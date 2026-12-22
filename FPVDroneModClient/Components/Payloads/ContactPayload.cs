using System;
using EFT;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Components.Drone;
using UnityEngine;
using Comfort.Common;
using EFT.Ballistics;
using EFT.Vehicle;
using FPVDroneModClient.Helpers;
using UnityEngine.UIElements;

namespace FPVDroneModClient.Components.Payloads
{
    public class ContactPayload : BasePayloadController
    {
        // Players and bots: the drone used to fly through them and go off only on the ground behind (George,
        // 2026-12-15). Its trigger only hears about a body at a physics step where the two overlap, and the body's own
        // search for triggers runs every other frame at best; at 20 to 40 m/s the drone covers a body's width in one or
        // two steps. So each step the payload checks the whole stretch it covered (docs/contact-payload.md).
        private static readonly RaycastHit[] PathHits = new RaycastHit[16];
        private static readonly Collider[] HereHits = new Collider[16];
        private Vector3 _lastPosition;
        private bool _havePosition;
        private Vector3 _lastVelocity;
        private bool _haveVelocity;
        private bool _reported;
        private bool _wentOff;
        private bool _broken;

        private void OnEnable()
        {
            _havePosition = false;
            _haveVelocity = false;
            _reported = false;
            _wentOff = false;
        }

        private void FixedUpdate()
        {
            if (_broken)
                return;

            try
            {
                Vector3 position = transform.position;
                float jolt = Jolt();
                if (!IsArmed || _wentOff)
                {
                    _lastPosition = position;
                    _havePosition = true;
                    return;
                }

                if (!_reported)
                {
                    _reported = true;
                    ReportTrigger();
                }

                // George, 2026-12-22: a bot's drone that misses used to bounce off the ground on its frame, the small
                // trigger underneath never touching, and fly back at him. Armed, it goes off on whatever it runs into.
                if (jolt >= ContactRule.ImpactChange)
                {
                    _wentOff = true;
                    Plugin.Logger?.LogInfo($"Contact payload went off on impact: {jolt:F0} m/s jolt");
                    Detonate();
                    return;
                }

                Player touched = _havePosition ? FindPlayer(_lastPosition, position) : null;
                _lastPosition = position;
                _havePosition = true;
                if (touched == null)
                    return;

                _wentOff = true;
                Plugin.Logger?.LogInfo($"Contact payload went off touching {touched.Profile?.Nickname}");
                Detonate();
            }
            catch (Exception ex)
            {
                // The trigger still works as before; only this check stops.
                _broken = true;
                Plugin.Logger?.LogError($"Contact payload: checking for bodies on its path failed, left to its trigger. {ex}");
            }
        }

        // How hard the drone was knocked since the last physics step, for a bot's drone only (the player's own goes
        // off as before). 0 when there is nothing to compare.
        private float Jolt()
        {
            var fpv = DroneController as FPVDroneController;
            if (fpv == null || !fpv.IsBotPiloted || !fpv.RigidBody)
            {
                _haveVelocity = false;
                return 0f;
            }

            Vector3 velocity = fpv.RigidBody.velocity;
            float jolt = _haveVelocity && ContactRule.Impact(_lastVelocity, velocity) ? (velocity - _lastVelocity).magnitude : 0f;
            _lastVelocity = velocity;
            _haveVelocity = true;
            return jolt;
        }

        private Player FindPlayer(Vector3 from, Vector3 to)
        {
            int mask = LayersMaskController.PlayerMask | LayersMaskController.HitColliderMask;
            if (ContactRule.Stretch(from, to, out Vector3 direction, out float distance))
            {
                // Bodies the sphere starts inside come back too, at distance 0.
                int count = Physics.SphereCastNonAlloc(from, ContactRule.Radius, direction, PathHits, distance, mask, QueryTriggerInteraction.Collide);
                for (int i = 0; i < count; i++)
                {
                    Player player = PlayerOf(PathHits[i].collider);
                    if (player != null)
                        return player;
                }
                return null;
            }

            int here = Physics.OverlapSphereNonAlloc(to, ContactRule.Radius, HereHits, mask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < here; i++)
            {
                Player player = PlayerOf(HereHits[i]);
                if (player != null)
                    return player;
            }
            return null;
        }

