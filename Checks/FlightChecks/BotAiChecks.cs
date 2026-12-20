using System.IO;
using FPVDroneModClient.Bots;
using FPVDroneModClient.Flight;
using UnityEngine;
using P = FPVDroneModClient.Bots.AutopilotRules.StrikePhase;

// Bot drone AI (docs/bot-drone-ai.md): the pure rules, and that the drone mod's bot pilot really drives both drone types.
static class BotAiChecks
{
    const string Src = @"E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod/FPVDroneModClient/";

    static bool Near(float a, float b) => Mathf.Abs(a - b) < 1e-4f;

    public static void Run()
    {
        // ---- Recon drone: the sticks, as Senezh's recon drone flies them ----
        var stick = AutopilotRules.ReconStick(new Vector3(0, 0, 30), Vector3.zero, 0f);
        Check.That("recon bot ai: a point ahead means forward, no side", stick.y > 0.5f && Mathf.Abs(stick.x) < 1e-3f);
        stick = AutopilotRules.ReconStick(new Vector3(0, 0, 30), Vector3.zero, 90f);
        Check.That("recon bot ai: facing east, a point north means left", stick.x < -0.5f && Mathf.Abs(stick.y) < 1e-3f);
        stick = AutopilotRules.ReconStick(Vector3.zero, new Vector3(0, 0, 6), 0f);
        Check.That("recon bot ai: on the point but moving, it brakes", stick.y < 0f);
        Check.That("recon bot ai: stick never past full", Mathf.Abs(AutopilotRules.ReconStick(new Vector3(0, 0, 500), Vector3.zero, 0f).y) <= 1f);
        Check.That("recon bot ai: tall climb, far below", AutopilotRules.ReconClimb(20f, 0f) == 1f);
        Check.That("recon bot ai: rising fast stops pushing", AutopilotRules.ReconClimb(20f, 5f) == 0f);
        Check.That("recon bot ai: far above sinks", AutopilotRules.ReconClimb(-20f, 0f) == -1f);
        Check.That("recon bot ai: sinking fast holds", AutopilotRules.ReconClimb(-20f, -4f) == 0f);
        Check.That("recon bot ai: close holds", AutopilotRules.ReconClimb(0.5f, 0f) == 0f);

        // ---- Strike drone: climbs out toward the target with a varying height, dives early ----
        var launch = new Vector3(0, 0, 0);
        var target = new Vector3(100, 0, 80);
        const float H = 20f; // a cruise height in the 15..30 range
        Check.That("strike: cruise heights vary from launch to launch (15 to 30 m)", AutopilotRules.StrikeCruiseMin == 15f && AutopilotRules.StrikeCruiseMax == 30f);
        Check.That("strike: starts with takeoff", AutopilotRules.NextPhase(P.None, launch, launch, target, 0f, H) == P.Takeoff);
        Check.That("strike: cruise altitude is the height over launch or target", Near(AutopilotRules.CruiseAltitude(launch, target, H), 20f) && Near(AutopilotRules.CruiseAltitude(launch, new Vector3(100, 40, 80), H), 60f));
        Check.That("strike: the dive distance scales with the height (1.5x), kept 25 to 60 m", Near(AutopilotRules.DiveDistance(20f), 30f) && Near(AutopilotRules.DiveDistance(15f), 25f) && Near(AutopilotRules.DiveDistance(30f), 45f) && Near(AutopilotRules.DiveDistance(80f), 60f));
        var takeoffAim = AutopilotRules.StrikeAim(P.Takeoff, launch, launch, target, H);
        Check.That("strike: takeoff aims toward the target while it climbs", Near(AutopilotRules.AimPitch(takeoffAim), AutopilotRules.StrikeClimbPitchDegrees * Mathf.Deg2Rad) && Near(AutopilotRules.AimYaw(takeoffAim), Mathf.Atan2(100f, 80f)));
        Check.That("strike: takeoff heads at the target, not straight up", takeoffAim.x > 0.1f && takeoffAim.z > 0.1f && takeoffAim.y > 0.1f && takeoffAim.y < 0.9f);
        Check.That("strike: still climbing below the cruise height", AutopilotRules.NextPhase(P.Takeoff, launch, new Vector3(15, 10, 12), target, 1f, H) == P.Takeoff);
        Check.That("strike: cruise starts at the cruise height", AutopilotRules.NextPhase(P.Takeoff, launch, new Vector3(40, 18.6f, 32), target, 2f, H) == P.Cruise);
        Check.That("strike: a target already in dive range goes straight to the dive", AutopilotRules.NextPhase(P.Takeoff, launch, new Vector3(5, 2, 4), new Vector3(20, 0, 0), 0.5f, H) == P.Dive);
        var flatToTarget = AutopilotRules.FlatDirection(launch, target);
        var cruiseGoal = AutopilotRules.StrikeGoal(P.Cruise, launch, new Vector3(20, 18, 16), target, H);
        Check.That("strike: cruise heads for the point at the cruise height, short of the target", (cruiseGoal - new Vector3(100f - flatToTarget.x * 30f, 20f, 80f - flatToTarget.z * 30f)).magnitude < 1e-3f);
        Check.That("strike: the cruise point is the dive distance from the target", Near(AutopilotRules.FlatDistance(cruiseGoal, target), 30f));
        Check.That("strike: stays in cruise just outside the dive distance", AutopilotRules.NextPhase(P.Cruise, launch, new Vector3(100, 20, 80) - flatToTarget * 31f, target, 5f, H) == P.Cruise);
        Check.That("strike: the dive starts the dive distance out", AutopilotRules.NextPhase(P.Cruise, launch, new Vector3(100, 20, 80) - flatToTarget * 29f, target, 5f, H) == P.Dive);
        var divePos = new Vector3(100, 20, 80) - flatToTarget * 30f;
        Check.That("strike: the dive aims down at the target (about -34 degrees from 20 m up, 30 m out)", Near(AutopilotRules.AimPitch(AutopilotRules.StrikeAim(P.Dive, launch, divePos, target, H)), Mathf.Atan2(-20f, 30f)) && AutopilotRules.StrikeGoal(P.Dive, launch, divePos, target, H) == target);
        Check.That("strike: the timeout ends the attack", AutopilotRules.NextPhase(P.Dive, launch, divePos, target, AutopilotRules.StrikeTimeoutSeconds, H) == P.Done);
        Check.That("strike: not before the timeout", AutopilotRules.NextPhase(P.Dive, launch, divePos, target, AutopilotRules.StrikeTimeoutSeconds - 0.1f, H) == P.Dive);
        Check.That("strike: done stays done", AutopilotRules.NextPhase(P.Done, launch, divePos, target, 1f, H) == P.Done);

        var takeoff = AutopilotRules.StrikeInput(P.Takeoff, 50f);
        Check.That("strike input: takeoff holds W and Space, no boost (a steeper climb-out out of the trees)", takeoff.Forward == 1f && takeoff.Climb == 1f && !takeoff.Boost);
        var cruise = AutopilotRules.StrikeInput(P.Cruise, 50f);
        Check.That("strike input: cruise forward, no boost", cruise.Forward == 1f && !cruise.Boost && cruise.Climb == 0f);
        var dive = AutopilotRules.StrikeInput(P.Dive, 25f);
        Check.That("strike input: dive forward, no boost far out", dive.Forward == 1f && !dive.Boost && dive.Climb == 0f);
        var diveClose = AutopilotRules.StrikeInput(P.Dive, 15f);
        Check.That("strike input: boost only close to the target", diveClose.Forward == 1f && diveClose.Boost);
        var done = AutopilotRules.StrikeInput(P.Done, 5f);
        Check.That("strike input: done is no input", done.Forward == 0f && !done.Boost && done.Climb == 0f);

        Check.That("strike: contact payload armed on the way in, once", AutopilotRules.ShouldArm(false, P.Dive, 30f) && !AutopilotRules.ShouldArm(true, P.Dive, 30f));
        Check.That("strike: too far to arm", !AutopilotRules.ShouldArm(false, P.Dive, 31f));
        Check.That("strike: never armed in cruise", !AutopilotRules.ShouldArm(false, P.Cruise, 10f));
        Check.That("strike: airburst goes off close to the target", AutopilotRules.ShouldDetonateAirburst(P.Dive, 2.5f));
        Check.That("strike: airburst not 3 m out", !AutopilotRules.ShouldDetonateAirburst(P.Dive, 3f));
        Check.That("strike: airburst never in cruise", !AutopilotRules.ShouldDetonateAirburst(P.Cruise, 1f));

        Check.That("aim: +x is yaw 90 degrees", Near(AutopilotRules.AimYaw(Vector3.right), Mathf.PI / 2f));
        Check.That("aim: +z is yaw 0", Near(AutopilotRules.AimYaw(Vector3.forward), 0f));
        Check.That("aim: straight up is clamped to the pitch limit", Near(AutopilotRules.AimPitch(Vector3.up), FlightAim.PitchMax));
        Check.That("aim: straight down is clamped to the pitch limit", Near(AutopilotRules.AimPitch(Vector3.down), FlightAim.PitchMin));
        Check.That("aim: level is pitch 0", Near(AutopilotRules.AimPitch(Vector3.right), 0f));

        // ---- Trees and hitboxes (George, 2026-12-20): the climb-out is the model's nose-up limit, a stuck drone climbs
        // out the same way, and the bullet hulls are grown a little ----
        Check.That("strike: the climb-out is the steepest the model allows (34 degrees)", AutopilotRules.StrikeClimbPitchDegrees == 34f && AutopilotRules.StrikeClimbPitchDegrees == FlightAim.PitchMax * Mathf.Rad2Deg);
        Check.That("unstick: a drone told to move that got nowhere is stuck", AutopilotRules.Stuck(Vector3.zero, new Vector3(0.5f, 0f, 0f), true, true, false) && !AutopilotRules.Stuck(Vector3.zero, new Vector3(0f, 2f, 0f), true, true, false));
        Check.That("unstick: not stuck when not told to move, unpowered or on the ground", !AutopilotRules.Stuck(Vector3.zero, Vector3.zero, false, true, false) && !AutopilotRules.Stuck(Vector3.zero, Vector3.zero, true, false, false) && !AutopilotRules.Stuck(Vector3.zero, Vector3.zero, true, true, true));
        Check.That("unstick: climbs at the nose-up limit with W and Space, 8 m or 2.5 s", AutopilotRules.UnstickPitch == FlightAim.PitchMax && AutopilotRules.UnstickInput.Forward == 1f && AutopilotRules.UnstickInput.Climb == 1f && AutopilotRules.UnstickClimb == 8f && AutopilotRules.UnstickSeconds == 2.5f && AutopilotRules.StuckSeconds == 0.8f && AutopilotRules.StuckDistance == 0.8f);
        string autoSrc = File.ReadAllText(Src + "Bots/BotDroneAutopilot.cs");
        string droneRefs = File.ReadAllText(Src + "Components/Base/BaseDroneController.cs");
        Check.That("unstick: the autopilot checks the rules and logs a stuck drone", autoSrc.Contains("AutopilotRules.Stuck(_stuckAt, at, _input.Moving, powered, fpv.Grounded)") && autoSrc.Contains("AutopilotRules.UnstickInput, _aimYaw, AutopilotRules.UnstickPitch") && autoSrc.Contains("Drone stuck at"));
        string hitbox = File.ReadAllText(Src + "Helpers/Hitbox.cs");
        Check.That("hitbox: a convex hull grown around its centre by 1.35", hitbox.Contains("public const float Scale = 1.35f") && hitbox.Contains("vertices[i] = center + (vertices[i] - center) * scale") && hitbox.Contains("hull.sharedMesh = bigger"));
        Check.That("hitbox: never grown twice", hitbox.Contains("EndsWith(Grown)") && hitbox.Contains("bigger.name = original.name + Grown"));
        Check.That("hitbox: body, battery and payload hulls grown with the drone's references", droneRefs.Contains("Hitbox.Enlarge(BallisticCollider)") && droneRefs.Contains("Hitbox.Enlarge(BatteryController.BallisticCollider)") && droneRefs.Contains("Hitbox.Enlarge(payloadHull.BallisticCollider)"));
        Check.That("aim: direction between two points", (AutopilotRules.Direction(new Vector3(0, 0, 0), new Vector3(0, 0, 5)) - Vector3.forward).magnitude < 1e-5f);
        Check.That("aim: no distance is forward", AutopilotRules.Direction(Vector3.zero, Vector3.zero) == Vector3.forward);

        Check.That("land: on the ground no push", AutopilotRules.LandClimb(0.1f) == 0f);
        Check.That("land: eases off near the ground", Near(AutopilotRules.LandClimb(1f), -0.25f));
        Check.That("land: full push from 4 m up", AutopilotRules.LandClimb(4f) == -1f);

        // ---- The drone mod's side: BotPilot drives both drone types ----
        string pilot = File.ReadAllText(Src + "Bots/BotPilot.cs");
        foreach (string member in new[] { "FlyTo(Component drone, Vector3 point, float turn)", "Attack(Component drone, Vector3 target)",
                     "Land(Component drone)", "Hover(Component drone)", "Release(Component drone)", "State(Component drone)",
                     "FindDropped(IPlayer pilot)", "TakeControl(Component drone)",
                     "Steer(Component drone, float climb, float forward, float side, float turn)" })
        {
            Check.That("bot pilot api: " + member, pilot.Contains("public static") && pilot.Contains(member));
        }
        Check.That("bot pilot: finds either drone type", !pilot.Contains("dc is ReconDroneController &&") && pilot.Contains("!dc.IsInInventory"));
        Check.That("bot pilot: takes an FPV drone as well as a recon drone", pilot.Contains("drone is ReconDroneController recon") && pilot.Contains("drone is FPVDroneController fpv"));
        Check.That("bot pilot: an FPV drone flies on its own mouse-aim bot flight", pilot.Contains("fpv.OnPilotEnter(false)") && pilot.Contains("fpv.BotHold()"));
        Check.That("bot pilot: every bot drone gets the autopilot", pilot.Contains("AddComponent<BotDroneAutopilot>()") && pilot.Contains("autopilot.Bind(drone as BaseDroneController)"));
        Check.That("bot pilot: attack is the strike drone's", pilot.Contains("!(drone is FPVDroneController)"));
        Check.That("bot pilot: DropFresh drops a fresh copy of a drone item", pilot.Contains("DropFresh(IPlayer pilot, Item source)") && pilot.Contains("BotSupply.DropFresh(pilot, source)"));

        string supply = File.ReadAllText(Src + "Bots/BotSupply.cs");
        Check.That("bot supply: the copy is built from the drone's own templates", supply.Contains("new DroneItem(NewId(), template)") && supply.Contains("new PayloadItem(NewId(), payloadTemplate)") && supply.Contains("new BatteryItem(NewId(), batteryTemplate)"));
        Check.That("bot supply: dropped with the game's own ThrowItem", supply.Contains("Singleton<GameWorld>.Instance.ThrowItem(copy, pilot, null)"));
        Check.That("bot supply: its own try/catch", supply.Contains("catch (Exception ex)") && supply.Contains("Could not drop a fresh drone"));

        string autopilot = File.ReadAllText(Src + "Bots/BotDroneAutopilot.cs");
        Check.That("autopilot: flies both drone types", autopilot.Contains("_drone is ReconDroneController recon") && autopilot.Contains("_drone is FPVDroneController fpv"));
        Check.That("autopilot: its own try/catch, logged once", autopilot.Contains("catch (Exception ex)") && autopilot.Contains("Bot drone autopilot stopped"));
        Check.That("autopilot: strike follows the rules", autopilot.Contains("AutopilotRules.NextPhase(") && autopilot.Contains("AutopilotRules.StrikeInput(") && autopilot.Contains("AutopilotRules.ShouldArm(") && autopilot.Contains("AutopilotRules.ShouldDetonateAirburst("));
        Check.That("autopilot: the cruise height is picked at random per attack, and the aim comes from the rules", autopilot.Contains("UnityEngine.Random.Range(AutopilotRules.StrikeCruiseMin, AutopilotRules.StrikeCruiseMax)") && autopilot.Contains("AutopilotRules.StrikeAim("));
        Check.That("autopilot: recon steers by the rules", autopilot.Contains("AutopilotRules.ReconStick(") && autopilot.Contains("AutopilotRules.ReconClimb("));
        Check.That("autopilot: sets off a trigger payload with ToggleArmed", autopilot.Contains("airburst.ToggleArmed()"));
        Check.That("autopilot: never arms a dud", autopilot.Contains("!payload.IsDud"));
        Check.That("autopilot: reports its state", autopilot.Contains("StateName") && autopilot.Contains("\"Attack:\""));

        string controller = File.ReadAllText(Src + "Components/Drone/FPVDroneController.cs");
        Check.That("fpv bot flight: a bot takes the mouse-aim flight model", controller.Contains("IsBotPiloted") && controller.Contains("StartBotFlight()") && controller.Contains("UsesMouseAimFlight = isDoneLocally ? FlightConfig.FlightMode.Value == EFlightMode.MouseAim : true"));
        Check.That("fpv bot flight: BotSteer and BotHold", controller.Contains("public void BotSteer(FlightInput input, float aimYaw, float aimPitch)") && controller.Contains("public void BotHold()"));
        Check.That("fpv bot flight: the bot's input is not read from the player's keys", controller.Contains("if (_flightFailed || IsBotPiloted) return;"));
        Check.That("fpv bot flight: no camera for a bot", controller.Contains("HasFlightCamera => UsesMouseAimFlight && !IsBotPiloted"));
        int start = controller.IndexOf("private void StartBotFlight()");
        int steer = controller.IndexOf("public void BotSteer(");
        Check.That("fpv bot flight: a bot sees the drone's own model (nothing hidden)", start >= 0 && steer > start && !controller.Substring(start, steer - start).Contains("HideModel"));
        Check.That("fpv bot flight: leaves bot mode when the pilot exits", controller.Contains("IsBotPiloted = false;"));
        Check.That("fpv bot flight: the landing reads the height above ground", controller.Contains("public float HeightNow => _height;"));

        // ---- Dev aid: drone outlines through walls (Components/DroneOutline.cs) ----
        string outline = File.ReadAllText(Src + "Components/DroneOutline.cs");
        Check.That("drone outline: the same through-walls silhouette recipe as DevTools' chams", outline.Contains("Hidden/Internal-Colored") && outline.Contains("SetInt(\"_ZTest\", 8)") && outline.Contains("SetInt(\"_ZWrite\", 0)") && outline.Contains("renderQueue = 4000"));
        Check.That("drone outline: walks every active drone, skips ones in a pack or going off", outline.Contains("BotDroneListener.ActiveDrones") && outline.Contains("dc.IsInInventory") && outline.Contains("dc.IsAboutToBeDestroyed"));
        Check.That("drone outline: your drones and other pilots' get their own colour", outline.Contains("ReferenceEquals(dc.Owner, local) ? OwnMat() : OtherMat()"));
        Check.That("drone outline: originals are put back when off or the drone is gone", outline.Contains("skin.Rend.sharedMaterials = skin.Orig") && outline.Contains("if (!GeneralConfig.OutlineDrones.Value)"));
        Check.That("drone outline: own meshes only, no particles or trails", outline.Contains("!(rend is MeshRenderer) && !(rend is SkinnedMeshRenderer)"));
        Check.That("drone outline: started with the raid, its own try/catch", File.ReadAllText(Src + "Patches/GameStartedPatch.cs").Contains("AddComponent<DroneOutline>()") && outline.Contains("Drone outlines stopped"));
        string general = File.ReadAllText(Src + "Config/GeneralConfig.cs");
        Check.That("drone outline: F12 toggle and colours, off by default", general.Contains("\"Show Drone Outlines\", false") && general.Contains("\"Drone Outline Color (yours)\", \"#33E0FF\"") && general.Contains("\"Drone Outline Color (others)\", \"#FF5A2A\""));

        // ---- Shot drones (George, 2026-12-20): a small burst on the hit; an FPV drone is a dud that falls ----
        string hit = File.ReadAllText(Src + "Helpers/HitFeedback.cs");
        Check.That("hit: the game's own impact effect for the drone's material, at the hit point, no decal", hit.Contains("effects.Get(material)") && hit.Contains("MaterialType.MetalThin") && hit.Contains("effect.Emit(point, normal, null, false, 1f)"));
        Check.That("hit: its own try/catch", hit.Contains("Drone hit feedback failed"));
        string payloadFile = File.ReadAllText(Src + "Components/Base/BasePayloadController.cs");
        string batteryFile = File.ReadAllText(Src + "Components/BatteryController.cs");
        string droneFile = File.ReadAllText(Src + "Components/Base/BaseDroneController.cs");
        Check.That("hit: the payload's collider goes to the drone, not straight to the detonation", payloadFile.Contains("DroneController.OnHit(damageInfo)"));
        Check.That("hit: the battery goes to the drone too, and is not destroyed", batteryFile.Contains("DroneController.OnHit(DamageInfo)") && !batteryFile.Contains("Destroy(gameObject)"));
        Check.That("hit: a shot FPV drone is felt, made a dud and its motors cut; a recon drone drops after the burst", droneFile.Contains("HitFeedback.Sparks(damageInfo, transform.position)") && droneFile.Contains("payload.MakeDud(\"was shot\")") && droneFile.Contains("CutMotors();") && droneFile.Contains("DestroyDrone();"));
        Check.That("hit: the flight model's force is cut when the drone is shot down", controller.Contains("bool powered = !MotorCut &&") && controller.Contains("public override void CutMotors()") && controller.Contains("MotorCut ? default : DroneInput.ReadFlightInput()"));
        Check.That("hit: the autopilot stops steering a shot-down drone", autopilot.Contains("down.MotorCut"));
    }
}
