using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class HorrorScore : MonoBehaviour
{
    [Serializable]
    public sealed class Cue
    {
        public AudioClip drone, texture, pulses, impact;
        [Range(0, 1)] public float volume = .7f;
        [Range(0, 1)] public float intensity = .8f;
        [Range(0, 1)] public float ambientGain = .2f;
        [Range(0, 1)] public float impactVolume = .65f;
        [Min(0)] public float fadeIn = 1.2f, hold = 1.5f, fadeOut = 3, impactDelay = .035f;
    }

    readonly AudioSource[] stems = new AudioSource[3];
    readonly Dictionary<AudioSource, float> sceneBeds = new();
    AudioSource impact;
    AlleySoundscape outdoors;
    Cue active;
    float level, approach, intensity, proximity, ambience = 1, releaseAt = -1;
    float revealAt = float.NegativeInfinity;
    bool playedImpact;
    internal float AmbientGain=>ambience;

    internal void BindAlley(AlleySoundscape soundscape) => outdoors = soundscape;
    internal void Prepare(float progress) => approach = Mathf.Clamp01(progress);
    internal void SetProximity(float amount) => proximity = Mathf.Clamp01(amount);

    internal void ChangeIntensity(Cue cue,bool impactAllowed)
    {
        if(active==null||releaseAt>=0||active.drone!=cue.drone||active.texture!=cue.texture||active.pulses!=cue.pulses)
        {
            Begin(cue);
            return;
        }
        active=cue;
        if(impactAllowed)playedImpact=false;
    }

    internal void Begin(Cue cue)
    {
        if (cue == null || active == cue && releaseAt < 0) return;
        if (stems[0] == null)
        {
            stems[0] = Source("Entity score · bass and machinery");
            stems[1] = Source("Entity score · bowed metal, strings and voice");
            stems[2] = Source("Entity score · pressure pulses");
            impact = Source("Entity score · reveal impact");
        }
        StopSources();
        CaptureSceneBeds();
        active = cue;
        playedImpact = false;
        revealAt = float.NegativeInfinity;
        releaseAt = -1;
        level = 0;
        proximity = 0;
        intensity = cue.intensity;
        double start = AudioSettings.dspTime + .055;
        Assign(stems[0], cue.drone);
        Assign(stems[1], cue.texture);
        Assign(stems[2], cue.pulses);

        void Assign(AudioSource source, AudioClip clip)
        {
            source.clip = clip;
            source.volume = 0;
            source.loop = true;
            if (clip != null) source.PlayScheduled(start);
        }
    }

    internal void Reveal(float strength = 1)
    {
        if (active?.impact == null || playedImpact) return;
        playedImpact = true;
        PlayerFearAudio.Scare();
        impact.clip = active.impact;
        impact.volume = active.impactVolume * Mathf.Clamp01(strength);
        float delay = Mathf.Max(.02f, active.impactDelay);
        revealAt = Time.time + delay;
        impact.PlayScheduled(AudioSettings.dspTime + delay);
    }

    internal void Release()
    {
        approach = 0;
        if (active != null && releaseAt < 0) releaseAt = Time.time + active.hold;
    }

    void Update()
    {
        if (Time.timeScale == 0) return;
        float dt = Time.deltaTime;
        float gain = Mathf.Lerp(1, .30f, approach);
        if (active != null)
        {
            bool fading = releaseAt >= 0 && Time.time >= releaseAt;
            level = Mathf.MoveTowards(level, fading ? 0 : 1, dt / Mathf.Max(.02f, fading ? active.fadeOut : active.fadeIn));
            float blend = Mathf.SmoothStep(0, 1, level);
            float impactSpace = Mathf.Lerp(.61f, 1, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.22f, 1.16f, Time.time - revealAt)));
            float volume = blend * active.volume * impactSpace;
            intensity = Mathf.MoveTowards(intensity, Mathf.Clamp01(active.intensity + proximity * .22f), dt * .68f);
            stems[0].volume = volume;
            stems[1].volume = volume * Mathf.Lerp(.42f, .91f, intensity);
            stems[2].volume = volume * Mathf.Lerp(.27f, .92f, intensity);
            gain = Mathf.Min(gain, Mathf.Lerp(1, active.ambientGain, blend));
            if (fading && level <= 0)
            {
                StopSources();
                active = null;
            }
        }

        ambience = Mathf.MoveTowards(ambience, gain, dt * (gain < ambience ? .57f : .30f));
        if (outdoors != null) outdoors.SetEncounterGain(ambience);
        foreach (var bed in sceneBeds)
            if (bed.Key != null) bed.Key.volume = bed.Value * ambience;
        if (active == null && ambience >= 1) sceneBeds.Clear();
    }

    void CaptureSceneBeds()
    {
        if (outdoors != null || sceneBeds.Count > 0) return;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        foreach (var source in root.GetComponentsInChildren<AudioSource>())
            if (source.playOnAwake && source.loop && source.outputAudioMixerGroup != null &&
                source.outputAudioMixerGroup.name == "Ambient")
                sceneBeds.Add(source, source.volume);
    }

    AudioSource Source(string label)
    {
        var speaker = new GameObject(label);
        speaker.transform.SetParent(transform, false);
        var voice = speaker.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0;
        voice.priority = 54;
        GameOptions.Route(voice, "Music");
        return voice;
    }

    void StopSources()
    {
        foreach (var voice in stems)
            if (voice != null) voice.Stop();
        if (impact != null) impact.Stop();
    }

    void OnDisable()=>Cut();

    internal void Cut()
    {
        StopSources();
        active = null;
        level = approach = proximity = 0;
        ambience = 1;
        releaseAt = -1;
        if (outdoors != null) outdoors.SetEncounterGain(1);
        foreach (var bed in sceneBeds)
            if (bed.Key != null) bed.Key.volume = bed.Value;
        sceneBeds.Clear();
    }
}
