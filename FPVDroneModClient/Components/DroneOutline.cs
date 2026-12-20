using Comfort.Common;
using EFT;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Config;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPVDroneModClient.Components
{
    // Dev aid (George, 2026-12-20): the same through-walls silhouette DevTools' chams gives bots, for drones - the
    // player's and the bots' (Senezh's strike drone) - so a drone is easy to keep track of in a raid. F12: "Show
    // Drone Outlines". Off, or the drone is back in a pack / gone, the original materials are put back exactly.
    public class DroneOutline : MonoBehaviour
    {
        private const float RefreshSeconds = 0.25f;

        private sealed class Skin
        {
            public Renderer Rend;
            public Material[] Orig;
        }

        private static readonly Dictionary<BaseDroneController, List<Skin>> _outlined = new();
        private static Material _own;   // the local player's drones
        private static Material _other; // anyone else's: a Senezh operator's strike drone, another player's in co-op
        private float _nextRefresh;

        private void Start()
        {
            _outlined.Clear(); // a new raid: the old drones' objects are gone with their materials
        }

        private void Update()
        {
            if (Time.time < _nextRefresh) return;
            _nextRefresh = Time.time + RefreshSeconds;

            try
            {
                Refresh();
            }
            catch (Exception ex)
            {
                Plugin.Logger?.LogWarning($"Drone outlines stopped: {ex}");
                RestoreAll();
                enabled = false;
            }
        }

        private static void Refresh()
        {
            // Drones that went back in a pack, were destroyed, or are about to: materials back as they were.
            List<BaseDroneController> gone = null;
            foreach (KeyValuePair<BaseDroneController, List<Skin>> kv in _outlined)
            {
                if (kv.Key == null || kv.Key.IsInInventory || kv.Key.IsAboutToBeDestroyed)
                    (gone ??= []).Add(kv.Key);
            }
            if (gone != null)
                foreach (BaseDroneController dc in gone) Restore(dc);

            if (!GeneralConfig.OutlineDrones.Value)
            {
                RestoreAll();
                return;
            }

            GameWorld world = Singleton<GameWorld>.Instance;
            IPlayer local = world != null ? world.MainPlayer : null;

            foreach (BaseDroneController dc in BotDroneListener.ActiveDrones)
            {
                if (dc == null || dc.IsInInventory || dc.IsAboutToBeDestroyed || _outlined.ContainsKey(dc)) continue;
                Material mat = dc.Owner != null && ReferenceEquals(dc.Owner, local) ? OwnMat() : OtherMat();
                List<Skin> skins = Setup(dc, mat);
                if (skins.Count > 0) _outlined[dc] = skins;
            }
        }

        private static List<Skin> Setup(BaseDroneController drone, Material mat)
        {
            List<Skin> skins = [];
            Renderer[] rends = drone.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer rend in rends)
            {
                // The drone's own meshes only: not prop-wash particles, trails or beams.
                if (!(rend is MeshRenderer) && !(rend is SkinnedMeshRenderer)) continue;
                Material[] orig = rend.sharedMaterials;
                int count = orig.Length > 0 ? orig.Length : 1;
                Material[] swapped = new Material[count];
                for (int i = 0; i < count; i++) swapped[i] = mat;
                rend.sharedMaterials = swapped;
                skins.Add(new Skin { Rend = rend, Orig = orig });
            }
            return skins;
        }

        private static void Restore(BaseDroneController drone)
        {
            if (drone != null && _outlined.TryGetValue(drone, out List<Skin> skins))
            {
                foreach (Skin skin in skins)
                {
                    if (skin.Rend != null) skin.Rend.sharedMaterials = skin.Orig;
                }
            }
            _outlined.Remove(drone);
        }

        private static void RestoreAll()
        {
            foreach (BaseDroneController dc in new List<BaseDroneController>(_outlined.Keys)) Restore(dc);
        }

        private static Material OwnMat()
        {
            if (_own == null) _own = Silhouette(GeneralConfig.OutlineDroneColor.Value, "#33E0FF");
            return _own;
        }

        private static Material OtherMat()
        {
            if (_other == null) _other = Silhouette(GeneralConfig.OutlineBotDroneColor.Value, "#FF5A2A");
            return _other;
        }

        // DevTools' chams recipe: Hidden/Internal-Colored, depth test off, no depth write, both faces, opaque.
        private static Material Silhouette(string hex, string fallback)
        {
            Color color = Color.cyan;
            if (!ColorUtility.TryParseHtmlString(string.IsNullOrWhiteSpace(hex) ? fallback : hex, out color))
                ColorUtility.TryParseHtmlString(fallback, out color);

            Material mat = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetInt("_ZTest", 8);    // Always: seen through walls
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", 2);     // off
            mat.SetInt("_SrcBlend", 1); // One
            mat.SetInt("_DstBlend", 0); // Zero
            mat.SetColor("_Color", color);
            mat.renderQueue = 4000;
            return mat;
        }
    }
}
