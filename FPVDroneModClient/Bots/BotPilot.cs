using EFT;
using FPVDroneModClient.Components;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Components.Drone;
using FPVDroneModClient.Components.Jamming;
using UnityEngine;

namespace FPVDroneModClient.Bots
{
    // Lets another mod's bot fly a recon drone (Senezh docs/recon-drone.md). Every member takes and returns plain types,
    // so a mod can call it by reflection without referencing this assembly. The bot supplies the stick inputs the
    // player's keys would; DroneInput stays disabled, so the keyboard never overwrites them.
    public static class BotPilot
    {
        // A player's own drone plays at full volume only within 1 m; a bot's drone overhead would be silent. Full volume
        // within this distance (m), fading out to the max (m) (George, 2026-12-15; 20 m sounded too close at 50 m up).
        private const float BotSoundMinDistance = 5f;
        private const float BotSoundMaxDistance = 250f;

        // The recon drone this player dropped that is out in the world, or null.
        public static Component FindDropped(IPlayer pilot)
        {
            if (pilot == null) return null;
            foreach (BaseDroneController dc in BotDroneListener.ActiveDrones)
            {
                if (dc && dc is ReconDroneController && !dc.IsInInventory && !dc.IsAboutToBeDestroyed
                    && dc.Owner != null && dc.Owner.ProfileId == pilot.ProfileId)
                {
                    return dc;
                }
            }
            return null;
        }

        // Starts the motors for a bot: no camera, no HUD, the sound in the world. Signal from distance stays full.
        public static bool TakeControl(Component drone)
        {
            if (!(drone is ReconDroneController recon) || recon.IsAboutToBeDestroyed) return false;
            recon.GetReferences();
            recon.OnPilotEnter(false);
            if (recon.DroneSoundController && recon.DroneSoundController.AudioSource)
            {
                recon.DroneSoundController.AudioSource.minDistance = BotSoundMinDistance;
                recon.DroneSoundController.AudioSource.maxDistance = BotSoundMaxDistance;
            }
            recon.SignalController.DistanceStrength = 1f;
            Steer(recon, 0f, 0f, 0f, 0f);
            return true;
        }

        // Each -1 to 1. Climb 0 holds the height (the recon drone's own stable hover).
        public static void Steer(Component drone, float climb, float forward, float side, float turn)
        {
            if (!(drone is ReconDroneController recon) || !recon.DroneInput) return;
            recon.DroneInput.AltitudeInput = Mathf.Clamp(climb, -1f, 1f);
            recon.DroneInput.PitchInput = Mathf.Clamp(forward, -1f, 1f);
            recon.DroneInput.RollInput = Mathf.Clamp(side, -1f, 1f);
            recon.DroneInput.YawInput = Mathf.Clamp(turn, -1f, 1f);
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

        // The jammer leaves this drone alone (its own squad's).
        public static void Spare(Component jammer, Component drone)
        {
            if (jammer is ElectronicWarfareController ewc && drone is BaseDroneController dc)
            {
                ewc.Spared.Add(dc);
            }
        }
    }
}
