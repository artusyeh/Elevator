using System;
using UnityEngine;

namespace AlleyStudy
{
    /// <summary>One breathing cycle shared by the body and the first-person camera.</summary>
    [Serializable]
    public sealed class ProceduralBreathing
    {
        public bool enabled = true;
        [Range(0, 2), Tooltip("Overall breathing animation strength. Body and camera share the same breathing cycle.")]
        public float intensity = 1;
        [Range(4, 35), Tooltip("Resting breaths per minute.")]
        public float breathsPerMinute = 14;
        [Range(0, .02f), Tooltip("Chest rise in metres. The shoulders and arms follow the chest naturally.")]
        public float chestRise = .004f;
        [Range(0, 2), Tooltip("Gentle chest expansion/relaxation through a pitch rotation, in degrees.")]
        public float chestPitch = .3f;
        [Range(0, .015f), Tooltip("Breathing camera rise in metres. Backtick toggles this along with walking bob.")]
        public float cameraRise = .003f;
        [Range(0, .01f), Tooltip("Small forward/back camera motion in metres.")]
        public float cameraForward = .001f;
        [Range(0, .5f), Tooltip("Breathing camera nod in degrees.")]
        public float cameraPitch = .06f;
        [Range(0, 1), Tooltip("Breathing camera motion retained at walking speed. Body breathing is unaffected.")]
        public float movingCameraMultiplier = .35f;
        [Range(1, 2), Tooltip("Breathing rate at full sprint.")]
        public float sprintRateMultiplier = 1.5f;
        [Range(.1f, 10), Tooltip("Seconds over which exertion builds and recovers after running.")]
        public float recoveryTime = 3;

        [NonSerialized] float phase, effort, amplitude;
        public float Sample { get; private set; }

        public void Tick(float speedRatio, float dt, float fear=0)
        {
            if (dt <= 0) return;
            float exertion = Mathf.InverseLerp(1, 1.55f, speedRatio);
            effort = Mathf.Lerp(effort, exertion, 1 - Mathf.Exp(-dt / Mathf.Clamp(recoveryTime, .1f, 10)));
            float rate = Mathf.Clamp(breathsPerMinute, 4, 35) / 60 *
                Mathf.Lerp(1, Mathf.Clamp(sprintRateMultiplier, 1, 2), effort) *
                Mathf.Lerp(1,1.44f,Mathf.Clamp01(fear));
            phase = Mathf.Repeat(phase + dt * rate, 1);
            float targetAmplitude = enabled ? Mathf.Clamp(intensity, 0, 2) * Mathf.Lerp(1, 1.2f, effort) : 0;
            amplitude = Mathf.Lerp(amplitude, targetAmplitude, 1 - Mathf.Exp(-dt * 3));
            // The quiet harmonic makes inhalation/exhalation feel less mechanically uniform.
            float cycle = phase * Mathf.PI * 2;
            float irregularity=Mathf.Clamp01(fear)*.18f*Mathf.Sin(cycle*2+.7f);
            Sample = (Mathf.Sin(cycle+irregularity) + .12f * Mathf.Sin(cycle * 2)) / 1.12f * amplitude;
        }

        public Vector3 CameraOffset(float speedRatio)
        {
            float amount = CameraSample(speedRatio);
            return new Vector3(0, Mathf.Clamp(cameraRise, 0, .015f), Mathf.Clamp(cameraForward, 0, .01f)) * amount;
        }

        public float CameraPitch(float speedRatio) => Mathf.Clamp(cameraPitch, 0, .5f) * CameraSample(speedRatio);

        float CameraSample(float speedRatio) => Sample *
            Mathf.Lerp(1, Mathf.Clamp01(movingCameraMultiplier), Mathf.Clamp01(speedRatio));
    }
}
