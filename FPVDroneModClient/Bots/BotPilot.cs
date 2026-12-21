using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using FPVDroneModClient.Components;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Components.Drone;
using FPVDroneModClient.Components.Jamming;
using FPVDroneModClient.Helpers;
using UnityEngine;

namespace FPVDroneModClient.Bots
{
    // Lets another mod's bot fly a drone (Senezh docs/recon-drone.md and docs/drone-operator.md): both drone types, the
    // recon drone and the FPV strike drone (docs/bot-drone-ai.md). Every member takes and returns plain types, so a mod
    // can call it by reflection without referencing this assembly.
    //
    // Two ways to fly, one per drone at a time:
    //   - Steer: the caller supplies the recon drone's stick inputs every tick (the Senezh recon drone does this).
    //   - FlyTo, Attack, Circle, Land, Hover: the drone's BotDroneAutopilot flies it, for either drone type. Senezh's strike
    //     drone uses Attack.
    // The bot's drone has no player's camera or keys; DroneInput stays disabled, so the keyboard never overwrites it.
    public static class BotPilot
    {
        // A player's own drone plays at full volume only within 1 m; a bot's drone overhead would be silent.
        // George, 2026-12-20: full volume within ViewRules.SoundMinDistance and silent from the hearing range of the
        // drone's type on (ViewRules.Volume); Unity's logarithmic rolloff stayed faint everywhere past maxDistance.

        // The strike drones bots have flown, by item id (the game pools the objects): never taken again.
        private static readonly HashSet<string> Flown = new HashSet<string>();

        // The drone this player dropped that is out in the world, or null. Either type: the signaller's recon drone,
        // or the operator's strike drone.
        public static Component FindDropped(IPlayer pilot)
        {
            if (pilot == null) return null;
            foreach (BaseDroneController dc in BotDroneListener.ActiveDrones)
            {
                if (dc && !dc.IsInInventory && !dc.IsAboutToBeDestroyed
                    && dc.Owner != null && dc.Owner.ProfileId == pilot.ProfileId
                    && AutopilotRules.CanTakeAgain(dc is FPVDroneController, dc.Item != null && Flown.Contains(dc.Item.Id)))
                {
                    return dc;
                }
            }
            return null;
        }

        // Starts the motors for a bot: no camera, no HUD, the sound in the world. Signal from distance stays full.
        // A recon drone takes the sticks; an FPV drone flies with the mouse-aim flight model (BotDroneAutopilot).
        public static bool TakeControl(Component drone)
        {
            if (drone == null) return false;

            if (drone is ReconDroneController recon)
            {
                if (recon.IsAboutToBeDestroyed) return false;
                recon.GetReferences();
                recon.OnPilotEnter(false);
                Quiet(recon.DroneSoundController, ViewRules.ReconHearing);
                Hitbox.AddBulletBox(recon);
                recon.SignalController.DistanceStrength = 1f;
                Steer(recon, 0f, 0f, 0f, 0f);
                Prepare(recon);
                return true;
            }

            if (drone is FPVDroneController fpv)
            {
                if (fpv.IsAboutToBeDestroyed) return false;
                fpv.GetReferences();
                fpv.OnPilotEnter(false);
                Quiet(fpv.DroneSoundController, ViewRules.StrikeHearing);
                Hitbox.AddBulletBox(fpv);
                fpv.SignalController.DistanceStrength = 1f;
                if (fpv.Item != null)
                    Flown.Add(fpv.Item.Id);
                fpv.BotHold();
                Prepare(fpv);
                return true;
            }

            return false;
        }

        // Each -1 to 1. Climb 0 holds the height (the recon drone's own stable hover). Writes the recon drone's
        // sticks directly, for a caller that flies it itself.
        public static void Steer(Component drone, float climb, float forward, float side, float turn)
        {
            if (!(drone is ReconDroneController recon) || !recon.DroneInput) return;
            recon.DroneInput.AltitudeInput = Mathf.Clamp(climb, -1f, 1f);
            recon.DroneInput.PitchInput = Mathf.Clamp(forward, -1f, 1f);
            recon.DroneInput.RollInput = Mathf.Clamp(side, -1f, 1f);
            recon.DroneInput.YawInput = Mathf.Clamp(turn, -1f, 1f);
        }

        // Fly to a point and hold there (either type). For the recon drone it climbs or sinks to the point's height and
        // turns at the turn stick; for the FPV drone it flies toward the point and hovers on arrival.
        public static bool FlyTo(Component drone, Vector3 point, float turn)
        {
            var autopilot = AutopilotOf(drone);
            if (autopilot == null) return false;
            autopilot.FlyTo(point, turn);
            return true;
        }

