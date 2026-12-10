using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using QuestConductor.Core;

namespace QuestConductor
{
    /// <summary>
    /// One directory per session; never overwrites an earlier participant's recording.
    /// CSV uses invariant decimals and quoted text. All writing happens on Unity's main thread.
    /// Disk errors are surfaced to the controller, which aborts the trial rather than losing data silently.
    /// </summary>
    public sealed class SessionLogger : IDisposable
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        StreamWriter motion,beats,events;
        double nextFlush; long sequence;
        public string DirectoryPath { get; private set; }
        public string Error { get; private set; }
        public bool Healthy { get { return Error==null; } }
        [Serializable] sealed class Metadata
        {
            public string sessionId,participantCode,condition,createdUtc,unityVersion,appVersion;
            public string deviceModel,operatingSystem,configJson,coordinateSystem,clockNotes;
            public bool desktopSimulation;
        }
        public SessionLogger(string participant,Condition condition,ExperimentConfig config,bool simulation)
        {
            if(!Regex.IsMatch(participant??"",@"^[A-Za-z0-9_-]{1,32}$"))
                throw new ArgumentException("Use a 1-32 character anonymous participant code: letters, digits, _ or -.");
            string id=DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff")+"_"+Guid.NewGuid().ToString("N").Substring(0,8);
            DirectoryPath=Path.Combine(Application.persistentDataPath,"Sessions",participant+"_"+id);
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                var data=new Metadata {sessionId=id,participantCode=participant,condition=condition.ToString(),
                    createdUtc=DateTime.UtcNow.ToString("O"),unityVersion=Application.unityVersion,
                    appVersion=Application.version,deviceModel=SystemInfo.deviceModel,operatingSystem=SystemInfo.operatingSystem,
                    configJson=JsonUtility.ToJson(config,true),desktopSimulation=simulation,
                    coordinateSystem="Raw pose: XR tracking-space metres. Calibrated tip: metres relative to tip at calibration, yaw aligned to head.",
                    clockNotes="realtime_s: frame observation time. dsp_s: audio clock at observation. Scheduled events are not measured acoustic onset."};
                File.WriteAllText(Path.Combine(DirectoryPath,"metadata.json"),JsonUtility.ToJson(data,true));
                motion=Writer("motion.csv"); beats=Writer("beats.csv"); events=Writer("events.csv");
                motion.WriteLine("sequence,trial,phase,realtime_s,dsp_s,tracked,head_tracked,px,py,pz,qx,qy,qz,qw,tip_x,tip_y,tip_z,local_x,local_y,local_z,estimated_bpm,playback_bpm");
                beats.WriteLine("trial,phase,beat_time_s,observed_time_s,confidence,pattern_index,estimated_bpm");
                events.WriteLine("trial,phase,realtime_s,dsp_s,event,detail");
            }
            catch(Exception e) { Error=e.Message; Dispose(); throw; }
        }
        StreamWriter Writer(string name) { return new StreamWriter(Path.Combine(DirectoryPath,name),false,new UTF8Encoding(false),65536); }
        static string N(double n) { return n.ToString("R",Inv); }
        static string Q(string s) { return "\""+(s??"").Replace("\"","\"\"")+"\""; }
        void Write(Action action)
        { if(!Healthy) return; try { action(); } catch(Exception e) { Error=e.Message; Debug.LogError("Recording stopped: "+Error); } }
        public void Motion(int trial,TrialPhase phase,BatonFrame f,bool headValid,Vector3 local,double estimate,double playback)
        {
            Write(()=>motion.WriteLine(string.Join(",",new[]{(++sequence).ToString(Inv),trial.ToString(Inv),phase.ToString(),
                N(f.Realtime),N(f.DspTime),f.Valid?"1":"0",headValid?"1":"0",
                N(f.Position.x),N(f.Position.y),N(f.Position.z),N(f.Rotation.x),N(f.Rotation.y),N(f.Rotation.z),N(f.Rotation.w),
                N(f.Tip.x),N(f.Tip.y),N(f.Tip.z),N(local.x),N(local.y),N(local.z),N(estimate),N(playback)})));
        }
        public void Beat(int trial,TrialPhase phase,Beat b,double observed,double bpm)
        { Write(()=>beats.WriteLine(string.Join(",",new[]{trial.ToString(Inv),phase.ToString(),N(b.Time),N(observed),N(b.Confidence),b.PatternIndex.ToString(Inv),N(bpm)}))); }
        public void Event(int trial,TrialPhase phase,string name,string detail="")
        { Write(()=>events.WriteLine(string.Join(",",new[]{trial.ToString(Inv),phase.ToString(),N(Time.realtimeSinceStartupAsDouble),N(AudioSettings.dspTime),Q(name),Q(detail)}))); }
        public void FlushIfDue(double now)
        { if(now<nextFlush) return; nextFlush=now+1; Write(()=>{motion.Flush(); beats.Flush(); events.Flush();}); }
        public void Dispose()
        {
            // Close each file even if a previous flush fails (e.g. the device storage is full).
            foreach(var writer in new[]{motion,beats,events})
                try { writer?.Dispose(); } catch(Exception e) { if(Error==null) Error=e.Message; }
            motion=beats=events=null;
        }
    }
}
