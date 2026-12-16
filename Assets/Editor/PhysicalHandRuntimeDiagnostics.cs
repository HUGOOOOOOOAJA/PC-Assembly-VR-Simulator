using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Hands;

[InitializeOnLoad]
public static class PhysicalHandRuntimeDiagnostics
{
    const string FilePath = "C:/Users/hcade/Documents/Codex/2026-10-19/computador-plugin-computer-use-openai-bundled-4/work/rigid-contact-2026-10-29/live-hands.csv";
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static double s_Next;
    static bool s_Started;
    static PhysicalHandRuntimeDiagnostics() { EditorApplication.update += Tick; }
    static void Tick()
    {
        if (!EditorApplication.isPlaying) { s_Started = false; return; }
        if (EditorApplication.timeSinceStartup < s_Next) return;
        s_Next = EditorApplication.timeSinceStartup + .1;
        if (!s_Started)
        {
            File.WriteAllText(FilePath,"time,hand,sourceActive,trackingValid,physicsActive,visible,enabledColliders,wristTargetError,maxSpeed\n");
            s_Started = true;
        }
        foreach (var controller in Object.FindObjectsByType<PhysicalHandController>(FindObjectsInactive.Include))
        {
            var type = typeof(PhysicalHandController);
            var tracker = type.GetField("m_Tracking",Private).GetValue(controller) as PhysicalHandTracking;
            var rig = type.GetField("m_Rig",Private).GetValue(controller) as PhysicalHandRig;
            var visual = type.GetField("m_Visual",Private).GetValue(controller) as PhysicalHandVisual;
            var driver = controller.GetComponent<XRHandSkeletonDriver>();
            var error = -1f; var speed = 0f;
            if (rig != null)
            {
                if (tracker != null && tracker.WorldPoses.TryGetValue(driver.rootTransform,out var target))
                    error = Vector3.Distance(rig.Bodies[driver.rootTransform].position,target.position);
                speed = rig.Bodies.Values.Max(b=>b.linearVelocity.magnitude);
            }
            File.AppendAllText(FilePath,string.Join(",",Time.unscaledTime.ToString("F3",CultureInfo.InvariantCulture),controller.name,
                controller.isActiveAndEnabled,tracker?.IsValid??false,rig?.IsActive??false,visual?.Renderer.enabled??false,
                rig?.Colliders.Count(c=>c.enabled)??0,error.ToString("F4",CultureInfo.InvariantCulture),speed.ToString("F3",CultureInfo.InvariantCulture))+"\n");
        }
    }
}
