using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using System.Collections.Generic;

namespace QuestConductor
{
    public struct BatonFrame
    {
        public double Realtime, DspTime;
        public bool Valid;
        public Vector3 Position, Tip;
        public Quaternion Rotation;
    }

    /// <summary>
    /// Reads actions from an ASSET prepared before XR startup, not runtime-created bindings.
    /// Pose values are tracking-space coordinates; the generated rig uses identity transforms.
    /// Invalid samples are logged and never reused as valid motion.
    /// </summary>
    public sealed class BatonInput : MonoBehaviour
    {
        public InputActionAsset actions;
        public Transform head, baton;
        public bool leftHanded;
        public float batonLength=.3f;
        [Tooltip("Manual desktop debugging only. Never enable in a participant build.")]
        public bool desktopSimulation;
        public bool HeadValid { get; private set; }
        public BatonFrame Frame { get; private set; }
        public bool NextPressed { get; private set; }
        public bool AbortPressed { get; private set; }
        InputAction pos,rot,tracked,state,headPos,headRot,headTracked,headState,next,abort;
        bool enabledAsset, originReady, originChanged;
        readonly List<XRInputSubsystem> subsystems=new List<XRInputSubsystem>();
        TrackedPoseDriver headDriver;
        readonly List<InputActionReference> references=new List<InputActionReference>();
        InputActionProperty Ref(InputAction action)
        { var reference=InputActionReference.Create(action); references.Add(reference); return new InputActionProperty(reference); }

        public void Initialise()
        {
            string hand=leftHanded ? "Left" : "Right";
            pos=actions.FindAction(hand+"/Position",true); rot=actions.FindAction(hand+"/Rotation",true);
            tracked=actions.FindAction(hand+"/Tracked",true); state=actions.FindAction(hand+"/TrackingState",true);
            headPos=actions.FindAction("Head/Position",true); headRot=actions.FindAction("Head/Rotation",true);
            headTracked=actions.FindAction("Head/Tracked",true); headState=actions.FindAction("Head/TrackingState",true);
            // Researcher advances with the NON-baton controller to avoid grip changes during practice.
            string other=leftHanded ? "Right" : "Left";
            next=actions.FindAction(other+"/Next",true); abort=actions.FindAction(other+"/Abort",true);
            actions.Enable(); enabledAsset=true;
            if(!desktopSimulation)
            {
                // Late pose application reduces head-motion latency; motion logging still runs once per frame.
                headDriver=head.gameObject.AddComponent<TrackedPoseDriver>();
                headDriver.positionInput=Ref(headPos); headDriver.rotationInput=Ref(headRot);
                headDriver.trackingStateInput=Ref(headState);
                headDriver.updateType=TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            }
        }
        public bool ConsumeOriginChange()
        { bool changed=originChanged; originChanged=false; return changed; }
        void OnOriginChanged(XRInputSubsystem subsystem) { originChanged=true; }
        public void Poll()
        {
            var frame=new BatonFrame { Realtime=Time.realtimeSinceStartupAsDouble,
                DspTime=AudioSettings.dspTime, Rotation=Quaternion.identity };
            NextPressed=next.WasPressedThisFrame(); AbortPressed=abort.WasPressedThisFrame();
            if(desktopSimulation)
            {
                // Mouse moves a manual debug baton; no automatic "successful participant" trajectory.
                Vector2 mouse=Mouse.current!=null ? Mouse.current.position.ReadValue() : Vector2.zero;
                frame.Position=new Vector3((mouse.x/Mathf.Max(1,Screen.width)-.5f)*1.2f,
                    .8f+mouse.y/Mathf.Max(1,Screen.height)*.8f,.5f);
                frame.Valid=true; HeadValid=true;
                head.localPosition=new Vector3(0,1.65f,0); head.localRotation=Quaternion.identity;
                if(Keyboard.current!=null)
                {
                    NextPressed|=Keyboard.current.spaceKey.wasPressedThisFrame;
                    AbortPressed|=Keyboard.current.escapeKey.wasPressedThisFrame;
                }
            }
            else
            {
                if(!originReady)
                {
                    SubsystemManager.GetSubsystems(subsystems);
                    foreach(var subsystem in subsystems)
                        if(subsystem.running && subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor))
                        {
                            originReady=true;
                            subsystem.trackingOriginUpdated+=OnOriginChanged;
                            break;
                        }
                }
                // Position and rotation bits (1|2) must both be valid, rather than trusting a stale pose.
                frame.Valid=tracked.ReadValue<float>()>.5f && (state.ReadValue<int>()&3)==3;
                HeadValid=originReady && headTracked.ReadValue<float>()>.5f && (headState.ReadValue<int>()&3)==3;
                if(frame.Valid) { frame.Position=pos.ReadValue<Vector3>(); frame.Rotation=rot.ReadValue<Quaternion>(); }
                if(HeadValid) { head.localPosition=headPos.ReadValue<Vector3>(); head.localRotation=headRot.ReadValue<Quaternion>(); }
            }
            if(frame.Valid)
            {
                frame.Tip=frame.Position+frame.Rotation*Vector3.forward*batonLength;
                baton.localPosition=frame.Position; baton.localRotation=frame.Rotation;
            }
            baton.gameObject.SetActive(frame.Valid);
            Frame=frame;
        }
        void OnDestroy()
        {
            foreach(var subsystem in subsystems) subsystem.trackingOriginUpdated-=OnOriginChanged;
            if(headDriver!=null) headDriver.enabled=false;
            if(enabledAsset && actions!=null) actions.Disable();
            foreach(var reference in references) Destroy(reference);
        }
    }
}
