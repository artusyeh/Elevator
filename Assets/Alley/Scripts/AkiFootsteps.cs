using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlleyStudy
{
    internal sealed class AkiFootsteps : MonoBehaviour
    {
        internal enum Surface { Asphalt, Concrete, Interior, Stairs, Elevator, Wet }

        readonly Dictionary<Surface, AudioClip[]> banks = new();
        readonly Dictionary<Surface, int> lastVariant = new();
        readonly RaycastHit[] floorHits = new RaycastHit[10];
        AudioSource voice;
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
            voice.transform.position = contact + Vector3.up * .07f;
            voice.pitch = UnityEngine.Random.Range(.92f, 1.02f) * (running ? 1.07f : 1);
            voice.PlayOneShot(clips[index], soft ? .42f : running ? .83f : .62f);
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
                if (!alley) continue;
                var material = part.GetComponent<Renderer>()?.sharedMaterial;
                if (material != null && material.HasProperty("_Wetness") || name.Equals("Road", StringComparison.OrdinalIgnoreCase) ||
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
