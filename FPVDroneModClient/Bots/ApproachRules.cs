using FPVDroneModClient.Flight;
using UnityEngine;

namespace FPVDroneModClient.Bots
{
    // How a bot's strike drone comes at its target (George, 2026-12-20: not fast and straight at me): it swings round
    // the target on a circle until it is on the attack side, then dives. Pure, for Checks/FlightChecks.
    // Bearings are from the target to the drone, in radians: 0 is +z, halfway pi is +x.
    public static class ApproachRules
    {
        public const float RadiusMin = 30f;
        public const float RadiusMax = 55f;
        public const float RadiusFactor = 0.7f;                  // of the flat launch distance
        public const float SwingStep = 35f * Mathf.Deg2Rad;      // how far round the next goal sits
        public const float DiveTolerance = 20f * Mathf.Deg2Rad;  // this close to the attack bearing is "there"
        public const float DiveSlack = 10f;                      // m outside the circle that still counts
        public const float CircleStep = 30f * Mathf.Deg2Rad;     // waiting over a building

        public static float Bearing(Vector3 centre, Vector3 point)
        {
            return Mathf.Atan2(point.x - centre.x, point.z - centre.z);
        }

        public static float Radius(float flatLaunchDistance)
        {
            return Mathf.Clamp(flatLaunchDistance * RadiusFactor, RadiusMin, RadiusMax);
        }

        /// <summary>The final run comes from <paramref name="direction"/>, give or take the spread; random is -1 to 1.</summary>
        public static float AttackBearing(Vector3 direction, float spreadDegrees, float random)
        {
            return FlightMath.WrapPi(Mathf.Atan2(direction.x, direction.z) + random * spreadDegrees * Mathf.Deg2Rad);
        }

        /// <summary>With no direction asked for: a side of the launch line, 90 to 150 degrees round; sign picks which.</summary>
        public static float SideBearing(Vector3 target, Vector3 launch, float extra01, float sign)
        {
            var side = (90f + 60f * extra01) * Mathf.Deg2Rad;
            return FlightMath.WrapPi(Bearing(target, launch) + (sign < 0f ? -side : side));
        }

        public static Vector3 OrbitPoint(Vector3 centre, float bearing, float radius, float altitude)
        {
            return new Vector3(centre.x + Mathf.Sin(bearing) * radius, altitude, centre.z + Mathf.Cos(bearing) * radius);
        }

        /// <summary>The next point on the circle, one step round toward the attack bearing the short way.</summary>
        public static Vector3 SwingGoal(Vector3 target, Vector3 position, float attackBearing, float radius, float altitude)
        {
            var now = Bearing(target, position);
            var step = Mathf.Clamp(FlightMath.AngleDelta(now, attackBearing), -SwingStep, SwingStep);
            return OrbitPoint(target, now + step, radius, altitude);
        }

        public static bool ReadyToDive(Vector3 target, Vector3 position, float attackBearing, float radius)
        {
            var flat = AutopilotRules.FlatDistance(position, target);
            if (flat <= radius * 0.5f)
                return true;
            return flat <= radius + DiveSlack
                && Mathf.Abs(FlightMath.AngleDelta(Bearing(target, position), attackBearing)) <= DiveTolerance;
        }

        /// <summary>Waiting for somebody indoors: round and round at this radius and height (world y).</summary>
        public static Vector3 CircleGoal(Vector3 centre, Vector3 position, float radius, float altitude)
        {
            return OrbitPoint(centre, Bearing(centre, position) + CircleStep, radius, altitude);
        }
    }
}
