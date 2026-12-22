using System.IO;
using FPVDroneModClient.Bots;
using FPVDroneModClient.Flight;
using FPVDroneModClient.Helpers;
using UnityEngine;
using P = FPVDroneModClient.Bots.AutopilotRules.StrikePhase;

// Bot drone AI (docs/bot-drone-ai.md): the pure rules, and that the drone mod's bot pilot really drives both drone types.
static class BotAiChecks
{
    const string Src = @"E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod/FPVDroneModClient/";

    static bool Near(float a, float b) => Mathf.Abs(a - b) < 1e-4f;

    static AttackPlan Plan(AttackStyle style) => new AttackPlan
    {
        Style = style, Speed = 0.85f, CruiseHeight = 20f, LowHeight = 4f, HighHeight = 45f,
        WeaveSide = 0.6f, WeaveRate = 0.4f, Phase = 0f, Side = 1f
    };

    // George, 2026-12-20: not the same straight line every time. Four ways in, picked per drone, with a weave that
    // settles before the hit and a boosted dive.
    static void Attacks()
    {
        const float East = Mathf.PI / 2f;
        const float R = 40f;
        var launch = Vector3.zero;
        var target = new Vector3(100, 0, 0); // due east of the launch, so "beyond the target" is further east

        var picked = new System.Collections.Generic.HashSet<AttackStyle>();
        var repeated = false;
        for (var i = 0; i < 100; i++)
        {
            picked.Add(AttackRules.PickStyle(i / 100f, null));
            repeated |= AttackRules.PickStyle(i / 100f, AttackStyle.LowRun) == AttackStyle.LowRun;
        }
        Check.That("attack: four ways in, never the same twice running", picked.Count == 4 && !repeated && AttackRules.PickStyle(1f, AttackStyle.Swing) != AttackStyle.Swing);

        var least = AttackPlan.Roll(AttackStyle.Swing, () => 0f);
        var most = AttackPlan.Roll(AttackStyle.Swing, () => 1f);
        Check.That("attack: speed and height differ from drone to drone", Near(least.Speed, 0.75f) && Near(most.Speed, 1f) && Near(least.CruiseHeight, 15f) && Near(most.CruiseHeight, 30f));
        Check.That("attack: low runs 3 to 6 m up, high drops 38 to 52 m", Near(least.LowHeight, 3f) && Near(most.LowHeight, 6f) && Near(least.HighHeight, 38f) && Near(most.HighHeight, 52f));
        Check.That("attack: the weave and its side differ too", Near(least.WeaveSide, 0.35f) && Near(most.WeaveSide, 0.8f) && least.Side != most.Side && least.WeaveRate < most.WeaveRate && least.Phase != most.Phase);

        var stage = 0;
        P Next(AttackPlan plan, P phase, Vector3 at, float elapsed, Vector3? aim = null) =>
            AttackRules.NextPhase(plan, phase, ref stage, launch, at, aim ?? target, elapsed, East, R);

        // Swing: round to the side, at a height and distance that drift.
        var swing = Plan(AttackStyle.Swing);
        Check.That("swing: starts with takeoff", Next(swing, P.None, launch, 0f) == P.Takeoff);
        Check.That("swing: climbs to its cruise height first", Next(swing, P.Takeoff, new Vector3(15, 10, 0), 1f) == P.Takeoff && Next(swing, P.Takeoff, new Vector3(20, 18.6f, 0), 2f) == P.Cruise);
        Check.That("swing: a target right beside the launch goes straight to the dive", Next(swing, P.Takeoff, new Vector3(5, 2, 0), 0.5f, new Vector3(12, 0, 0)) == P.Dive);
        Check.That("swing: stays in cruise on the wrong side", Next(swing, P.Cruise, new Vector3(60, 20, 0), 5f) == P.Cruise);
        Check.That("swing: dives from the attack side", Next(swing, P.Cruise, new Vector3(135, 20, 0), 5f) == P.Dive);
        var early = AttackRules.Goal(swing, P.Cruise, 0, launch, new Vector3(20, 18, 0), target, 0f, 2f, East, R);
        var later = AttackRules.Goal(swing, P.Cruise, 0, launch, new Vector3(20, 18, 0), target, 0f, 6f, East, R);
        Check.That("swing: the arc's distance and height drift", Mathf.Abs(AutopilotRules.FlatDistance(early, target) - AutopilotRules.FlatDistance(later, target)) > 3f && Mathf.Abs(early.y - later.y) > 1f);

        // Low run: a few metres off the ground, then a pop up.
        var low = Plan(AttackStyle.LowRun);
        stage = 0;
        Check.That("low run: levels off just above the ground", Next(low, P.Takeoff, new Vector3(5, 4.2f, 0), 1f) == P.Cruise);
        var skim = AttackRules.Goal(low, P.Cruise, 0, launch, new Vector3(30, 9, 0), target, 5f, 3f, East, R);
        Check.That("low run: holds its height over the ground below it", Near(skim.y, 9f));
        stage = 0;
        var popStart = Next(low, P.Cruise, new Vector3(140, 4, 0), 6f);
        Check.That("low run: pops up once on the attack side", popStart == P.Cruise && stage == 1);
        var pop = AttackRules.Goal(low, P.Cruise, 1, launch, new Vector3(140, 4, 0), target, 0f, 6f, East, R);
        var popInput = AttackRules.Input(low, P.Cruise, 1, new Vector3(140, 4, 0), pop, target, 6f);
        Check.That("low run: the pop climbs hard", Near(pop.y, AttackRules.PopHeight) && popInput.Climb == 1f);
        Check.That("low run: dives from the top of the pop", Next(low, P.Cruise, new Vector3(128, 11, 0), 7f) == P.Dive);

        // High drop: over the trees, nearly overhead, then down.
        var high = Plan(AttackStyle.HighDrop);
        stage = 0;
        Check.That("high drop: no early dive while still low", Next(high, P.Takeoff, new Vector3(5, 3, 0), 0.5f, new Vector3(12, 0, 0)) == P.Takeoff);
        var over = AttackRules.Goal(high, P.Cruise, 0, launch, new Vector3(80, 30, 0), target, 0f, 4f, East, R);
        var wide = AttackRules.Goal(high, P.Cruise, 0, launch, new Vector3(20, 30, 0), target, 0f, 4f, East, R);
        Check.That("high drop: no straight line on the long way in", Mathf.Abs(wide.z - over.z) > 20f);
        Check.That("high drop: heads for a spot nearly over the target", Near(AutopilotRules.FlatDistance(over, target), AttackRules.HighStandOff) && Near(over.y, 45f));
        Check.That("high drop: waits until it is high enough", Next(high, P.Cruise, new Vector3(110, 25, 0), 6f) == P.Cruise);
        Check.That("high drop: then drops", Next(high, P.Cruise, new Vector3(110, 41, 0), 8f) == P.Dive);
        Check.That("high drop: drops anyway if it never gets that high", Next(high, P.Cruise, new Vector3(110, 25, 0), 30f) == P.Dive);
        var creep = AttackRules.Input(high, P.Cruise, 0, new Vector3(108, 45, 0), over, target, 8f);
        Check.That("high drop: eases off for the last bit, no crawling", creep.Forward <= 0.55f && creep.Forward >= 0.5f);

        // Fly past and come back.
        var by = Plan(AttackStyle.FlyBy);
        stage = 0;
        var pass = AttackRules.Goal(by, P.Cruise, 0, launch, new Vector3(80, 20, 0), target, 0f, 2f, East, R);
        var bowed = AttackRules.Goal(by, P.Cruise, 0, launch, new Vector3(0, 20, 0), target, 0f, 2f, East, R);
        Check.That("fly past: curves out on the long way in", Mathf.Abs(bowed.z) > Mathf.Abs(pass.z) + 20f);
        Check.That("fly past: aims to miss to one side", Near(pass.x, 100f) && Near(Mathf.Abs(pass.z), AttackRules.PassOffset));
        Check.That("fly past: keeps going once level with the target", Next(by, P.Cruise, new Vector3(101, 20, 15), 5f) == P.Cruise && stage == 1);
        var beyond = AttackRules.Goal(by, P.Cruise, 1, launch, new Vector3(101, 20, 15), target, 0f, 5f, East, R);
        Check.That("fly past: carries on well beyond", beyond.x > 100f + 40f);
        Check.That("fly past: turns and dives from the far side", Next(by, P.Cruise, new Vector3(140, 20, 16), 7f) == P.Dive);

        // The inputs: speed that changes, a weave that settles, boost at the end.
        FlightInput In(P phase, float distance, float elapsed) =>
            AttackRules.Input(swing, phase, 0, new Vector3(100 - distance, 20, 0), phase == P.Dive ? target : new Vector3(100, 20, 0), new Vector3(100, 20, 0), elapsed);

        var takeoff = In(P.Takeoff, 80f, 0.5f);
        Check.That("input: steep climb-out, no weave, no boost", takeoff.Forward == 0.5f && takeoff.Climb == 0.6f && takeoff.Side == 0f && !takeoff.Boost);
        float slowest = 1f, fastest = 0f, left = 0f, right = 0f;
        for (var t = 0f; t < 20f; t += 0.1f)
        {
            var input = In(P.Cruise, 60f, t);
            slowest = Mathf.Min(slowest, input.Forward);
            fastest = Mathf.Max(fastest, input.Forward);
            left = Mathf.Min(left, input.Side);
            right = Mathf.Max(right, input.Side);
        }
        Check.That("input: the speed comes and goes on the way in", slowest >= 0.7f && fastest <= 1f && fastest - slowest > 0.2f);
        Check.That("input: weaves both ways", left < -0.5f && right > 0.5f);
        Check.That("input: still weaving early in the dive", Mathf.Abs(In(P.Dive, 40f, 0.625f).Side) > 0.5f);
        Check.That("input: straight for the last 20 m", In(P.Dive, 20f, 0.625f).Side == 0f && In(P.Dive, 8f, 0.625f).Side == 0f);
        Check.That("input: full speed in the dive, boost for the last 25 m", In(P.Dive, 40f, 1f).Forward == 1f && !In(P.Dive, 40f, 1f).Boost && In(P.Dive, 25f, 1f).Boost);
        var done = In(P.Done, 10f, 1f);
        Check.That("input: done is no input", done.Forward == 0f && !done.Boost && done.Climb == 0f && done.Side == 0f);

        var climbOut = AttackRules.Aim(P.Takeoff, launch, new Vector3(30, 20, 30));
        Check.That("aim: climbs out at the pitch limit toward where it is going", Near(AutopilotRules.AimPitch(climbOut), AutopilotRules.StrikeClimbPitchDegrees * Mathf.Deg2Rad) && Near(AutopilotRules.AimYaw(climbOut), Mathf.PI / 4f));
        Check.That("aim: in the dive it points at the target", AutopilotRules.Direction(new Vector3(130, 20, 0), target) == AttackRules.Aim(P.Dive, new Vector3(130, 20, 0), target));
        Check.That("aim: turns at a rate, the short way", Near(AttackRules.TurnToward(0f, East, 0.5f), 0.5f) && Near(AttackRules.TurnToward(0f, -East, 0.5f), -0.5f) && Near(AttackRules.TurnToward(0f, 0.2f, 0.5f), 0.2f));


        Check.That("attack: the timeout ends it", Next(swing, P.Dive, new Vector3(130, 20, 0), AutopilotRules.StrikeTimeoutSeconds) == P.Done && Next(swing, P.Done, new Vector3(130, 20, 0), 1f) == P.Done);
    }

