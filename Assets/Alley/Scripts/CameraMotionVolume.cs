using UnityEngine;
using UnityEngine.Rendering;

namespace AlleyStudy
{
    /// <summary>Applies the player's motion blur preference to the scene's dedicated volume.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(310)]
    [RequireComponent(typeof(Volume))]
    public sealed class CameraMotionVolume : MonoBehaviour
    {
        Volume motionVolume;
        PhonePresentation phone;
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
            if (phone == null && InteractionScanner.Active != null)
                phone = InteractionScanner.Active.GetComponentInChildren<PhonePresentation>(true);
            bool readingPhone = phone != null && phone.isActiveAndEnabled && (phone.Raised || phone.Amount > .001f);
            bool enabled = authoredEnabled && !GameOptions.Current.disableMotionBlur && !readingPhone;
            if (motionVolume.enabled != enabled) motionVolume.enabled = enabled;
        }

        void OnDisable()
        {
            if (motionVolume != null) motionVolume.enabled = authoredEnabled;
        }
    }
}
