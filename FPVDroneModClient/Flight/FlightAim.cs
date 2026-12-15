using UnityEngine;

namespace FPVDroneModClient.Flight
{
    // Where the pilot aims, in radians. Yaw turns right as it grows; pitch is up as it grows.
    public sealed class FlightAim
    {
        public const float PitchMin = -80f * Mathf.Deg2Rad;
        public const float PitchMax = 34f * Mathf.Deg2Rad;
        public const float StartPitch = -17f * Mathf.Deg2Rad;

        public float Yaw;
        public float Pitch;

        public Vector3 Nose => new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch));
        public Vector3 Flat => new Vector3(Mathf.Sin(Yaw), 0f, Mathf.Cos(Yaw));
        public Vector3 Right => new Vector3(Mathf.Cos(Yaw), 0f, -Mathf.Sin(Yaw));

        // Taking control: keep the drone's heading, aim a little down.
        public void Reset(float heading)
        {
            Yaw = FlightMath.WrapPi(heading);
            Pitch = StartPitch;
        }

        public void Apply(FlightInput input, FlightSettings settings, float dt)
        {
            float perUnit = settings.MouseSensitivity * Mathf.Deg2Rad;
            float invert = settings.InvertMouseY ? -1f : 1f;
            Yaw += input.MouseX * perUnit + input.Turn * settings.KeyTurnSpeed * Mathf.Deg2Rad * dt;
            Pitch += input.MouseY * perUnit * invert + input.Aim * settings.KeyAimSpeed * Mathf.Deg2Rad * dt;
            Yaw = FlightMath.WrapPi(Yaw);
            Pitch = Mathf.Clamp(Pitch, PitchMin, PitchMax);
        }
    }
}
