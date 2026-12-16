using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Hands;

[InitializeOnLoad]
public static class RamLivePressureDiagnostics
{
    const string Path = "C:/Users/hcade/Documents/Codex/2026-10-19/computador-plugin-computer-use-openai-bundled-4/work/rigid-contact-2026-10-29/live-pressure.csv";
    static readonly List<XRHandSubsystem> Subsystems = new List<XRHandSubsystem>();
    static readonly List<XRHandSubsystem> Bound = new List<XRHandSubsystem>();
    static StreamWriter Writer;
    static RamThumbTracking Tracker;
    static RamPressSlot[] Slots;
    static RamPressCoordinator Coordinator;
    static int Dynamic, BeforeRender, DynamicValid, RenderValid, Frames, ValidFrames;
    static float LastWrite;
    static RamThumbFrame LastFrame;
    static readonly FieldInfo SeatField = typeof(RamPressSlot).GetField("m_FinalSeat", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo ProgressField = typeof(RamPressSlot).GetField("m_PressProgress", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo ContactsField = typeof(RamPressCoordinator).GetField("m_Contacts", BindingFlags.NonPublic | BindingFlags.Instance);
    static RamLivePressureDiagnostics()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) Begin();
            if (state == PlayModeStateChange.ExitingPlayMode) End();
        };
        EditorApplication.update += Poll;
        AssemblyReloadEvents.beforeAssemblyReload += End;
    }
    static void Begin()
    {
        End();
        Writer = new StreamWriter(Path, false, Encoding.UTF8) { AutoFlush = true };
        Writer.WriteLine("time,dynamic,render,dynamicValid,renderValid,trackerFrames,trackerValid,focus,slot,state,feedback,exclusive,zones,leftHeightMM,rightHeightMM,leftCrossMM,rightCrossMM,leftLongMM,rightLongMM,latchesOpen,module,owner,progress,heightMM,poseErrorMM,physicalContacts,leftThumbAgeMS,rightThumbAgeMS,leftTop,rightTop");
        Tracker = Object.FindAnyObjectByType<RamThumbTracking>();
        Coordinator = Object.FindAnyObjectByType<RamPressCoordinator>();
        Slots = Object.FindObjectsByType<RamPressSlot>();
        if (Tracker != null) Tracker.Updated += Frame;
        Dynamic = BeforeRender = DynamicValid = RenderValid = Frames = ValidFrames = 0;
        LastWrite = -1f;
    }
    static void Frame(RamThumbFrame frame) { LastFrame = frame; Frames++; if(frame.LeftValid && frame.RightValid) ValidFrames++; }
    static void Hands(XRHandSubsystem subsystem, XRHandSubsystem.UpdateSuccessFlags flags, XRHandSubsystem.UpdateType type)
    {
        var both = (flags & (XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints | XRHandSubsystem.UpdateSuccessFlags.RightHandJoints)) == (XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints | XRHandSubsystem.UpdateSuccessFlags.RightHandJoints);
        if (type == XRHandSubsystem.UpdateType.Dynamic) { Dynamic++; if (both) DynamicValid++; }
        else { BeforeRender++; if (both) RenderValid++; }
    }
    static void Poll()
    {
        if (!EditorApplication.isPlaying || Writer == null) return;
        SubsystemManager.GetSubsystems(Subsystems);
        foreach(var subsystem in Subsystems)
            if(subsystem.running && !Bound.Contains(subsystem)) { subsystem.updatedHands += Hands; Bound.Add(subsystem); Writer.WriteLine("# subsystem,"+subsystem.subsystemDescriptor.id); }
        if(Time.unscaledTime - LastWrite < 0.1f) return;
        LastWrite = Time.unscaledTime;
        foreach(var slot in Slots.Where(item=>item != null))
        {
            var hasZones = slot.TryGetPressZones(out var first, out var second);
            var module = slot.Module;
            var exclusive = module != null && module.interactorsSelecting.Count == 1;
            var socket = slot.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>();
            var seat = (Transform)SeatField.GetValue(slot);
            var up = socket.attachTransform.forward;
            var along = hasZones ? (second-first).normalized : Vector3.right;
            var left = hasZones ? LastFrame.LeftPosition - first : Vector3.zero;
            var right = hasZones ? LastFrame.RightPosition - second : Vector3.zero;
            var cross = Vector3.Cross(up,along).normalized;
            var contacts = Coordinator != null ? ContactsField.GetValue(Coordinator) as List<PhysicalHandContact> : null;
            var leftAge = float.PositiveInfinity; var rightAge = float.PositiveInfinity;
            var leftTop = false; var rightTop = false;
            if (contacts != null && module != null)
                foreach (var entry in contacts)
                {
                    var touch = entry.Collision;
                    if (entry.Source == null || !entry.Source.IsPhysicalActive || !touch.IsThumb || touch.OtherCollider == null ||
                        touch.OtherCollider.gameObject != module.gameObject) continue;
                    var age = Time.fixedTime - touch.Time;
                    var topContact = age >= 0f && age <= Time.fixedDeltaTime * 1.6f &&
                        slot.ClassifyPhysicalContact(touch.OtherCollider,touch.Point,touch.Normal);
                    if (entry.Source.Hand == Handedness.Left) { leftAge = Mathf.Min(leftAge,age); leftTop |= topContact; }
                    if (entry.Source.Hand == Handedness.Right) { rightAge = Mathf.Min(rightAge,age); rightTop |= topContact; }
                }
            Writer.WriteLine(string.Join(",", Time.unscaledTime.ToString("F2", CultureInfo.InvariantCulture),Dynamic,BeforeRender,DynamicValid,RenderValid,Frames,ValidFrames,Coordinator?.FocusedSlot?.name??"none",slot.name,slot.State,slot.Feedback,exclusive,hasZones,
                MM(Vector3.Dot(left,up)),MM(Vector3.Dot(right,up)),MM(Vector3.Dot(left,cross)),MM(Vector3.Dot(right,cross)),MM(Vector3.Dot(left,along)),MM(Vector3.Dot(right,along)),slot.GetComponent<RamSlotLatches>().IsOpen,module?.name??"none",module?.firstInteractorSelecting?.transform.name??"none",ProgressField.GetValue(slot),seat!=null?MM(Vector3.Dot(socket.attachTransform.position-seat.position,up)):"none",module!=null?MM(Vector3.Distance(module.GetAttachTransform(socket).position,socket.attachTransform.position)):"none",contacts?.Count??0,MM(leftAge),MM(rightAge),leftTop,rightTop));
        }
    }
    static string MM(float value) => (value*1000f).ToString("F1",CultureInfo.InvariantCulture);
    static void End()
    {
        if(Tracker != null) Tracker.Updated -= Frame;
        foreach(var subsystem in Bound) subsystem.updatedHands -= Hands;
        Bound.Clear();
        Writer?.Dispose(); Writer = null;
    }
}
