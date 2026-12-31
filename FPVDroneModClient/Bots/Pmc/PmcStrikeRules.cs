using System.Collections.Generic;

namespace FPVDroneModClient.Bots.Pmc
{
    // One enemy of a PMC with a strike drone, as far as he knows.
    public struct PmcTarget
    {
        public float SeenAgo;   // s since he saw them himself; float.MaxValue for never
        public float Distance;  // m
        public bool Indoors;
        public bool InSight;    // he sees them now
    }

    // What the drone in the air does next.
    public enum PmcDroneTask
    {
        Chase,    // it sees them: the attack follows
        Approach, // on its way to where they were last seen
        Search,   // there, looking round
        Circle,   // they went indoors while it watched
        Land
    }

    // PMC bots with strike drones (docs/pmc-strike-drones.md): every decision and number. Pure, for Checks/FlightChecks.
    public static class PmcStrikeRules
    {
        // Launching.
        public const float SawWithin = 20f;         // s: he has to have seen them himself, this recently
        public const float MinDistance = 40f;
        public const float MaxDistance = 150f;
        public const float CalmSeconds = 8f;        // s since a hit or a bullet close by
        public const float HideSearch = 15f;        // m he moves to get out of sight
        public const float HideGiveUpSeconds = 12f;
        public const float SettleSeconds = 1.5f;    // s lying down before the drone goes up
        public const float RetrySeconds = 30f;
        public const float NextDroneSeconds = 60f;
        public const float PatchUpGiveUpSeconds = 60f;

        // At the controls.
        public const float TouchDistance = 10f;     // m: this close he notices anybody
        public const float AwaySeconds = 3f;        // s something else had him (an enemy drone, a flashbang)
        public const float LostControlSeconds = 3f; // s the drone hovers before it lands
        public const float LandingGiveUpSeconds = 15f;

        // The drone's own sight.
        public const float DroneSight = 80f;        // m
        public const float SearchFrom = 45f;        // m, flat: before an attack arms (30 m)
        public const float SearchHeight = 18f;
        public const float SearchSeconds = 10f;
        public const float CircleSeconds = 15f;
        public const float CircleRadius = 25f;
        public const float CircleHeight = 18f;
        public const float WatchedSeconds = 2f;     // s after losing them it still knows they went in a door
        public const float LoseSeconds = 2f;        // s out of sight before it stops chasing: a branch is not an escape
        public const float FlightSeconds = 150f;    // s in the air at most

        /// <summary>The nearest enemy he may launch at, or -1.</summary>
        public static int PickTarget(IList<PmcTarget> targets)
        {
            int best = -1;
            for (int i = 0; i < targets.Count; i++)
            {
                PmcTarget t = targets[i];
                if (t.SeenAgo > SawWithin || t.Indoors || t.Distance < MinDistance || t.Distance > MaxDistance)
                    continue;
                if (best < 0 || t.Distance < targets[best].Distance)
                    best = i;
            }
            return best;
        }

        /// <summary>Somebody he knows is close: seen now or lately within MinDistance, or right on top of him.</summary>
        public static bool TooClose(IList<PmcTarget> targets)
        {
            foreach (PmcTarget t in targets)
            {
                if (t.Distance < TouchDistance || (t.Distance < MinDistance && (t.InSight || t.SeenAgo <= SawWithin)))
                    return true;
            }
            return false;
        }

        /// <summary>Why he can't launch now, or null.</summary>
        public static string NotNow(bool switchedOn, float secondsSinceShot, bool treating, bool wounded, float secondsSinceHit,
            bool tooClose, bool groupHasOneUp, int up, int most)
        {
            if (!switchedOn) return "switched off";
            if (secondsSinceShot < CalmSeconds) return "shot at";
            if (treating || (wounded && secondsSinceHit < PatchUpGiveUpSeconds)) return "wounded";
            if (tooClose) return "an enemy is close";
            if (groupHasOneUp) return "his group has a drone up";
            return up >= most ? "enough drones up" : null;
        }

        /// <summary>Why he lets go of the controls (or gives up getting to cover), or null.</summary>
        public static string LetsGo(bool shotSince, bool tooClose, float secondsAway)
        {
            if (shotSince) return "he was shot at";
            if (tooClose) return "an enemy came close";
            return secondsAway > AwaySeconds ? "something else had him" : null;
        }

        /// <summary>The nearest spot out of sight and under open sky, or -1.</summary>
        public static int PickSpot(IList<float> distances, IList<bool> hidden, IList<bool> openSky)
        {
            int best = -1;
            for (int i = 0; i < distances.Count; i++)
            {
                if (hidden[i] && openSky[i] && (best < 0 || distances[i] < distances[best]))
                    best = i;
            }
            return best;
        }

        /// <summary>
        /// What the drone does now. <paramref name="unseen"/>: seconds since it (or he) saw them.
        /// <paramref name="toLast"/>: metres, flat, to where that was. <paramref name="inTask"/>: seconds in <paramref name="now"/>
        /// (for a search, since it got there).
        /// </summary>
        public static PmcDroneTask Next(PmcDroneTask now, bool sees, float unseen, bool indoors, bool diving, float toLast,
            float inTask, float inAir)
        {
            if (now == PmcDroneTask.Land) return PmcDroneTask.Land;
            // Once it dives at somebody it goes through with it, at them or at where they were a moment ago.
            if (diving && now == PmcDroneTask.Chase) return PmcDroneTask.Chase;
            if (inAir >= FlightSeconds) return PmcDroneTask.Land;

            if (now == PmcDroneTask.Circle)
            {
                if (sees && !indoors) return PmcDroneTask.Chase;
                return inTask >= CircleSeconds ? PmcDroneTask.Land : PmcDroneTask.Circle;
            }
            if (indoors && unseen <= WatchedSeconds && now == PmcDroneTask.Chase) return PmcDroneTask.Circle;
            if (sees && !indoors) return PmcDroneTask.Chase;
            // Carries on at where they were. Dropping the chase at once started the whole attack over (first raid, 2026-12-30).
            if (now == PmcDroneTask.Chase && unseen <= LoseSeconds) return PmcDroneTask.Chase;

            if (now == PmcDroneTask.Search)
                return inTask >= SearchSeconds ? PmcDroneTask.Land : PmcDroneTask.Search;
            // Some attacks dive from further out than SearchFrom: never at a place where it sees nobody.
            return toLast > SearchFrom && !diving ? PmcDroneTask.Approach : PmcDroneTask.Search;
        }
    }
}
