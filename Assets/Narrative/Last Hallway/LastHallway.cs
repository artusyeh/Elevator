using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LastHallway : MonoBehaviour
{
    [Serializable]
    public struct Tentacle
    {
        public MeshRenderer mesh;
        public Vector3 anchor;
        public Vector3 heading;
        public Vector3 emergence;
        public Vector3 strike;
        public Vector3 closing;
        public Vector3 travel;
        public Vector3 press;
        public float start, full, attack, attackLength, recoil, close, reach;
        public float coilWidth;
    }

    [SerializeField, Min(8)] float duration = 11.8f;
    [SerializeField, Range(0, 1)] float red = .66f;
    [SerializeField, Range(0, .5f)] float compression = .23f;
    [SerializeField, Range(0, 20)] float blur = 8f;
    [SerializeField] MeshRenderer leftHand, rightHand;
    [SerializeField] Tentacle[] tentacles;
    [SerializeField] Light corridorLight, captureLight;
    [SerializeField] AudioClip heartbeatLub, heartbeatDub, floorImpact;

    internal static Camera ActiveCamera { get; private set; }
    internal float Duration => duration;

    readonly float[] beats = { .35f, 2.08f, 3.62f, 4.98f, 6.42f, 7.72f, 9.77f };
    MaterialPropertyBlock properties;
    Camera view;
    AlleyStudy.AkiPlayerVisual aki;
    AudioSource audioSource;
    Vector3 startEye;
    Quaternion startRotation;
    float floor, previousTime;
    bool reducedFlashing;

    internal void Begin(Camera camera, CharacterController body, AudioSource sound)
    {
        view = camera;
        aki = body != null ? body.GetComponent<AlleyStudy.AkiPlayerVisual>() : null;
        ActiveCamera = camera;
        audioSource = sound;
        properties ??= new MaterialPropertyBlock();
        reducedFlashing = GameOptions.Current.reducedFlashing;
        startEye = view.transform.position;
        startRotation = view.transform.rotation;
        floor = body != null ? body.bounds.min.y : startEye.y - 1.63f;
        if (Physics.Raycast(startEye, Vector3.down, out var ground, 2.3f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && ground.normal.y > .65f && Mathf.Abs(ground.point.y - floor) < .3f)
            floor = ground.point.y;

        Vector3 forward = startRotation * Vector3.forward;
        float direction = startEye.z < 5.5f ? 1 : startEye.z > 8.4f ? -1
            : Mathf.Abs(forward.z) > .25f ? Mathf.Sign(forward.z) : startEye.z < 6f ? 1 : -1;
        Vector3 along = Vector3.forward * direction;
        if (Physics.Raycast(new Vector3(0, floor + 1.2f, startEye.z), along, 2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            along = -along;
        transform.SetPositionAndRotation(new Vector3(0, floor, startEye.z), Quaternion.LookRotation(along));
        previousTime = -1;
        gameObject.SetActive(true);
        Frame(0);
    }

    internal void Frame(float time)
    {
        float t = time / duration;
        float pressure = Ease(t, .65f, .78f);
        float pressDown = Mathf.Pow(Mathf.InverseLerp(.695f, .775f, t), 2.65f);
        float settle = Pulse(t, .770f, .783f, .834f);
        float hit = Pulse(t, .564f, .586f, .651f);
        float left = Pulse(t, .103f, .163f, .214f);
        float right = Pulse(t, .173f, .226f, .29f);
        float hands = Ease(t, .083f, .147f) * (1 - Ease(t, .23f, .31f));
        float breath = Mathf.Sin(time * 2.65f) * (1 - .89f * pressure);
        float retreat = .16f * Ease(t, .35f, .52f) + .13f * hit;

        Vector3 position = startEye + transform.TransformDirection(new Vector3(
            .09f * hit + .30f * pressDown, .003f * breath, -retreat + .10f * pressDown));
        position.y = Mathf.Lerp(position.y, floor + .22f, .09f * pressure + .91f * pressDown) - .024f * settle;
        Quaternion upright = Quaternion.Slerp(startRotation, transform.rotation, Ease(t, 0, .15f));
        Quaternion rotation = upright * Quaternion.Euler(30 * hands - 15 * hit + 6 * pressDown + 4 * settle + .4f * breath,
            8 * (right - left) + 5 * hit - 6 * pressDown, -4 * hit - 46 * pressDown - 3 * settle);
        view.transform.SetPositionAndRotation(position, rotation);
        if (aki != null)
        {
            leftHand.enabled = rightHand.enabled = false;
            aki.InspectHands(hands, left, right, leftHand.sharedMaterial, Ease(t, .124f, .23f));
        }
        else
        {
            PoseHand(leftHand, -1, hands, left, Ease(t, .124f, .23f));
            PoseHand(rightHand, 1, hands * Ease(t, .10f, .16f), right, Ease(t, .155f, .26f));
        }

        float pulse = Heartbeat(time);
        if (previousTime < duration * .775f && time >= duration * .775f && floorImpact != null)
            audioSource.PlayOneShot(floorImpact, NarrativeSfx.Level(.45f));
        previousTime = time;

        float fatigue = Ease(t, .17f, .91f);
        float clarity = Pulse(t, .785f, .85f, .925f);
        float blink = .31f * Pulse(t, .302f, .314f, .345f)
            + .55f * Pulse(t, .575f, .60f, .68f) + .54f * settle;
        float shut = Ease(t, .88f, 1f);
        float dimPulse = pulse * (reducedFlashing ? .32f : 1);
        Shader.SetGlobalVector("_DeathLighting", new Vector4(dimPulse, Ease(t, .955f, 1f), time, .105f * fatigue));
        Shader.SetGlobalVector("_DeathVision", new Vector4(.043f * fatigue, .0021f * fatigue, .32f * fatigue, blink));
        Shader.SetGlobalVector("_HeartbeatSettings", new Vector4(red, .22f, .007f, 0));
        Shader.SetGlobalVector("_VisionFocus", new Vector4(fatigue, .65f, blur, clarity));
        Shader.SetGlobalFloat("_MissedFocus", .4f * Pulse(t, .012f, .055f, .13f));
        Shader.SetGlobalVector("_Hallway", new Vector4(compression * Ease(t, .26f, .67f), 9, .004f * fatigue, 0));
        Shader.SetGlobalVector("_EyeShape", new Vector4(.23f, .055f, shut, 0));
        Shader.SetGlobalVector("_LastHallwayOrigin", new Vector4(startEye.x, floor, startEye.z, Ease(t, .16f, .62f)));
        Shader.SetGlobalFloat("_CaptureFill", .20f + .88f * Ease(t, .34f, .77f));

        corridorLight.intensity = .72f + 1.90f * Ease(t, .25f, .55f) + .49f * hands
            + (reducedFlashing ? 0 : .10f * Mathf.Sin(time * 10.2f) * Ease(t, .3f, .65f));
        captureLight.intensity = 2.55f * Ease(t, .38f, .74f);
        captureLight.transform.position = position + transform.forward * .12f + Vector3.up * .43f;
        for (int i = 0; i < tentacles.Length; i++)
        {
            var cue = tentacles[i];
            float growth = Ease(t, cue.start, cue.full);
            float curl = cue.close > 0 ? Ease(t, cue.close, cue.close + .18f) : 0;
            float lunge = 0;
            if (cue.attackLength > 0)
                lunge = Ease(t, cue.attack, cue.attack + cue.attackLength)
                    * (1 - cue.recoil * Ease(t, cue.attack + cue.attackLength, cue.attack + cue.attackLength + .11f));
            Vector3 tilt = cue.emergence * Pulse(t, cue.start - .01f, cue.start + .035f, cue.full + .06f)
                + cue.strike * lunge + cue.closing * curl + cue.press * pressure;
            cue.mesh.transform.SetLocalPositionAndRotation(cue.anchor + cue.travel * curl,
                Quaternion.Euler(tilt) * Quaternion.Euler(cue.heading));
            cue.mesh.enabled = growth > .004f;
            cue.mesh.GetPropertyBlock(properties);
            properties.SetVector("_Tentacle", new Vector4(growth, cue.reach * (.25f * growth + .60f * lunge + .31f * curl), i * 1.37f, curl));
            properties.SetFloat("_Coil", cue.coilWidth > 0 ? 1 : 0);
            properties.SetFloat("_CoilWidth", cue.coilWidth);
            cue.mesh.SetPropertyBlock(properties);
        }
    }

    void PoseHand(MeshRenderer hand, float side, float raise, float focus, float infection)
    {
        Transform eyes = view.transform;
        Vector3 offset = Vector3.Lerp(new Vector3(side * .25f, -.55f, .43f),
            new Vector3(side * (.19f - .052f * focus), -.196f + .044f * focus, .505f + side * .016f), raise);
        hand.transform.SetPositionAndRotation(eyes.TransformPoint(offset),
            eyes.rotation * Quaternion.Euler(-19f - raise * (15f + 12f * focus), -side * (16f + 8f * focus), -side * (14f + 19f * focus)));
        hand.enabled = raise > .035f;
        hand.GetPropertyBlock(properties);
        properties.SetFloat("_HandInfection", infection);
        hand.SetPropertyBlock(properties);
    }

    float Heartbeat(float time)
    {
        float value = 0;
        foreach (float onset in beats)
        {
            float beat = time - onset;
            float strength = onset > 9 ? .34f : onset > 2f ? .82f : .58f;
            value += strength * (Pulse(beat, 0, .043f, .19f) + .59f * Pulse(beat, .31f, .345f, .46f));
            if (previousTime < onset && time >= onset && heartbeatLub != null)
                audioSource.PlayOneShot(heartbeatLub, NarrativeSfx.Level(.70f * strength));
            if (previousTime < onset + .31f && time >= onset + .31f && heartbeatDub != null)
                audioSource.PlayOneShot(heartbeatDub, NarrativeSfx.Level(.58f * strength));
        }
        return value;
    }

    internal void End()
    {
        if (ActiveCamera == view) ActiveCamera = null;
        if (aki != null) aki.InspectHands(0, 0, 0, null);
        aki = null;
        view = null;
        gameObject.SetActive(false);
    }

    void OnDisable()
    {
        if (ActiveCamera == view) ActiveCamera = null;
    }

    static float Ease(float time, float begin, float end) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(begin, end, time));

    static float Pulse(float time, float begin, float peak, float end)
        => Ease(time, begin, peak) * (1 - Ease(time, peak, end));
}
