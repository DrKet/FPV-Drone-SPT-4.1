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

        // A drone that loses its signal carries a dud from then on (George, 2026-12-15: a jammed drone diving at the
        // signaller still killed him, its bomb going off where it hit the ground).
        string payload = File.ReadAllText(Src + "Components/Base/BasePayloadController.cs");
        string drone = File.ReadAllText(Src + "Components/Base/BaseDroneController.cs");
        Check.That("dud: a payload can be a dud", payload.Contains("public bool IsDud"));
        Check.That("dud: a dud never goes off", payload.IndexOf("if (IsDud) return;") >= 0 && payload.IndexOf("if (IsDud) return;") < payload.IndexOf("GetItemComponent<ExplosiveAmmoComponent>"));
        Check.That("dud: a dud can't be armed again", payload.Contains("public void MakeDud()") && payload.Contains("if (IsDud)"));
        Check.That("dud: a shot drone with a dud just breaks", drone.Contains("payload && !payload.IsDud"));
        Check.That("dud: losing the signal makes the payload a dud", drone.Contains("SignalController.OnSignalLost += OnSignalLostDud;") && drone.Contains("MakeDud()"));
    }
}
