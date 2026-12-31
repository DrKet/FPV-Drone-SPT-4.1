using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using DrakiaXYZ.BigBrain.Brains;
using EFT;
using EFT.InventoryLogic;
using FPVDroneModClient.Bots.Layers;
using FPVDroneModClient.Config;
using FPVDroneModClient.Globals;
using FPVDroneModClient.Helpers;
using FPVDroneModClient.Items;
using FPVDroneModClient.Models;
using SPT.Reflection.Patching;
using System;
using System.Collections.Generic;
using WTTClientCommonLib.Helpers;

namespace FPVDroneModClient
{
    [BepInPlugin("com.pein.fpvdronemod", "SPTFPVDroneMod", "0.9.0")]
    [BepInDependency("xyz.drakia.bigbrain")]
    public class Plugin : BaseUnityPlugin
    {
        internal static new ManualLogSource Logger;

        public static Plugin Instance;
        public static TankDeathState TankDeathState;
        public static ConfigEntry<float> CameraNearClip;
        
        private void Awake()
        {
            Logger = base.Logger;
            Instance = this;
            
            DebugLogger.Logger = Logger;
            
            PatchManager patchManager = new PatchManager(this, true);

            GeneralConfig.Bind(0, Category.General, Config);
            FPVDroneConfig.Bind(1, Category.Drone, Config);
            FPVBindsConfig.Bind(2, Category.Binds, Config);
            ReconDroneConfig.Bind(3, Category.ReconDrone, Config);
            ReconBindsConfig.Bind(4, Category.ReconBinds, Config);
            PostProcessConfig.Bind(5, Category.PP, Config);
            FlightConfig.Bind(6, Category.Flight, Config);
            FlightConfig.BindKeys(7, Category.FlightBinds, Config);
            PmcDroneConfig.Bind(8, Category.PmcDrones, Config);

            AssetHelper.LoadBundles();
            AssetHelper.LoadAssets();
            
            patchManager.EnablePatches();

            BrainManager.AddCustomLayer(typeof(DroneCombatLayer),
                BotGlobals.AllBrainNames,
                9999 // wtf :waytoodank: TODO: rewrite ai stuff
            );
            
            // PMC bots with strike drones (docs/pmc-strike-drones.md). By role: SPT gives PMCs all kinds of brains.
            BrainManager.AddCustomLayer(typeof(PmcPilotLayer), BotGlobals.AllBrainNames, PmcPilotLayer.LayerPriority,
                new List<WildSpawnType> { WildSpawnType.pmcBEAR, WildSpawnType.pmcUSEC });

            Type itemType = typeof(Item);
            SortHelper.InsertAfter(typeof(DroneItem), itemType);
            SortHelper.InsertAfter(typeof(PayloadItem), itemType);
            SortHelper.InsertAfter(typeof(BatteryItem), itemType);

            TankDeathState = RouteHelper.FetchTankDeathState();
            
            CameraNearClip = Config.Bind("General", "Drone Camera Near Clip", 0.051f, "Changes camera near clip plane distance while piloting drone.");
        }
    }
}
