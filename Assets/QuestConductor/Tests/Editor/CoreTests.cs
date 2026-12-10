using System;
using System.Collections.Generic;
using NUnit.Framework;
using QuestConductor.Core;

namespace QuestConductor.Tests
{
    public sealed class CoreTests
    {
        [Test] public void PulseDetectorFindsRepeatedReboundsAt90Bpm()
        {
            var detector=new PulseDetector(); var times=new List<double>();
            for(int i=0;i<900;i++)
            {
                double t=i/90.0, y=.15*Math.Cos(t*2*Math.PI*1.5);
                if(detector.Add(t,y,true,out Beat b)) times.Add(b.Time);
            }
            Assert.That(times.Count,Is.InRange(14,15));
            for(int i=1;i<times.Count;i++) Assert.That(times[i]-times[i-1],Is.EqualTo(2.0/3).Within(.025));
        }
        [Test] public void StationaryNoiseDoesNotBecomeBeats()
        {
            var detector=new PulseDetector(); int count=0;
            for(int i=0;i<900;i++)
                if(detector.Add(i/90.0,.002*Math.Sin(i*1.7),true,out _)) count++;
            Assert.That(count,Is.Zero);
        }
        [Test] public void TrackingLossCannotCompleteAnOldStroke()
        {
            var d=new PulseDetector();
            d.Add(0,.3,true,out _); d.Add(.1,.1,true,out _);
            d.Add(.11,0,false,out _);
            Assert.That(d.Add(.12,.2,true,out _),Is.False);
            Assert.That(d.Add(.13,.3,true,out _),Is.False);
        }
        [Test] public void FourFourRequiresTheCorrectNextGate()
        {
            var d=new PatternGateDetector(.2,false);
            d.Add(0,new Point3(0,0,0),true,out _);
            bool accepted=false;
            for(int i=1;i<=8;i++) accepted|=d.Add(i*.05,new Point3(.2*i/8,0,0),true,out _);
            Assert.That(accepted,Is.False,"The outward gate must not count as the initial downbeat.");
        }
        [Test] public void PatternDoesNotCountStationaryHoldingAsRepeatedBeats()
        {
            var d=new PatternGateDetector(.2,false); int count=0;
            for(int i=0;i<100;i++) if(d.Add(i*.02,new Point3(0,-.2,0),true,out _)) count++;
            Assert.That(count,Is.Zero);
        }
        [Test] public void TempoMedianRejectsAnExtraBeatAndResetsAfterAGap()
        {
            var e=new TempoEstimator(90); e.Add(0,45,180); e.Add(2.0/3,45,180);
            e.Add(2.0/3+.02,45,180); e.Add(4.0/3,45,180);
            Assert.That(e.Bpm,Is.EqualTo(90).Within(.01));
            e.Add(10,45,180); Assert.That(e.HasEstimate,Is.False);
            e.Add(10.5,45,180); Assert.That(e.Bpm,Is.EqualTo(120).Within(.01));
        }
        [Test] public void AssignmentNeverChangesAssessmentPolicy()
        {
            foreach(Condition c in Enum.GetValues(typeof(Condition)))
            {
                Assert.That(TrialPolicy.IsResponsive(TrialPhase.PreTest,c),Is.False);
                Assert.That(TrialPolicy.IsResponsive(TrialPhase.PostTest,c),Is.False);
                Assert.That(TrialPolicy.ShowGuide(TrialPhase.PreTest),Is.False);
            }
            Assert.That(TrialPolicy.IsResponsive(TrialPhase.Training,Condition.Responsive),Is.True);
            Assert.That(TrialPolicy.IsResponsive(TrialPhase.Training,Condition.Fixed),Is.False);
        }
    }
}
