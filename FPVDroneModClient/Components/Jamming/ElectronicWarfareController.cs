using EFT;
using FPVDroneModClient.Components.Base;
using System.Collections.Generic;
using UnityEngine;

namespace FPVDroneModClient.Components.Jamming
{
    public class ElectronicWarfareController : MonoBehaviour
    {
        public List<BaseDroneController> DronesInRange = [];
        
        public float MaxRange = 150f;
        public float MinRange = 10f;

        // Drones this jammer leaves alone: its own squad's (Senezh docs/recon-drone.md).
        public readonly HashSet<BaseDroneController> Spared = new HashSet<BaseDroneController>();

        // Drones this jammer has already logged reaching, so each is logged once.
        private readonly HashSet<BaseDroneController> _reached = new HashSet<BaseDroneController>();

        private float _timeSinceLastCheck = 0f;
        private readonly float _timeBetweenChecks = 0.1f;

        private void Update()
        {
            _timeSinceLastCheck += Time.deltaTime;

            if (_timeSinceLastCheck >= _timeBetweenChecks)
            {
                GetDronesInRange();
                _timeSinceLastCheck = 0f;
            }
        }

        // Every drone in the raid is in BotDroneListener.ActiveDrones, the player's and the bots'. Measuring the distance
        // to each replaces a physics search that passed a layer number as a layer mask into 64 slots, and so found a
        // drone only by luck (George, 2026-12-16: a drone flew into a signaller with no static and no cut-out).
        private void GetDronesInRange()
        {
            DronesInRange.Clear();
            Vector3 position = transform.position;

            foreach (BaseDroneController controller in BotDroneListener.ActiveDrones)
            {
                if (!controller) continue;

                float distance = (controller.transform.position - position).magnitude;
                if (distance > MaxRange) continue;

                DronesInRange.Add(controller);

                if (!Spared.Contains(controller) && _reached.Add(controller))
                {
                    Player owner = GetComponentInParent<Player>();
                    string who = owner != null && owner.Profile != null ? owner.Profile.Nickname : name;
                    Plugin.Logger?.LogInfo($"A jammer reaches a drone: {who}'s jammer, drone {distance:F0} m away (static from {MaxRange:F0} m, cut-out at {MinRange:F0} m)");
                }
            }

            _reached.RemoveWhere(dc => !dc);
        }

        private void Awake()
        {
            if (ElectronicWarfareManager.Instance) ElectronicWarfareManager.Instance.AddController(this);
        }

        private void OnDestroy()
        {
            if (ElectronicWarfareManager.Instance) ElectronicWarfareManager.Instance.RemoveController(this);
        }
    }
}
