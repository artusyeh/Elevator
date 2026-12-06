using System.Collections.Generic;
using UnityEngine;

public enum DoorSound { Knock, Locked, Open, GateOpen, GateLocked }

[DisallowMultipleComponent]
public sealed class DoorInteractionAudio : MonoBehaviour
{
    readonly Dictionary<DoorSound, AudioSource> voices = new();

    public static void Play(Component door, DoorSound sound, Vector3? position = null)
    {
        if (!Application.isPlaying || door == null) return;
        var audio = door.GetComponent<DoorInteractionAudio>();
        if (audio == null) audio = door.gameObject.AddComponent<DoorInteractionAudio>();
        audio.PlaySound(sound, position);
    }

    void PlaySound(DoorSound sound, Vector3? position)
    {
        if (!voices.TryGetValue(sound, out var voice) || voice == null)
        {
            string resource = sound switch
            {
                DoorSound.Knock => "Audio/Door Knock",
                DoorSound.Locked => "Audio/Door Locked",
                DoorSound.GateLocked => "Audio/Metal Gate Locked",
                DoorSound.Open => "Audio/Door Open",
                _ => "Audio/Front Gate Open"
            };
            var clip = Resources.Load<AudioClip>(resource);
            if (clip == null) return;
            var emitter = new GameObject(sound + " audio");
            emitter.transform.SetParent(transform, false);
            var hitbox = GetComponent<Collider>();
            emitter.transform.position = position ?? (hitbox != null ? hitbox.bounds.center : transform.position);
            voice = emitter.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.clip = clip;
            voice.volume = sound == DoorSound.GateLocked ? .6f : sound == DoorSound.Locked ? .65f : .75f;
            voice.spatialBlend = 1;
            voice.spread = 0;
            voice.dopplerLevel = 0;
            voice.rolloffMode = sound == DoorSound.GateLocked ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
            voice.minDistance = 1.3f;
            voice.maxDistance = sound == DoorSound.GateLocked ? 7 : 14;
            NarrativeSfx.Route(voice);
            voices[sound] = voice;
        }
        // Repeated interaction presses must not stack the same recording.
        if (voice.isPlaying) return;
        if (position.HasValue) voice.transform.position = position.Value;
        voice.Play();
    }
}
