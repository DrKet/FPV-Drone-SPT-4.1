using UnityEngine;

namespace FPVDroneModClient.Helpers
{
    /// <summary>
    /// When a contact payload counts as touching somebody (docs/contact-payload.md). Pure, so the checks can run it.
    /// </summary>
    public static class ContactRule
    {
        /// <summary>How close to a body the payload has to come, in metres: about the drone's half width.</summary>
        public const float Radius = 0.15f;

        /// <summary>
        /// The stretch the payload covered since the last physics step: false when it hasn't moved, then only where it
        /// is now is checked.
        /// </summary>
        public static bool Stretch(Vector3 from, Vector3 to, out Vector3 direction, out float distance)
        {
            var step = to - from;
            distance = step.magnitude;
            if (distance < 0.001f)
            {
                direction = Vector3.zero;
                distance = 0f;
                return false;
            }

            direction = step / distance;
            return true;
        }

        /// <summary>
        /// A jolt of this much (m/s) in one physics step is the drone running into something: the flight model can't
        /// change its speed that fast.
        /// </summary>
        public const float ImpactChange = 3f;

        public static bool Impact(Vector3 before, Vector3 now) => (now - before).magnitude >= ImpactChange;

        /// <summary>A living player who isn't the drone's own pilot.</summary>
        public static bool Counts(bool alive, string profileId, string pilotProfileId)
        {
            return alive && !string.IsNullOrEmpty(profileId) && profileId != pilotProfileId;
        }
    }
}
