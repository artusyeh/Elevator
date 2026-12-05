using UnityEngine;
using UnityEngine.Rendering;

namespace AlleyStudy
{
    /// <summary>Applies the player's motion blur preference to the scene's dedicated volume.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Volume))]
    public sealed class CameraMotionVolume : MonoBehaviour
    {
        Volume motionVolume;
        bool authoredEnabled;

        void OnEnable()
        {
            motionVolume = GetComponent<Volume>();
            authoredEnabled = motionVolume.enabled;
            ApplyPreference();
        }

        void LateUpdate() => ApplyPreference();

        void ApplyPreference()
        {
            if (motionVolume == null) return;
            bool enabled = authoredEnabled && !GameOptions.Current.disableMotionBlur;
            if (motionVolume.enabled != enabled) motionVolume.enabled = enabled;
        }

        void OnDisable()
        {
            if (motionVolume != null) motionVolume.enabled = authoredEnabled;
        }
    }
}
