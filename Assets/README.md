# Quest Conductor — Unity prototype starter

A small, commented Unity implementation for a Meta Quest 3 conducting experiment. Import it into your own Unity project. This is an **Assets starter kit**, not an APK or a Unity project with tested platform settings.

## What is implemented

- Editor menu that creates a scene, an Input Actions asset, and an experiment configuration.
- One controller as a baton; the other controller advances/aborts trials.
- OpenXR/Input System pose reading and a before-render head pose driver.
- A generated rehearsal room and six placeholder musicians.
- Steady-pulse rebound detection and a separate, provisional ordered 4/4 gate detector.
- A tempo estimator and a DSP-scheduled musical exercise using generated tones.
- Fixed versus responsive training with the same pre/post assessment policy.
- Calibration, demonstration, familiarisation, pre-test, training, post-test, and completion.
- Tracking and interruption handling, configuration snapshots, and CSV/JSON logging.
- Python analysis with tests and Unity Edit Mode tests for the pure C# logic.

**Not implemented or validated:** professional orchestral synthesis, realistic musicians, free-hand dynamics, professional conducting recognition, automatic independent pattern-quality scoring, participant randomisation, retention/transfer assessment, a polished questionnaire interface, or a deployment tested on Quest hardware. The response follows estimated **tempo**, not beat-for-beat phase alignment. It starts at the target tempo and stops scheduling additional musical beats after the gesture timeout.

## Quick start in Unity

1. Create a **Unity 6 LTS 3D project**, preferably the Universal 3D template. Install Android Build Support, the SDK/NDK, and OpenJDK through Unity Hub if building standalone.
2. **Before copying these scripts**, install the released versions offered for your Editor of:
   - Input System (`com.unity.inputsystem`).
   - XR Plug-in Management (`com.unity.xr.management`).
   - OpenXR Plugin (`com.unity.xr.openxr`).
   - Test Framework (`com.unity.test-framework`) to run the supplied Edit Mode tests.
3. Set Active Input Handling to **Input System Package (New)** and restart if prompted.
4. Copy `Assets/QuestConductor` from this kit into your project's `Assets` folder. Keep `Documentation` and `Tools` alongside your project for reference.
5. Wait for import/compilation. Choose **Tools > Quest Conductor > Create Demo Scene**.
6. The menu creates assets under `Assets/QuestConductor/Generated` and opens the scene. Select the `Quest Conductor` object to inspect its configuration and participant assignment. Repeated creation uses unique paths.
7. Add the generated scene to your build's scene list. Keep the root transform at position/rotation zero and scale one. The app creates its camera and scene presentation at runtime; do not add a second XR camera or AudioListener.
8. Configure XR for the platform you will run (details below). There is no need to install the Meta all-in-one SDK or XR Interaction Toolkit for this first version. XRI can be added later for richer menus and interaction.

API references checked: OpenXR 1.14 documentation and Input System 1.11 documentation. These are API reference baselines, not a claim that this exact combination was compiled or that they are the newest releases. Resolve packages for your installed Unity version, then record/freeze the actual Editor and `Packages/packages-lock.json` for the experiment.

### Quest 3 standalone build

- Select Android in Build Profiles (or Build Settings in older UI).
- Enable OpenXR under XR Plug-in Management **on the Android tab**; enable initialization on startup.
- Enable the Meta Quest support feature/group provided by your OpenXR package and the **Oculus Touch Controller Profile** used by the generated bindings. If Unity's Quest configuration recommends the Unity OpenXR: Meta package, install its compatible released version and complete validation. Do not enable a second competing XR loader.
- Use IL2CPP and ARM64. Choose API levels and rendering options accepted by the installed OpenXR/Quest Project Validation rather than guessing version numbers.
- Resolve Project Validation errors for Android. Use a unique application identifier, for example `com.yourteam.questconductor`.
- Enable developer mode and USB debugging on the Quest, connect it, and use Build And Run.
- This starter requests floor-relative tracking. Before pressing calibration, stand facing the ensemble with space for your arms. If floor mode or pose actions are not available, it will not allow a trial to start.
- Run a real-device smoke test before participant use. Desktop simulation is not a hardware test.

### Quest Link / PC development

Configure OpenXR separately for the desktop platform and use the Meta PC OpenXR runtime. Use the same generated action asset and scene. Keep the connection method fixed during a study because performance/latency may differ from standalone Android.

### Desktop debug mode

