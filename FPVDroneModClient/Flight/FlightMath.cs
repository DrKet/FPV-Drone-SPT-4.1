using UnityEngine;

namespace FPVDroneModClient.Flight
{
    // Angle and rotation helpers in plain C#. Quaternion.Euler, AngleAxis, LookRotation and Inverse are engine
    // calls that throw outside the game (checked 2026-12-15), and Checks/FlightChecks runs outside it.
    // Unity is left-handed with +Y up and +Z forward: a positive yaw turns right.
    public static class FlightMath
    {
        // Share of a gap closed in dt when easing at rate per second.
        public static float Ease(float rate, float dt)
        {
            return 1f - Mathf.Exp(-rate * dt);
        }

        public static float WrapPi(float radians)
        {
            return Mathf.Repeat(radians + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
        }

        public static float AngleDelta(float from, float to)
        {
            return WrapPi(to - from);
        }

        public static float EaseAngle(float from, float to, float rate, float dt)
        {
            return WrapPi(from + AngleDelta(from, to) * Ease(rate, dt));
        }

        public static Quaternion AxisAngle(Vector3 axis, float radians)
        {
            Vector3 a = axis.normalized;
            float s = Mathf.Sin(radians * 0.5f);
            return new Quaternion(a.x * s, a.y * s, a.z * s, Mathf.Cos(radians * 0.5f));
        }

        public static Quaternion Yaw(float radians)
        {
            return AxisAngle(Vector3.up, radians);
        }

        // Yaw (right +), then pitch (up +), then roll (right side down +). A rotation about +X by a positive
        // angle tips the nose down, and one about +Z lifts the right side, hence the minus signs.
        public static Quaternion YawPitchRoll(float yaw, float pitch, float rollRight)
        {
            return Yaw(yaw) * AxisAngle(Vector3.right, -pitch) * AxisAngle(Vector3.forward, -rollRight);
        }

        // The shortest rotation that turns from onto to.
        public static Quaternion FromTo(Vector3 from, Vector3 to)
        {
            Vector3 f = from.normalized;
            Vector3 t = to.normalized;
            float dot = Mathf.Clamp(Vector3.Dot(f, t), -1f, 1f);
            Vector3 axis = Vector3.Cross(f, t);
            if (axis.sqrMagnitude < 1e-12f)
            {
                if (dot > 0f) return Quaternion.identity;
                Vector3 side = Mathf.Abs(f.x) < 0.9f ? Vector3.right : Vector3.forward;
                return AxisAngle(Vector3.Cross(f, side), Mathf.PI);
            }
            return AxisAngle(axis, Mathf.Acos(dot));
        }
    }
}
