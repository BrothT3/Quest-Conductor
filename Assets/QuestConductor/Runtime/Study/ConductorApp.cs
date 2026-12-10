using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using QuestConductor.Core;

namespace QuestConductor
{
    /// <summary>
    /// Composition root and explicit trial state machine. Setup -> demonstration/familiarisation
    /// -> pre-test -> training -> post-test -> done. An interrupted trial is aborted, never resumed
    /// invisibly. The next button repeats that phase in a NEW trial with its own log index.
    /// </summary>
    public sealed class ConductorApp : MonoBehaviour
    {
        public ExperimentConfig config;
        public InputActionAsset inputActions;
        public string participantCode="pilot";
        public Condition assignedCondition=Condition.Responsive;
        public bool desktopSimulation;
        public string Status { get; private set; }="Starting";
        public string LogDirectory { get { return logger?.DirectoryPath??"Not started"; } }
        public bool Running { get; private set; }
        // Observer-only diagnostics; never added to the assessment HUD.
        public int DetectedBeats { get; private set; }
        public string Diagnostics => input==null ? "Not initialized" :
            $"Phase: {phase} | Calibrated: {calibrated} | Measuring: {measuring}\n"+
            $"Head tracked: {input.HeadValid} | Baton tracked: {input.Frame.Valid}\n"+
            $"Detected beats: {DetectedBeats} | Gesture BPM: {tempo?.Bpm:F1} (estimate ready: {tempo?.HasEstimate}) | Audio BPM: {orchestra?.CurrentBpm:F1} | Stalled: {orchestra?.Stalled}\n"+
            $"Last detected beat age: {(DetectedBeats==0 ? "none" : (Time.realtimeSinceStartupAsDouble-lastGesture).ToString("F2")+" s")}";
        [Serializable] sealed class Setup { public string participantCode; public string condition; }
        BatonInput input; OrchestraPlayer orchestra; RehearsalView view; SessionLogger logger;
        PulseDetector pulse; PatternGateDetector pattern; TempoEstimator tempo;
        TrialPhase phase=TrialPhase.Familiarisation;
        int trial; bool calibrated,complete,measuring,failed,previousTracking=true,started;
        Vector3 centre; Quaternion inverseYaw;
        double exerciseDsp,endDsp,lastGesture,invalidSince=-1,lastDsp,lastRealtime,nextHud;
        ExperimentConfig settings; // Snapshot prevents Inspector edits changing a running protocol.