Before entering Play Mode, enable `Desktop Simulation` on `ConductorApp`. Mouse position moves the baton; Space calibrates/advances and Escape aborts. The generated camera is fixed. No hardware pose is required. Simulation is recorded in metadata so those sessions can be excluded from research data. Restart Play Mode to change simulation mode.

## Controls and session flow

Default: baton in the **right** hand. Change `Left Handed` in the config before starting a new session.

| Action | Right-hand baton | Left-hand baton |
|---|---|---|
| Calibrate / next phase | Left X button | Right A button |
| Abort current trial | Left Y button | Right B button |

1. Hold the **tip** at the centre of your intended gesture area and press the non-baton primary button. Calibration records tip position and headset yaw.
2. Watch the cyan demonstration; the researcher should explain the task and target tempo.
3. Press primary for familiarisation (20 s by default, plus a four-beat reference count-in).
4. Press again for pre-test (30 s), then training (60 s), then post-test (30 s). Each phase waits for explicit advancement.
5. Assessments provide four reference beats followed by silence, with the spatial guide hidden. The participant continues the pulse/pattern from memory.
6. During training, the static movement path is visible in both conditions. There is no animated ghost metronome during training.
7. Completed phases advance. An aborted phase is repeated as a new trial ID; the original is retained and marked aborted.
8. At completion, conduct your external questionnaire/interview. Restart the app for a new participant/session.

The Inspector offers the same advance/abort controls during Editor Play Mode and displays the log directory. Runtime settings are snapshotted at session start; changing config fields while running does not alter the active protocol.

## Assignment and participant ID

For early pilots, set the anonymous `Participant Code` and `Assigned Condition` in the Inspector before launch. Accepted IDs contain 1–32 letters, digits, underscores, or hyphens.

For a standalone build, place `study-setup.json` in `Application.persistentDataPath` before starting the app:

```json
{
  "participantCode": "P001",
  "condition": "Responsive"
}
```

Allowed conditions are exactly `Fixed` and `Responsive`. This file overrides the Inspector values. It assigns a condition; it does not randomise participants. Maintain your allocation schedule separately. Do not use participant names.

Typical Android example (replace the application identifier):

```bash
adb shell am force-stop com.yourteam.questconductor
adb push study-setup.json /sdcard/Android/data/com.yourteam.questconductor/files/study-setup.json
adb pull /sdcard/Android/data/com.yourteam.questconductor/files/Sessions ./Sessions
```

Launch the app once to create its files directory if needed. Device permissions/tooling can affect ADB access. The exact path printed in the Editor/Player log is authoritative.

## Data and analysis

Each session gets a unique folder in `Application.persistentDataPath/Sessions`:

| File | Contents |
|---|---|
| `metadata.json` | Assignment, anonymous ID, config snapshot, app/Unity versions, device, clock explanation, simulation flag |
| `motion.csv` | Frame timestamps, tracking flags, raw controller pose, computed tip, calibrated position, estimated/playback BPM |
| `beats.csv` | Detected beat time, observation time, heuristic confidence, pattern gate index, estimated BPM |
| `events.csv` | Trial boundaries, count-in/audio scheduling, visual presentations, calibration and interruptions |

Run:

```bash
python3 Tools/analyse_session.py /path/to/one/session --output summary.csv
python3 -m unittest discover -s Tools -p 'test_*.py' -v
```

Analysis excludes aborted trials and beat intervals crossing invalid tracking/frame gaps. It reports detected beats, valid intervals, tracking fraction, tempo error, and inter-beat variability. It retains large interval errors rather than quietly trimming detector mistakes. No detections produce missing values, not a perfect score. All successful repeats are retained as separate rows; select trials according to a predeclared protocol.

## Validation status

Executed in the delivery environment:

- Five Python tests for exact tempo, aborted trials, invalid tracking, empty beat streams, and frame gaps.
- C# syntax parsing and JSON/assembly-reference consistency checks (see `Documentation/VALIDATION.md`).

Not executed here: Unity compilation, the seven supplied Unity Edit Mode tests, Android build, Quest tracking/audio/visual tests. A Unity Editor and headset were not available. Run **Window > General > Test Runner > EditMode > Run All** before piloting. The source is a development starting point, not validated research equipment.

Start with `Documentation/ARCHITECTURE.md` for the code walkthrough and `Documentation/PILOT_CHECKLIST.md` for the first hardware tests.
