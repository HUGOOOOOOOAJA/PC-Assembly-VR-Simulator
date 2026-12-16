using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Samples.Hands;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class HandRayLiveDiagnostics
{
    const string Root = "C:/Users/hcade/Documents/Codex/2026-10-19/computador-plugin-computer-use-openai-bundled-4/work/ray-seat-2026-11-09/";
    static readonly List<HandSample> Hands = new();
    static StreamWriter writer;
    static float nextSample;

    static HandRayLiveDiagnostics()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) Begin();
            if (state == PlayModeStateChange.ExitingPlayMode) End();
        };
        EditorApplication.update += Tick;
        AssemblyReloadEvents.beforeAssemblyReload += End;
    }

    static void Begin()
    {
        End();
        writer = new StreamWriter(Root + "ray-live-" + DateTime.Now.ToString("HHmmss") + ".csv") { AutoFlush = true };
        writer.WriteLine("time,side,eventCount,tracking,handActive,followActive,castActive,curveActive,visualActive,rendererEnabled,positionCount,length,hit,driverEnabled,metaFlags,handFwd,commonFwd,metaFwd,aimFwd,castFwd,visualFwd,renderedFwd,handPos,aimPos,lineStart,headFwd,hoverCount,selectedCount");
        var sources = Object.FindObjectsByType<XRHandTrackingEvents>(FindObjectsInactive.Include);
        foreach (var follow in Object.FindObjectsByType<PinchPointFollow>(FindObjectsInactive.Include))
        {
            var serialized = new SerializedObject(follow);
            var aim = serialized.FindProperty("m_TargetRotation").objectReferenceValue as Transform;
            var interactor = serialized.FindProperty("m_NearFarInteractor").objectReferenceValue as NearFarInteractor;
            if (aim == null || interactor == null) continue;
            var caster = interactor.GetComponent<CurveInteractionCaster>();
            var visual = interactor.GetComponentInChildren<CurveVisualController>(true);
            var visualOrigin = visual != null ? new SerializedObject(visual).FindProperty("m_LineOriginTransform").objectReferenceValue as Transform : null;
            var hand = new HandSample { Follow = follow, Aim = aim, Interactor = interactor, Caster = caster, Visual = visual, Origin = visualOrigin, Line = visual != null ? visual.GetComponent<LineRenderer>() : null, Driver = aim.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>() };
            foreach (var source in sources.Where(s => Enumerable.Range(0,s.jointsUpdated.GetPersistentEventCount()).Any(i=>s.jointsUpdated.GetPersistentTarget(i)==follow)))
            {
                hand.Side = source.handedness;
                UnityAction<XRHandJointsUpdatedEventArgs> listener = hand.OnJoints;
                source.jointsUpdated.AddListener(listener);
                hand.Unsubscribe.Add(() => { if (source != null) source.jointsUpdated.RemoveListener(listener); });
            }
            Hands.Add(hand);
        }
        nextSample = 0f;
    }

    static void Tick()
    {
        if (writer == null || !EditorApplication.isPlaying || Time.unscaledTime < nextSample) return;
        nextSample = Time.unscaledTime + .1f;
        foreach (var h in Hands)
        {
            var curve = (ICurveInteractionDataProvider)h.Interactor;
            var cast = h.Caster != null ? h.Caster.effectiveCastOrigin : null;
            var line = h.Line;
            var count = line != null ? line.positionCount : 0;
            var start = count > 0 ? LinePoint(line, 0) : Vector3.zero;
            var delta = count > 1 ? LinePoint(line, count-1)-start : Vector3.zero;
            var head = Camera.main;
            writer.WriteLine(string.Join(",", N(Time.unscaledTime), h.Side, h.Count, h.Tracked,
                h.Follow.transform.parent.gameObject.activeInHierarchy, h.Follow.isActiveAndEnabled,
                h.Caster != null && h.Caster.isActiveAndEnabled, curve.isActive, h.Visual != null && h.Visual.isActiveAndEnabled,
                line != null && line.enabled, count, N(delta.magnitude), curve.TryGetCurveEndPoint(out _),
                h.Driver != null && h.Driver.enabled, h.MetaFlags, V(h.HandForward), V(h.CommonForward), V(h.MetaForward),
                V(h.Aim.forward), V(cast != null ? cast.forward : Vector3.zero),
                V(h.Origin != null ? h.Origin.forward : Vector3.zero), V(delta.normalized), V(h.Wrist), V(h.Aim.position),
                V(start), V(head != null ? head.transform.forward : Vector3.zero), h.Interactor.interactablesHovered.Count, h.Interactor.interactablesSelected.Count));
        }
    }

    static Vector3 LinePoint(LineRenderer line, int index) => line.useWorldSpace ? line.GetPosition(index) : line.transform.TransformPoint(line.GetPosition(index));
    static string N(float value) => value.ToString("F4", CultureInfo.InvariantCulture);
    static string V(Vector3 v) => N(v.x) + ";" + N(v.y) + ";" + N(v.z);

    static void End()
    {
        foreach (var hand in Hands) foreach (var unsubscribe in hand.Unsubscribe) unsubscribe();
        Hands.Clear();
        writer?.Dispose();
        writer = null;
    }

    sealed class HandSample
    {
        public readonly List<Action> Unsubscribe = new();
        public Handedness Side;
        public PinchPointFollow Follow;
        public Transform Aim, Origin;
        public NearFarInteractor Interactor;
        public CurveInteractionCaster Caster;
        public CurveVisualController Visual;
        public LineRenderer Line;
        public UnityEngine.InputSystem.XR.TrackedPoseDriver Driver;
        public int Count, MetaFlags;
        public bool Tracked;
        public Vector3 HandForward, CommonForward, MetaForward, Wrist;
        public void OnJoints(XRHandJointsUpdatedEventArgs args)
        {
            Count++;
            Tracked = args.hand.isTracked;
            var origin = Follow.transform.parent;
            HandForward = Vector3.zero;
            if (args.hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out var wrist) &&
                args.hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out var index))
            {
                Wrist = origin.TransformPoint(wrist.position);
                HandForward = origin.TransformDirection((index.position-wrist.position).normalized);
            }
            var gestures = Side == Handedness.Left ? args.subsystem?.leftHandCommonGestures : args.subsystem?.rightHandCommonGestures;
            CommonForward = gestures != null && gestures.TryGetAimPose(out var aim) ? origin.TransformDirection(aim.rotation*Vector3.forward) : Vector3.zero;
            var meta = Side == Handedness.Left ? MetaAimHand.left : MetaAimHand.right;
            MetaFlags = meta != null ? meta.aimFlags.ReadValue() : 0;
            MetaForward = meta != null && meta.isTracked.ReadValue()>0f ? origin.TransformDirection(meta.deviceRotation.ReadValue()*Vector3.forward) : Vector3.zero;
        }
    }
}
