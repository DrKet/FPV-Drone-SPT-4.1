using UnityEngine;

namespace FPVDroneModClient.Flight
{
    // The pilot's view in mouse-aim flight: follows the aim, leans into sideways moves and turns, dips when
    // speeding up, and shakes. Updated once per frame from where CameraPos is.
    public sealed class FlightCamera
    {
        public const float AccelEase = 10f;      // per second, smoothing the measured acceleration
        public const float LeanEase = 8f;        // per second, for lean and dip
        public const float LeanPerAccel = 0.045f; // rad per m/s² of sideways acceleration
        public const float LeanPerTurn = 0.11f;  // rad per rad/s of turning
        public const float LeanMax = 0.6f;       // rad (34 degrees)
        public const float DipPerAccel = 0.013f; // rad per m/s² of forward acceleration
        public const float DipMax = 0.35f;       // rad
        public const float ShakeBase = 0.0055f;  // rad
        public const float ShakeNearGround = 2.2f;
        public const float PitchMin = -1.5f;     // rad (-86 degrees)
        public const float PitchMax = 1.2f;      // rad (69 degrees)

        public float Yaw;
        public float Pitch;
        public float Lean;  // right side down +
        public float Dip;   // view down +
        public float Shake;
        public Vector3 ViewVelocity;
        public Vector3 ViewAcceleration;
        public Quaternion Rotation = Quaternion.identity;

        private Vector3 _lastPosition;
        private bool _started;

        public void Reset(FlightAim aim, Vector3 position)
        {
            Yaw = aim.Yaw;
            Pitch = aim.Pitch;
            Lean = 0f;
            Dip = 0f;
            Shake = 0f;
            ViewVelocity = Vector3.zero;
            ViewAcceleration = Vector3.zero;
            _lastPosition = position;
            _started = true;
            Rotation = FlightMath.YawPitchRoll(Yaw, Pitch, 0f);
        }

        public Quaternion Update(FlightAim aim, Vector3 position, float height, float dt, float time, FlightSettings s)
        {
            if (!_started) Reset(aim, position);
            if (dt <= 0f) return Rotation;

            Vector3 velocity = (position - _lastPosition) / dt;
            _lastPosition = position;
            ViewAcceleration = Vector3.Lerp(ViewAcceleration, (velocity - ViewVelocity) / dt, FlightMath.Ease(AccelEase, dt));
            ViewVelocity = velocity;

            float lastYaw = Yaw;
            Yaw = FlightMath.EaseAngle(Yaw, aim.Yaw, s.CameraFollow, dt);
            Pitch += (aim.Pitch - Pitch) * FlightMath.Ease(s.CameraFollow, dt);
            float yawRate = FlightMath.AngleDelta(lastYaw, Yaw) / dt;

            var flat = new Vector3(Mathf.Sin(Yaw), 0f, Mathf.Cos(Yaw));
            var right = new Vector3(Mathf.Cos(Yaw), 0f, -Mathf.Sin(Yaw));
            float ease = FlightMath.Ease(LeanEase, dt);
            float leanTarget = Mathf.Clamp(
                (Vector3.Dot(ViewAcceleration, right) * LeanPerAccel + yawRate * LeanPerTurn) * s.CameraLean,
                -LeanMax, LeanMax);
            Lean += (leanTarget - Lean) * ease;
            float dipTarget = Mathf.Clamp(Vector3.Dot(ViewAcceleration, flat) * DipPerAccel * s.CameraDip, -DipMax, DipMax);
            Dip += (dipTarget - Dip) * ease;

            float speed = ViewVelocity.magnitude;
            Shake = ShakeBase * s.CameraShake * (0.4f + speed / Mathf.Max(s.BoostSpeed, 1f))
                * (height < FlightModel.WashHeight ? ShakeNearGround : 1f);

            float pitch = Mathf.Clamp(Pitch - Dip + Mathf.Sin(time * 31f) * Shake, PitchMin, PitchMax);
            float roll = Lean + Mathf.Cos(time * 27f) * Shake;
            Rotation = FlightMath.YawPitchRoll(Yaw, pitch, roll);
            return Rotation;
        }
    }
}
