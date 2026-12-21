using System;
using FPVDroneModClient.Flight;
using UnityEngine;

namespace FPVDroneModClient.Bots
{
    // Going round things and getting unstuck (George, 2026-12-20: the drone got stuck and would not path round them).
    // Pure, for Checks/FlightChecks: the autopilot does the casting. It looks ahead and picks another way past; it is
    // not route finding.
    public static class Avoidance
    {
        public const float Radius = 0.6f;          // m: the drone's room
        public const float CloseObstacle = 6f;     // m: this near, slow right down
        public const float CommitDistance = 12f;   // m: in the dive, this close to the target nothing turns it away
        public const float DiveAvoidSeconds = 6f;  // getting round things this long in one dive, it goes anyway
        public const float SameSpot = 6f;          // m: stuck again this near is the same snag
        public const int TriesBeforeGivingUp = 3;

        /// <summary>How far ahead (m) to look: further the faster it goes, in the dive never past the target.</summary>
        public static float LookDistance(float speed, float toGoal, bool diving)
        {
            var look = Mathf.Clamp(speed * 0.9f, 8f, 26f);
            return diving ? Mathf.Min(look, Mathf.Max(toGoal - 2f, 0f)) : look;
        }

        public static bool ShouldAvoid(bool diving, float toGoal, float detourSeconds, bool clearLine)
        {
            return !diving || (!clearLine && toGoal > CommitDistance && detourSeconds < DiveAvoidSeconds);
        }

        /// <summary>
        /// The way to fly: the wanted one if it is clear, else the closest clear one (to a side, over the top, then
        /// wider), else straight up. <paramref name="side"/> keeps it going round the same way (+1 or -1, 0 for none
        /// yet).
        /// </summary>
        public static Vector3 Steer(Vector3 wanted, Func<Vector3, bool> blocked, ref int side)
        {
            if (!blocked(wanted))
                return wanted;

            var yaw = Mathf.Atan2(wanted.x, wanted.z);
            var pitch = Mathf.Asin(Mathf.Clamp(wanted.normalized.y, -1f, 1f));
            var level = Mathf.Max(pitch, 0f);
            var first = side == 0 ? 1 : side;

            if (Try(yaw, level, 35f, first, blocked, ref side, out var found)
                || TryOne(yaw, level + 45f * Mathf.Deg2Rad, blocked, out found)
                // Climbing with something overhead: out from under it first.
                || (level > 0.3f && (TryOne(yaw, 0f, blocked, out found) || Try(yaw, 0f, 70f, first, blocked, ref side, out found)))
                || Try(yaw, level, 70f, first, blocked, ref side, out found)
                || TryOne(0f, Mathf.PI / 2f, blocked, out found)
                || Try(yaw, level, 115f, first, blocked, ref side, out found)
                || TryOne(yaw + Mathf.PI, level + 30f * Mathf.Deg2Rad, blocked, out found))
                return found;

            return Vector3.up;
        }

        private static bool Try(float yaw, float pitch, float degrees, int first, Func<Vector3, bool> blocked, ref int side,
            out Vector3 found)
        {
            for (var i = 0; i < 2; i++)
            {
                var s = i == 0 ? first : -first;
                if (TryOne(yaw + s * degrees * Mathf.Deg2Rad, pitch, blocked, out found))
                {
                    side = s;
                    return true;
                }
            }
            found = default;
            return false;
        }

        private static bool TryOne(float yaw, float pitch, Func<Vector3, bool> blocked, out Vector3 found)
        {
            found = pitch >= 80f * Mathf.Deg2Rad ? Vector3.up : Direction(yaw, pitch);
            return !blocked(found);
        }

        private static Vector3 Direction(float yaw, float pitch)
        {
            return new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
        }

        /// <summary>The way the drone will really fly with this input: along the nose, plus the climb.</summary>
        public static Vector3 Heading(FlightInput input, float yaw, float pitch)
        {
            var settings = new FlightSettings();
            var velocity = Direction(yaw, pitch) * (input.Forward * (input.Boost ? settings.BoostSpeed : settings.CruiseSpeed));
            velocity.y += input.Climb * settings.ClimbSpeed;
            return velocity.sqrMagnitude > 0.01f ? velocity.normalized : Direction(yaw, pitch);
        }

        /// <summary>
        /// The nearest real thing among a cast's hits: not the drone's own parts, and not an overlap at distance 0
        /// (the thin ray reports what the drone is touching).
        /// </summary>
        public static float FirstSolid(float[] distances, bool[] own, int count, float max)
        {
            var nearest = max;
            for (var i = 0; i < count; i++)
            {
                if (!own[i] && distances[i] > 0f && distances[i] < nearest)
                    nearest = distances[i];
            }
            return nearest;
        }

        /// <summary>The input and aim that fly a detour: slower, no weave or boost.</summary>
        public static FlightInput Detour(FlightInput wanted, Vector3 direction, float clearAhead, float currentYaw,
            out float yaw, out float pitch)
        {
            var flat = new Vector3(direction.x, 0f, direction.z).magnitude;
            if (flat < 0.2f)
            {
                yaw = currentYaw;
                pitch = 0f;
                return new FlightInput { Climb = 1f };
            }

            yaw = Mathf.Atan2(direction.x, direction.z);
            pitch = Mathf.Clamp(Mathf.Atan2(direction.y, flat), FlightAim.PitchMin, FlightAim.PitchMax);
            return new FlightInput
            {
                Forward = clearAhead < CloseObstacle ? 0.4f : 0.75f,
                Climb = direction.y > 0.2f ? 1f : 0f
            };
        }

        /// <summary>
        /// Stuck: straight up if the sky is open, otherwise the most open way out. <paramref name="clearance"/> is
        /// metres to the nearest thing that way.
        /// </summary>
        public static Vector3 Escape(Func<Vector3, float> clearance)
        {
            var above = clearance(Vector3.up);
            if (above >= 10f)
                return Vector3.up;

            var best = Vector3.up;
            var bestScore = above >= 1f ? above + 2f : 0f;
            foreach (var degrees in new[] { 0f, 35f })
            {
                for (var i = 0; i < 8; i++)
                {
                    var direction = Direction(i * Mathf.PI / 4f, degrees * Mathf.Deg2Rad);
                    var room = clearance(direction);
                    var score = room + direction.y * 2f;
                    // Nothing under 1 m of room is worth turning for.
                    if (room >= 1f && score > bestScore)
                    {
                        best = direction;
                        bestScore = score;
                    }
                }
            }
            return best;
        }

        /// <summary>Counts snags in one place. True once it has been caught there once too often.</summary>
        public static bool StuckAgain(ref Vector3 spot, Vector3 at, ref int count)
        {
            count = count > 0 && Vector3.Distance(at, spot) <= SameSpot ? count + 1 : 1;
            spot = at;
            return count > TriesBeforeGivingUp;
        }
    }
}
