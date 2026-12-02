using UnityEngine;

namespace AlleyStudy
{
    public sealed class AkiPhoneGripPose : ScriptableObject
    {
        internal const int JointCount = 15;

        [Tooltip("Wrist position relative to the phone, in meters.")]
        public Vector3 wristPosition;
        public Quaternion wristRotation = Quaternion.identity;

        [Tooltip("Local joint rotations in Humanoid order, from right thumb through right little finger.")]
        public Quaternion[] fingerRotations = new Quaternion[JointCount];
    }
}
