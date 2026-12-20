using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Items;
using System;
using UnityEngine;

namespace FPVDroneModClient.Bots
{
    // Drops a fresh copy of a drone item into the world for a bot (docs/bot-drone-ai.md, "Unlimited supply"). A bot's
    // drones usually come from its own backpack and run out; Senezh's drone operator uses this in test mode, where
    // the operator never runs out. The copy is built from the same templates as the source drone (drone, payload,
    // battery) with new ids and dropped with the game's own GameWorld.ThrowItem, so the drone mod's DropItemPatch
    // hands it to the pilot like any drone a player drops.
    public static class BotSupply
    {
        /// <summary>A fresh drone copy dropped at the pilot's feet, or null. The source can be any drone of the same kit.</summary>
        public static Component DropFresh(IPlayer pilot, Item source)
        {
            try
            {
                if (pilot == null || source == null)
                    return null;
                if (!(source is DroneItem drone) || !(drone.Template is CompoundItemTemplate template))
                    return null;

                var copy = new DroneItem(NewId(), template);
                foreach (Slot slot in drone.Slots)
                {
                    Item child = slot.ContainedItem;
                    if (child == null)
                        continue;
                    Item childCopy = CloneChild(child);
                    if (childCopy == null)
                        continue;
                    Slot target = null;
                    foreach (Slot candidate in copy.Slots)
                    {
                        if (candidate.ID == slot.ID)
                            target = candidate;
                    }
                    if (target != null)
                        target.AddWithoutRestrictions(childCopy);
                }

                LootItem loot = Singleton<GameWorld>.Instance.ThrowItem(copy, pilot, null);
                return loot != null ? loot.GetComponentInChildren<BaseDroneController>() : null;
            }
            catch (Exception ex)
            {
                Plugin.Logger?.LogError($"Could not drop a fresh drone for {pilot?.Profile?.Nickname}; {ex}");
                return null;
            }
        }

        private static Item CloneChild(Item child)
        {
            if (child is PayloadItem payload && payload.Template is PayloadItemTemplate payloadTemplate)
                return new PayloadItem(NewId(), payloadTemplate);
            if (child is BatteryItem battery && battery.Template is BatteryItemTemplate batteryTemplate)
                return new BatteryItem(NewId(), batteryTemplate);
            return null;
        }

        private static string NewId()
        {
            return Guid.NewGuid().ToString("N").Substring(0, 24);
        }
    }
}
