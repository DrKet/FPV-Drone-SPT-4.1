using UnityEngine;

namespace FPVDroneModClient.Helpers
{
    // The bend of the strike drone's lens (docs/fisheye.md). Same formula as the game's Hidden/FisheyeShader, so things
    // drawn over the picture can follow it. Pure, for Checks/FlightChecks.
    public static class FisheyeRules
    {
        public const float MaxBend = 0.22f; // at strength 1; from 0.25 the shader folds the picture over in the corners

        /// <summary>The shader's intensity for a slider value from 0 to 1.</summary>
        public static float Bend(float strength) => Mathf.Clamp01(strength) * MaxBend;

        /// <summary>Where the shader reads the straight picture for a point on screen. Viewport points, 0 to 1.</summary>
        public static Vector2 Source(Vector2 screen, float bend)
        {
            float x = screen.x * 2f - 1f;
            float y = screen.y * 2f - 1f;
            return new Vector2(
                (x * Shrink(y, bend) + 1f) * 0.5f,
                (y * Shrink(x, bend) + 1f) * 0.5f);
        }

        /// <summary>Where a point of the straight picture ends up on screen: the reverse of <see cref="Source"/>.</summary>
        public static Vector2 Screen(Vector2 source, float bend)
        {
            float sx = source.x * 2f - 1f;
            float sy = source.y * 2f - 1f;
            float x = sx;
            float y = sy;
            for (int i = 0; i < 24; i++)
            {
                x = sx / Shrink(y, bend);
                y = sy / Shrink(x, bend);
            }
            return new Vector2((x + 1f) * 0.5f, (y + 1f) * 0.5f);
        }

        /// <summary>How much bigger things look around a point on screen.</summary>
        public static float Magnify(Vector2 screen, float bend)
        {
            float x = screen.x * 2f - 1f;
            float y = screen.y * 2f - 1f;
            return 2f / (Shrink(x, bend) + Shrink(y, bend));
        }

        private static float Shrink(float across, float bend) => 1f - 2f * bend * (1f - Mathf.Min(1f, across * across));
    }
}
