using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Helpers;
using System.Collections.Generic;
using UnityEngine;

namespace FPVDroneModClient.Components.Jamming
{
    public class ElectronicWarfareManager : MonoBehaviour
    {
        public static ElectronicWarfareManager Instance;

        public HashSet<ElectronicWarfareController> Controllers = [];

        // One per raid (GameStartedPatch). A jammer that woke before it registers here.
        private void Awake()
        {
            Instance = this;
            foreach (ElectronicWarfareController ewc in FindObjectsOfType<ElectronicWarfareController>())
            {
                Controllers.Add(ewc);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void AddController(ElectronicWarfareController controller)
        {
            Controllers.Add(controller);
        }

        public void RemoveController(ElectronicWarfareController controller)
        {
            Controllers.Remove(controller);
        }

        // Every drone starts each frame unjammed, so one that left every range, or whose jammer is gone, has its
        // signal back (before, only drones in range were reset and the rest stayed jammed for good).
        private void Update()
        {
            foreach (BaseDroneController dc in BotDroneListener.ActiveDrones)
            {
                if (dc && dc.SignalController) dc.SignalController.JammingStrength = 0f;
            }

            Controllers.RemoveWhere(ewc => !ewc);
            foreach (ElectronicWarfareController ewc in Controllers)
            {
                foreach (BaseDroneController dc in ewc.DronesInRange)
                {
                    if (!dc || !dc.SignalController || ewc.Spared.Contains(dc)) continue;
                    float dist = (dc.transform.position - ewc.transform.position).magnitude;
                    dc.SignalController.JammingStrength += JammingRule.Strength(dist, ewc.MinRange, ewc.MaxRange);
                }
            }
        }
    }
}
