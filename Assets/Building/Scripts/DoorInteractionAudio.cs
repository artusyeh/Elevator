using System.Collections.Generic;
using UnityEngine;

public enum DoorSound { Knock, Locked, Open, GateOpen, GateLocked, Closed, HeavyClose }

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

    // Call after moving the door. A transition to zero gap is the actual closing contact.
    public static void PlayOnClosed(Component door,float previousGap,float remainingGap,Vector3? position=null,DoorSound sound=DoorSound.Closed)
    {
        if(previousGap>0&&remainingGap<=0)Play(door,sound,position);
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
                DoorSound.Closed => "Audio/Door Closed",
                DoorSound.HeavyClose => "Audio/Heavy Door Slam",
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
            voice.volume = sound == DoorSound.HeavyClose ? 1f : sound == DoorSound.GateLocked || sound == DoorSound.Closed ? .6f : sound == DoorSound.Locked ? .65f : .75f;
            voice.spatialBlend = 1;
            voice.spread = 0;
            voice.dopplerLevel = 0;
            voice.rolloffMode = sound == DoorSound.HeavyClose || sound == DoorSound.GateLocked || sound == DoorSound.Closed ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
            voice.minDistance = sound == DoorSound.HeavyClose ? 3.5f : 1.3f;
            voice.maxDistance = sound == DoorSound.HeavyClose ? 22 : sound == DoorSound.GateLocked ? 7 : sound == DoorSound.Closed ? 10 : 14;
            NarrativeSfx.Route(voice);
            voices[sound] = voice;
        }
        // Repeated interaction presses must not stack the same recording.
        if (voice.isPlaying) return;
        if (position.HasValue) voice.transform.position = position.Value;
        voice.Play();
        if(sound==DoorSound.HeavyClose)PlayerFearAudio.Scare();
    }
}