        // Strike drone only: take off, cruise at the strike height, dive at the point, arm the payload on the way in
        // (a contact payload goes off on the hit, an airburst within StrikeAirburstDistance). Call again with a new
        // point to follow a moving target.
        public static bool Attack(Component drone, Vector3 target)
        {
            var autopilot = AutopilotOf(drone);
            if (autopilot == null || !(drone is FPVDroneController)) return false;
            autopilot.Attack(target);
            return true;
        }

        // Strike drone only: the final run of the attack comes from this direction (world), give or take the spread.
        public static bool ComeFrom(Component drone, Vector3 direction, float spreadDegrees)
        {
            var autopilot = AutopilotOf(drone);
            if (autopilot == null || !(drone is FPVDroneController)) return false;
            autopilot.ComeFrom(direction, spreadDegrees);
            return true;
        }

        // Strike drone only: round and round the centre at this radius and height above it.
        public static bool Circle(Component drone, Vector3 centre, float radius, float height)
        {
            var autopilot = AutopilotOf(drone);
            if (autopilot == null || !(drone is FPVDroneController)) return false;
            autopilot.Circle(centre, radius, height);
            return true;
        }

        // Go down and sit on the ground.
        public static bool Land(Component drone)
        {
            var autopilot = AutopilotOf(drone);
            if (autopilot == null) return false;
            autopilot.Land();
            return true;
        }

        // Hold where it is (the FPV drone hovers level; the recon drone stops its sticks and holds its height).
        public static bool Hover(Component drone)
        {
            var autopilot = AutopilotOf(drone);
            if (autopilot == null) return false;
            autopilot.Hover();
            return true;
        }

        // Back to no autopilot order, so Steer can fly the recon drone directly again.
        public static bool Release(Component drone)
        {
            var autopilot = AutopilotOf(drone);
            if (autopilot == null) return false;
            autopilot.Release();
            return true;
        }

        // What the autopilot is doing: "None", "FlyTo", "Land", "Hover", "Circle", or "Attack:<phase>" ("Attack:Takeoff").
        public static string State(Component drone)
        {
            var autopilot = AutopilotOf(drone);
            return autopilot != null ? autopilot.StateName : "";
        }

        public static float Battery(Component drone)
        {
            return drone is BaseDroneController dc && dc.BatteryResource != null ? dc.BatteryResource.RelativeValue : 0f;
        }

        public static void Refill(Component drone)
        {
            if (drone is BaseDroneController dc && dc.BatteryResource != null)
            {
                dc.BatteryResource.Value = dc.BatteryResource.MaxResource;
            }
        }

        public static bool Grounded(Component drone)
        {
            return drone is BaseDroneController dc && dc.Grounded;
        }

        // True when the drone's payload is a dud (a jammed or shot FPV drone): it can't go off and its strike is over.
        public static bool Dud(Component drone)
        {
            return drone is BaseDroneController dc && dc.Detonatable is BasePayloadController payload && payload.IsDud;
        }

        // The jammer leaves this drone alone (its own squad's).
        public static void Spare(Component jammer, Component drone)
        {
            if (jammer is ElectronicWarfareController ewc && drone is BaseDroneController dc)
            {
                ewc.Spared.Add(dc);
            }
        }

        // A fresh copy of a drone item (drone, payload and battery) dropped at the bot's feet, like a drone a player
        // drops. For a bot whose supply is unlimited (Senezh's operator in test mode): there is no need for the copy
        // to be in a backpack. Returns the new drone, or null.
        public static Component DropFresh(IPlayer pilot, Item source)
        {
            return BotSupply.DropFresh(pilot, source);
        }

        // Silent from the hearing range on: the curve is over 0 to 1 of maxDistance.
        private static void Quiet(DroneSoundController sound, float hearing)
        {
            if (!sound || !sound.AudioSource)
                return;

            const int Keys = 32;
            var curve = new AnimationCurve();
            for (var i = 0; i <= Keys; i++)
            {
                var share = (float)i / Keys * i / Keys; // closer keys near the drone, where it falls fastest
                curve.AddKey(share, ViewRules.Volume(share * hearing, hearing));
            }
            for (var i = 0; i < curve.length; i++)
            {
                curve.SmoothTangents(i, 0f);
            }
            sound.AudioSource.minDistance = ViewRules.SoundMinDistance;
            sound.AudioSource.maxDistance = hearing;
            sound.AudioSource.rolloffMode = AudioRolloffMode.Custom;
            sound.AudioSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
        }

        private static void Prepare(Component drone)
        {
            BotDroneAutopilot autopilot = drone.GetComponent<BotDroneAutopilot>();
            if (autopilot == null)
            {
                autopilot = drone.gameObject.AddComponent<BotDroneAutopilot>();
            }
            autopilot.Bind(drone as BaseDroneController);
        }

        private static BotDroneAutopilot AutopilotOf(Component drone)
        {
            return drone ? drone.GetComponent<BotDroneAutopilot>() : null;
        }
    }
}
