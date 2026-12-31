using System.Reflection;
using FPVDroneModServer.Services;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Bots;

namespace FPVDroneModServer.Patches
{
    // SPT forgets a bot's containers when its inventory is done, so the drones go in just before the loot. A failure
    // leaves the bot without drones, never without its loot.
    public class PmcDroneKitPatch : AbstractPatch
    {
        private static PmcDroneKitService? _kits;
        private static Action<string>? _logError;

        public static void Enable(PmcDroneKitService kits, Action<string> logError)
        {
            _kits = kits;
            _logError = logError;
            new PmcDroneKitPatch().Enable();
        }

        protected override MethodBase? GetTargetMethod()
        {
            return typeof(BotLootGenerator).GetMethod(nameof(BotLootGenerator.GenerateLoot));
        }

        [PatchPrefix]
        private static void Prefix(MongoId botId, BotGenerationDetails botGenerationDetails, BotBaseInventory botInventory)
        {
            try
            {
                _kits?.AddKit(botId, botGenerationDetails, botInventory);
            }
            catch (Exception ex)
            {
                _logError?.Invoke($"[FPV Drone Mod] Could not give a PMC a strike drone: {ex}");
            }
        }
    }
}
