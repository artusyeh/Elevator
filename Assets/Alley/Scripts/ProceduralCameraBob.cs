using System;
using UnityEngine;

namespace AlleyStudy
{
    /// <summary>Additive, gait-synchronised walking and breathing camera motion. Distances are local metres; angles are degrees.</summary>
    [Serializable]
    public sealed class ProceduralCameraBob
    {
        [Tooltip("Disable all walking and breathing camera motion. Crouching, body animation and scripted cameras still work.")]
        public bool enabled = true;
        [Range(0, 2), Tooltip("Overall walking and breathing camera strength. Set to zero for a completely steady view.")]
        public float intensity = 1;
        [Range(.5f, 1.5f), Tooltip("Stride cadence multiplier, shared with the body animation and footsteps so they stay in sync.")]
        public float cadence = 1;
        [Range(0, .08f), Tooltip("Up/down travel in metres. Two gentle dips per full left/right stride.")]
        public float verticalAmount = .022f;
        [Range(0, .05f), Tooltip("Side-to-side travel in metres, alternating between feet.")]
        public float lateralAmount = .012f;
        [Range(0, .03f), Tooltip("Small forward/back motion in metres.")]
        public float forwardAmount = .004f;
        [Range(0, 2), Tooltip("Subtle nod in degrees. Set to zero to disable rotational pitch motion.")]
        public float pitchAmount = .25f;
        [Range(0, 2), Tooltip("Sideways head tilt in degrees. Set to zero to keep the horizon level.")]
        public float rollAmount = .35f;
        [Range(1, 30), Tooltip("How quickly the camera follows the gait. Lower values feel softer.")]
        public float smoothing = 14;
        [Range(1, 30), Tooltip("How quickly motion settles back to the neutral view after stopping.")]
        public float returnSpeed = 10;
        [Range(1, 2), Tooltip("Extra amplitude at full sprint.")]
        public float sprintMultiplier = 1.3f;
        [Range(0, 1), Tooltip("Motion retained when crouched.")]
        public float crouchMultiplier = .45f;
        [Range(0, 1), Tooltip("Motion retained while the phone interface is open.")]
        public float phoneMultiplier = .5f;
        [Range(0, 1), Tooltip("Motion retained at full zoom.")]
        public float zoomMultiplier = .45f;
        [Range(.01f, .3f), Tooltip("Actual horizontal speed below which the camera settles. Pressing against a wall does not bob.")]
        public float minimumSpeed = .08f;

        [NonSerialized] Vector3 offset, angles, basePosition, appliedPosition;
        [NonSerialized] Quaternion baseRotation, appliedRotation;
        [NonSerialized] Transform appliedCamera;
        [NonSerialized] bool applied;

        /// <summary>Remove only this effect, before crouch/look/seat/cutscene authors update the camera.</summary>
        public void Restore()
        {
            if (applied && appliedCamera != null)
            {
                // A cutscene may already have replaced either part of the pose. Never undo that new pose.
                if ((appliedCamera.localPosition - appliedPosition).sqrMagnitude < .00000001f)
                    appliedCamera.localPosition = basePosition;
                if (Quaternion.Angle(appliedCamera.localRotation, appliedRotation) < .001f)
                    appliedCamera.localRotation = baseRotation;
            }
            applied = false;
        }

        public void Reset()
        {
            Restore();
            offset = angles = Vector3.zero;
            appliedCamera = null;
        }

        /// <summary>Call after the unmodified camera pose is complete, once per rendered frame.</summary>
        public void Tick(Transform camera, float phase, float horizontalSpeed, float walkSpeed,
            float crouch, bool phoneOpen, float zoom, float dt, Vector3 breathingOffset = default, float breathingPitch = 0,
            Vector3 startleOffset = default)
        {
            Restore();
            if (!enabled || intensity <= 0 || camera == null || dt <= 0)
            {
                Reset();
                return;
            }

            bool walking = horizontalSpeed > Mathf.Max(.01f, minimumSpeed);
            float weight = 0;
            if (walking)
            {
                float ratio = horizontalSpeed / Mathf.Max(.1f, walkSpeed);
                float running = Mathf.InverseLerp(1, 1.55f, ratio);
                weight = Mathf.Clamp01(ratio) * Mathf.Lerp(1, Mathf.Clamp(sprintMultiplier, 1, 2), running);
                weight *= Mathf.Lerp(1, Mathf.Clamp01(crouchMultiplier), Mathf.Clamp01(crouch));
                weight *= phoneOpen ? Mathf.Clamp01(phoneMultiplier) : 1;
                weight *= Mathf.Lerp(1, Mathf.Clamp01(zoomMultiplier), Mathf.Clamp01(zoom));
                weight *= Mathf.Clamp(intensity, 0, 2);
            }

            float stride = phase * Mathf.PI * 2;
            float side = Mathf.Sin(stride);
            float step = Mathf.Sin(stride * 2);
            // A small second harmonic gives a rounded heel-strike dip rather than a mechanical sine bounce.
            float rise = (-Mathf.Cos(stride * 2) - .18f * Mathf.Cos(stride * 4)) / 1.18f;
            Vector3 targetOffset = new Vector3(side * Mathf.Clamp(lateralAmount, 0, .05f),
                rise * Mathf.Clamp(verticalAmount, 0, .08f), step * Mathf.Clamp(forwardAmount, 0, .03f)) * weight;
            Vector3 targetAngles = new Vector3(step * Mathf.Clamp(pitchAmount, 0, 2), 0,
                -side * Mathf.Clamp(rollAmount, 0, 2)) * weight;
            float comfort = Mathf.Clamp(intensity, 0, 2) *
                Mathf.Lerp(1, Mathf.Clamp01(crouchMultiplier), Mathf.Clamp01(crouch)) *
                (phoneOpen ? Mathf.Clamp01(phoneMultiplier) : 1) *
                Mathf.Lerp(1, Mathf.Clamp01(zoomMultiplier), Mathf.Clamp01(zoom));
            targetOffset += breathingOffset * comfort;
            targetAngles.x += breathingPitch * comfort;
            float blend = 1 - Mathf.Exp(-Mathf.Clamp(walking ? smoothing : returnSpeed, 1, 30) * dt);
            offset = Vector3.Lerp(offset, targetOffset, blend);
            angles = Vector3.Lerp(angles, targetAngles, blend);
            if (!walking && offset.sqrMagnitude < .0000000001f && angles.sqrMagnitude < .000001f)
                offset = angles = Vector3.zero;

            appliedCamera = camera;
            basePosition = camera.localPosition;
            baseRotation = camera.localRotation;
            appliedPosition = basePosition + offset + startleOffset;
            appliedRotation = baseRotation * Quaternion.Euler(angles);
            camera.SetLocalPositionAndRotation(appliedPosition, appliedRotation);
            applied = true;
        }
    }
}
