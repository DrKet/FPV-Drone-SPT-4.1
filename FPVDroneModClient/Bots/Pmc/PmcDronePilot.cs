using Comfort.Common;
using EFT;
using EFT.Ballistics;
using EFT.InventoryLogic;
using FPVDroneModClient.Config;
using FPVDroneModClient.Globals;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FPVDroneModClient.Bots.Pmc
{
    // On every BEAR and USEC bot; it switches itself off when he carries no strike drone (docs/pmc-strike-drones.md).
    // Waiting, getting out of sight, launching, flying and landing. PmcStrikeRules decides, PmcPilotLayer holds him.
    public class PmcDronePilot : MonoBehaviour
    {
        private enum Step { Waiting, Hiding, Dropping, Flying, LostControl, Landing }

        private const string DroneTpl = "690e9265772bfce1d043966d";
        private const float TickSeconds = 0.1f;
        private const float StartSeconds = 5f;     // his gear is on him by then
        private const float DropWait = 3f;
        private const float SpotSeconds = 1f;      // the search casts some fifty rays
        private const float SearchArrive = 12f;    // m, flat: "there"
        private const float WhySeconds = 30f;

        // Everybody with a drone, for the limits on drones in the air.
        private static readonly List<PmcDronePilot> Pilots = new List<PmcDronePilot>();

        private BotOwner _bot;
        private Component _drone;
        private Step _step = Step.Waiting;
        private PmcDroneTask _task;
        private float _stepSince, _taskSince, _nextTick, _nextLaunch, _nextSpot, _nextWhy;
        private int _dronesLeft;
        private bool _started, _ready, _sawSomebody;
        private string _targetId;
        private Vector3 _lastSeenAt;   // their body, where he or the drone last saw it
        private float _lastSeen;
        private float _controlsSince, _atControls;
        private float _lastHit = -999f;
        private readonly List<EnemyInfo> _enemies = new List<EnemyInfo>();
        private readonly List<PmcTarget> _targets = new List<PmcTarget>();

        public bool WantsControl => enabled && (_step == Step.Hiding || _step == Step.Dropping || _step == Step.Flying);
        public bool Hiding => _step == Step.Hiding;
        public Vector3? Spot { get; private set; }
        public Vector3 LookAt => _lastSeenAt;

        private bool InTheAir => _step == Step.Dropping || _step == Step.Flying || _step == Step.LostControl;
        private string Name => _bot.Profile.Nickname;

        /// <summary>This bot's pilot, made when he has none. The game may reuse a body: another bot's pilot doesn't count.</summary>
        public static PmcDronePilot Of(BotOwner bot)
        {
            GameObject body = bot.GetPlayer.gameObject;
            foreach (PmcDronePilot old in body.GetComponents<PmcDronePilot>())
            {
                if (old._bot == bot) return old;
                Destroy(old);
            }

            var pilot = body.AddComponent<PmcDronePilot>();
            pilot._bot = bot;
            pilot._nextTick = Time.time + StartSeconds;
            return pilot;
        }

        /// <summary>The layer is running him.</summary>
        public void AtControls() => _atControls = Time.time;

        /// <summary>He is out of sight and down.</summary>
        public void Ready() => _ready = true;

        /// <summary>The target can see this spot after all.</summary>
        public void AnotherSpot() => Spot = null;

        public bool HiddenHere()
        {
            Player target = Find(_targetId);
            return target == null || (PmcHideSpot.Hidden(Eyes(target), _bot.Position) && PmcHideSpot.OpenSky(_bot.Position));
        }

        private void Update()
        {
            if (Time.time < _nextTick) return;
            _nextTick = Time.time + TickSeconds;

            try
            {
                if (!_started) Begin();
                else Tick();
            }
            catch (Exception ex)
            {
                Plugin.Logger?.LogError($"A PMC's strike drone stopped, he goes on without it: {ex}");
                enabled = false;
                try
                {
                    if (_drone) BotPilot.Land(_drone);
                }
                catch (Exception)
                {
                    // Logged above; nothing more to do.
                }
            }
        }

        // Also when switched off after an error, so a stopped pilot never counts as a drone in the air.
        private void OnDisable() => Pilots.Remove(this);

        private void OnDestroy()
        {
            Player player = _bot != null ? _bot.GetPlayer : null;
            if (_started && player != null) player.BeingHitAction -= OnHit;
        }

        private void OnHit(DamageInfo damage, EBodyPart part, float amount) => _lastHit = Time.time;

        private void Begin()
        {
            if (_bot == null || _bot.IsDead || _bot.GetPlayer == null)
            {
                enabled = false;
                return;
            }

            _dronesLeft = Items(DroneTpl).Count();
            if (_dronesLeft == 0 || !Items(ItemIds.ControllerTemplateId).Any())
            {
                enabled = false;
                return;
            }

            _started = true;
            Pilots.Add(this);
            _bot.GetPlayer.BeingHitAction += OnHit;
            Plugin.Logger?.LogInfo($"PMC drone: {Name} ({_bot.Profile.Info.Side}) carries {_dronesLeft}");
        }

        private void Tick()
        {
            if (_bot.IsDead || _bot.GetPlayer == null)
            {
                // A dive under way finishes on its own.
                if (_drone && !Diving) BotPilot.Land(_drone);
                Log("died");
                enabled = false;
                return;
            }

            ListEnemies();
            if (LetsGo()) return;

            switch (_step)
            {
                case Step.Waiting: Wait(); break;
                case Step.Hiding: Hide(); break;
                case Step.Dropping: Launch(); break;
                case Step.Flying: Fly(); break;

                case Step.LostControl:
                    if (Gone()) break;
                    if (Time.time - _stepSince >= PmcStrikeRules.LostControlSeconds && !Diving)
                    {
                        BotPilot.Land(_drone);
                        Set(Step.Landing);
                    }
                    break;

                case Step.Landing:
                    if (Gone()) break;
                    if (BotPilot.Grounded(_drone) || Time.time - _stepSince >= PmcStrikeRules.LandingGiveUpSeconds) Used("landed");
                    break;
            }
        }

        private void Wait()
        {
            if (Time.time < _nextLaunch) return;

            int pick = PmcStrikeRules.PickTarget(_targets);
            if (pick < 0) return;

            string whyNot = PmcStrikeRules.NotNow(PmcDroneConfig.Use.Value, SinceShot, _bot.Medecine.Using, Wounded, Time.time - _lastHit,
                PmcStrikeRules.TooClose(_targets), Pilots.Any(p => p != this && p.InTheAir && p._bot.BotsGroup == _bot.BotsGroup),
                Pilots.Count(p => p.InTheAir || p.Hiding), PmcDroneConfig.MostAtOnce.Value);
            if (whyNot != null)
            {
                if (Time.time >= _nextWhy)
                {
                    _nextWhy = Time.time + WhySeconds;
                    Log($"has a target but doesn't launch: {whyNot}");
                }
                return;
            }

            Aim(pick);
            _controlsSince = _atControls = Time.time;
            _ready = false;
            Spot = null;
            Set(Step.Hiding);
            Log($"takes cover to launch: saw {Find(_targetId)?.Profile.Nickname} {_targets[pick].SeenAgo:F0} s ago, {_targets[pick].Distance:F0} m away");
        }

        private void Hide()
        {
            Player target = Find(_targetId);
            if (target == null)
            {
                Later("the target is gone");
                return;
            }
            if (_ready)
            {
                Drop();
                return;
            }
            if (Time.time - _stepSince > PmcStrikeRules.HideGiveUpSeconds)
            {
                Later("could not get out of sight in time");
                return;
            }
            if (!Spot.HasValue && Time.time >= _nextSpot)
            {
                _nextSpot = Time.time + SpotSeconds;
                Spot = PmcHideSpot.Find(_bot, Eyes(target));
                if (!Spot.HasValue) Later("has no hidden spot with open sky");
            }
        }

        private void Drop()
        {
            Item item = Items(DroneTpl).FirstOrDefault();
            if (item == null)
            {
                Log("has no drone any more");
                enabled = false;
                return;
            }
            _bot.GetPlayer.InventoryController.ThrowItem(item, true, null);
            Set(Step.Dropping);
        }

        private void Launch()
        {
            _drone = BotPilot.FindDropped(_bot.GetPlayer);
            if (_drone && BotPilot.TakeControl(_drone))
            {
                BotPilot.Refill(_drone);
                _controlsSince = _atControls = Time.time;
                Set(Step.Flying);
                Give(PmcDroneTask.Approach);
                Log($"launches a strike drone at where he saw {Find(_targetId)?.Profile.Nickname}, {Vector3.Distance(_bot.Position, _lastSeenAt):F0} m away");
            }
            else if (Time.time - _stepSince > DropWait)
            {
                Log("dropped his drone but it never came out");
                enabled = false;
            }
        }

        private void Fly()
        {
            if (Gone()) return;

            bool sees = Look(out Player target);
            bool indoors = target != null && target.Environment == EnvironmentType.Indoor;
            float toLast = AutopilotRules.FlatDistance(_drone.transform.position, _lastSeenAt);
            // A search counts from when it got there.
            if (_task == PmcDroneTask.Search && toLast > SearchArrive) _taskSince = Time.time;

            // The autopilot gave up (too long, or stuck too often).
            PmcDroneTask next = BotPilot.State(_drone) == "Attack:Done"
                ? PmcDroneTask.Land
                : PmcStrikeRules.Next(_task, sees, Time.time - _lastSeen, indoors, Diving, toLast,
                    Time.time - _taskSince, Time.time - _stepSince);

            if (next != _task) Give(next);
            else if (_task == PmcDroneTask.Chase || _task == PmcDroneTask.Approach) BotPilot.Attack(_drone, _lastSeenAt);
        }

        // Tells the drone what to do from now on.
        private void Give(PmcDroneTask task)
        {
            _task = task;
            _taskSince = Time.time;
            switch (task)
            {
                case PmcDroneTask.Chase:
                    Player target = Find(_targetId);
                    if (target != null)
                    {
                        Vector3 facing = target.LookDirection;
                        facing.y = 0f;
                        if (facing.sqrMagnitude > 0.01f) BotPilot.ComeFrom(_drone, -facing.normalized, 90f);
                    }
                    BotPilot.Attack(_drone, _lastSeenAt);
                    Log($"'s drone sees {target?.Profile.Nickname} and goes for them");
                    break;
                case PmcDroneTask.Approach:
                    BotPilot.Attack(_drone, _lastSeenAt);
                    break;
                case PmcDroneTask.Search:
                    BotPilot.FlyTo(_drone, _lastSeenAt + Vector3.up * PmcStrikeRules.SearchHeight, 0f);
                    Log("'s drone looks round where they were last seen");
                    break;
                case PmcDroneTask.Circle:
                    BotPilot.Circle(_drone, _lastSeenAt, PmcStrikeRules.CircleRadius, PmcStrikeRules.CircleHeight);
                    Log("'s drone circles: they went indoors");
                    break;
                case PmcDroneTask.Land:
                    BotPilot.Land(_drone);
                    Set(Step.Landing);
                    Log("'s drone lands: nobody to go for");
                    break;
            }
        }

        // Whether the drone (or he) sees somebody. The one it is after first, otherwise the nearest it can see.
        private bool Look(out Player target)
        {
            Vector3 drone = _drone.transform.position;
            target = Find(_targetId);
            bool sees = target != null && (DroneEyes.Sees(drone, target) || (InfoOf(_targetId)?.IsVisible ?? false));

            if (!sees && !Diving)
            {
                Player other = null;
                float nearest = float.MaxValue;
                foreach (EnemyInfo enemy in _enemies)
                {
                    Player player = Find(enemy.ProfileId);
                    if (player == null || player == target || player.Environment == EnvironmentType.Indoor) continue;
                    float distance = Vector3.Distance(drone, player.Position);
                    if (distance >= nearest || !DroneEyes.Sees(drone, player)) continue;
                    other = player;
                    nearest = distance;
                }
                if (other != null)
                {
                    target = other;
                    _targetId = other.ProfileId;
                    sees = true;
                }
            }

            if (sees)
            {
                _lastSeen = Time.time;
                // Indoors it keeps the last place outdoors: that is what it circles.
                if (target.Environment != EnvironmentType.Indoor) _lastSeenAt = Body(target);
            }
            return sees;
        }

        private bool LetsGo()
        {
            if (_step != Step.Hiding && _step != Step.Flying) return false;

            bool shot = _lastHit > _controlsSince || _bot.Memory.UnderFireTime > _controlsSince;
            string why = PmcStrikeRules.LetsGo(shot, PmcStrikeRules.TooClose(_targets),
                _step == Step.Flying ? Time.time - _atControls : 0f);
            if (why == null) return false;

            if (_step == Step.Hiding)
            {
                Later(why);
                return true;
            }
            // A dive under way finishes on its own.
            if (_drone && !Diving) BotPilot.Hover(_drone);
            Set(Step.LostControl);
            Log($"lets go of the controls: {why}");
            return true;
        }

        private void ListEnemies()
        {
            _enemies.Clear();
            _targets.Clear();
            foreach (KeyValuePair<IPlayer, EnemyInfo> pair in _bot.EnemiesController.EnemyInfos)
            {
                EnemyInfo info = pair.Value;
                Player player = info != null ? Find(info.ProfileId) : null;
                if (player == null) continue;

                bool saw = info.HaveSeenPersonal && info.PersonalLastSeenTime > 0f;
                if (saw && !_sawSomebody)
                {
                    _sawSomebody = true;
                    Log($"sees his first enemy, {player.Profile.Nickname}, {Vector3.Distance(_bot.Position, player.Position):F0} m away");
                }
                _enemies.Add(info);
                _targets.Add(new PmcTarget
                {
                    SeenAgo = saw ? Time.time - info.PersonalLastSeenTime : float.MaxValue,
                    Distance = Vector3.Distance(_bot.Position, player.Position),
                    Indoors = player.Environment == EnvironmentType.Indoor,
                    InSight = info.IsVisible
                });
            }
        }

        private void Aim(int pick)
        {
            EnemyInfo info = _enemies[pick];
            _targetId = info.ProfileId;
            _lastSeenAt = info.PersonalLastPos + Vector3.up;
            _lastSeen = info.PersonalLastSeenTime;
        }

        // True when the drone is no longer his to fly: gone, or shot down.
        private bool Gone()
        {
            if (!_drone)
            {
                Used("is gone");
                return true;
            }
            if (!BotPilot.Dud(_drone)) return false;
            Used("was shot down or jammed");
            return true;
        }

        private void Used(string how)
        {
            _drone = null;
            _dronesLeft--;
            Log($"'s drone {how}, {_dronesLeft} left");
            if (_dronesLeft <= 0)
            {
                enabled = false;
                return;
            }
            _nextLaunch = Time.time + PmcStrikeRules.NextDroneSeconds;
            Set(Step.Waiting);
        }

        private void Later(string why)
        {
            _nextLaunch = Time.time + PmcStrikeRules.RetrySeconds;
            Set(Step.Waiting);
            Log($"doesn't launch: {why}");
        }

        private void Set(Step step)
        {
            _step = step;
            _stepSince = Time.time;
        }

        private void Log(string what) =>
            Plugin.Logger?.LogInfo(what.StartsWith("'") ? $"PMC drone: {Name}{what}" : $"PMC drone: {Name} {what}");

        private bool Diving => _drone && BotPilot.State(_drone) == "Attack:Dive";

        private float SinceShot => Time.time - Mathf.Max(_lastHit, _bot.Memory.UnderFireTime);

        private bool Wounded
        {
            get
            {
                var aid = _bot.Medecine.FirstAid;
                var surgery = _bot.Medecine.SurgicalKit;
                return (aid.HaveSmth2Use && (aid.IsBleeding || aid.Have2Do)) || (surgery.HaveSmth2Use && surgery.HaveWork);
            }
        }

        private EnemyInfo InfoOf(string id) => _enemies.FirstOrDefault(enemy => enemy.ProfileId == id);

        private static Player Find(string id) => id == null ? null : Singleton<GameWorld>.Instance.GetAlivePlayerByProfileID(id);

        private static Vector3 Eyes(Player player) => player.MainParts[BodyPartType.head].Position;

        private static Vector3 Body(Player player) => player.MainParts[BodyPartType.body].Position;

        private IEnumerable<Item> Items(string tpl) =>
            _bot.GetPlayer.Inventory.GetPlayerItems(EPlayerItems.All).Where(item => item.StringTemplateId == tpl);
    }
}
