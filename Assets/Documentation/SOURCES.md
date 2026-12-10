# Implementation references

Official Unity documentation checked on 19 October 2026. Package examples reference the documented APIs; this is not a certification of a particular Editor/package/hardware combination.

- [OpenXR project configuration](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.14/manual/project-configuration.html): loader configuration, platform tabs, interaction profiles, validation.
- [OpenXR input](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.14/manual/input.html): action assets established before startup, controller bindings, pose components, HMD bindings.
- [Oculus Touch Controller Profile](https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.14/api/UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile.html): OpenXR Touch profile.
- [Input System TrackedPoseDriver](https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/api/UnityEngine.InputSystem.XR.TrackedPoseDriver.html): action references and before-render head tracking.
- [AudioSource.PlayScheduled](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AudioSource.PlayScheduled.html): audio scheduling against the DSP timeline.

The source code is original prototype code. The beat rules, gates, default parameters, exercise, and research protocol are design proposals, not validated claims from these API documents or the background literature.
