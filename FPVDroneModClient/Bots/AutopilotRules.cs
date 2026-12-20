using FPVDroneModClient.Flight;
using UnityEngine;

namespace FPVDroneModClient.Bots
{
    // Bot drone AI decisions (docs/bot-drone-ai.md), pure so Checks/FlightChecks can test them outside the game.
    // Nothing here touches the engine beyond Vector3/Vector2/Mathf (no Quaternion, no Physics).
    public static class AutopilotRules
    {
        // ---- Recon drone: sticks toward a point, as the player's keys would (the recon drone's own hover does the rest) ----

        public const float ReconMaxSpeed = 6f;     // m/s toward a point
        public const float ReconSpeedGain = 0.3f;  // wanted speed per meter off the point
        public const float ReconStickGain = 0.25f; // stick per m/s of speed error
        public const float ReconHeightBand = 1f;   // m either side of the height counts as there
        public const float ReconMaxClimbSpeed = 4f;
        public const float ReconMaxSinkSpeed = 3f;

        /// <summary>Stick toward a point offset away (world), moving at velocity (world). x = side (+right), y = forward.</summary>
        public static Vector2 ReconStick(Vector3 offset, Vector3 velocity, float yawDegrees)
        {
            var flat = new Vector3(offset.x, 0f, offset.z);
            var wanted = Vector3.ClampMagnitude(flat * ReconSpeedGain, ReconMaxSpeed);
            var error = wanted - new Vector3(velocity.x, 0f, velocity.z);
            var yaw = yawDegrees * Mathf.Deg2Rad;
            var right = error.x * Mathf.Cos(yaw) - error.z * Mathf.Sin(yaw);
            var forward = error.x * Mathf.Sin(yaw) + error.z * Mathf.Cos(yaw);
            return new Vector2(Mathf.Clamp(right * ReconStickGain, -1f, 1f), Mathf.Clamp(forward * ReconStickGain, -1f, 1f));
        }

        /// <summary>1 climbs, -1 lets it sink, 0 holds (the recon drone's own hover). heightError = wanted - current.</summary>
        public static float ReconClimb(float heightError, float verticalSpeed)
        {
            if (heightError > ReconHeightBand)
                return verticalSpeed < ReconMaxClimbSpeed ? 1f : 0f;
            if (heightError < -ReconHeightBand)
                return verticalSpeed > -ReconMaxSinkSpeed ? -1f : 0f;
            return 0f;
        }

        // ---- Strike drone (FPV): the bot flies it with the mouse-aim flight model ----
        // Profile (George, 2026-12-19, after the first raid): the climb out is diagonal toward the target, not straight
        // up, and its height varies from launch to launch; the dive starts well short of the target, so the drone
        // angles down at it from a distance instead of passing overhead first.

        public enum StrikePhase
        {
            None,    // an attack was ordered but the first step hasn't run
            Takeoff, // climbs out toward the target at StrikeClimbPitchDegrees
            Cruise,  // level, toward the point at the cruise height short of the target
            Dive,    // nose on the target, payload armed on the way in
            Done     // timed out: the autopilot holds where it is
        }

        /// <summary>Cruise height (m) above the higher of launch and target: picked at random per attack between these.</summary>
        public const float StrikeCruiseMin = 15f;
        public const float StrikeCruiseMax = 30f;

        /// <summary>Nose up (degrees) while climbing out: with W held it moves toward the target while it climbs. The
        /// model's nose-up limit (34), as steep as it goes (George, 2026-12-20: caught on trees after launch).</summary>
        public const float StrikeClimbPitchDegrees = 34f;

        /// <summary>The dive starts this many times the cruise height short of the target (flat) ...</summary>
        public const float StrikeDiveFactor = 1.5f;

        /// <summary>... and that distance (m) is kept between these two: about a 32 degree dive at any height.</summary>
        public const float StrikeDiveMin = 25f;
        public const float StrikeDiveMax = 60f;

        /// <summary>Boost (33 m/s) is only switched on this close (m) to the target; the dive itself is at cruise speed.</summary>
        public const float StrikeBoostDistance = 20f;

