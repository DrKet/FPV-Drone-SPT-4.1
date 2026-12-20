using EFT.InventoryLogic;
using FPVDroneModClient.Interface;
using FPVDroneModClient.Models;
using System;
using UnityEngine;
using EFT;
using EFT.Ballistics;
using Comfort.Common;
using FPVDroneModClient.Config;
using FPVDroneModClient.Helpers;
using FPVDroneModClient.Items;
using Systems.Effects;

namespace FPVDroneModClient.Components.Base
{
    public abstract class BasePayloadController : MonoBehaviour, IArmable, IDetonatable, IOwnable
    {
        public bool IsArmed { get; set; } = false;
        public bool IsAntiTank;
        public string Description { get; }
        public Detonator Detonator;
        public event Action<bool> OnToggleArmed;
        public event Action OnDetonate;
        public IPlayer Owner { get; set; }
        public BaseDroneController DroneController;
        public Item Item;
        public BallisticCollider BallisticCollider;
        public bool IsBeingDetonated = false;

        // Set when the drone loses its signal (jammed or out of range): from then on it can't go off or be armed again.
        public bool IsDud { get; private set; }

        public void MakeDud(string why = "lost its signal")
        {
            if (IsDud) return;
            IsDud = true;
            if (IsArmed)
            {
                IsArmed = false;
                OnToggleArmed?.Invoke(false);
            }
            Plugin.Logger?.LogInfo($"A drone {why}: its payload is a dud");
        }

        // A pilot took the drone again with its signal back (George, 2026-12-15: a jammed drone picked up after the
        // fight could never be armed again). It can be armed again; it stays disarmed until the pilot arms it.
        public void ClearDud()
        {
            if (!IsDud) return;
            IsDud = false;
            Plugin.Logger?.LogInfo("A pilot took a dud drone with its signal back: it can be armed again");
        }

        private void Awake()
        {
            BallisticCollider = GetComponentInChildren<BallisticCollider>();
            Detonator = GetComponentInChildren<Detonator>();

            BallisticCollider.OnHitAction += OnHit;
            
            if (Detonator)
            {
                Detonator.TriggerEntered += OnTriggerEnter;
                Detonator.TriggerExited += OnTriggerExit;
            }
        }

        public void OnHit(DamageInfo damageInfo)
        {
            // George, 2026-12-20: a bullet on the drone's payload no longer sets it off. The drone is shot down instead:
            // BaseDroneController.OnHit makes the payload a dud and cuts the motors, and the drone falls.
            if (DroneController != null)
                DroneController.OnHit(damageInfo);
            else
                Detonate();
        }

        public virtual void ToggleArmed()
        {
            if (IsDud)
            {
                IsArmed = false;
                return;
            }
            IsArmed = !IsArmed;
            
            OnToggleArmed?.Invoke(IsArmed);
        }

        public virtual void Detonate()
        {
            if (IsDud) return;
            var explosiveComponent = Item.GetItemComponent<ExplosiveAmmoComponent>();
            if (explosiveComponent != null && Item is PayloadItem payloadItem)
            {
                var ballistics = Singleton<GameWorld>.Instance.SharedBallisticsCalculator as BallisticsCalculator;
                if (ballistics == null) return;
                
                var template = (PayloadItemTemplate)payloadItem.Template;
                var pos = transform.position;
                var shift = Vector3.up * 0.08f;
                
                Singleton<Effects>.Instance.EmitGrenade(
                    template.ExplosionType,
                    pos,
                    Vector3.up
                );
                
                Grenade.Explosion(
                    null,
                    explosiveComponent,
                    transform.position,
                    Owner.ProfileId,
                    ballistics,
                    DroneController.Item,
                    shift
                );
            }
            
            OnDetonate?.Invoke();
        }

        public abstract void OnTriggerEnter(Collider collider);
        
        public abstract void OnTriggerExit(Collider collider);
    }
}

