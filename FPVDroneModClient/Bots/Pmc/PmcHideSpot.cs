using EFT;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FPVDroneModClient.Bots.Pmc
{
    // Where a PMC goes before he launches: walkable, out of the target's sight, under open sky. From Senezh's HideWorld.
    public static class PmcHideSpot
    {
        private static readonly float[] Rings = { 0f, 4f, 8f, 12f, PmcStrikeRules.HideSearch };
        private const int Directions = 12;
        private const float NavSearch = 1.5f;
        private const float DownHeight = 0.4f; // how high somebody lying down sticks up
        private const float SkyHeight = 15f;
        private const float DroneRadius = 0.6f;

        public static Vector3? Find(BotOwner bot, Vector3 enemyEyes)
        {
            Vector3 from = bot.Position;
            var points = new List<Vector3>();
            var distances = new List<float>();
            var hidden = new List<bool>();
            var sky = new List<bool>();

            foreach (float ring in Rings)
            {
                for (int i = 0; i < (ring > 0f ? Directions : 1); i++)
                {
                    float angle = i * Mathf.PI * 2f / Directions;
                    Vector3 wanted = from + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * ring;
                    if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, NavSearch, NavMesh.AllAreas)) continue;

                    points.Add(hit.position);
                    distances.Add(Vector3.Distance(from, hit.position));
                    hidden.Add(Hidden(enemyEyes, hit.position));
                    sky.Add(OpenSky(hit.position));
                }
            }

            var path = new NavMeshPath();
            while (true)
            {
                int pick = PmcStrikeRules.PickSpot(distances, hidden, sky);
                if (pick < 0) return null;
                if (distances[pick] <= NavSearch
                    || (NavMesh.CalculatePath(from, points[pick], NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete))
                {
                    return points[pick];
                }
                hidden[pick] = false; // no way there
            }
        }

        // Room for the drone to climb straight out.
        public static bool OpenSky(Vector3 point)
        {
            int solid = LayersMaskController.HighPolyWithTerrainNoGrassMask | LayerMask.GetMask("LowPolyCollider");
            return !Physics.SphereCast(point + Vector3.up, DroneRadius, Vector3.up, out _, SkyHeight, solid, QueryTriggerInteraction.Ignore);
        }

        public static bool Hidden(Vector3 enemyEyes, Vector3 point)
        {
            return Physics.Linecast(enemyEyes, point + Vector3.up * DownHeight, LayersMaskController.HighPolyWithTerrainNoGrassMask);
        }
    }
}
