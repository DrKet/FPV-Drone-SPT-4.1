using FPVDroneModServer.Models;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Bot;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Bots;
using SPTarkov.Server.Core.Utils;
using Path = System.IO.Path;

namespace FPVDroneModServer.Services
{
    // Puts strike drones and a controller in some PMC bots' backpacks (docs/pmc-strike-drones.md). The client mod flies
    // them; without it they are loot.
    [Injectable(InjectionType.Singleton)]
    public class PmcDroneKitService(
        ISptLogger<PmcDroneKitService> logger,
        BotGeneratorHelper botGeneratorHelper,
        RandomUtil randomUtil,
        ModHelper modHelper,
        JsonUtil jsonUtil)
    {
        private const string FileName = "pmcdrones.json";

        private static readonly MongoId Drone = new("690e9265772bfce1d043966d");
        private static readonly MongoId Battery = new("69ca5a1a614396c9669b5ce2");
        private static readonly MongoId FragPayload = new("6967050ffbc7d14017c06bb7");
        private static readonly MongoId Controller = new("68f5333abc75f09d96d97500");
        private static readonly HashSet<EquipmentSlots> Pack = [EquipmentSlots.Backpack];

        private PmcDroneConfig _config = new();

        public void LoadConfig(string configPath)
        {
            string file = Path.Combine(configPath, FileName);
            try
            {
                if (File.Exists(file))
                {
                    _config = modHelper.GetJsonDataFromFile<PmcDroneConfig>(configPath, FileName) ?? new PmcDroneConfig();
                }
                else
                {
                    Directory.CreateDirectory(configPath);
                    File.WriteAllText(file, jsonUtil.Serialize(_config, true));
                }
            }
            catch (Exception ex)
            {
                _config = new PmcDroneConfig();
                logger.Error($"[FPV Drone Mod] Could not read {FileName}, PMC drones use the defaults: {ex.Message}");
            }

            logger.Info($"[FPV Drone Mod] PMC bots with strike drones: {_config.Chance}% from level {_config.MinLevel}");
        }

        /// <summary>Before SPT fills the pack with loot, so the drones get their room first.</summary>
        public void AddKit(MongoId botId, BotGenerationDetails details, BotBaseInventory inventory)
        {
            if (!PmcDroneRules.MayCarry(details.IsPmc, details.Role, details.BotLevel, details.Location, _config.MinLevel)
                || !randomUtil.GetChance100(_config.Chance))
            {
                return;
            }

            // The drone, then what flies it, then the spare: a pack too small for all of it loses the spare first.
            if (!AddDrone(botId, inventory))
            {
                return;
            }

            var controllerId = new MongoId();
            var controller = new List<Item> { new() { Id = controllerId, Template = Controller } };
            bool canFly = botGeneratorHelper.AddItemWithChildrenToEquipmentSlot(botId, Pack, controllerId, Controller, controller, inventory)
                == ItemAddedResult.SUCCESS;
            bool second = canFly && randomUtil.GetChance100(_config.SecondDroneChance) && AddDrone(botId, inventory);

            logger.Debug($"[FPV Drone Mod] {details.Role} level {details.BotLevel} carries {(second ? 2 : 1)} strike drone(s), controller: {canFly}");
        }

        private bool AddDrone(MongoId botId, BotBaseInventory inventory)
        {
            var droneId = new MongoId();
            var drone = new List<Item>
            {
                new() { Id = droneId, Template = Drone },
                new() { Id = new MongoId(), Template = FragPayload, ParentId = droneId.ToString(), SlotId = "mod_payload" },
                new() { Id = new MongoId(), Template = Battery, ParentId = droneId.ToString(), SlotId = "mod_battery" }
            };
            return botGeneratorHelper.AddItemWithChildrenToEquipmentSlot(botId, Pack, droneId, Drone, drone, inventory)
                == ItemAddedResult.SUCCESS;
        }
    }
}
