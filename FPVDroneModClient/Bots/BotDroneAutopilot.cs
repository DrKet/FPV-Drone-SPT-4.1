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

        // Going round things and getting unstuck (George, 2026-12-20: it got stuck and would not path round them).
        private FlightInput _input;
        private Vector3 _stuckAt;
        private float _nextStuckCheck;
        private float _unstickUntil;
        private Vector3 _escape;
        private Vector3 _escapeFrom;
        private Vector3 _snagSpot;
        private int _snags;
        private bool _gaveUp;
        private int _side;
        private float _detourSeconds;
        private int _solid; // the layers that stop this drone
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private readonly float[] _distances = new float[16];
        private readonly bool[] _own = new bool[16];
        private Collider _nearest;   // what the last cast stopped on
        private string _avoiding;    // what the drone is getting round, for the flight log
        private float _nextFlightLog;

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
            // A newly taken drone starts clean: a pooled object may still hold the last one's flight.
            _plan = null;
            _asSwing = null;
            _forceSwing = false;
            _phase = AutopilotRules.StrikePhase.None;
            _stage = 0;
            _hasLaunch = false;
            _hasBearing = false;
            _armed = false;
            _input = default;
            _nextStuckCheck = 0f;
            _unstickUntil = 0f;
            _snags = 0;
            _gaveUp = false;
            _side = 0;
            _detourSeconds = 0f;
            _avoiding = null;
            _nextFlightLog = 0f;
            _solid = SolidLayers(drone);
        }

        // What physically stops this drone, from the game's own collision table, plus the world's solid geometry.
        // Not players: the drone is meant to hit them.
        private static int SolidLayers(BaseDroneController drone)
        {
            int world = LayersMaskController.HighPolyWithTerrainNoGrassMask;
            var mask = world;
            foreach (var own in drone.GetComponentsInChildren<Collider>())
            {
                if (own.isTrigger)
                    continue;
                for (var layer = 0; layer < 32; layer++)
                {
                    if (!Physics.GetIgnoreLayerCollision(own.gameObject.layer, layer))
                        mask |= 1 << layer;
                }
            }
            return mask & ~(int)LayersMaskController.PlayerMask;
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
                _detourSeconds = 0f;
                _gaveUp = false;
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

            // Given up: hold where it is until whoever flies it lands it.
            if (_gaveUp)
            {
                fpv.BotHold();
                return;
            }

            // Stuck on a tree or a wall: head for open space for a moment, then carry on with the order.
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
            var diving = _phase == AutopilotRules.StrikePhase.Dive;
            // Diving with nothing but air to the target, it goes straight in (George, 2026-12-21: it swerved off).
            var clearLine = diving && ClearLine(at, _point);
            Fly(fpv, at, _input, yaw, AutopilotRules.AimPitch(aim), diving ? distance : float.MaxValue, diving, clearLine,
                diving ? AttackRules.DiveTurnRate : AttackRules.TurnRate);
            LogFlight(fpv, plan, distance);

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

        // Flies the input along this aim, or round whatever is in the way (Avoidance).
        private void Fly(FPVDroneController fpv, Vector3 at, FlightInput input, float yaw, float pitch, float toGoal,
            bool diving, bool clearLine, float turnRate)
        {
            _input = input;
            var detour = false;
            _avoiding = null;
            if (Avoidance.ShouldAvoid(diving, toGoal, _detourSeconds, clearLine))
            {
                var speed = fpv.RigidBody ? fpv.RigidBody.velocity.magnitude : 0f;
                var look = Avoidance.LookDistance(speed, toGoal, diving);
                var wanted = Avoidance.Heading(input, yaw, pitch);
                var way = Avoidance.Steer(wanted, direction => Clearance(at, direction, look) < look, ref _side);
                if (way != wanted)
                {
                    detour = true;
                    var clear = Clearance(at, wanted, look);
                    _avoiding = _nearest != null
                        ? $"{_nearest.name} ({LayerMask.LayerToName(_nearest.gameObject.layer)}) {clear:F1} m"
                        : null;
                    _input = Avoidance.Detour(input, way, clear, _aimYaw, out yaw, out pitch);
                    turnRate = AttackRules.DiveTurnRate;
                }
            }
            if (detour && diving)
                _detourSeconds += Time.deltaTime;

            // The nose comes round like a pilot's, not in one snap.
            _aimYaw = AttackRules.TurnToward(_aimYaw, yaw, turnRate * Time.deltaTime);
            fpv.BotSteer(_input, _aimYaw, pitch);
        }

        // Nothing solid on the thin line to just short of the target.
        private bool ClearLine(Vector3 at, Vector3 target)
        {
            var to = target - at;
            var reach = to.magnitude - 1.5f;
            if (reach <= 0f)
                return true;
            return First(Physics.RaycastNonAlloc(at, to.normalized, _hits, reach, _solid, QueryTriggerInteraction.Ignore), reach) >= reach;
        }

        // Metres to the first thing that would stop the drone this way, no further than max. A sphere cast does not
        // report what it starts against, so a thin ray goes with it for a surface the drone is already touching.
        private float Clearance(Vector3 at, Vector3 direction, float max)
        {
            _nearest = null;
            if (max <= 0f)
                return max;
            var clear = First(Physics.RaycastNonAlloc(at, direction, _hits, max, _solid, QueryTriggerInteraction.Ignore), max);
            return First(Physics.SphereCastNonAlloc(at, Avoidance.Radius, direction, _hits, clear, _solid,
                QueryTriggerInteraction.Ignore), clear);
        }

        // The nearest of this cast's hits that is not the drone itself: its battery and warhead are colliders too.
        private float First(int count, float max)
        {
            for (var i = 0; i < count; i++)
            {
                var other = _hits[i].collider;
                _distances[i] = _hits[i].distance;
                _own[i] = other.transform.IsChildOf(_drone.transform)
                    || (_drone.RigidBody != null && other.attachedRigidbody == _drone.RigidBody);
            }
            var nearest = Avoidance.FirstSolid(_distances, _own, count, max);
            for (var i = 0; nearest < max && i < count; i++)
            {
                if (!_own[i] && _distances[i] == nearest)
                    _nearest = _hits[i].collider;
            }
            return nearest;
        }

        // Every couple of seconds, so a raid's log shows what a drone was doing.
        private void LogFlight(FPVDroneController fpv, AttackPlan plan, float toTarget)
        {
            if (Time.time < _nextFlightLog)
                return;
            _nextFlightLog = Time.time + 2f;
            var speed = fpv.RigidBody ? fpv.RigidBody.velocity.magnitude : 0f;
            var height = fpv.HeightNow < GroundKnown ? $"{fpv.HeightNow:F0} m up" : "high up";
            Plugin.Logger?.LogInfo($"Drone flight: {plan.Style} {_phase} {_stage}, {toTarget:F0} m to target, {height}, {speed:F0} m/s"
                + (_avoiding != null ? $", going round {_avoiding}" : ""));
        }

        // Feeds the stuck check (every StuckSeconds) and, once stuck, flies for the most open space until it is
        // Avoidance.SameSpot clear or UnstickSeconds pass. Caught too often in one place, it gives up. True while the
        // unstick is in charge of the drone.
        private bool Unstick(FPVDroneController fpv, Vector3 at)
        {
            if (_unstickUntil > Time.time)
            {
                if (Vector3.Distance(at, _escapeFrom) < Avoidance.SameSpot)
                {
                    SteerOut(fpv);
                    return true;
                }
                _unstickUntil = 0f;
            }

            if (Time.time >= _nextStuckCheck)
            {
                var powered = !fpv.MotorCut && !fpv.IsAboutToBeDestroyed;
                if (_nextStuckCheck > 0f && AutopilotRules.Stuck(_stuckAt, at, _input.Moving, powered, fpv.Grounded))
                {
                    _nextStuckCheck = 0f;
                    var where = $"({at.x:F1}, {at.y:F1}, {at.z:F1})";
                    if (Avoidance.StuckAgain(ref _snagSpot, at, ref _snags))
                    {
                        _gaveUp = true;
                        _phase = AutopilotRules.StrikePhase.Done;
                        Plugin.Logger?.LogInfo($"Drone stuck at {where} again: giving it up");
                        fpv.BotHold();
                        return true;
                    }
                    _escape = Avoidance.Escape(direction => Clearance(at, direction, 15f));
                    _escapeFrom = at;
                    _unstickUntil = Time.time + AutopilotRules.UnstickSeconds;
                    Plugin.Logger?.LogInfo($"Drone stuck at {where}: heading {(_escape == Vector3.up ? "up" : "out")} ({_escape.x:F1}, {_escape.y:F1}, {_escape.z:F1}); {Around(at)}");
                    SteerOut(fpv);
                    return true;
                }
                _stuckAt = at;
                _nextStuckCheck = Time.time + AutopilotRules.StuckSeconds;
            }
            return false;
        }

        private void SteerOut(FPVDroneController fpv)
        {
            _input = Avoidance.Detour(default, _escape, Avoidance.CommitDistance, _aimYaw, out var yaw, out var pitch);
            _aimYaw = yaw;
            fpv.BotSteer(_input, yaw, pitch);
        }

        // For reading a raid: the nearest thing around a snag and its layer.
        private string Around(Vector3 at)
        {
            var near = Physics.OverlapSphere(at, 1.5f, _solid, QueryTriggerInteraction.Ignore);
            foreach (var thing in near)
            {
                if (_drone != null && !thing.transform.IsChildOf(_drone.transform))
                    return $"next to {thing.name} ({LayerMask.LayerToName(thing.gameObject.layer)})";
            }
            return "nothing within 1.5 m";
        }

        private void Aim(FPVDroneController fpv, Vector3 at, Vector3 goal, FlightInput input)
        {
            var direction = AutopilotRules.Direction(at, goal);
            Fly(fpv, at, input, AutopilotRules.AimYaw(direction), AutopilotRules.AimPitch(direction), float.MaxValue,
                false, false, AttackRules.TurnRate);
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