    // George, 2026-12-20: the drone got stuck and would not path round things.
    static void Avoiding()
    {
        var east = Vector3.right;
        bool Within(Vector3 a, Vector3 b, float degrees) => Vector3.Dot(a.normalized, b.normalized) > Mathf.Cos(degrees * Mathf.Deg2Rad);

        var side = 0;
        Check.That("avoid: a clear path is left alone", Avoidance.Steer(east, _ => false, ref side) == east && side == 0);

        var round = Avoidance.Steer(east, d => Within(d, east, 20f), ref side);
        Check.That("avoid: goes round a tree, level and close to the line", !Within(round, east, 20f) && Within(round, east, 45f) && Mathf.Abs(round.y) < 0.01f);

        var went = side;
        var again = Avoidance.Steer(east, d => Within(d, east, 20f), ref side);
        Check.That("avoid: keeps to the side it chose", went != 0 && side == went && again == round);

        var otherSide = Avoidance.Steer(east, d => Within(d, east, 20f) || Within(d, round, 20f), ref side);
        Check.That("avoid: that side shut too, takes the other", side == -went && Mathf.Abs(otherSide.y) < 0.01f && Vector3.Dot(otherSide, round) < Vector3.Dot(otherSide, east));

        side = 0;
        var over = Avoidance.Steer(east, d => d.y < 0.4f, ref side);
        Check.That("avoid: a wall too wide to go round, goes over", over.y >= 0.4f && over.x > 0f);

        side = 0;
        var up50 = new Vector3(Mathf.Cos(50f * Mathf.Deg2Rad), Mathf.Sin(50f * Mathf.Deg2Rad), 0f);
        var under = Avoidance.Steer(up50, d => d.y > 0.2f, ref side);
        Check.That("avoid: climbing under a roof, flies out level first", Mathf.Abs(under.y) < 0.01f && under.x > 0.99f);

        Check.That("avoid: shut in on every side, goes straight up", Avoidance.Steer(east, d => d.y < 0.99f, ref side) == Vector3.up && Avoidance.Steer(east, _ => true, ref side) == Vector3.up);

        Check.That("avoid: looks further the faster it goes", Avoidance.LookDistance(2f, 100f, false) == 8f && Near(Avoidance.LookDistance(20f, 100f, false), 18f) && Avoidance.LookDistance(40f, 100f, false) == 26f);
        Check.That("avoid: in the dive, never looks past the target", Near(Avoidance.LookDistance(30f, 12f, true), 10f));
        Check.That("avoid: commits to the hit within 12 m, or after 6 s of getting round things", Avoidance.ShouldAvoid(true, 13f, 0f, false) && !Avoidance.ShouldAvoid(true, 12f, 0f, false) && !Avoidance.ShouldAvoid(true, 20f, 6f, false) && Avoidance.ShouldAvoid(false, 5f, 60f, true));
        Check.That("avoid: a dive with a clear line to the target goes straight in", !Avoidance.ShouldAvoid(true, 40f, 0f, true));

        var cruise = new FlightInput { Forward = 0.9f, Side = 0.6f, Climb = -0.4f, Boost = true };
        var level = Avoidance.Detour(cruise, new Vector3(1, 0, 1).normalized, 20f, 0.2f, out var yaw, out var pitch);
        Check.That("avoid: flies the detour slower, without weave or boost", level.Forward == 0.75f && level.Side == 0f && level.Climb == 0f && !level.Boost && Near(yaw, Mathf.PI / 4f) && Near(pitch, 0f));
        Check.That("avoid: slower still with it right in front", Avoidance.Detour(cruise, east, 4f, 0f, out _, out _).Forward == 0.4f);
        var lift = Avoidance.Detour(cruise, Vector3.up, 4f, 0.2f, out yaw, out pitch);
        Check.That("avoid: straight up is Space with no forward, the nose held", lift.Forward == 0f && lift.Climb == 1f && yaw == 0.2f && pitch == 0f);
        Check.That("avoid: going over holds Space", Avoidance.Detour(cruise, new Vector3(1, 1, 0).normalized, 20f, 0f, out _, out pitch).Climb == 1f && pitch > 0f);

        var ahead = Avoidance.Heading(new FlightInput { Forward = 1f }, Mathf.PI / 2f, 0f);
        var climbing = Avoidance.Heading(new FlightInput { Forward = 0.5f, Climb = 0.6f }, Mathf.PI / 2f, 34f * Mathf.Deg2Rad);
        Check.That("avoid: probes the way it will really fly, climb and all", Within(ahead, east, 1f) && climbing.y > Mathf.Sin(45f * Mathf.Deg2Rad) && climbing.x > 0f);

        // The casts also report the drone's own battery and warhead, and overlaps at distance 0.
        Check.That("avoid: its own parts are not in the way", Avoidance.FirstSolid(new[] { 0.05f, 6f, 4f }, new[] { true, false, false }, 3, 20f) == 4f);
        Check.That("avoid: nothing but itself is clear", Avoidance.FirstSolid(new[] { 0.05f, 0f }, new[] { true, false }, 2, 20f) == 20f);

        Check.That("stuck: straight up when the sky is open", Avoidance.Escape(d => d.y > 0.99f ? 30f : 5f) == Vector3.up);
        var away = Avoidance.Escape(d => d.x < -0.7f ? 20f : 0.3f);
        Check.That("stuck: under a roof, backs out toward the open side", away.x < -0.7f);
        Check.That("stuck: shut in everywhere, still tries up", Avoidance.Escape(_ => 0.2f) == Vector3.up);

        var spot = Vector3.zero;
        var count = 0;
        var gaveUp = 0;
        for (var i = 1; i <= 4; i++)
        {
            if (Avoidance.StuckAgain(ref spot, new Vector3(i * 0.5f, 0, 0), ref count))
                gaveUp = i;
        }
        Check.That("stuck: gives up the fourth time in the same place", gaveUp == 4);
        Check.That("stuck: a new place starts the count over", !Avoidance.StuckAgain(ref spot, new Vector3(40, 0, 0), ref count) && count == 1);

        Check.That("bot drone: a strike drone once flown is done, the recon drone can be taken again", AutopilotRules.CanTakeAgain(false, true) && AutopilotRules.CanTakeAgain(true, false) && !AutopilotRules.CanTakeAgain(true, true));
    }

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
        Check.That("strike: cruise altitude is the height over launch or target", Near(AutopilotRules.CruiseAltitude(launch, target, H), 20f) && Near(AutopilotRules.CruiseAltitude(launch, new Vector3(100, 40, 80), H), 60f));
        // ---- Swing around (George, 2026-12-20): slower, a curved route, the final run from the side or behind ----
        const float East = Mathf.PI / 2f; // bearings from the target: 0 is +z, halfway pi is +x
        var centre = new Vector3(100, 0, 100);
        Check.That("swing: bearing from the target", Near(ApproachRules.Bearing(centre, new Vector3(130, 5, 100)), East) && Near(ApproachRules.Bearing(centre, new Vector3(100, 0, 130)), 0f));
        Check.That("swing: the radius follows the launch distance, 30 to 55 m", Near(ApproachRules.Radius(20f), 30f) && Near(ApproachRules.Radius(60f), 42f) && Near(ApproachRules.Radius(150f), 55f));
        Check.That("swing: the attack comes from the asked direction, give or take the spread", Near(ApproachRules.AttackBearing(Vector3.right, 90f, 0f), East) && Mathf.Abs(FlightMath.AngleDelta(ApproachRules.AttackBearing(Vector3.right, 90f, 1f), Mathf.PI)) < 1e-4f && Near(ApproachRules.AttackBearing(Vector3.right, 90f, -1f), 0f));
        Check.That("swing: with no direction given it comes from a side of the launch line", Near(ApproachRules.SideBearing(centre, new Vector3(100, 0, 20), 0f, 1f), FlightMath.WrapPi(Mathf.PI + East)) && Near(ApproachRules.SideBearing(centre, new Vector3(100, 0, 20), 0f, -1f), FlightMath.WrapPi(Mathf.PI - East)));
        var far = new Vector3(100, 20, 20); // 80 m south of the target, to attack from the east
        var goal = ApproachRules.SwingGoal(centre, far, East, 40f, 25f);
        Check.That("swing: heads for the circle one step round toward the attack side", Near(AutopilotRules.FlatDistance(goal, centre), 40f) && Near(goal.y, 25f) && Near(Mathf.Abs(FlightMath.AngleDelta(Mathf.PI, ApproachRules.Bearing(centre, goal))), 35f * Mathf.Deg2Rad) && goal.x > centre.x);
        Check.That("swing: no dive from the wrong side", !ApproachRules.ReadyToDive(centre, new Vector3(100, 20, 60), East, 40f));
        Check.That("swing: dives once on the attack side at the circle", ApproachRules.ReadyToDive(centre, new Vector3(140, 20, 105), East, 40f));
        Check.That("swing: on the right side but still far out keeps coming", !ApproachRules.ReadyToDive(centre, new Vector3(190, 20, 100), East, 40f));
        Check.That("swing: if it ends up close to the target it just dives", ApproachRules.ReadyToDive(centre, new Vector3(100, 20, 85), East, 40f));
        var ring = ApproachRules.CircleGoal(centre, new Vector3(100, 18, 75), 25f, 18f);
        Check.That("circle: keeps its radius and height and moves round", Near(AutopilotRules.FlatDistance(ring, centre), 25f) && Near(ring.y, 18f) && Mathf.Abs(FlightMath.AngleDelta(Mathf.PI, ApproachRules.Bearing(centre, ring))) > 0.3f);

