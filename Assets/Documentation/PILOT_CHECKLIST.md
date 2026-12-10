# Pilot acceptance checks

Do these in order. The starter is not yet a validated learning intervention.

## Import and desktop

- Install dependencies before importing scripts; confirm there are no compile errors.
- Run all seven Edit Mode tests.
- Generate the scene. Enter Desktop Simulation and complete all four phases.
- Confirm pre/post count-ins stop after four reference beats and the ghost/path are hidden during measured assessment.
- Confirm CSVs have a unique session directory, correct condition/config, and completion/abort events.
- Compare Fixed and Responsive with the same recorded researcher procedure. No instruction or scoring difference should leak into assessment.

## Quest smoke test

- Disable Desktop Simulation. Build and launch on Quest 3.
- Confirm floor height, forward direction, comfortable text size, stereo rendering, and one AudioListener.
- Verify all four pose/tracking actions for each controller in Input Debugger if the baton is missing.
- Check the virtual baton offset against the controller grip.
- Confirm X/Y controls with right-hand baton and A/B with left-hand baton.
- Confirm calibration guides remain correctly placed when looking around.
- Remove the headset, obscure the controller, and recenter. Confirm abort/recalibration behaviour and events.
- Do not resume a partially recorded trial; verify a new trial ID is used on retry.
- Disable tracking briefly; inspect validity rows and excluded intervals in analysis.
- Profile CPU/GPU frame time, GC allocations, and audio scheduling on the exact device/build. No performance result is assumed from the source code.

## Musical interaction

- Test slow, target, and fast pulses; verify the responsive tempo changes and fixed tempo does not.
- Stop moving; responsive scheduling should cease after the configured timeout (a previously scheduled note may finish).
- Verify no burst of catch-up notes after a stall.
- Check whether tempo smoothing hides relevant inconsistency or feels too sluggish.
- Evaluate phase mismatch explicitly: this version follows tempo, not individual beat alignment.
- Ask a conducting expert whether the selected pulse and provisional 4/4 gestures are appropriate and what should count as an error.
- Review the need for reference audio: the current silent assessments test continuation of a remembered target tempo.

## Before collecting main data

- Freeze Editor/package versions, build, configuration, headset connection, audio output, lesson, duration, and instructions.
- Use an external allocation schedule; record prior musical experience separately.
- Establish rules for interruptions/retries before data collection.
- Manually annotate some movements and compare with detector output. Investigate systematic false/missed beats.
- Confirm recording can be exported from the Quest and analysis handles every completed session.
- Run a small beginner pilot; revise instructions and thresholds before freezing the final build.
- Decide whether a phase-following audio implementation and improved sound/visual assets are necessary to make a credible immersive conducting task.
