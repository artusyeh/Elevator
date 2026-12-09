using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlleyStudy
{
    internal sealed class AkiFootsteps : MonoBehaviour
    {
        internal enum Surface { Asphalt, Concrete, Interior, Stairs, Elevator, Wet, Basement }

        readonly Dictionary<Surface, AudioClip[]> banks = new();
        readonly Dictionary<Surface, int> lastVariant = new();
        readonly RaycastHit[] floorHits = new RaycastHit[10];
        AudioSource voice, stairVoice;
        AudioReverbFilter stairReverb;
        AudioEchoFilter stairEcho;
        [Header("Stairwell and Basement Footsteps")]
        [Range(1f, 1.5f)] public float stairVolumeMultiplier = 1.2f;
        [Range(.2f, 5f)] public float stairReverbDecay = 2.6f;
        [Range(-3000f, 0f)] public float stairReverbLevel = -150f;
        [Range(0f, .5f)] public float stairEchoMix = .22f;
        [Range(40f, 250f)] public float stairEchoDelayMs = 115f;
        static AudioClip bootClip;
        internal static AudioClip BootClip => bootClip != null ? bootClip :
            bootClip = Resources.Load<AudioClip>("Audio/Footsteps/Boot Footstep");

        internal void Plant(Vector3 ankle, bool soft, bool running)
        {
            if (voice == null) CreateVoice();
            var surface = SurfaceAt(ankle, out var contact);
            if (!banks.TryGetValue(surface, out var clips))
            {
                // All surfaces share the supplied boot recording. Keep contact placement and gait timing.
                clips = new[] { BootClip };
                banks.Add(surface, clips);
            }
            if (clips.Length == 0 || clips[0] == null) return;

            int index = UnityEngine.Random.Range(0, clips.Length);
            if (clips.Length > 1 && lastVariant.TryGetValue(surface, out int last) && index == last)
                index = (index + UnityEngine.Random.Range(1, clips.Length)) % clips.Length;
            lastVariant[surface] = index;
            bool reverberant = surface == Surface.Stairs || surface == Surface.Basement;
            if (reverberant && stairVoice == null) CreateStairVoice();
            var source = reverberant ? stairVoice : voice;
            if (reverberant)
            {
                stairReverb.decayTime = stairReverbDecay;
                stairReverb.reverbLevel = stairReverbLevel;
                stairEcho.wetMix = stairEchoMix;
                stairEcho.delay = stairEchoDelayMs;
            }
            source.transform.position = contact + Vector3.up * .07f;
            source.pitch = UnityEngine.Random.Range(.92f, 1.02f) * (running ? 1.07f : 1);
            float gain = soft ? .42f : running ? .83f : .62f;
            source.PlayOneShot(clips[index], gain * (reverberant ? stairVolumeMultiplier : 1f));
        }

        void CreateVoice()
        {
            var foot = new GameObject("Aki · work boots");
            foot.transform.SetParent(transform, false);
            voice = foot.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = .48f;
            voice.minDistance = 1.6f;
            voice.maxDistance = 7.5f;
            voice.dopplerLevel = 0;
            GameOptions.Route(voice, "Effects");
        }

        void CreateStairVoice()
        {
            // A separate source lets stairwell and basement echoes decay after leaving those areas.
            var foot = new GameObject("Aki · stairwell and basement boots");
            foot.transform.SetParent(transform, false);
            stairVoice = foot.AddComponent<AudioSource>();
            stairVoice.playOnAwake = false;
            stairVoice.spatialBlend = 1f;
            stairVoice.minDistance = 1.6f;
            stairVoice.maxDistance = 7.5f;
            stairVoice.dopplerLevel = 0;
            GameOptions.Route(stairVoice, "Effects");
            // Short repeating reflections give concrete stairwells a distinct slap before the tail.
            stairEcho = foot.AddComponent<AudioEchoFilter>();
            stairEcho.delay = stairEchoDelayMs;
            stairEcho.decayRatio = .3f;
            stairEcho.dryMix = 1f;
            stairEcho.wetMix = stairEchoMix;
            stairReverb = foot.AddComponent<AudioReverbFilter>();
            stairReverb.reverbPreset = AudioReverbPreset.User;
            stairReverb.dryLevel = 0;
            stairReverb.room = -350;
            stairReverb.roomHF = -250;
            stairReverb.decayTime = stairReverbDecay;
            stairReverb.decayHFRatio = .85f;
            stairReverb.reflectionsLevel = -650;
            stairReverb.reflectionsDelay = .045f;
            stairReverb.reverbLevel = stairReverbLevel;
            stairReverb.reverbDelay = .065f;
            stairReverb.diffusion = 70;
            stairReverb.density = 85;
        }

        Surface SurfaceAt(Vector3 ankle, out Vector3 contact)
        {
            bool alley = gameObject.scene.name == "Alley";
            bool wet = alley && StoryDirector.Active?.state?.night == 4;
            contact = ankle - Vector3.up * .055f;
            int count = Physics.RaycastNonAlloc(ankle + Vector3.up * .20f, Vector3.down,
                floorHits, .62f, ~0, QueryTriggerInteraction.Ignore);
            Collider floor = null;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = floorHits[i];
                if (hit.distance >= nearest || hit.normal.y < .5f || hit.collider.transform.IsChildOf(transform))
                    continue;
                nearest = hit.distance;
                floor = hit.collider;
                contact = hit.point;
            }
            return ResolveSurface(floor, alley, wet);
        }

        internal static Surface ResolveSurface(Collider floor, bool alley, bool wet)
        {
            for (var part = floor != null ? floor.transform : null; part != null; part = part.parent)
            {
                string name = part.name;
                if (Has(name, "Cabin Floor") || Has(name, "Cabin Threshold") || name.Equals("Cabin", StringComparison.OrdinalIgnoreCase))
                    return Surface.Elevator;
                if (Has(name, "Stair") || Has(name, "Tread") || Has(name, "Landing Steps"))
                    return Surface.Stairs;
                if (!alley && (name.Equals("B1", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("B1 Services", StringComparison.OrdinalIgnoreCase) || Has(name, "Basement")))
                    return Surface.Basement;
                if (!alley) continue;
                var renderer = part.GetComponent<Renderer>();
                var material = renderer != null ? renderer.sharedMaterial : null;
                if ((material != null && material.HasProperty("_Wetness")) || name.Equals("Road", StringComparison.OrdinalIgnoreCase) ||
                    Has(name, "Asphalt") || Has(name, "Passage Threshold"))
                    return wet ? Surface.Wet : Surface.Asphalt;
                if (Has(name, "Walkway") || Has(name, "Sidewalk") || Has(name, "Pavement") || Has(name, "Concrete") || Has(name, "Gutter"))
                    return wet ? Surface.Wet : Surface.Concrete;
            }
            return alley ? wet ? Surface.Wet : Surface.Concrete : Surface.Interior;
        }

        static bool Has(string text, string term) => text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
