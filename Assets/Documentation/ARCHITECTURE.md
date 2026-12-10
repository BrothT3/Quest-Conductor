# Architecture and commented-code walkthrough

## Design goal

Keep the experiment condition separate from motion capture and assessment. The same sensors, detection rules, instructions, and logging must be used in both assignments. Only training playback changes. Avoid a separate “responsive app” and “fixed app” that diverge over time.

```mermaid
flowchart TD
    Config["ExperimentConfig + participant setup"] --> App["ConductorApp: session state"]
    Input["BatonInput: Quest pose"] --> Detector["Pulse or 4/4 detector"]
    Detector --> Tempo["TempoEstimator"]
    Tempo --> Audio["OrchestraPlayer"]
    App --> Audio
    Audio --> View["RehearsalView"]
    Input --> Log["SessionLogger"]
    Detector --> Log
    App --> Log
    Audio --> Log
```

`ConductorApp` owns the update order and calls these components. No global event bus or dependency-injection framework is needed for this size of prototype.

## Code map

| File | Responsibility | Change it when… |
|---|---|---|
| `Runtime/Core/ConductingCore.cs` | Domain types, pulse detector, provisional gate detector, tempo estimator, trial policy | Revising gesture rules or pure timing logic |
| `Runtime/XR/BatonInput.cs` | Input asset reading, tracking flags, head driver, computed baton tip, desktop input | Changing hardware/input method |
| `Runtime/Audio/OrchestraPlayer.cs` | Generated sound bank, note scheduling, tempo adaptation, stop/start | Replacing tones with instrument samples or changing timing behaviour |
| `Runtime/Study/ExperimentConfig.cs` | Protocol parameters in a ScriptableObject | Defining a frozen experiment configuration |
| `Runtime/Study/ConductorApp.cs` | Calibration, phases, resets, condition selection, abort handling | Changing the experimental procedure |
| `Runtime/Study/SessionLogger.cs` | Session metadata and raw/event CSV files | Changing the recording schema |
| `Runtime/Presentation/RehearsalView.cs` | Placeholder scene, instructions, guide and musician pulses | Adding visual polish |
| `Editor/DemoSceneBuilder.cs` | Generates assets/scene; researcher Inspector buttons | Changing initial scene setup |
| `Tests/Editor/CoreTests.cs` | NUnit checks of detector, timing, and condition policy | Regression-testing core changes |
| `Tools/analyse_session.py` | Descriptive per-trial metrics from saved recordings | Refining the analysis protocol |

## Input and coordinate systems

Raw controller poses are expressed in floor-relative tracking space. The sample has an identity root transform. A head TrackedPoseDriver updates at render time; data capture uses the frame observation time, not a claimed hardware sensor timestamp.

The baton tip is calculated as:

```csharp
// A rigid baton needs a handle pose and a known offset, not independent tip tracking.
frame.Tip = frame.Position
          + frame.Rotation * Vector3.forward * batonLength;
```

The +Z offset is a prototype convention. Check its physical alignment with the Touch controller and the participant's grip. If it is awkward, expose a local position/rotation offset instead of asking the participant to adapt to an incorrect virtual grip.

Calibration stores the tip's neutral position and headset yaw. The resulting local plane is upright and facing the ensemble. Recentring invalidates calibration, aborts any active trial, and requests recalibration. For a study, restart the participant session if recalibration would make pre/post measurements incomparable.

## Gesture interpretation

### Steady pulse

`PulseDetector` observes vertical tip motion. It requires a downward stroke with minimum speed and excursion, followed by an upward rebound. It records the lowest observed point as the beat timestamp. Detection is therefore known slightly after the candidate beat occurred; `observed_time_s` preserves this distinction.

This detector is intentionally specific to the pulse exercise. It will miss other legitimate conducting techniques. Calibrate it against expert-labelled recordings before using its output as a learning metric.

### 4/4 exploration

