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
            Attack, // strike drone: takeoff, one of AttackRules' ways in, dive; arm and set off the payload
            Land,   // go down and sit on the ground
            Hover,  // hold where it is
            Circle  // strike drone: round and round a point (somebody indoors)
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
        private AttackPlan _plan;
        private AttackPlan _asSwing;
        private bool _forceSwing;
        private int _stage;
        private static AttackStyle? _lastStyle; // no drone flies the same way in as the one before it
        private bool _armed;
        private float _attackBearing;
        private bool _hasBearing;
        private float _radius = ApproachRules.RadiusMin;
        private float _circleRadius;
        private float _circleHeight;
        private bool _failed;

        // Getting unstuck (George, 2026-12-20: caught on trees after launch).
        private FlightInput _input;
        private Vector3 _stuckAt;
        private float _nextStuckCheck;
        private float _unstickUntil;
        private float _unstickTop;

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
                var from = _drone != null ? _drone.transform.position : transform.position;
                if (!_hasLaunch)
                {
                    _hasLaunch = true;
                    _launch = from;
                    _armed = false;
                }
                _phase = AutopilotRules.StrikePhase.None;
                _stage = 0;
                // Each drone gets its own way in, speed, height and weave (George, 2026-12-20).
                if (_plan == null)
                {
                    var style = AttackRules.PickStyle(UnityEngine.Random.value, _lastStyle);
                    _lastStyle = style;
                    _plan = AttackPlan.Roll(style, () => UnityEngine.Random.value);
                    Plugin.Logger?.LogInfo($"Bot strike drone: {style} attack, speed {_plan.Speed:F2}");
                }
                _radius = ApproachRules.Radius(AutopilotRules.FlatDistance(from, target));
                if (!_hasBearing)
                {
                    _attackBearing = ApproachRules.SideBearing(target, from, UnityEngine.Random.value, UnityEngine.Random.value - 0.5f);
                    _hasBearing = true;
                }
                _startedAt = Time.time;
                StartOrder(Order.Attack);
            }
            _point = target;
        }

        // The final run of the attack comes from this direction (world), give or take the spread. Set before or during
        // an attack.
        public void ComeFrom(Vector3 direction, float spreadDegrees)
        {
            _attackBearing = ApproachRules.AttackBearing(direction, spreadDegrees, UnityEngine.Random.Range(-1f, 1f));
            _hasBearing = true;
            _forceSwing = spreadDegrees < AttackRules.ForceSwingSpread;
        }

        public void Circle(Vector3 centre, float radius, float height)
        {
            StartOrder(Order.Circle);
            _point = centre;
            _circleRadius = radius;
            _circleHeight = height;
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

            // Stuck on a tree or a wall: climb straight out for a moment, then carry on with the order.
            if (Unstick(fpv, at))
                return;

            if (_order == Order.Circle)
            {
                var goal = ApproachRules.CircleGoal(_point, at, _circleRadius, _point.y + _circleHeight);
                Aim(fpv, at, goal, new FlightInput { Forward = AutopilotRules.CircleForward });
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
            var plan = _forceSwing ? _asSwing ?? (_asSwing = _plan.AsSwing()) : _plan;
            var elapsed = Time.time - _startedAt;
            _phase = AttackRules.NextPhase(plan, _phase, ref _stage, _launch, at, _point, elapsed, _attackBearing, _radius);
            if (_phase == AutopilotRules.StrikePhase.Done)
            {
                fpv.BotHold();
                return;
            }

            var distance = Vector3.Distance(at, _point);
            var ground = fpv.HeightNow < GroundKnown ? at.y - fpv.HeightNow : Mathf.Min(_launch.y, _point.y) - 1f;
            var heading = AttackRules.Goal(plan, _phase, _stage, _launch, at, _point, ground, elapsed, _attackBearing, _radius);
            _input = AttackRules.Input(plan, _phase, _stage, at, heading, _point, elapsed);
            var aim = AttackRules.Aim(_phase, at, heading);
            var yaw = AutopilotRules.AimYaw(aim);
            if (plan.Style == AttackStyle.LowRun && _phase == AutopilotRules.StrikePhase.Cruise && _stage == 0 && Blocked(at, yaw))
                yaw += AttackRules.Avoid(ref _input, true, Blocked(at, yaw + AttackRules.AvoidTurn), Blocked(at, yaw - AttackRules.AvoidTurn));
            // The nose comes round like a pilot's, not in one snap.
            var rate = _phase == AutopilotRules.StrikePhase.Dive ? AttackRules.DiveTurnRate : AttackRules.TurnRate;
            _aimYaw = AttackRules.TurnToward(_aimYaw, yaw, rate * Time.deltaTime);
            fpv.BotSteer(_input, _aimYaw, AutopilotRules.AimPitch(aim));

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

        private const float GroundKnown = 60f; // m: further than this below, the controller saw no ground

        // A tree or a wall within AttackRules.LookAhead this way.
        private static bool Blocked(Vector3 at, float yaw)
        {
            var direction = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            return Physics.SphereCast(at, 0.5f, direction, out _, AttackRules.LookAhead,
                LayersMaskController.HighPolyWithTerrainMask, QueryTriggerInteraction.Ignore);
        }

        // Feeds the stuck check (every StuckSeconds) and, once stuck, steers straight up and forward at the nose-up
        // limit with Space held until it has climbed UnstickClimb above where it stuck, or UnstickSeconds pass. True
        // while the unstick is in charge of the drone.
        private bool Unstick(FPVDroneController fpv, Vector3 at)
        {
            if (_unstickUntil > Time.time)
            {
                if (at.y < _unstickTop)
                {
                    fpv.BotSteer(AutopilotRules.UnstickInput, _aimYaw, AutopilotRules.UnstickPitch);
                    return true;
                }
                _unstickUntil = 0f;
            }

            if (Time.time >= _nextStuckCheck)
            {
                var powered = !fpv.MotorCut && !fpv.IsAboutToBeDestroyed;
                if (_nextStuckCheck > 0f && AutopilotRules.Stuck(_stuckAt, at, _input.Moving, powered, fpv.Grounded))
                {
                    _unstickUntil = Time.time + AutopilotRules.UnstickSeconds;
                    _unstickTop = at.y + AutopilotRules.UnstickClimb;
                    Plugin.Logger?.LogInfo($"Drone stuck at ({at.x:F1}, {at.y:F1}, {at.z:F1}): climbing out");
                    fpv.BotSteer(AutopilotRules.UnstickInput, _aimYaw, AutopilotRules.UnstickPitch);
                    return true;
                }
                _stuckAt = at;
                _nextStuckCheck = Time.time + AutopilotRules.StuckSeconds;
            }
            return false;
        }

        private void Aim(FPVDroneController fpv, Vector3 at, Vector3 goal, FlightInput input)
        {
            var direction = AutopilotRules.Direction(at, goal);
            _input = input;
            _aimYaw = AutopilotRules.AimYaw(direction);
            fpv.BotSteer(input, _aimYaw, AutopilotRules.AimPitch(direction));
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