        Attacks();
        Avoiding();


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
        string autoSrc = File.ReadAllText(Src + "Bots/BotDroneAutopilot.cs");
        string droneRefs = File.ReadAllText(Src + "Components/Base/BaseDroneController.cs");
        Check.That("unstick: the autopilot checks the rules and logs a stuck drone", autoSrc.Contains("AutopilotRules.Stuck(_stuckAt, at, _input.Moving, powered, fpv.Grounded)") && autoSrc.Contains("Drone stuck at"));
        // ---- Bullet box, on-screen box and sound (George, 2026-12-20: 834e4ab's grown meshes could not be hit) ----
        var size = ViewRules.HitboxSize(new Vector3(0.33f, 0.35f, 0.034f), Vector3.one);
        Check.That("hitbox: twice the body, at least 20 cm thick", Near(size.x, 0.66f) && Near(size.y, 0.70f) && Near(size.z, 0.2f));
        var scaled = ViewRules.HitboxSize(new Vector3(33f, 35f, 3.4f), new Vector3(0.01f, 0.01f, 0.01f));
        Check.That("hitbox: the minimum thickness is in world meters on a scaled drone", Near(scaled.x * 0.01f, 0.66f) && Near(scaled.z * 0.01f, 0.2f));
        Check.That("screen box: shrinks with distance", ViewRules.BoxPixels(0.7f, 10f, 60f, 1080f) > ViewRules.BoxPixels(0.7f, 20f, 60f, 1080f) && Near(ViewRules.BoxPixels(0.7f, 10f, 90f, 1000f), 35f));
        Check.That("screen box: never under 24 px", Near(ViewRules.BoxPixels(0.7f, 500f, 60f, 1080f), 24f) && Near(ViewRules.BoxPixels(0.7f, 0f, 60f, 1080f), 24f));
        Check.That("sound: full close up, silent from the hearing range on", Near(ViewRules.Volume(5f, ViewRules.ReconHearing), 1f) && ViewRules.Volume(ViewRules.ReconHearing, ViewRules.ReconHearing) == 0f && ViewRules.Volume(400f, ViewRules.StrikeHearing) == 0f);
        Check.That("sound: recon 255 m, strike 200 m", ViewRules.ReconHearing == 255f && ViewRules.StrikeHearing == 200f);
        // George heard the recon to about 100 m with it silent at 120 m: the loudness there is what he can just hear.
        var faintest = ViewRules.Volume(100f, 120f);
        Check.That("sound: the recon carries to about 175 m", ViewRules.Volume(175f, ViewRules.ReconHearing) >= faintest * 0.95f && ViewRules.Volume(190f, ViewRules.ReconHearing) < faintest);
        Check.That("sound: still heard at 100 m for a strike drone, fading with distance", ViewRules.Volume(100f, ViewRules.StrikeHearing) > 0.04f && ViewRules.Volume(50f, ViewRules.ReconHearing) > ViewRules.Volume(100f, ViewRules.ReconHearing));

