using BepInEx.Configuration;
using FPVDroneModClient.Globals;
using FPVDroneModClient.Helpers;

namespace FPVDroneModClient.Config
{
    public static class GeneralConfig
    {
        public static ConfigEntry<bool> EnableDebug;
        public static ConfigEntry<bool> DisableCulling;
        public static ConfigEntry<bool> EnableTankPermaDeath;
        public static ConfigEntry<float> DroneAudioVolume;
        // George's dev copy, 2026-12-15 (docs/pairing-and-goggles.md).
        public static ConfigEntry<bool> RequireGoggles;
        public static ConfigEntry<bool> PairDroppedDrones;

        // George's dev copy, 2026-12-20: through-walls drone silhouettes, like DevTools' chams for bots.
        public static ConfigEntry<bool> OutlineDrones;
        public static ConfigEntry<string> OutlineDroneColor;
        public static ConfigEntry<string> OutlineBotDroneColor;

        public static void Bind(int order, string category, ConfigFile cfg)
        {
            string formatted = Category.Format(order, category);

            EnableDebug = cfg.Bind(formatted, "Enable Debug Logging", false, new ConfigDescription("Enables debug logging.", null, new ConfigurationManagerAttributes { Order = 1000 }));
            DisableCulling = cfg.Bind(formatted, "Disable Culling", true,
                new ConfigDescription(
                    "Disables culling while piloting drone. Disabling this will increase FPS but cause objects to render incorrectly while flying at high altitudes.", null,
                    new ConfigurationManagerAttributes { Order = 990 }
                )
            );
            EnableTankPermaDeath = cfg.Bind(formatted, "Enable BTR Permadeath", true,
                new ConfigDescription(
                    "Enables the permanent death of the BTR and its driver.", null,
                    new ConfigurationManagerAttributes { Order = 980 }
                )
            );
            DroneAudioVolume = cfg.Bind(formatted, "Drone Audio Volume", 0.2f,
                new ConfigDescription(
                    "Changes the drone's motor sound volume. and stuff", new AcceptableValueRange<float>(0f, 3f),
                    new ConfigurationManagerAttributes { Order = 970 }
                )
            );
            RequireGoggles = cfg.Bind(formatted, "Require FPV Goggles", false,
                new ConfigDescription(
                    "On: you need the FPV goggles on to fly a drone, as in the original mod. Off: the controller in your hands is enough.", null,
                    new ConfigurationManagerAttributes { Order = 960 }
                )
            );
            PairDroppedDrones = cfg.Bind(formatted, "Pair Dropped Drones", true,
                new ConfigDescription(
                    "On: a drone you drop becomes your drone at once, and when your drone is gone, the last one you picked or dropped that is still out takes over. "
                    + "Use on a drone still switches to it. Off: only Use picks a drone, as in the original mod.", null,
                    new ConfigurationManagerAttributes { Order = 950 }
                )
            );
            OutlineDrones = cfg.Bind(formatted, "Show Drone Outlines", false,
                new ConfigDescription("Dev aid: draws every deployed drone - yours and the bots' - as a solid silhouette through walls, like Dev Tools' chams for bots.", null,
                    new ConfigurationManagerAttributes { Order = 940 }
                )
            );
            OutlineDroneColor = cfg.Bind(formatted, "Drone Outline Color (yours)", "#33E0FF",
                new ConfigDescription("Hex colour of your drones' outlines.", null,
                    new ConfigurationManagerAttributes { Order = 935 }
                )
            );
            OutlineBotDroneColor = cfg.Bind(formatted, "Drone Outline Color (others)", "#FF5A2A",
                new ConfigDescription("Hex colour of other pilots' drone outlines (a Senezh drone operator's strike drone, in co-op another player's).", null,
                    new ConfigurationManagerAttributes { Order = 930 }
                )
            );
        }
    }
}

