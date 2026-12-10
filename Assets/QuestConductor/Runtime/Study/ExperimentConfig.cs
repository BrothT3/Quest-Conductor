using UnityEngine;
using QuestConductor.Core;

namespace QuestConductor
{
    [CreateAssetMenu(menuName="Quest Conductor/Experiment Config")]
    public sealed class ExperimentConfig : ScriptableObject
    {
        public string protocolVersion="pilot-0.1";
        [Tooltip("Serialized reference keeps the generated scene shader in player builds.")]
        public Shader unlitShader;
        public Lesson lesson=Lesson.SteadyPulse;
        public bool leftHanded;
        [Range(50,150)] public float targetBpm=90;
        [Range(30,90)] public float minimumBpm=45;
        [Range(100,220)] public float maximumBpm=180;
        [Min(5)] public float familiarisationSeconds=20;
        [Min(5)] public float assessmentSeconds=30;
        [Min(5)] public float trainingSeconds=60;
        [Min(.05f)] public float batonLength=.30f;
        [Min(.1f)] public float patternSize=.20f;
        [Min(.01f)] public float patternGateRadius=.08f;
        [Min(.01f)] public float pulseMinimumTravel=.06f;
        [Min(.01f)] public float pulseMinimumDownSpeed=.12f;
        [Min(.05f)] public float refractorySeconds=.28f;
        [Range(.02f,.15f)] public float schedulingLeadSeconds=.06f;
        [Min(.2f)] public float gestureTimeoutSeconds=2f;
        [Range(.01f,1)] public float audioVolume=.12f;
        // Smoothing is disclosed in metadata: it changes what the learner hears.
        [Range(1,100)] public float maximumTempoChangePerSecond=40;
        public float Duration(TrialPhase phase)
        {
            if(phase==TrialPhase.Familiarisation) return familiarisationSeconds;
            if(phase==TrialPhase.Training) return trainingSeconds;
            return assessmentSeconds;
        }
        public bool IsValid(out string reason)
        {
            reason="";
            if(minimumBpm<=0 || maximumBpm<=minimumBpm || targetBpm<minimumBpm || targetBpm>maximumBpm)
                reason="Tempo range must contain the target.";
            else if(refractorySeconds>=60f/maximumBpm)
                reason="Detector refractory interval must be shorter than the fastest supported beat interval.";
            else if(assessmentSeconds<=0 || trainingSeconds<=0 || familiarisationSeconds<=0)
                reason="Trial durations must be positive.";
            return reason.Length==0;
        }
    }
}
