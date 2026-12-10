using System;
using System.Collections.Generic;

namespace QuestConductor.Core
{
    public enum Condition { Fixed, Responsive }
    public enum Lesson { SteadyPulse, FourFour }
    public enum TrialPhase { Familiarisation, PreTest, Training, PostTest }

    // These types deliberately have no Unity dependency. They can be tested offline.
    public struct Point3
    {
        public double X, Y, Z;
        public Point3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public double Distance(Point3 b)
        { double x = X-b.X, y = Y-b.Y, z = Z-b.Z; return Math.Sqrt(x*x+y*y+z*z); }
    }

    public struct Beat
    {
        public double Time, Confidence;
        public int PatternIndex; // -1 for a pulse; 0..3 for the provisional 4/4 gates.
        public Beat(double time, double confidence, int index = -1)
        { Time = time; Confidence = confidence; PatternIndex = index; }
    }

    /// <summary>
    /// Detects a downward stroke followed by an upward rebound. Intended ONLY for
    /// the steady-pulse lesson. This is not a universal professional ictus detector.
    /// Invalid tracking/gaps erase the stroke history so reacquisition cannot make a beat.
    /// </summary>
    public sealed class PulseDetector
    {
        public double MinTravel = .06, MinDownSpeed = .12, ReboundSpeed = .04;
        public double RefractorySeconds = .28, MaximumGap = .15;
        bool seeded, descending;
        double lastTime, lastY, highY, lowY, lowestTime, peakDown;
        double lastBeat = double.NegativeInfinity;
        public void Reset()
        { seeded = descending = false; lastBeat = double.NegativeInfinity; }
        public bool Add(double time, double y, bool tracked, out Beat beat)
        {
            beat = default;
            if (!tracked || double.IsNaN(y) || double.IsInfinity(y)) { Reset(); return false; }
            double dt = time-lastTime;
            if (!seeded || dt <= 0 || dt > MaximumGap)
            {
                seeded = true; descending = false; highY = lowY = lastY = y;
                lastTime = lowestTime = time; peakDown = 0; return false;
            }
            double velocity = (y-lastY)/dt;
            lastTime = time; lastY = y;
            if (!descending)
            {
                highY = Math.Max(highY,y);
                if (velocity < -MinDownSpeed)
                { descending = true; lowY = y; lowestTime = time; peakDown = -velocity; }
                return false;
            }
            peakDown = Math.Max(peakDown,-velocity);
            if (y < lowY) { lowY = y; lowestTime = time; }
            if (velocity <= ReboundSpeed) return false;
            double travel = highY-lowY;
            descending = false; highY = y;
            if (travel < MinTravel || lowestTime-lastBeat < RefractorySeconds) return false;
            lastBeat = lowestTime;
            // Confidence is a heuristic amplitude/speed quality value, not a probability.
            double confidence = Math.Min(1, Math.Min(travel/(2*MinTravel),peakDown/(2*MinDownSpeed)));
            beat = new Beat(lowestTime,confidence); return true;
        }
    }

    /// <summary>
    /// Explicit scaffold for 4/4: enter four calibrated spatial regions in order.
    /// It rewards THIS template, not conducting competence. Replace/validate with an expert.
    /// Kept separate from pulse detection to avoid pretending every beat is a vertical bounce.
    /// </summary>
    public sealed class PatternGateDetector
    {
        public readonly Point3[] Targets;
        public double Radius = .08, MinimumTravel = .06, RefractorySeconds = .28;
        int expected; bool seeded; Point3 previous; double travel, lastTime;
        double lastBeat = double.NegativeInfinity;
        public PatternGateDetector(double size, bool leftHanded)
        {
            double sign = leftHanded ? -1 : 1;
            Targets = new[] { new Point3(0,-size,0), new Point3(-sign*size,0,0),
                new Point3(sign*size,0,0), new Point3(0,size,0) };
        }
        public void Reset()
        { expected=0; seeded=false; travel=0; lastBeat=double.NegativeInfinity; }
        public bool Add(double time, Point3 p, bool tracked, out Beat beat)
        {
            beat=default;
            if (!tracked) { Reset(); return false; }
            if (!seeded || time <= lastTime || time-lastTime > .15)
            { Reset(); seeded=true; previous=p; lastTime=time; return false; }
            travel+=previous.Distance(p); previous=p; lastTime=time;
            double distance=Targets[expected].Distance(p);
            if (distance>Radius || travel<MinimumTravel || time-lastBeat<RefractorySeconds) return false;
            beat=new Beat(time,Math.Max(0,1-distance/Radius),expected);
            expected=(expected+1)%4; travel=0; lastBeat=time; return true;
        }
    }

    // Robust interval median limits single-beat outliers without rounding tempo to integer BPM.
    public sealed class TempoEstimator
    {
        readonly Queue<double> intervals = new Queue<double>();
        double previous=double.NaN;
        public double Bpm { get; private set; }
        public bool HasEstimate { get { return intervals.Count>0; } }
        public TempoEstimator(double initialBpm) { Reset(initialBpm); }
        public void Reset(double initialBpm)
        { intervals.Clear(); previous=double.NaN; Bpm=initialBpm; }
        public bool Add(double time, double minimumBpm, double maximumBpm)
        {
            if (double.IsNaN(previous)) { previous=time; return false; }
            double dt=time-previous;
            if (dt<=0) return false;
            if (dt<60/maximumBpm) return false; // Ignore an implausible extra beat.
            previous=time;
            if (dt>60/minimumBpm) { intervals.Clear(); return false; }
            intervals.Enqueue(dt);
            while(intervals.Count>5) intervals.Dequeue();
            double[] sorted=intervals.ToArray(); Array.Sort(sorted);
            int mid=sorted.Length/2;
            double median=sorted.Length%2==0 ? (sorted[mid-1]+sorted[mid])*.5 : sorted[mid];
            Bpm=60/median; return true;
        }
    }

    /// <summary>
    /// Training is the only phase allowed to differ by assignment.
    /// Assessment has the same reference count-in and then silence in BOTH conditions.
    /// </summary>
    public static class TrialPolicy
    {
        public static bool IsResponsive(TrialPhase phase, Condition assigned)
        { return phase==TrialPhase.Training && assigned==Condition.Responsive; }
        public static bool IsAssessment(TrialPhase phase)
        { return phase==TrialPhase.PreTest || phase==TrialPhase.PostTest; }
        public static bool ShowGuide(TrialPhase phase) { return !IsAssessment(phase); }
    }
}
