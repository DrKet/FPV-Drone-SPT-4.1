using FPVDroneModClient.Helpers;
using System.IO;

// Jamming (Senezh docs/jammer.md): full strength within MinRange, none past MaxRange, straight line between.
static class JammingChecks
{
    const string Src = @"E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod/FPVDroneModClient/";

    public static void Run()
    {
        Check.That("jamming: full within the cut-out distance", JammingRule.Strength(20f, 30f, 150f) == 1f);
        Check.That("jamming: full at exactly the cut-out distance", JammingRule.Strength(30f, 30f, 150f) == 1f);
        Check.That("jamming: none past the outer distance", JammingRule.Strength(151f, 30f, 150f) == 0f);
        Check.That("jamming: half way, half strength", System.Math.Abs(JammingRule.Strength(90f, 30f, 150f) - 0.5f) < 1e-4f);
        Check.That("jamming: broken ranges jam nothing", JammingRule.Strength(10f, 150f, 30f) == 0f && JammingRule.Strength(10f, 30f, 30f) == 0f);

        string manager = File.ReadAllText(Src + "Components/Jamming/ElectronicWarfareManager.cs");
        string controller = File.ReadAllText(Src + "Components/Jamming/ElectronicWarfareController.cs");
        string started = File.ReadAllText(Src + "Patches/GameStartedPatch.cs");
        Check.That("jamming: every drone is reset each frame, not only those in range", manager.Contains("BotDroneListener.ActiveDrones"));
        Check.That("jamming: the manager uses the rule", manager.Contains("JammingRule.Strength("));
        Check.That("jamming: the manager picks up jammers that woke before it", manager.Contains("FindObjectsOfType<ElectronicWarfareController>"));
        Check.That("jamming: a jammer registers only with a live manager", controller.Contains("if (ElectronicWarfareManager.Instance)"));
        Check.That("jamming: a manager every raid", started.Contains("AddComponent<ElectronicWarfareManager>()"));
        // George, 2026-12-16 (Lighthouse): an FPV drone flew into a signaller with no static, no cut-out and no dud. The
        // jammer searched with OverlapSphereNonAlloc, passing a layer number as a layer mask, into 64 slots.
        Check.That("jammer: finds drones in the raid's drone list", controller.Contains("BotDroneListener.ActiveDrones"));
        Check.That("jammer: no physics search", !controller.Contains("OverlapSphere") && !controller.Contains("DeadbodyLayer"));
        Check.That("jammer: logs the first time it reaches a drone", controller.Contains("A jammer reaches a drone"));
        Check.That("jammer: a spared drone isn't logged", controller.IndexOf("Spared.Contains(") >= 0 && controller.IndexOf("Spared.Contains(") < controller.IndexOf("A jammer reaches a drone"));

        // A drone that loses its signal carries a dud from then on (George, 2026-12-15: a jammed drone diving at the
        // signaller still killed him, its bomb going off where it hit the ground).
        string payload = File.ReadAllText(Src + "Components/Base/BasePayloadController.cs");
        string drone = File.ReadAllText(Src + "Components/Base/BaseDroneController.cs");
        Check.That("dud: a payload can be a dud", payload.Contains("public bool IsDud"));
        Check.That("dud: a dud never goes off", payload.IndexOf("if (IsDud) return;") >= 0 && payload.IndexOf("if (IsDud) return;") < payload.IndexOf("GetItemComponent<ExplosiveAmmoComponent>"));
        Check.That("dud: a dud can't be armed again", payload.Contains("public void MakeDud(string why") && payload.Contains("if (IsDud)"));
        // George, 2026-12-20: a hit FPV drone makes its payload a dud and falls (it used to explode in the air).
        Check.That("dud: a shot FPV drone becomes a dud and falls", drone.Contains("payload.MakeDud(\"was shot\")") && drone.Contains("CutMotors()"));
        Check.That("dud: a shot drone is a dud for good once it is down", drone.Contains("if (!payload.IsDud)") && !drone.Contains("payload.OnHit(damageInfo)"));
        Check.That("dud: losing the signal makes the payload a dud", drone.Contains("SignalController.OnSignalLost += OnSignalLostDud;") && drone.Contains("MakeDud()"));
        // George, 2026-12-15: a jammed drone picked up after the fight could never be armed again, and jittered.
        Check.That("dud: cleared when a pilot takes the drone with signal", payload.Contains("public void ClearDud()") && drone.Contains("SignalController.HasSignal && Detonatable is BasePayloadController relaunched") && drone.Contains("relaunched.ClearDud()"));
        Check.That("signal lost: one handler, not one more each time a pilot takes over", !drone.Contains("OnSignalLost += () =>") && drone.Contains("SignalController.OnSignalLost -= OnSignalLostDropControl;"));
        Check.That("signal lost: only the drone being flown drops control", drone.Contains("DroneHelper.CurrentController == this"));
        Check.That("pilot enter: logs signal, jamming, dud and handlers", drone.Contains("A pilot takes a drone: signal"));

        // Senezh docs/recon-drone.md: a bot can fly a recon drone, and a jammer can spare its own squad's drone.
        string pilot = File.Exists(Src + "Bots/BotPilot.cs") ? File.ReadAllText(Src + "Bots/BotPilot.cs") : "";
        Check.That("bot pilot: the API exists", pilot.Contains("public static class BotPilot"));
        foreach (string member in new[] { "FindDropped(IPlayer pilot)", "TakeControl(Component drone)",
                     "Steer(Component drone, float climb, float forward, float side, float turn)", "Battery(Component drone)",
                     "Refill(Component drone)", "Grounded(Component drone)", "Spare(Component jammer, Component drone)" })
        {
            Check.That("bot pilot: " + member, pilot.Contains("public static") && pilot.Contains(member));
        }
        Check.That("bot pilot: takes control without the player's camera or keys", pilot.Contains("OnPilotEnter(false)"));
        Check.That("bot pilot: the recon drone still takes the sticks", pilot.Contains("recon is ReconDroneController") || pilot.Contains("drone is ReconDroneController"));
        Check.That("jammer: has spared drones", controller.Contains("public readonly HashSet<BaseDroneController> Spared"));
        Check.That("jammer: skips spared drones", manager.Contains("ewc.Spared.Contains(dc)"));
        // George, 2026-12-15: a bot's recon drone 50 m up was silent (full volume only within 1 m). Heard from far off.
        // George, 2026-12-15: at 20 m full volume it sounded too close at 50 m up. Fades from 5 m.
        // George, 2026-12-20: louder, and full 3D from the drone's own position unless the local player flies it.
        Check.That("bot pilot: fades from 8 m", FPVDroneModClient.Helpers.ViewRules.SoundMinDistance == 8f);
        string sound = File.ReadAllText(Src + "Components/Drone/DroneSoundController.cs");
        Check.That("sound: louder than 0.1 to 0.8", sound.Contains("VolumeMin = 0.2f") && sound.Contains("VolumeMax = 1f"));
        Check.That("sound: 2D only for the local pilot, full 3D from the drone's position for everyone else", sound.Contains("AudioSource.spatialBlend = LocalPilot() ? 0f : 1f") && sound.Contains("drone.Owner.IsYourPlayer") && sound.Contains("fpv.IsBotPiloted"));
        Check.That("bot pilot: Dud(Component drone) tells a shot or jammed strike is over", pilot.Contains("public static bool Dud(Component drone)") && pilot.Contains("payload.IsDud"));
        Check.That("bot pilot: the drone is heard from afar", pilot.Contains("AudioSource.minDistance = ViewRules.SoundMinDistance") && pilot.Contains("AudioSource.maxDistance = hearing"));
    }
}
