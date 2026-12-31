using EFT;
using UnityEngine;

namespace FPVDroneModClient.Bots.Pmc
{
    // What a PMC's strike drone can see (docs/pmc-strike-drones.md): somebody within its range with nothing solid and no
    // bush in between.
    public static class DroneEyes
    {
        private const float OffTheDrone = 0.6f; // m: past the drone's own battery and warhead

        public static bool Sees(Vector3 drone, Player target)
        {
            Vector3 body = target.MainParts[BodyPartType.body].Position;
            if (Vector3.Distance(drone, body) > PmcStrikeRules.DroneSight) return false;
            return Clear(drone, body) || Clear(drone, target.MainParts[BodyPartType.head].Position);
        }

        private static bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            if (way.magnitude <= OffTheDrone) return true;
            return !Physics.Linecast(from + way.normalized * OffTheDrone, to, LayersMaskController.HighPolyWithTerrainNoGrassMask,
                QueryTriggerInteraction.Ignore);
        }
    }
}