        // The player a body collider belongs to, if it counts: alive and not this drone's pilot.
        private Player PlayerOf(Collider collider)
        {
            if (!collider)
                return null;

            BodyPartCollider bodyPart = collider.GetComponent<BodyPartCollider>();
            Player player = bodyPart != null
                ? bodyPart.Player as Player
                : Singleton<GameWorld>.Instance?.GetPlayerByCollider(collider);
            if (player == null)
                return null;

            // The pilot is the drone's owner; if that isn't known, the player at this computer, so a drone armed at
            // his feet doesn't go off on him.
            bool alive = player.HealthController != null && player.HealthController.IsAlive;
            string pilot = Owner?.ProfileId ?? Singleton<GameWorld>.Instance?.MainPlayer?.ProfileId;
            return ContactRule.Counts(alive, player.ProfileId, pilot) ? player : null;
        }

        // Once per arming, for reading a raid: what the trigger is, and whether either of the game's two ways of
        // telling it about a body can work for it.
        private void ReportTrigger()
        {
            Collider trigger = Detonator ? Detonator.GetComponent<Collider>() : null;
            if (!trigger)
            {
                Plugin.Logger?.LogInfo("Contact payload armed: it has no trigger collider");
                return;
            }

            int layer = trigger.gameObject.layer;
            bool searched = ((int)EFTHardSettings.Instance.TriggersCastLayerMask & (1 << layer)) != 0;
            bool paired = !Physics.GetIgnoreLayerCollision(layer, LayersMaskController.PlayerLayer);
            Plugin.Logger?.LogInfo($"Contact payload armed: trigger {trigger.GetType().Name} {trigger.bounds.size} on layer {LayerMask.LayerToName(layer)}; bodies search that layer: {searched}; physics pairs it with bodies: {paired}");
        }

        public override void OnTriggerEnter(Collider collider)
        {
            int layerMask = 1 << collider.gameObject.layer;
            bool hitSomethingOrWater = (layerMask & LayersMaskController.TripwireCheckLayerMask) != 0 || (layerMask & LayersMaskController.WaterLayer) != 0;
        
            if (IsArmed && hitSomethingOrWater && !_wentOff)
            {
                _wentOff = true;
                DebugLogger.LogInfo(collider.gameObject.name);
                Plugin.Logger?.LogInfo($"Contact payload went off on its trigger: {collider.gameObject.name} on layer {LayerMask.LayerToName(collider.gameObject.layer)}");

                if (IsAntiTank)
                {
                    BTRView btr = collider.GetComponentInParent<BTRView>();
                    var gameWorld = Singleton<GameWorld>.Instance;
                    var mapId = gameWorld.LocationId;

                    if (btr)
                    {
                        DebugLogger.LogInfo("hit btr :)");
                        btr.gameObject.SetActive(false);
                        btr.enabled = false;
                        InstanceHelper.CreateTankCorpse(btr.transform.position, btr.transform.eulerAngles, true);
                        RouteHelper.UpdateTankDeathState(true, mapId, btr.transform.position, btr.transform.eulerAngles);
                        
                        var driver = BtrController.Instance.BotShooterBtr;
                        var playerBridge = gameWorld.GetAlivePlayerBridgeByProfileID(Owner.ProfileId);
                        var player = gameWorld.GetAlivePlayerByProfileID(Owner.ProfileId);
                        var damageInfo = new DamageInfo
                        {
                            Damage = 10000f,
                            BodyPartColliderType = EBodyPartColliderType.HeadCommon,
                            DamageType = EDamageType.Explosion,
                            Player = playerBridge,
                            Weapon = DroneController.Item
                        };
                        
                        driver.GetPlayer.ApplyDamageInfo(damageInfo, EBodyPart.Head, EBodyPartColliderType.HeadCommon, 0f);
                        driver.GetPlayer.OnBeenKilledByAggressor(player, damageInfo, EBodyPart.Head, EDamageType.Explosion);
                        driver.Dispose();
                        Destroy(driver.gameObject);
                    }
                    else
                    {
                        DebugLogger.LogInfo("not hit btr :(");
                    }
                }
                
                Detonate();
            }
        }

        public override void OnTriggerExit(Collider collider)
        {
            
        }
    }
}

