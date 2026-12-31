using BepInEx.Configuration;
using FPVDroneModClient.Globals;
using FPVDroneModClient.Helpers;

namespace FPVDroneModClient.Config
{
    // PMC bots with strike drones (docs/pmc-strike-drones.md). How many carry one is the server's config/pmcdrones.json.
    public static class PmcDroneConfig
    {
        public static ConfigEntry<bool> Use;
        public static ConfigEntry<int> MostAtOnce;

        public static void Bind(int order, string category, ConfigFile cfg)
        {
            string formatted = Category.Format(order, category);

            Use = cfg.Bind(formatted, "PMC Bots Use Strike Drones", true, new ConfigDescription(
                "On: a PMC bot that carries a strike drone can launch it at somebody he has seen. Off: he only carries it. "
                + "How many PMCs carry one is set on the server, in user/mods/FPVDroneModServer/config/pmcdrones.json.", null,
                new ConfigurationManagerAttributes { Order = 1000 }));

            MostAtOnce = cfg.Bind(formatted, "Most PMC Drones At Once", 2, new ConfigDescription(
                "No PMC launches while this many PMC drones are in the air.", new AcceptableValueRange<int>(1, 10),
                new ConfigurationManagerAttributes { Order = 990 }));
        }
    }
}
