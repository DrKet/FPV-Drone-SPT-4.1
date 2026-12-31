using System.Collections.Generic;
using FPVDroneModClient.Bots;
using FPVDroneModClient.Bots.Pmc;
using R = FPVDroneModClient.Bots.Pmc.PmcStrikeRules;
using T = FPVDroneModClient.Bots.Pmc.PmcDroneTask;

// PMC bots with strike drones: when they launch, when they let go, and what the drone does with what it can see.
static class PmcStrikeChecks
{
    static PmcTarget At(float distance, float seenAgo = 5f, bool indoors = false, bool inSight = false) =>
        new PmcTarget { Distance = distance, SeenAgo = seenAgo, Indoors = indoors, InSight = inSight };

    static int Pick(params PmcTarget[] all) => R.PickTarget(all);

    static string Now(bool on = true, float shot = 99f, bool treating = false, bool wounded = false, float hit = 99f,
        bool close = false, bool group = false, int up = 0, int most = 2) =>
        R.NotNow(on, shot, treating, wounded, hit, close, group, up, most);

    static T Next(T now, bool sees = false, float unseen = 5f, bool indoors = false, bool diving = false, float toLast = 100f,
        float inTask = 1f, float inAir = 20f) => R.Next(now, sees, unseen, indoors, diving, toLast, inTask, inAir);

    public static void Run()
    {
        Check.That("pmc: nobody, nobody", Pick() == -1);
        Check.That("pmc: somebody he saw at 80 m", Pick(At(80f)) == 0);
        Check.That("pmc: never seen is no target", Pick(At(80f, float.MaxValue)) == -1);
        Check.That("pmc: seen too long ago is no target", Pick(At(80f, 21f)) == -1);
        Check.That("pmc: too close, too far, indoors", Pick(At(39f), At(151f), At(80f, 1f, true)) == -1);
        Check.That("pmc: the nearest that will do", Pick(At(120f), At(30f), At(60f), At(50f, 60f)) == 2);

        Check.That("pmc: seen close by is too close", R.TooClose(new List<PmcTarget> { At(35f) }));
        Check.That("pmc: he doesn't know somebody sneaking up", !R.TooClose(new List<PmcTarget> { At(20f, float.MaxValue) }));
        Check.That("pmc: until they are on top of him", R.TooClose(new List<PmcTarget> { At(9f, float.MaxValue) }));
        Check.That("pmc: far is fine", !R.TooClose(new List<PmcTarget> { At(80f, 0f, false, true) }));

        Check.That("pmc: calm and well, he may launch", Now() == null, Now());
        Check.That("pmc: not when switched off", Now(on: false) != null);
        Check.That("pmc: not when just shot at", Now(shot: 7f) != null && Now(shot: 8f) == null);
        Check.That("pmc: not while treating himself", Now(treating: true) != null);
        Check.That("pmc: wounded waits, but not for ever", Now(wounded: true, hit: 30f) != null && Now(wounded: true, hit: 61f) == null);
        Check.That("pmc: not with an enemy close", Now(close: true) != null);
        Check.That("pmc: one drone a group", Now(group: true) != null);
        Check.That("pmc: no more than the most", Now(up: 2) != null && Now(up: 1) == null && Now(up: 0, most: 0) != null);

        Check.That("pmc: undisturbed he stays", R.LetsGo(false, false, 0f) == null);
        Check.That("pmc: a shot, an enemy, or something else gets him off",
            R.LetsGo(true, false, 0f) != null && R.LetsGo(false, true, 0f) != null && R.LetsGo(false, false, 3.1f) != null);

        Check.That("pmc: hides at the nearest hidden spot with a sky",
            R.PickSpot(new[] { 0f, 4f, 8f, 12f }, new[] { false, true, true, true }, new[] { true, false, true, true }) == 2);
        Check.That("pmc: no such spot", R.PickSpot(new[] { 4f }, new[] { true }, new[] { false }) == -1);

        Check.That("pmc drone: goes to where he saw them", Next(T.Approach) == T.Approach);
        Check.That("pmc drone: sees them, goes for them", Next(T.Approach, sees: true, unseen: 0f) == T.Chase);
        Check.That("pmc drone: loses them far off, goes to the last place", Next(T.Chase, toLast: 60f) == T.Approach);
        Check.That("pmc drone: a branch in the way doesn't end the chase", Next(T.Chase, unseen: 0.1f, toLast: 30f) == T.Chase && Next(T.Chase, unseen: 2f, toLast: 30f) == T.Chase);
        Check.That("pmc drone: 2 s out of sight does", Next(T.Chase, unseen: 2.1f, toLast: 30f) == T.Search && Next(T.Chase, unseen: 2.1f, toLast: 60f) == T.Approach);
        Check.That("pmc drone: there and nobody, looks round", Next(T.Approach, toLast: 44f) == T.Search);
        Check.That("pmc drone: finds them again", Next(T.Search, sees: true, unseen: 0f, toLast: 10f) == T.Chase);
        Check.That("pmc drone: looks for 10 s, then lands", Next(T.Search, inTask: 9f) == T.Search && Next(T.Search, inTask: 10f) == T.Land);
        Check.That("pmc drone: searching, it doesn't set off again on its own", Next(T.Search, toLast: 100f) == T.Search);
        Check.That("pmc drone: watched them go in, circles", Next(T.Chase, unseen: 1f, indoors: true) == T.Circle);
        Check.That("pmc drone: doesn't know they went in later", Next(T.Approach, unseen: 9f, indoors: true) == T.Approach);
        Check.That("pmc drone: circles 15 s, then lands", Next(T.Circle, indoors: true, inTask: 14f) == T.Circle && Next(T.Circle, indoors: true, inTask: 15f) == T.Land);
        Check.That("pmc drone: they come out", Next(T.Circle, sees: true, unseen: 0f) == T.Chase);
        Check.That("pmc drone: doesn't dive at a window", Next(T.Circle, sees: true, unseen: 0f, indoors: true) == T.Circle);
        Check.That("pmc drone: a dive is a dive", Next(T.Chase, diving: true, toLast: 20f) == T.Chase && Next(T.Chase, diving: true, indoors: true, inAir: 999f) == T.Chase);
        Check.That("pmc drone: not up for ever", Next(T.Chase, sees: true, unseen: 0f, inAir: 150f) == T.Land);
        Check.That("pmc drone: landing is landing", Next(T.Land, sees: true, unseen: 0f) == T.Land);
        // The swing dives from as far as 65 m: on the way to a place where it sees nobody, it must not.
        Check.That("pmc drone: never dives at an empty spot", Next(T.Approach, diving: true, toLast: 60f) == T.Search);
        Check.That("pmc drone: diving when it sees them, it goes", Next(T.Approach, sees: true, unseen: 0f, diving: true, toLast: 60f) == T.Chase);
        Check.That("pmc drone: searches before an attack would arm", R.SearchFrom > AutopilotRules.StrikeArmDistance && R.SearchFrom < R.DroneSight);
    }
}
