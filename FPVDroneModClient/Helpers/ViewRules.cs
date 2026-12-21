using UnityEngine;

namespace FPVDroneModClient.Helpers
{
    // The numbers for seeing, hearing and hitting a bot's drone (George, 2026-12-20). Pure, for Checks/FlightChecks.
    public static class ViewRules
    {
        public const float HitboxScale = 2f;          // of the drone body, each way
        public const float HitboxMinThickness = 0.2f; // m; the FPV frame is 3.4 cm thick
        public const float BoxWorldSize = 0.7f;       // m the on-screen box stands for
        public const float BoxMinPixels = 24f;
        public const float SoundMinDistance = 8f;     // full volume within this
        public const float ReconHearing = 255f;       // silent from here on; heard to about 175 m
        public const float StrikeHearing = 200f;

        /// <summary>
        /// The bullet box in the hull's own units: the body's size doubled, its thinnest side at least 20 cm in the world.
        /// </summary>
        public static Vector3 HitboxSize(Vector3 boundsSize, Vector3 lossyScale)
        {
            var size = boundsSize * HitboxScale;
            var thin = 0;
            for (var axis = 1; axis < 3; axis++)
            {
                if (size[axis] * Mathf.Abs(lossyScale[axis]) < size[thin] * Mathf.Abs(lossyScale[thin]))
                    thin = axis;
            }
            var scale = Mathf.Abs(lossyScale[thin]);
            if (scale > 0f && size[thin] * scale < HitboxMinThickness)
                size[thin] = HitboxMinThickness / scale;
            return size;
        }

        /// <summary>Side of the on-screen box in pixels.</summary>
        public static float BoxPixels(float worldSize, float distance, float verticalFovDegrees, float screenHeight)
        {
            if (distance <= 0f)
                return BoxMinPixels;
            var view = 2f * distance * Mathf.Tan(verticalFovDegrees * Mathf.Deg2Rad * 0.5f);
            return Mathf.Max(BoxMinPixels, worldSize / view * screenHeight);
        }

        /// <summary>
        /// 0 to 1 at a distance: the usual 1/distance falloff, faded so it is silent at the hearing range. Unity's own
        /// logarithmic rolloff stays faint forever past maxDistance, so drones were heard from 400 m.
        /// </summary>
        public static float Volume(float distance, float hearing)
        {
            if (distance >= hearing)
                return 0f;
            var near = distance <= SoundMinDistance ? 1f : SoundMinDistance / distance;
            var share = distance <= SoundMinDistance ? 0f : distance / hearing;
            return near * (1f - share * share);
        }
    }
}
