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

        // ---- Strike drone (FPV): the bot flies it with the mouse-aim flight model, in three phases ----

        public enum StrikePhase
        {
            None,    // an attack was ordered but the first step hasn't run
            Takeoff, // straight up to the cruise height
            Cruise,  // toward the point above the target
            Dive,    // nose on the target, boost on, payload armed on the way in
            Done     // timed out: the autopilot holds where it is
        }

        /// <summary>How high (m) above the launch point or the target, whichever is higher, the drone cruises.</summary>
        public const float StrikeCruiseHeight = 30f;

        /// <summary>Short of the cruise height by this much (m) counts as there.</summary>
        public const float StrikeTakeoffBand = 1.5f;

        /// <summary>Horizontal distance (m) to the target where the dive starts.</summary>
        public const float StrikeDiveDistance = 20f;

        /// <summary>Distance (m) to the target from which a contact payload is armed.</summary>
        public const float StrikeArmDistance = 30f;

        /// <summary>Distance (m) to the target at which an airburst payload goes off.</summary>
        public const float StrikeAirburstDistance = 2.5f;

        /// <summary>Seconds after the attack starts before it is given up.</summary>
        public const float StrikeTimeoutSeconds = 90f;

        /// <summary>Distance (m) within which a FlyTo point counts as reached.</summary>
        public const float FlyToArrival = 2f;

        public static float CruiseAltitude(Vector3 launch, Vector3 target)
        {
            return Mathf.Max(launch.y, target.y) + StrikeCruiseHeight;
        }

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            var dx = a.x - b.x;
            var dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>The phase after this frame's check: takeoff ends at the cruise height, cruise ends at the dive distance, and the timeout ends the attack.</summary>
        public static StrikePhase NextPhase(StrikePhase phase, Vector3 launch, Vector3 position, Vector3 target, float elapsed)
        {
            if (phase == StrikePhase.Done)
                return StrikePhase.Done;
            if (elapsed >= StrikeTimeoutSeconds)
                return StrikePhase.Done;

            switch (phase)
            {
                case StrikePhase.None:
                    return StrikePhase.Takeoff;
                case StrikePhase.Takeoff:
                    return position.y >= CruiseAltitude(launch, target) - StrikeTakeoffBand ? StrikePhase.Cruise : StrikePhase.Takeoff;
                case StrikePhase.Cruise:
                    return FlatDistance(position, target) <= StrikeDiveDistance ? StrikePhase.Dive : StrikePhase.Cruise;
                default:
                    return phase;
            }
        }

        /// <summary>Where the drone heads in this phase: straight above the launch point, the point above the target, or the target itself.</summary>
        public static Vector3 StrikeGoal(StrikePhase phase, Vector3 launch, Vector3 position, Vector3 target)
        {
            switch (phase)
            {
                case StrikePhase.Takeoff:
                    return new Vector3(launch.x, CruiseAltitude(launch, target), launch.z);
                case StrikePhase.Cruise:
                    return new Vector3(target.x, CruiseAltitude(launch, target), target.z);
                case StrikePhase.Dive:
                    return target;
                default:
                    return position;
            }
        }

        /// <summary>The flight input the mouse-aim flight model takes in this phase.</summary>
        public static FlightInput StrikeInput(StrikePhase phase)
        {
            switch (phase)
            {
                case StrikePhase.Takeoff:
                    return new FlightInput { Climb = 1f };
                case StrikePhase.Cruise:
                    return new FlightInput { Forward = 1f };
                case StrikePhase.Dive:
                    return new FlightInput { Forward = 1f, Boost = true };
                default:
                    return default;
            }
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