        /// <summary>Short of the cruise height by this much (m) counts as there.</summary>
        public const float StrikeTakeoffBand = 1.5f;

        /// <summary>Distance (m) to the target from which a contact payload is armed.</summary>
        public const float StrikeArmDistance = 30f;

        /// <summary>Distance (m) to the target at which an airburst payload goes off.</summary>
        public const float StrikeAirburstDistance = 2.5f;

        /// <summary>Seconds after the attack starts before it is given up.</summary>
        public const float StrikeTimeoutSeconds = 90f;

        /// <summary>Distance (m) within which a FlyTo point counts as reached.</summary>
        public const float FlyToArrival = 2f;

        /// <summary>Height (world y) the drone cruises at: <paramref name="height"/> above the higher of launch and target.</summary>
        public static float CruiseAltitude(Vector3 launch, Vector3 target, float height)
        {
            return Mathf.Max(launch.y, target.y) + height;
        }

        /// <summary>Flat distance (m) from the target where the dive starts, from the cruise height.</summary>
        public static float DiveDistance(float height)
        {
            return Mathf.Clamp(height * StrikeDiveFactor, StrikeDiveMin, StrikeDiveMax);
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            var dx = a.x - b.x;
            var dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Flat unit direction from one point to another; forward when they are the same point.</summary>
        public static Vector3 FlatDirection(Vector3 from, Vector3 to)
        {
            var d = new Vector3(to.x - from.x, 0f, to.z - from.z);
            var m = d.magnitude;
            return m > 0.0001f ? d / m : Vector3.forward;
        }

        /// <summary>
        /// The phase after this frame's check: takeoff ends at the cruise height (or turns into the dive when the target
        /// is already within dive distance), cruise ends at the dive distance, the timeout ends the attack.
        /// </summary>
        public static StrikePhase NextPhase(StrikePhase phase, Vector3 launch, Vector3 position, Vector3 target, float elapsed, float height)
        {
            if (phase == StrikePhase.Done)
                return StrikePhase.Done;
            if (elapsed >= StrikeTimeoutSeconds)
                return StrikePhase.Done;

            var dive = DiveDistance(height);
            switch (phase)
            {
                case StrikePhase.None:
                    return StrikePhase.Takeoff;
                case StrikePhase.Takeoff:
                    if (FlatDistance(position, target) <= dive)
                        return StrikePhase.Dive;
                    return position.y >= CruiseAltitude(launch, target, height) - StrikeTakeoffBand ? StrikePhase.Cruise : StrikePhase.Takeoff;
                case StrikePhase.Cruise:
                    return FlatDistance(position, target) <= dive ? StrikePhase.Dive : StrikePhase.Cruise;
                default:
                    return phase;
            }
        }

        /// <summary>The point the drone heads for in a phase: the cruise point at the cruise height, short of the target by the dive distance, or the target itself in the dive.</summary>
        public static Vector3 StrikeGoal(StrikePhase phase, Vector3 launch, Vector3 position, Vector3 target, float height)
        {
            switch (phase)
            {
                case StrikePhase.Cruise:
                    var flat = FlatDirection(launch, target);
                    var dive = DiveDistance(height);
                    return new Vector3(target.x - flat.x * dive, CruiseAltitude(launch, target, height), target.z - flat.z * dive);
                case StrikePhase.Dive:
                    return target;
                default:
                    return position;
            }
        }

        /// <summary>
        /// The unit direction the drone aims along: up at the climb pitch toward the target while taking off (so it
        /// moves toward the target while it climbs), at the cruise point short of the target, or at the target in the dive.
        /// </summary>
        public static Vector3 StrikeAim(StrikePhase phase, Vector3 launch, Vector3 position, Vector3 target, float height)
        {
            if (phase == StrikePhase.Takeoff)
            {
                var flat = FlatDirection(position, target);
                var pitch = StrikeClimbPitchDegrees * Mathf.Deg2Rad;
                return flat * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
            }
            if (phase == StrikePhase.Cruise || phase == StrikePhase.Dive)
                return Direction(position, StrikeGoal(phase, launch, position, target, height));
            return Vector3.forward;
        }

        /// <summary>The flight input the mouse-aim flight model takes in this phase.</summary>
        public static FlightInput StrikeInput(StrikePhase phase, float distanceToTarget)
        {
            switch (phase)
            {
                case StrikePhase.Takeoff:
                    // W and Space both: up at 15.7 m/s (19 at 34 degrees) plus 7, so it is out of the canopy sooner
                    // and still moving toward the target (George, 2026-12-20: caught on trees after launch).
                    return new FlightInput { Forward = 1f, Climb = 1f };
                case StrikePhase.Cruise:
                    return new FlightInput { Forward = 1f };
                case StrikePhase.Dive:
                    return new FlightInput { Forward = 1f, Boost = distanceToTarget <= StrikeBoostDistance };
                default:
                    return default;
            }
        }

        // ---- Getting unstuck (George, 2026-12-20: a strike drone caught on a tree after launch): a drone told to move
        // that gets nowhere climbs out at the model's nose-up limit with Space held too, then carries on. ----

        /// <summary>How often (s) the autopilot compares the drone's position with the last check.</summary>
        public const float StuckSeconds = 0.8f;

        /// <summary>Moving less than this (m) in that time while told to move counts as stuck.</summary>
        public const float StuckDistance = 0.8f;

        /// <summary>How far (m) up the unstick climbs before going back to the order.</summary>
        public const float UnstickClimb = 8f;

        /// <summary>Give up on the unstick climb after this (s).</summary>
        public const float UnstickSeconds = 2.5f;

        /// <summary>The aim pitch for climbing out: the model's nose-up limit.</summary>
        public const float UnstickPitch = FlightAim.PitchMax;

        /// <summary>Held while climbing out of a snag: W and Space, at the nose-up limit.</summary>
        public static FlightInput UnstickInput => new FlightInput { Forward = 1f, Climb = 1f };

        /// <summary>Stuck: it was told to move and got less than <see cref="StuckDistance"/> further since the last check.</summary>
        public static bool Stuck(Vector3 from, Vector3 to, bool wantsToMove, bool powered, bool grounded)
        {
            return wantsToMove && powered && !grounded && (to - from).magnitude < StuckDistance;
        }

        /// <summary>Arming a contact payload: only in the dive, once, within <see cref="StrikeArmDistance"/>.</summary>
        public static bool ShouldArm(bool alreadyArmed, StrikePhase phase, float distanceToTarget)
        {
            return !alreadyArmed && phase == StrikePhase.Dive && distanceToTarget <= StrikeArmDistance;
        }

        /// <summary>Setting off an airburst payload: in the dive, within <see cref="StrikeAirburstDistance"/>.</summary>
        public static bool ShouldDetonateAirburst(StrikePhase phase, float distanceToTarget)
        {
            return phase == StrikePhase.Dive && distanceToTarget <= StrikeAirburstDistance;
        }

        /// <summary>Unit direction from one point to another; forward when they are the same point.</summary>
        public static Vector3 Direction(Vector3 from, Vector3 to)
        {
            var d = to - from;
            var m = d.magnitude;
            return m > 0.0001f ? d / m : Vector3.forward;
        }

        /// <summary>Aim yaw (radians, right as it grows) for a direction: 0 is +z, halfway pi is +x.</summary>
        public static float AimYaw(Vector3 direction)
        {
            return Mathf.Atan2(direction.x, direction.z);
        }

        /// <summary>Aim pitch (radians, up as it grows) for a direction, within the flight model's limits.</summary>
        public static float AimPitch(Vector3 direction)
        {
            var pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f));
            return Mathf.Clamp(pitch, FlightAim.PitchMin, FlightAim.PitchMax);
        }

        /// <summary>How far down (-1) a landing FPV drone should push: faster from high up, easing off near the ground.</summary>
        public static float LandClimb(float heightAboveGround)
        {
            if (heightAboveGround <= 0.2f)
                return 0f;
            return Mathf.Clamp(-heightAboveGround / 4f, -1f, -0.25f);
        }
    }
}