        string hitbox = File.ReadAllText(Src + "Helpers/Hitbox.cs");
        Check.That("hitbox: a box beside the drone's hull, the hull's mesh left alone", hitbox.Contains("AddComponent<BoxCollider>()") && hitbox.Contains("ViewRules.HitboxSize(") && !hitbox.Contains(".vertices") && !hitbox.Contains(".sharedMesh ="));
        Check.That("hitbox: a trigger when bullets can hit triggers, so flying is unchanged", hitbox.Contains("Physics.queriesHitTriggers"));
        Check.That("hitbox: the old mesh growth is gone", !droneRefs.Contains("Hitbox.Enlarge"));
        Check.That("hitbox: only bot drones get it, and the local pilot taking one removes it", File.ReadAllText(Src + "Bots/BotPilot.cs").Contains("Hitbox.AddBulletBox(") && droneRefs.Contains("Hitbox.RemoveBulletBox("));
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
                     "Steer(Component drone, float climb, float forward, float side, float turn)",
                     "ComeFrom(Component drone, Vector3 direction, float spreadDegrees)",
                     "Circle(Component drone, Vector3 centre, float radius, float height)" })
        {
            Check.That("bot pilot api: " + member, pilot.Contains("public static") && pilot.Contains(member));
        }
        Check.That("bot pilot: finds either drone type", !pilot.Contains("dc is ReconDroneController &&") && pilot.Contains("!dc.IsInInventory"));
        Check.That("bot pilot: takes an FPV drone as well as a recon drone", pilot.Contains("drone is ReconDroneController recon") && pilot.Contains("drone is FPVDroneController fpv"));
        Check.That("bot pilot: an FPV drone flies on its own mouse-aim bot flight", pilot.Contains("fpv.OnPilotEnter(false)") && pilot.Contains("fpv.BotHold()"));
        Check.That("bot pilot: every bot drone gets the autopilot", pilot.Contains("AddComponent<BotDroneAutopilot>()") && pilot.Contains("autopilot.Bind(drone as BaseDroneController)"));
        Check.That("bot pilot: a bot drone fades to silence at its hearing range", pilot.Contains("AudioRolloffMode.Custom") && pilot.Contains("SetCustomCurve(AudioSourceCurveType.CustomRolloff") && pilot.Contains("ViewRules.ReconHearing") && pilot.Contains("ViewRules.StrikeHearing"));
        Check.That("bot pilot: attack is the strike drone's", pilot.Contains("!(drone is FPVDroneController)"));
        Check.That("bot pilot: DropFresh drops a fresh copy of a drone item", pilot.Contains("DropFresh(IPlayer pilot, Item source)") && pilot.Contains("BotSupply.DropFresh(pilot, source)"));

        string supply = File.ReadAllText(Src + "Bots/BotSupply.cs");
        Check.That("bot supply: the copy is built from the drone's own templates", supply.Contains("new DroneItem(NewId(), template)") && supply.Contains("new PayloadItem(NewId(), payloadTemplate)") && supply.Contains("new BatteryItem(NewId(), batteryTemplate)"));
        Check.That("bot supply: dropped with the game's own ThrowItem", supply.Contains("Singleton<GameWorld>.Instance.ThrowItem(copy, pilot, null)"));
        Check.That("bot supply: its own try/catch", supply.Contains("catch (Exception ex)") && supply.Contains("Could not drop a fresh drone"));

        string autopilot = File.ReadAllText(Src + "Bots/BotDroneAutopilot.cs");
        Check.That("autopilot: flies both drone types", autopilot.Contains("_drone is ReconDroneController recon") && autopilot.Contains("_drone is FPVDroneController fpv"));
        Check.That("autopilot: its own try/catch, logged once", autopilot.Contains("catch (Exception ex)") && autopilot.Contains("Bot drone autopilot stopped"));
        Check.That("autopilot: strike follows the rules", autopilot.Contains("AttackRules.NextPhase(") && autopilot.Contains("AttackRules.Input(") && autopilot.Contains("AutopilotRules.ShouldArm(") && autopilot.Contains("AutopilotRules.ShouldDetonateAirburst("));
        Check.That("autopilot: rolls a new attack for each drone, not the last one again", autopilot.Contains("AttackRules.PickStyle(UnityEngine.Random.value, _lastStyle)") && autopilot.Contains("AttackPlan.Roll(") && autopilot.Contains("AttackRules.Goal(") && autopilot.Contains("AttackRules.Aim("));
        Check.That("autopilot: turns smoothly", autopilot.Contains("AttackRules.TurnToward("));
        Check.That("autopilot: every order looks ahead for what would stop the drone", autopilot.Contains("Avoidance.Steer(") && autopilot.Contains("Physics.GetIgnoreLayerCollision(") && autopilot.Contains("LayersMaskController.PlayerMask"));
        Check.That("autopilot: stuck, it heads for open space and gives up in the end", autopilot.Contains("Avoidance.Escape(") && autopilot.Contains("Avoidance.StuckAgain(") && autopilot.Contains("giving it up"));
        Check.That("autopilot: the casts skip the drone's own parts", autopilot.Contains("Physics.RaycastNonAlloc(") && autopilot.Contains("Physics.SphereCastNonAlloc(") && autopilot.Contains("Avoidance.FirstSolid(") && autopilot.Contains("IsChildOf(_drone.transform)"));
        Check.That("autopilot: asks for a clear line before swerving in the dive", autopilot.Contains("Avoidance.ShouldAvoid(diving, toGoal, _detourSeconds, clearLine)"));
        Check.That("autopilot: logs the flight for reading a raid", autopilot.Contains("Drone flight:"));
        Check.That("autopilot: a newly taken drone starts clean", autopilot.Contains("_plan = null;"));
        Check.That("bot pilot: a strike drone a bot has flown is never taken again", pilot.Contains("AutopilotRules.CanTakeAgain(") && pilot.Contains("Flown.Add("));
        Check.That("autopilot: a tight direction (the dive on a doorway) is a plain swing", autopilot.Contains("_forceSwing = spreadDegrees < AttackRules.ForceSwingSpread"));
        Check.That("autopilot: circles by the rules", autopilot.Contains("ApproachRules.CircleGoal("));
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

        // ---- Dev aid: a box round every drone, through walls (Components/DroneOutline.cs) ----
        string outline = File.ReadAllText(Src + "Components/DroneOutline.cs");
        Check.That("drone box: drawn on screen with the distance, sized by the rules", outline.Contains("void OnGUI()") && outline.Contains("ViewRules.BoxPixels(") && outline.Contains("WorldToViewportPoint") && outline.Contains("+ \" m\""));
        Check.That("drone box: no colour paint any more", !outline.Contains("sharedMaterials") && !outline.Contains("Hidden/Internal-Colored"));
        Check.That("drone box: walks every active drone, skips ones in a pack or going off", outline.Contains("BotDroneListener.ActiveDrones") && outline.Contains("dc.IsInInventory") && outline.Contains("dc.IsAboutToBeDestroyed"));
        Check.That("drone box: your drones and other pilots' get their own colour", outline.Contains("ReferenceEquals(dc.Owner, local)") && outline.Contains("mine ? _own : _other"));
        Check.That("drone box: started with the raid, its own try/catch", File.ReadAllText(Src + "Patches/GameStartedPatch.cs").Contains("AddComponent<DroneOutline>()") && outline.Contains("Drone boxes stopped"));
        string general = File.ReadAllText(Src + "Config/GeneralConfig.cs");
        Check.That("drone box: F12 toggle and colours, off by default", general.Contains("\"Show Drone Outlines\", false") && general.Contains("\"Drone Outline Color (yours)\", \"#33E0FF\"") && general.Contains("\"Drone Outline Color (others)\", \"#FF5A2A\""));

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
        string cut = controller.Substring(controller.IndexOf("public override void CutMotors()"));
        cut = cut.Substring(0, cut.IndexOf("public override void ApplyPitch"));
        Check.That("hit: a shot-down drone's motor sound stops", cut.Contains("DroneSoundController.AudioSource.Stop()"));
    }
}
