using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class AlleySoundscape : MonoBehaviour
{
    sealed class Emitter
    {
        public AlleyAudioProfile.Point settings;
        public AudioSource source;
        public AudioLowPassFilter lowPass;
        public Transform anchor;
        public Light powerIndicator;
        public float nextSound, obstruction;
        public int currentClip = -1;
    }

    static readonly AnimationCurve DistanceCurve = new(
        new Keyframe(0,1),new Keyframe(.15f,.73f),new Keyframe(.43f,.20f),new Keyframe(1,0));
    readonly List<Emitter> emitters = new();
    readonly RaycastHit[] hits = new RaycastHit[12];
    AlleyAudioProfile profile;
    AlleyAudioProfile.Night look;
    float nextRay, duck = 1;
    int nextEmitter;
    bool suppressShopShutter;

    internal static void Install(Scene scene, int chapter)
    {
        var alley = Array.Find(scene.GetRootGameObjects(), root => root.name == "Alley");
        if (alley == null) return;
        var sound = alley.GetComponent<AlleySoundscape>();
        if (sound == null)
        {
            var data = Resources.Load<AlleyAudioProfile>("Audio/Alley Soundscape");
            if (data == null || data.nights.Length == 0) return;
            sound = alley.AddComponent<AlleySoundscape>();
            sound.Bind(scene, data);
        }
        sound.SetNight(chapter);
    }

    void Bind(Scene scene, AlleyAudioProfile data)
    {
        profile = data;
        var sceneTransforms = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>()).ToLookup(t => t.name);
        foreach (var point in data.points)
        {
            if (point.recordings == null || point.recordings.Length == 0) continue;
            Transform anchor = string.IsNullOrEmpty(point.objectName) ? null :
                sceneTransforms[point.objectName].OrderBy(t => (t.position - point.position).sqrMagnitude).FirstOrDefault();
            var obj = new GameObject(point.name);
            obj.transform.SetParent(transform, false);
            obj.transform.position = (anchor != null ? anchor.position : point.position) + point.offset;
            var source = obj.AddComponent<AudioSource>();
            source.playOnAwake = false;
            bool bed = point.layer == AlleyAudioProfile.Layer.LowTexture;
            source.spatialBlend = bed ? 0 : 1;
            source.dopplerLevel = 0;
            source.priority = point.loop ? 182 : 160;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.minDistance = point.nearDistance;
            source.maxDistance = point.farDistance;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, DistanceCurve);
            source.volume = 0;
            source.loop = point.loop;
            GameOptions.Route(source, "Ambient");
            var lowPass = point.occlusion ? obj.AddComponent<AudioLowPassFilter>() : null;
            if (lowPass != null) lowPass.cutoffFrequency = 19500;
            var emitter = new Emitter { settings=point, source=source, anchor=anchor, lowPass=lowPass };
            if (anchor != null && point.objectName == "Vending Machine")
                emitter.powerIndicator = anchor.GetComponentsInChildren<Light>().FirstOrDefault(l => l.name == "Display Light");
            emitters.Add(emitter);
            if (point.loop)
            {
                source.clip = point.recordings[0];
                source.time = UnityEngine.Random.Range(0, source.clip.length * .82f);
                source.Play();
            }
        }
    }

    void SetNight(int chapter)
    {
        suppressShopShutter=chapter is 1 or 4;
        look = profile.nights[Mathf.Clamp(chapter - 1, 0, profile.nights.Length - 1)];
        duck = 1;
        foreach (var emitter in emitters)
        {
            if (!emitter.settings.loop) emitter.source.Stop();
            Schedule(emitter, Time.time, .55f);
        }
    }

    internal void SetEncounterGain(float gain) => duck = Mathf.Clamp01(gain);

    void Update()
    {
        var player = InteractionScanner.Active;
        if (player == null || player.eyes == null || Time.timeScale == 0) return;
        Vector3 eyes = player.eyes.transform.position;
        float time = Time.time;
        if (time >= nextRay && emitters.Count > 0)
        {
            nextRay = time + .035f;
            var emitter = emitters[nextEmitter++ % emitters.Count];
            emitter.obstruction = emitter.lowPass != null && IsObstructed(emitter, eyes, player.transform) ? 1 : 0;
        }

        float fade = 1 - Mathf.Exp(-Time.deltaTime * 4.5f);
        foreach (var emitter in emitters)
        {
            var point = emitter.settings;
            var source = emitter.source;
            if (suppressShopShutter && string.Equals(point.objectName,"Closed Aluminium Shutter",StringComparison.OrdinalIgnoreCase))
            {
                source.Stop();
                continue;
            }
            float gain = duck * look.Gain(point.layer) * point.gain;
            if (emitter.powerIndicator != null && emitter.powerIndicator.intensity <= .001f)
                gain = 0;
            // The quiet air and low texture survive as a trace during the pre-appearance lull.
            if (point.layer == AlleyAudioProfile.Layer.Wind)
                gain = Mathf.Lerp(gain, point.gain * look.wind, .13f);
            source.volume = Mathf.Lerp(source.volume, gain * Mathf.Lerp(1, .44f, emitter.obstruction), fade);
            if (emitter.lowPass != null)
                emitter.lowPass.cutoffFrequency = Mathf.Lerp(emitter.lowPass.cutoffFrequency,
                    Mathf.Lerp(19500, 1050, emitter.obstruction), fade);
            if (point.loop || time < emitter.nextSound) continue;
            Schedule(emitter, time, 1);
            if (gain < .013f || (source.transform.position - eyes).sqrMagnitude > point.farDistance * point.farDistance)
                continue;
            int next = UnityEngine.Random.Range(0, point.recordings.Length);
            if (next == emitter.currentClip && point.recordings.Length > 1)
                next = (next + 1) % point.recordings.Length;
            emitter.currentClip = next;
            source.pitch = UnityEngine.Random.Range(.96f, 1.04f);
            source.PlayOneShot(point.recordings[next]);
        }
    }

    void Schedule(Emitter emitter, float time, float initialScale)
    {
        var interval = emitter.settings.repeatInterval;
        float density = Mathf.Clamp(look.Gain(emitter.settings.layer), .24f, 1.35f);
        emitter.nextSound = time + UnityEngine.Random.Range(interval.x, interval.y) * initialScale / density;
    }

    bool IsObstructed(Emitter emitter, Vector3 eyes, Transform player)
    {
        Vector3 path = emitter.source.transform.position - eyes;
        float distance = path.magnitude;
        if (distance < .65f || distance > emitter.settings.farDistance) return false;
        int count = Physics.RaycastNonAlloc(eyes, path / distance, hits, distance - .28f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i].collider.transform;
            if (!hit.IsChildOf(player) && (emitter.anchor == null || !hit.IsChildOf(emitter.anchor))) return true;
        }
        return false;
    }
}
