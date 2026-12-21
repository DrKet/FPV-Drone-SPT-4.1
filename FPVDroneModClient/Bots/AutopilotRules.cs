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
        // The way in is one of AttackRules' four (George, 2026-12-20: not the same straight line every time), with a
        // boost in the last metres of the dive.

        public enum StrikePhase
        {
            None,    // an attack was ordered but the first step hasn't run
            Takeoff, // climbs out toward the target at StrikeClimbPitchDegrees
            Cruise,  // on the way in, as the attack's style flies it
            Dive,    // nose on the target, payload armed on the way in
            Done     // timed out: the autopilot holds where it is
        }

        /// <summary>Cruise height (m) above the higher of launch and target: picked at random per attack between these.</summary>
        public const float StrikeCruiseMin = 15f;
        public const float StrikeCruiseMax = 30f;

        /// <summary>Nose up (degrees) while climbing out: with W held it moves toward the target while it climbs. The
        /// model's nose-up limit (34), as steep as it goes (George, 2026-12-20: caught on trees after launch).</summary>
        public const float StrikeClimbPitchDegrees = 34f;

        /// <summary>A target this close (flat, m) to a drone still climbing is dived at at once.</summary>
        public const float StrikeCloseDive = 15f;

        /// <summary>Share of the model's speed with W while climbing out, and of its Space climb.</summary>
        public const float StrikeTakeoffForward = 0.5f;
        public const float StrikeTakeoffClimb = 0.6f;

        /// <summary>Share of cruise speed while circling a building.</summary>
        public const float CircleForward = 0.45f;

        /// <summary>Boost in the dive from this far (m) out.</summary>
        public const float StrikeBoostDistance = 25f;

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
