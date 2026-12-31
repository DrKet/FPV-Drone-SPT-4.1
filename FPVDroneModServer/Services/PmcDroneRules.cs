#nullable enable
using System;
using System.Collections.Generic;

namespace FPVDroneModServer.Services
{
    // Which bots may carry strike drones (docs/pmc-strike-drones.md). Pure, for Checks/FlightChecks.
    public static class PmcDroneRules
    {
        // No open sky to fly in.
        private static readonly HashSet<string> ClosedMaps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "factory4_day", "factory4_night", "laboratory", "labyrinth"
        };

        /// <summary>BEAR and USEC bots only, high enough, on a map with a sky.</summary>
        public static bool MayCarry(bool isPmc, string? role, int level, string? location, int minLevel)
        {
            return isPmc
                && (string.Equals(role, "pmcBEAR", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(role, "pmcUSEC", StringComparison.OrdinalIgnoreCase))
                && level >= minLevel
                && (location == null || !ClosedMaps.Contains(location));
        }
    }
}
