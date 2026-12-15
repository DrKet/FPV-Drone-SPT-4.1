using UnityEngine;

namespace FPVDroneModClient.Helpers
{
    // How hard one jammer jams a drone at a distance: 1 within minRange, 0 past maxRange, a straight line between.
    // The pilot's signal is his distance strength minus the jamming; at 0 the motors cut (FPVDroneController.FlyStep).
    public static class JammingRule
    {
        public static float Strength(float distance, float minRange, float maxRange)
        {
            if (maxRange <= minRange) return 0f;
            return 1f - Mathf.Clamp01((distance - minRange) / (maxRange - minRange));
        }
    }
}
