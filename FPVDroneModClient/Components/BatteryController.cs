using EFT.Ballistics;
using EFT.InventoryLogic;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Interface;
using UnityEngine;
using FPVDroneModClient.Items;
using FPVDroneModClient.Helpers;

namespace FPVDroneModClient.Components
{
    // hi ozen if you ever see this
    // this is only for collision detection
    // sorry to disappoint
    public class BatteryController : MonoBehaviour
    {
        public Item Item;
        public BallisticCollider BallisticCollider;
        public BaseDroneController DroneController;

        public void Awake()
        {
            BallisticCollider = GetComponentInChildren<BallisticCollider>();

            if (!BallisticCollider)
            {
                DebugLogger.LogWarning("no ballistic collider found!");
            }
            
            BallisticCollider.OnHitAction += OnHit;
        }

        public void OnHit(DamageInfo DamageInfo)
        {
            // George, 2026-12-20: a bullet on the battery is a bullet on the drone - shot down, no explosion, the
            // battery stays on (it used to be destroyed here, and the payload went off).
            DebugLogger.LogInfo("battery hit");

            if (DroneController)
            {
                DroneController.OnHit(DamageInfo);
            }
        }
    }
}

