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
        }
    }
}

