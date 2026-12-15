using UnityEngine;

namespace FPVDroneModClient.Flight
{
    // Mouse-aim flight, one physics step at a time (docs/mouse-aim-flight.md, "How it works").
    public static class FlightModel
    {
        public const float WashHeight = 2.5f; // below this the wind and the camera shake are stronger
        public const float WashFactor = 2.5f;

        // The speed the pilot is asking for.
        public static Vector3 WantedVelocity(FlightInput input, FlightAim aim, Vector3 velocity, bool grounded, Vector3 wind, FlightSettings s)
        {
            Vector3 v = Vector3.zero;
            if (input.Forward > 0f)
            {
                v += aim.Nose * (input.Forward * (input.Boost ? s.BoostSpeed : s.CruiseSpeed));
            }
            else if (input.Forward < 0f)
            {
                v += aim.Flat * (input.Forward * s.ReverseSpeed);
            }
            v += aim.Right * (input.Side * s.StrafeSpeed);
            v.y += input.Climb * s.ClimbSpeed;
            if (input.Forward == 0f && input.Side == 0f)
            {
                v += new Vector3(velocity.x, 0f, velocity.z) * s.Coast;
            }
            v += wind;
            if (grounded && v.y < 0f)
            {
                v.y = 0f;
            }
            return v;
        }

        // A slow wobble of sines; phase is random per flight.
        public static Vector3 Wind(float time, Vector3 phase, float height, FlightSettings s)
        {
            if (s.Wind <= 0f) return Vector3.zero;
            var w = new Vector3(
                Mathf.Sin(time * 1.3f + phase.x) + 0.5f * Mathf.Sin(time * 2.9f + phase.y),
                0.4f * Mathf.Sin(time * 1.7f + phase.z),
                Mathf.Sin(time * 1.1f + phase.y) + 0.5f * Mathf.Sin(time * 3.3f + phase.x));
            return w * (s.Wind * (height < WashHeight ? WashFactor : 1f));
        }

        // The net acceleration for this step: toward the wanted speed, at most MaxAcceleration, and never faster
        // than BoostSpeed (or than the current speed, if something knocked it past that).
        public static Vector3 Acceleration(Vector3 wanted, Vector3 velocity, float dt, FlightSettings s)
        {
            Vector3 a = (wanted - velocity) / Mathf.Max(s.Response, 0.01f);
            a = Vector3.ClampMagnitude(a, s.MaxAcceleration);
            if (dt <= 0f) return a;
            float cap = Mathf.Max(s.BoostSpeed, velocity.magnitude);
            Vector3 next = Vector3.ClampMagnitude(velocity + a * dt, cap);
            return (next - velocity) / dt;
        }

        // Where the drone's top points: along the thrust (acceleration minus gravity), at most maxTilt from vertical.
        public static Vector3 BodyUp(Vector3 acceleration, Vector3 gravity, float maxTiltDegrees)
        {
            Vector3 thrust = acceleration - gravity;
            var level = new Vector3(thrust.x, 0f, thrust.z);
            if (level.sqrMagnitude < 1e-8f) return Vector3.up;
            float tilt = Mathf.Min(Mathf.Atan2(level.magnitude, thrust.y), maxTiltDegrees * Mathf.Deg2Rad);
            return Vector3.up * Mathf.Cos(tilt) + level.normalized * Mathf.Sin(tilt);
        }

        public static Quaternion BodyRotation(float heading, Vector3 acceleration, Vector3 gravity, float maxTiltDegrees)
        {
            return FlightMath.FromTo(Vector3.up, BodyUp(acceleration, gravity, maxTiltDegrees)) * FlightMath.Yaw(heading);
        }

        // How hard the motors work, 0 to 1. Drives the propellers, the motor sound and the battery drain.
        public static float Thrust(Vector3 acceleration, Vector3 gravity, float thrustForce)
        {
            if (thrustForce <= 0f) return 0f;
            return Mathf.Clamp01((acceleration - gravity).magnitude / thrustForce);
        }
    }
}
