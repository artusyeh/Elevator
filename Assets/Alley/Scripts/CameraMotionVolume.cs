using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace AlleyStudy
{
    /// <summary>Links a dedicated motion-blur volume to the camera comfort toggle.</summary>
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

        void Update()
        {
            // Also allow the shortcut in scenes without a player, including the menu.
            // The shared handler consumes each press once across additive scenes.
            if (Application.isFocused)
                AlleyWalker.ReadCameraMotionToggle(Keyboard.current);
        }

        void LateUpdate() => ApplyPreference();

        void ApplyPreference()
        {
            if (motionVolume == null) return;
            bool enabled = authoredEnabled && AlleyWalker.RealisticCameraMotionEnabled;
            if (motionVolume.enabled != enabled) motionVolume.enabled = enabled;
        }

        void OnDisable()
        {
            if (motionVolume != null) motionVolume.enabled = authoredEnabled;
        }
    }
}
