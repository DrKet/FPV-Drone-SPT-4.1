using System;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Components.Drone;
using FPVDroneModClient.Components.Payloads;
using FPVDroneModClient.Flight;
using UnityEngine;

namespace FPVDroneModClient.Bots
{
    // The bot drone AI (docs/bot-drone-ai.md): flies a drone a bot took control of, for both drone types. Orders come
    // from BotPilot (FlyTo, Attack, Land, Hover); BotPilot.TakeControl adds this. It only writes the same inputs a pilot
    // would (the recon drone's sticks, or the FPV drone's mouse-aim input and aim): the drone itself flies, drains its
    // battery, makes its sound and takes damage as always. A problem logs once and stops the autopilot, never the drone.
    public class BotDroneAutopilot : MonoBehaviour
    {
        private enum Order
        {
            None,   // no order: BotPilot.Steer writes the sticks directly (the Senezh recon drone does this)
            FlyTo,  // go to a point and hold there
            Attack, // strike drone: takeoff, cruise, dive at the target; arm and set off the payload
            Land,   // go down and sit on the ground
            Hover   // hold where it is
        }

        private BaseDroneController _drone;
        private Order _order = Order.None;
        private Vector3 _point;
        private float _turn;
        private float _aimYaw;
        private Vector3 _launch;
        private bool _hasLaunch;
        private float _startedAt;
        private AutopilotRules.StrikePhase _phase = AutopilotRules.StrikePhase.None;
        private float _cruiseHeight = (AutopilotRules.StrikeCruiseMin + AutopilotRules.StrikeCruiseMax) * 0.5f;
        private bool _armed;
        private bool _failed;

        /// <summary>For reading a raid: the order and, for an attack, its phase ("Attack:Dive").</summary>
        public string StateName
        {
            get
            {
                if (_order == Order.Attack)
                    return "Attack:" + _phase;
                return _order.ToString();
            }
        }

        /// <summary>Attached by BotPilot.TakeControl to the drone controller it took.</summary>
        public void Bind(BaseDroneController drone)
        {
            _drone = drone;
            _order = Order.None;
            _failed = false;
        }

        public void FlyTo(Vector3 point, float turn)
        {
            StartOrder(Order.FlyTo);
            _point = point;
            _turn = turn;
        }

        public void Attack(Vector3 target)
        {
            if (_order != Order.Attack)
            {
                if (!_hasLaunch)
                {
                    _hasLaunch = true;
                    _launch = _drone != null ? _drone.transform.position : transform.position;
                    _armed = false;
                }
                if (_phase == AutopilotRules.StrikePhase.Done || _phase == AutopilotRules.StrikePhase.None)
                {
                    _phase = AutopilotRules.StrikePhase.None;
                    // Cruise height varies from launch to launch (George, 2026-12-19).
                    _cruiseHeight = UnityEngine.Random.Range(AutopilotRules.StrikeCruiseMin, AutopilotRules.StrikeCruiseMax);
                }
                _startedAt = Time.time;
                StartOrder(Order.Attack);
            }
            _point = target;
        }

        public void Land()
        {
            StartOrder(Order.Land);
        }

        public void Hover()
        {
            StartOrder(Order.Hover);
        }

        /// <summary>Back to no order: BotPilot.Steer can drive the sticks again.</summary>
        public void Release()
        {
            _order = Order.None;
            ZeroSticks();
        }

        private void StartOrder(Order order)
        {
            if (_order == Order.None && _drone != null)
            {
                var forward = _drone.transform.forward;
                _aimYaw = Mathf.Atan2(forward.x, forward.z);
            }
            _order = order;
        }

        private void Update()
        {
            if (_order == Order.None || _drone == null || _failed)
                return;
            if (_drone.IsAboutToBeDestroyed)
                return;
            // Shot down (George, 2026-12-20): the payload is a dud and the motors are cut; the drone falls on its own.
            if (_drone is FPVDroneController down && down.MotorCut)
                return;

            try
            {
                if (_drone is ReconDroneController recon)
                    StepRecon(recon);
                else if (_drone is FPVDroneController fpv)
                    StepFpv(fpv);
            }
            catch (Exception ex)
            {
                _failed = true;
                _order = Order.None;
                Plugin.Logger?.LogError($"Bot drone autopilot stopped; the drone keeps its last input. {ex}");
            }
        }