        void Start()
        {
            try
            {
                if(config==null || inputActions==null) throw new InvalidOperationException("Assign configuration and input asset, or use Tools > Quest Conductor > Create Demo Scene.");
                settings=Instantiate(config);
                if(!settings.IsValid(out string reason)) throw new InvalidOperationException(reason);
                LoadSetup();
                view=GetComponent<RehearsalView>();
                if(view==null) view=gameObject.AddComponent<RehearsalView>();
                view.Initialise(settings);
                input=gameObject.AddComponent<BatonInput>(); input.actions=inputActions;
                input.head=view.Camera.transform; input.baton=view.Baton; input.leftHanded=settings.leftHanded;
                input.batonLength=settings.batonLength; input.desktopSimulation=desktopSimulation; input.Initialise();
                orchestra=gameObject.AddComponent<OrchestraPlayer>(); orchestra.Initialise(settings);
                orchestra.Scheduled+=(time,index,count)=>logger?.Event(trial,phase,"audio_scheduled",
                    time.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+";index="+index+";count_in="+count);
                orchestra.Presented+=(time,index,count)=>
                {
                    // No visual metronome during the silent part of an assessment.
                    view.Pulse(); logger?.Event(trial,phase,"visual_beat_presented","count_in="+count);
                };
                pulse=new PulseDetector {MinTravel=settings.pulseMinimumTravel,
                    MinDownSpeed=settings.pulseMinimumDownSpeed,RefractorySeconds=settings.refractorySeconds};
                pattern=new PatternGateDetector(settings.patternSize,settings.leftHanded)
                    {Radius=settings.patternGateRadius,RefractorySeconds=settings.refractorySeconds};
                tempo=new TempoEstimator(settings.targetBpm);
                logger=new SessionLogger(participantCode,assignedCondition,settings,desktopSimulation);
                Status="Hold the baton tip at the centre of your comfortable gesture area.\nFace the ensemble. Press the OTHER controller's primary button to calibrate.";
                started=true;
            }
            catch(Exception e) { Fail(e.Message); }
        }
        void LoadSetup()
        {
            // Optional device-side researcher setup, allowing new IDs without rebuilding the APK.
            string path=Path.Combine(Application.persistentDataPath,"study-setup.json");
            if(!File.Exists(path)) return;
            Setup setup=JsonUtility.FromJson<Setup>(File.ReadAllText(path));
            if(setup==null || string.IsNullOrWhiteSpace(setup.participantCode) ||
                !Enum.TryParse(setup.condition,false,out Condition parsed) || !Enum.IsDefined(typeof(Condition),parsed))
                throw new InvalidOperationException("Invalid study-setup.json. Use Fixed or Responsive and an anonymous participant code.");
            participantCode=setup.participantCode; assignedCondition=parsed;
        }
        void Update()
        {
            if(!started || failed) return;
            input.Poll(); var f=input.Frame; bool valid=f.Valid&&input.HeadValid;
            if(input.ConsumeOriginChange() && calibrated)
            {
                AbortTrial("tracking_origin_changed"); calibrated=false;
                logger.Event(trial,phase,"recalibration_required");
                Status="Tracking origin changed. Return to the starting position and recalibrate.";
            }
            if(input.AbortPressed) AbortTrial("operator_abort");
            else if(input.NextPressed) Advance();
            Vector3 local=f.Valid&&calibrated ? inverseYaw*(f.Tip-centre) : Vector3.zero;
            if(Running)
            {
                double real=f.Realtime, dsp=f.DspTime;
                // Audio-device changes/headset suspension can discontinuously change the DSP clock.
                if(lastRealtime>0 && (dsp<lastDsp || Math.Abs((dsp-lastDsp)-(real-lastRealtime))>.25))
                    AbortTrial("clock_discontinuity");
                lastDsp=dsp; lastRealtime=real;
                if(!valid)
                {
                    if(previousTracking) logger.Event(trial,phase,"tracking_lost");
                    if(invalidSince<0) invalidSince=real;
                    pulse.Reset(); pattern.Reset(); tempo.Reset(settings.targetBpm);
                    if(real-invalidSince>.25) AbortTrial("tracking_loss");
                }
                else
                {
                    if(!previousTracking) logger.Event(trial,phase,"tracking_recovered");
                    invalidSince=-1;
                }
                previousTracking=valid;
                if(Running && !measuring && dsp>=exerciseDsp)
                {
                    measuring=true; ResetDetection();
                    // Timestamp the intended DSP boundary as well as its frame-side observation.
                    logger.Event(trial,phase,"measurement_start",exerciseDsp.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                }
                if(Running && dsp>=endDsp) FinishTrial();
                if(Running)
                {
                    if(measuring && valid)
                    {
                        Beat beat;
                        bool found=settings.lesson==Lesson.SteadyPulse
                            ? pulse.Add(real,local.y,true,out beat)
                            : pattern.Add(real,new Point3(local.x,local.y,local.z),true,out beat);
                        if(found)
                        {
                            lastGesture=real; DetectedBeats++;
                            tempo.Add(beat.Time,settings.minimumBpm,settings.maximumBpm);
                            logger.Beat(trial,phase,beat,real,tempo.Bpm);
                        }
                    }
                    bool responsive=TrialPolicy.IsResponsive(phase,assignedCondition);
                    bool fresh=real-lastGesture<settings.gestureTimeoutSeconds;
                    orchestra.Tick(responsive,(float)tempo.Bpm,fresh&&valid);
                    logger.Motion(trial,phase,f,input.HeadValid,local,tempo.Bpm,orchestra.CurrentBpm);
                    if(real>nextHud)
                    {
                        nextHud=real+.2;
                        Status=!measuring ? "Listen to four reference beats." :
                            (TrialPolicy.IsAssessment(phase) ? "Continue the target pulse without music." : "Conduct the ensemble at the target tempo.")+
                            "\n"+Math.Max(0,endDsp-dsp).ToString("F0")+" seconds remaining";
                    }
                }
            }
            logger.FlushIfDue(f.Realtime);
            if(!logger.Healthy) { Fail("Recording failed: "+logger.Error); return; }
            bool guide=calibrated && !complete && (!Running || TrialPolicy.ShowGuide(phase));
            view.Tick(guide,calibrated&&!Running&&phase==TrialPhase.Familiarisation);
            view.Message(settings.lesson==Lesson.SteadyPulse ? "Steady pulse" : "Four-beat pattern (provisional)",Status);
        }
        public void Advance()
        {
            if(failed || !started || Running || complete) return;
            if(!input.Frame.Valid || !input.HeadValid) { Status="Head and baton must be tracked before continuing."; return; }
            if(!calibrated)
            {
                centre=input.Frame.Tip;
                Quaternion yaw=Quaternion.Euler(0,input.head.eulerAngles.y,0); inverseYaw=Quaternion.Inverse(yaw);
                calibrated=true; view.Calibrate(centre,yaw);
                logger.Event(trial,phase,"calibration",JsonUtility.ToJson(new Calibration {tip=centre,yaw=yaw.eulerAngles.y}));
                Status="Watch the cyan demonstration. Practise the motion.\nPress primary again for familiarisation; secondary aborts a trial.";
                return;
            }
            trial++; Running=true; measuring=false; previousTracking=true; invalidSince=-1;
            lastRealtime=0; ResetDetection();
            logger.Event(trial,phase,"trial_start","assigned="+assignedCondition);
            exerciseDsp=orchestra.StartTrial(TrialPolicy.IsAssessment(phase),settings.Duration(phase));
            endDsp=exerciseDsp+settings.Duration(phase);
            logger.Event(trial,phase,"measurement_boundary_dsp",exerciseDsp.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
        }
        [Serializable] struct Calibration { public Vector3 tip; public float yaw; }
        void ResetDetection()
        { DetectedBeats=0; pulse.Reset(); pattern.Reset(); tempo.Reset(settings.targetBpm); lastGesture=Time.realtimeSinceStartupAsDouble; }
        void FinishTrial()
        {
            orchestra.Stop(); Running=false; measuring=false;
            logger.Event(trial,phase,"trial_complete");
            if(phase==TrialPhase.PostTest)
            { complete=true; Status="Session complete.\nPlease tell the researcher you are finished."; }
            else { phase=(TrialPhase)((int)phase+1); Status="Take a short break.\nPress primary when ready for "+phase+"."; }
        }
        public void AbortTrial(string reason="operator_abort")
        {
            if(!Running) return;
            orchestra.Stop(); Running=false; measuring=false;
            logger?.Event(trial,phase,"trial_aborted",reason); ResetDetection();
            Status="Trial interrupted. Tell the researcher.\nPress primary to REPEAT this phase after the issue is resolved.";
        }
        void Fail(string reason)
        { failed=true; Running=false; orchestra?.Stop(); Status=reason; Debug.LogError(reason); if(view!=null) view.Message("Setup or recording error",reason); }
        void OnApplicationPause(bool paused) { if(paused) AbortTrial("application_paused"); }
        void OnApplicationFocus(bool focus) { if(!focus && !Application.isEditor) AbortTrial("application_focus_lost"); }
        void OnDestroy()
        {
            if(Running) AbortTrial("application_closed");
            logger?.Dispose(); if(settings!=null) Destroy(settings);
        }
    }
}