`PatternGateDetector` requires entry into four spatial regions in order: down, inward, outward, up (mirrored for the left hand). It makes the teaching constraint explicit and has hysteresis through minimum travel and a refractory interval.

This is a provisional interaction scaffold. It does **not** measure expressive communication or validate professional 4/4 technique. The gate centre/radius/plane and beat semantics need expert review. Do not use the number of accepted gates as an independent pattern-quality score. Raw trajectories support external annotation.

### Tempo

The estimator uses the median of the last five accepted intervals. Too-short events are ignored; an excessively long interval resets history. The playback BPM slews toward the estimate with a configured maximum change per second. These filters improve continuity but also change the feedback and its delay; freeze them before a main study.

## Condition isolation

The exact shared policy is:

```csharp
// Assignment affects training only. Both pre-test and post-test remain identical.
public static bool IsResponsive(TrialPhase phase, Condition assigned)
{
    return phase == TrialPhase.Training
        && assigned == Condition.Responsive;
}

// Both assessments use a reference count-in followed by silence.
public static bool IsAssessment(TrialPhase phase)
{
    return phase == TrialPhase.PreTest
        || phase == TrialPhase.PostTest;
}
```

Familiarisation uses fixed playback in both assignments. Training uses the assigned musical clock. A static spatial guide is available equally in both training conditions, with no animated ghost. Decide whether that guide is appropriate for the final research question and hold the choice constant.

## Musical response

The player schedules a short original C-major exercise. Notes are generated at fixed pitches, so changing the interval between notes changes tempo without transposing the music. This is a proof-of-interaction sound source, not an orchestral sound library.

```csharp
// Audio uses Unity's DSP clock. A frame's Update timing is not the sound onset time.
source.clip = clip;
source.volume = config.audioVolume * gain;
source.PlayScheduled(time);
```

A future beat is scheduled once it enters the short scheduling horizon. Once committed, it is not rescheduled by a subsequent gesture. A stalled frame skips the old deadline rather than firing a burst of overdue notes. The pool allows decays to overlap.

The initial implementation follows tempo, **not phase**. If the learner starts half a beat out of phase, the musical tempo can match while beat onsets remain offset. This matters pedagogically. Before the main experiment, decide whether to add bounded phase correction, a first-gesture launch, or a different response model, and evaluate that behaviour with an expert. Do not describe the current code as an orchestra precisely following every ictus.

The ensemble's visual motion follows playback events in both assignments. `audio_scheduled` logs an intended DSP time; `visual_beat_presented` logs the frame-side presentation. Neither measures physical sound at the ear. Use an external audio/video measurement if latency is a study variable.

## Lifecycle and data quality

An active trial is aborted on prolonged tracking loss, runtime focus/pause events, origin changes, operator abort, or large DSP/realtime divergence. A retry gets a new trial number. Brief tracking gaps reset detector and estimator state; raw validity flags let the analysis omit crossing intervals.

A session freezes its configuration and creates a unique directory. Buffered writes flush roughly once per second, keeping per-frame disk overhead lower; an OS crash may lose the final buffer. IO failures stop the trial. Logging presently allocates CSV strings per frame: profile the Quest build, and replace this with a bounded writer queue if allocation/IO affects frame timing.

The Python metrics are derived from this detector, so they are not an independent assessment. Expert ratings or independently annotated beat events should supplement them. No total “conducting score” is calculated.

## Extension boundaries

1. Replace the detector using labelled motion without rewriting the audio or logging layers.
2. Replace generated tones with a licensed sample bank in `OrchestraPlayer`.
3. Add true phase-following only after defining the intended interaction and latency trade-off.
4. Replace capsules with efficient musician meshes/animations while keeping visual responses tied to the same playback events.
5. Add XR Interaction Toolkit menus if needed; retain a single camera rig and a single owner for controller poses.
6. Add free-hand dynamics as a separate lesson/experimental factor, rather than silently extending the current task.
7. Add delayed retention/transfer trials by extending `TrialPhase`, the policy, and the tests together.