        // ---- Recon drone: the sticks the player's keys would give ----

        private void StepRecon(ReconDroneController recon)
        {
            var input = recon.DroneInput;
            if (!input)
                return;

            if (_order == Order.Land)
            {
                input.PitchInput = 0f;
                input.RollInput = 0f;
                input.YawInput = 0f;
                input.AltitudeInput = recon.Grounded ? 0f : -1f;
                return;
            }
            if (_order == Order.Hover)
            {
                ZeroSticks();
                input.AltitudeInput = 0f;
                return;
            }

            var at = recon.transform.position;
            var velocity = recon.RigidBody ? recon.RigidBody.velocity : Vector3.zero;
            var stick = AutopilotRules.ReconStick(_point - at, velocity, recon.transform.eulerAngles.y);
            input.PitchInput = stick.y;
            input.RollInput = stick.x;
            input.YawInput = _order == Order.FlyTo ? _turn : 0f;
            input.AltitudeInput = AutopilotRules.ReconClimb(_point.y - at.y, velocity.y);
        }

        // ---- Strike drone (FPV): the mouse-aim flight model, steered by the rules ----

        private void StepFpv(FPVDroneController fpv)
        {
            if (!fpv.IsBotPiloted)
                return;

            var at = fpv.transform.position;

            if (_order == Order.Hover)
            {
                fpv.BotHold();
                return;
            }

            if (_order == Order.Land)
            {
                fpv.BotSteer(new FlightInput { Climb = AutopilotRules.LandClimb(fpv.HeightNow) }, _aimYaw, 0f);
                return;
            }

            if (_order == Order.FlyTo)
            {
                var toPoint = _point - at;
                if (toPoint.magnitude <= AutopilotRules.FlyToArrival)
                {
                    fpv.BotHold();
                    return;
                }
                Aim(fpv, at, _point, new FlightInput { Forward = 1f });
                return;
            }

            // Attack.
            var elapsed = Time.time - _startedAt;
            _phase = AutopilotRules.NextPhase(_phase, _launch, at, _point, elapsed, _cruiseHeight);
            if (_phase == AutopilotRules.StrikePhase.Done)
            {
                fpv.BotHold();
                return;
            }

            var distance = Vector3.Distance(at, _point);
            var aim = AutopilotRules.StrikeAim(_phase, _launch, at, _point, _cruiseHeight);
            fpv.BotSteer(AutopilotRules.StrikeInput(_phase, distance), AutopilotRules.AimYaw(aim), AutopilotRules.AimPitch(aim));

            if (fpv.Armable is TriggerPayload airburst)
            {
                if (AutopilotRules.ShouldDetonateAirburst(_phase, distance))
                    airburst.ToggleArmed();
                return;
            }

            if (fpv.Armable is BasePayloadController payload && !payload.IsDud
                && AutopilotRules.ShouldArm(_armed, _phase, distance))
            {
                payload.ToggleArmed();
                _armed = payload.IsArmed;
            }
        }

        private static void Aim(FPVDroneController fpv, Vector3 at, Vector3 goal, FlightInput input)
        {
            var direction = AutopilotRules.Direction(at, goal);
            fpv.BotSteer(input, AutopilotRules.AimYaw(direction), AutopilotRules.AimPitch(direction));
        }

        private void ZeroSticks()
        {
            if (!(_drone is ReconDroneController recon) || !recon.DroneInput)
                return;
            recon.DroneInput.PitchInput = 0f;
            recon.DroneInput.RollInput = 0f;
            recon.DroneInput.YawInput = 0f;
            recon.DroneInput.AltitudeInput = 0f;
        }
    }
}
