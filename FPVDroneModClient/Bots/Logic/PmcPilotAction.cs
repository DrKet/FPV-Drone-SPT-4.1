using DrakiaXYZ.BigBrain.Brains;
using EFT;
using FPVDroneModClient.Bots.Pmc;
using System;
using UnityEngine;

namespace FPVDroneModClient.Bots.Logic
{
    // A PMC with a strike drone: to the spot out of sight, down, and still while it flies. From Senezh's OperatorAction.
    public class PmcPilotAction : CustomLogic
    {
        private const float Arrive = 1.2f;
        private const float SprintBeyond = 4f;
        private const float LayRetrySeconds = 1f;
        private const float GoRepeatSeconds = 1f;

        private readonly PmcDronePilot _pilot;
        private Vector3? _going;
        private float _downSince, _nextLay, _nextGo;

        public PmcPilotAction(BotOwner botOwner) : base(botOwner)
        {
            _pilot = PmcDronePilot.Of(botOwner);
        }

        public override void Start()
        {
            Try(() =>
            {
                _going = null;
                _downSince = 0f;
                SainHandOff.Release(BotOwner);
                BotOwner.AimingManager.CurrentAiming.LoseTarget();
                BotOwner.GetPlayer.MovementContext.SetPatrol(false);
            });
        }

        public override void Stop()
        {
            Try(() =>
            {
                BotOwner.Mover.Sprint(false);
                if (BotOwner.BotLay.IsLay) BotOwner.BotLay.IsLay = false;
                BotOwner.SetPose(1f);
            });
        }

        public override void Update(CustomLayer.ActionData data)
        {
            Try(Hold);
        }

        private void Hold()
        {
            _pilot.AtControls();
            BotOwner.ShootData.EndShoot();

            if (_pilot.Hiding)
            {
                if (!_pilot.Spot.HasValue) return; // being picked
                if (Vector3.Distance(BotOwner.Position, _pilot.Spot.Value) > Arrive)
                {
                    GoTo(_pilot.Spot.Value);
                    return;
                }
            }

            if (_going != null)
            {
                _going = null;
                BotOwner.Mover.Sprint(false);
                BotOwner.Mover.Stop();
            }
            SainHandOff.Release(BotOwner);
            // SAIN walks with Player.Move, which stays on the body after its layers stop.
            BotOwner.GetPlayer.Move(Vector2.zero);
            bool down = LieDown();
            BotOwner.Steering.LookToPoint(_pilot.LookAt);

            if (!_pilot.Hiding) return;
            if (!_pilot.HiddenHere())
            {
                _downSince = 0f;
                _pilot.AnotherSpot();
                return;
            }
            if (!down) return;
            if (_downSince <= 0f) _downSince = Time.time;
            else if (Time.time - _downSince >= PmcStrikeRules.SettleSeconds) _pilot.Ready();
        }

        private void GoTo(Vector3 spot)
        {
            _downSince = 0f;
            if (BotOwner.BotLay.IsLay) BotOwner.BotLay.IsLay = false;
            BotOwner.SetPose(1f);
            SainHandOff.Release(BotOwner);
            if (_going != spot || Time.time >= _nextGo)
            {
                _going = spot;
                _nextGo = Time.time + GoRepeatSeconds;
                BotOwner.Mover.GoToPoint(spot, false, Arrive * 0.5f);
            }
            BotOwner.Mover.Sprint(Vector3.Distance(BotOwner.Position, spot) > SprintBeyond);
            BotOwner.Steering.LookToMovingDirection();
        }

        // BotLay.TryLay() refuses without an enemy, so it is set directly. True once he is down, or crouched where he can't.
        private bool LieDown()
        {
            if (BotOwner.BotLay.IsLay) return true;
            if (!BotOwner.BotLay.CanProne)
            {
                BotOwner.SetPose(0f);
                return true;
            }
            if (Time.time >= _nextLay)
            {
                _nextLay = Time.time + LayRetrySeconds;
                BotOwner.BotLay.IsLay = true;
            }
            return BotOwner.BotLay.IsLay;
        }

        // An error leaves him to his normal behaviour for the rest of the raid.
        private void Try(System.Action what)
        {
            try
            {
                what();
            }
            catch (Exception ex)
            {
                Plugin.Logger?.LogError($"A PMC stopped using his strike drone: {ex}");
                if (_pilot) _pilot.enabled = false;
            }
        }
    }
}
