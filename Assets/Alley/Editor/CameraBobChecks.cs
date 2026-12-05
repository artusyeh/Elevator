using System;
using AlleyStudy;
using UnityEditor;
using UnityEngine;

public static partial class ApartmentBuilder
{
    [MenuItem("The Elevator/Player/Verify Breathing and Camera Toggle")]
    public static string VerifyBreathingAndCameraToggle()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Run this check outside Play Mode.");
        var probe = new GameObject("Breathing verification") { hideFlags = HideFlags.HideAndDontSave };
        var view = probe.transform;
        var rest = new Vector3(0, 1.65f, 0);
        var look = Quaternion.Euler(20, 0, 0);
        var breathing = new ProceduralBreathing();
        var bob = new ProceduralCameraBob();
        var walker = UnityEngine.Object.FindFirstObjectByType<AlleyWalker>();
        bool originalMotion = AlleyWalker.RealisticCameraMotionEnabled;
        int checks = 0;
        void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("Breathing check: " + description);
            checks++;
        }
        try
        {
            float min = float.PositiveInfinity, max = float.NegativeInfinity;
            view.SetLocalPositionAndRotation(rest, look);
            for (int i = 0; i < 1200; i++)
            {
                bob.Restore();
                Check(Vector3.Distance(view.localPosition, rest) < .00001f, "breathing drift");
                breathing.Tick(0, 1f / 60);
                bob.Tick(view, 0, 0, 2.2f, 0, false, 0, 1f / 60,
                    breathing.CameraOffset(0), breathing.CameraPitch(0));
                float y = view.localPosition.y - rest.y;
                min = Mathf.Min(min, y); max = Mathf.Max(max, y);
                Check(Mathf.Abs(y) <= breathing.cameraRise + .00001f, "idle amplitude bound");
            }
            Check(min < -.001f && max > .001f, "idle camera must visibly inhale and exhale");
            Check(breathing.CameraOffset(1).magnitude < breathing.CameraOffset(0).magnitude * .4f, "walking breathing reduction");
            bob.enabled = false;
            bob.Tick(view, 0, 0, 2.2f, 0, false, 0, .016f, breathing.CameraOffset(0), breathing.CameraPitch(0));
            Check(Vector3.Distance(view.localPosition, rest) < .00001f && Quaternion.Angle(view.localRotation, look) < .01f,
                "camera motion toggle must restore baseline including breathing");
            float oldSample = breathing.Sample;
            breathing.Tick(0, .15f);
            Check(Mathf.Abs(breathing.Sample - oldSample) > .001f, "body breath must continue with camera disabled");
            var a = new ProceduralBreathing(); var b = new ProceduralBreathing();
            for (int i = 0; i < 30 * 7; i++) a.Tick(0, 1f / 30);
            for (int i = 0; i < 144 * 7; i++) b.Tick(0, 1f / 144);
            Check(Mathf.Abs(a.Sample - b.Sample) < .002f, "30/144 Hz breathing consistency");
            breathing.enabled = false;
            for (int i = 0; i < 300; i++) breathing.Tick(0, 1f / 60);
            Check(Mathf.Abs(breathing.Sample) < .00001f, "disabled body breathing settles");
            float beforePause = a.Sample; a.Tick(1.55f, 0);
            Check(a.Sample == beforePause, "breathing must freeze at zero delta time");

            Check(walker != null, "open a player scene to verify the camera toggle");
            // Exercise the real toggle without injecting input into the live Editor.
            // Backquote edge detection remains in AlleyWalker.ReadCameraMotionToggle.
            walker.ToggleRealisticCameraMotion();
            Check(AlleyWalker.RealisticCameraMotionEnabled != originalMotion, "first toggle changes state");
            walker.ToggleRealisticCameraMotion();
            Check(AlleyWalker.RealisticCameraMotionEnabled == originalMotion, "second toggle restores state");
            string report = "PASS: Breathing and camera toggle checks (" + checks + "). Idle breath, bounds, no drift, body/camera independence, " +
                "disable/restore, pause, frame-rate consistency, camera toggle off/on. Physical key input is not simulated by this check.";
            Debug.Log(report); return report;
        }
        finally
        {
            if (walker != null && AlleyWalker.RealisticCameraMotionEnabled != originalMotion) walker.ToggleRealisticCameraMotion();
            bob.Reset(); UnityEngine.Object.DestroyImmediate(probe);
        }
    }

    [MenuItem("The Elevator/Player/Verify Camera Bob")]
    public static string VerifyCameraBob()
    {
        var probe = new GameObject("Camera bob verification") { hideFlags = HideFlags.HideAndDontSave };
        var view = probe.transform;
        Vector3 rest = new Vector3(.02f, 1.65f, .03f);
        Quaternion look = Quaternion.Euler(35, 0, 0);
        var bob = new ProceduralCameraBob();
        int checks = 0;
        void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("Camera bob: " + message);
            checks++;
        }
        void Neutral() { bob.Reset(); view.SetLocalPositionAndRotation(rest, look); }
        float Sample(float speed, float crouch = 0, bool phone = false, float zoom = 0)
        {
            Neutral();
            for (int i = 0; i < 180; i++) bob.Tick(view, .125f, speed, 2.2f, crouch, phone, zoom, 1f / 60);
            return (view.localPosition - rest).magnitude;
        }
        try
        {
            Neutral();
            for (int i = 0; i < 600; i++)
            {
                bob.Restore();
                Check(Vector3.Distance(view.localPosition, rest) < .00001f, "position accumulated at frame " + i);
                Check(Quaternion.Angle(view.localRotation, look) < .01f, "look rotation drifted");
                bob.Tick(view, (i / 60f) % 1, 2.2f, 2.2f, 0, false, 0, 1f / 60);
                Check(Mathf.Abs(view.localPosition.y - rest.y) <= bob.verticalAmount + .00001f, "vertical amplitude exceeded limit");
            }
            float walking = Sample(2.2f);
            Check(walking > .005f, "walking must produce visible, small motion");
            Check(Sample(3.41f) > walking * 1.2f, "sprint scaling");
            Check(Sample(2.2f, 1) < walking * .5f, "crouch attenuation");
            Check(Sample(2.2f, 0, true) < walking * .55f, "phone attenuation");
            Check(Sample(2.2f, 0, false, 1) < walking * .5f, "zoom attenuation");
            Sample(2.2f);
            for (int i = 0; i < 240; i++) bob.Tick(view, .125f, 0, 2.2f, 0, false, 0, 1f / 60);
            Check(Vector3.Distance(view.localPosition, rest) < .00001f, "idle/wall rest position");
            Check(Quaternion.Angle(view.localRotation, look) < .01f, "idle rest rotation");
            Check(Sample(.01f) < .00001f, "sub-threshold movement must not bob");
            Sample(2.2f); bob.enabled = false; bob.Tick(view, .1f, 2.2f, 2.2f, 0, false, 0, .016f);
            Check(Vector3.Distance(view.localPosition, rest) < .00001f, "disabled toggle restores camera");
            bob.enabled = true; Sample(2.2f); bob.intensity = 0; bob.Tick(view, .1f, 2.2f, 2.2f, 0, false, 0, .016f);
            Check(Vector3.Distance(view.localPosition, rest) < .00001f, "zero strength restores camera");
            bob.intensity = 1; Sample(2.2f);
            var cinematicPosition = new Vector3(3, .75f, -2);
            var cinematicRotation = Quaternion.Euler(-15, 20, 5);
            view.SetLocalPositionAndRotation(cinematicPosition, cinematicRotation); bob.Reset();
            Check(Vector3.Distance(view.localPosition, cinematicPosition) < .00001f &&
                Quaternion.Angle(view.localRotation, cinematicRotation) < .01f, "cutscene pose must be preserved");
            rest.y = .98f; Sample(2.2f, 1); bob.Reset();
            Check(Vector3.Distance(view.localPosition, rest) < .00001f, "crouched eye height must be preserved");
            rest.y = 1.65f;
            Vector3 end30 = EndAtRate(30), end144 = EndAtRate(144);
            Check(Vector3.Distance(end30, end144) < .004f, "frame-rate consistency (30/144 Hz)");
            string report = "PASS: " + checks + " camera-bob assertions. No drift; bounded gait; sprint/crouch/phone/zoom; " +
                "idle/wall settling; disabled/zero strength; cutscene ownership; crouch height; 30/144 Hz consistency.";
            Debug.Log(report);
            return report;
        }
        finally { bob.Reset(); UnityEngine.Object.DestroyImmediate(probe); }

        Vector3 EndAtRate(int hz)
        {
            Neutral();
            for (int i = 0; i < hz * 3; i++)
                bob.Tick(view, (i + 1f) / hz, 2.2f, 2.2f, 0, false, 0, 1f / hz);
            return view.localPosition;
        }
    }

    [MenuItem("The Elevator/Player/Select Camera Bob Controls")]
    public static string SelectCameraBobControls()
    {
        var walker = UnityEngine.Object.FindFirstObjectByType<AlleyWalker>();
        if (walker == null) throw new InvalidOperationException("Open Alley or Apartment first.");
        Selection.activeGameObject = walker.gameObject;
        EditorGUIUtility.PingObject(walker.gameObject);
        var serialized = new SerializedObject(walker);
        serialized.FindProperty("cameraBob").isExpanded = true;
        serialized.FindProperty("breathing").isExpanded = true;
        UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(walker, true);
        return "Selected " + walker.name + ": Alley Walker > Procedural Walking Camera > Camera Bob.";
    }
}
