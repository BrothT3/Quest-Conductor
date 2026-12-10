using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuestConductor
{
    /// <summary>
    /// DSP-clock sequencer with generated placeholder instrument tones. Pitch remains fixed
    /// when tempo changes. Replace the sample bank with licensed recordings later.
    /// Scheduled beats are committed: new gestures only influence future unscheduled beats.
    /// </summary>
    public sealed class OrchestraPlayer : MonoBehaviour
    {
        public event Action<double,int,bool> Scheduled; // dsp time, beat index, count-in?
        public event Action<double,int,bool> Presented; // frame-side visual marker, not measured audio onset
        readonly List<AudioClip> clips=new List<AudioClip>();
        readonly List<AudioSource> voices=new List<AudioSource>();
        readonly Queue<PendingBeat> pending=new Queue<PendingBeat>();
        struct PendingBeat { public double Time; public int Index; public bool CountIn; }
        // Original simple C-major exercise: one note per beat, four-bar loop.
        readonly int[] melody={0,2,4,2, 0,2,4,7, 7,4,2,0, 2,4,2,0};
        ExperimentConfig config; AudioClip click;
        double nextDsp,startDsp,endDsp; int index,voice;
        bool active,assessment;
        public bool Stalled { get; private set; }
        public float CurrentBpm { get; private set; }
        public void Initialise(ExperimentConfig c)
        {
            config=c;
            for(int n=0;n<12;n++) clips.Add(Tone(261.6256*Math.Pow(2,n/12.0),.28,false));
            click=Tone(880,.035,true);
            // Pooled voices avoid frame-time allocation and allow short overlapping decays.
            for(int i=0;i<24;i++)
            {
                var go=new GameObject("Voice "+i); go.transform.SetParent(transform,false);
                var source=go.AddComponent<AudioSource>(); source.playOnAwake=false;
                source.spatialBlend=0; source.volume=config.audioVolume; voices.Add(source);
            }
        }
        static AudioClip Tone(double frequency,double duration,bool pure)
        {
            const int rate=48000; int count=(int)(rate*duration); var samples=new float[count];
            for(int i=0;i<count;i++)
            {
                double t=(double)i/rate;
                double envelope=Math.Min(1,t/.006)*Math.Exp(-t/(duration*.27))*Math.Min(1,(duration-t)/.015);
                double fundamental=Math.Sin(2*Math.PI*frequency*t);
                samples[i]=(float)(.45*envelope*(pure ? fundamental : fundamental+.25*Math.Sin(4*Math.PI*frequency*t)));
            }
            var clip=AudioClip.Create("Generated "+frequency.ToString("F0"),count,1,rate,false);
            clip.SetData(samples,0); return clip;
        }
        public double StartTrial(bool isAssessment,float duration)
        {
            Stop(); assessment=isAssessment; active=true; index=0; Stalled=false;
            CurrentBpm=config.targetBpm; startDsp=AudioSettings.dspTime+.25;
            nextDsp=startDsp; endDsp=startDsp+4*60.0/config.targetBpm+duration;
            return startDsp+4*60.0/config.targetBpm; // Four reference beats precede measured practice.
        }
        public void Tick(bool responsive,float estimatedBpm,bool gestureFresh)
        {
            double now=AudioSettings.dspTime;
            while(pending.Count>0 && pending.Peek().Time<=now)
            { var p=pending.Dequeue(); Presented?.Invoke(p.Time,p.Index,p.CountIn); }
            if(!active) return;
            bool countIn=index<4;
            bool shouldStall=!countIn && responsive && !gestureFresh;
            Stalled=shouldStall;
            if(shouldStall) return; // Already scheduled short sound can finish; no additional beats are queued.
            float desired=responsive && !countIn ? estimatedBpm : config.targetBpm;
            CurrentBpm=Mathf.MoveTowards(CurrentBpm,Mathf.Clamp(desired,config.minimumBpm,config.maximumBpm),
                config.maximumTempoChangePerSecond*Time.unscaledDeltaTime);
            if(nextDsp<now+.01)
            {
                // A missed deadline/long stop must never create a burst of catch-up notes.
                nextDsp=now+config.schedulingLeadSeconds;
            }
            if(nextDsp>=endDsp || (assessment && index>=4)) return;
            if(nextDsp>now+config.schedulingLeadSeconds) return;
            bool isCountIn=index<4; int musicalIndex=index-4;
            if(isCountIn) Play(click,nextDsp,1);
            else
            {
                Play(clips[melody[musicalIndex%melody.Length]],nextDsp,.75f);
                if(musicalIndex%4==0) { Play(clips[0],nextDsp,.25f); Play(clips[7],nextDsp,.20f); }
            }
            pending.Enqueue(new PendingBeat {Time=nextDsp,Index=Math.Max(0,musicalIndex),CountIn=isCountIn});
            Scheduled?.Invoke(nextDsp,index,isCountIn);
            index++; nextDsp+=60.0/CurrentBpm;
        }
        void Play(AudioClip clip,double time,float gain)
        {
            var source=voices[voice++%voices.Count]; source.clip=clip;
            source.volume=config.audioVolume*gain; source.PlayScheduled(time);
        }
        public void Stop()
        { active=false; pending.Clear(); foreach(var s in voices) s.Stop(); }
        void OnDestroy()
        { Stop(); foreach(var clip in clips) Destroy(clip); if(click!=null) Destroy(click); }
    }
}
