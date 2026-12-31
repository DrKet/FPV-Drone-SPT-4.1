using Comfort.Common;
using EFT;
using EFT.CameraControl;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Config;
using FPVDroneModClient.Helpers;
using System;
using UnityEngine;

namespace FPVDroneModClient.Components
{
    // Dev aid (George, 2026-12-20): a box round every deployed drone, through walls, with the distance - the player's
    // and the bots' (Senezh's strike drone) - like the Dev Tools ESP boxes on bots. F12: "Show Drone Outlines".
    // It only draws on screen; nothing on the drones changes.
    public class DroneOutline : MonoBehaviour
    {
        private const float Line = 2f;

        private static Color _own;   // the local player's drones
        private static Color _other; // anyone else's: a Senezh operator's strike drone, another player's in co-op
        private GUIStyle _label;

        private void Start()
        {
            _own = Parse(GeneralConfig.OutlineDroneColor.Value, "#33E0FF");
            _other = Parse(GeneralConfig.OutlineBotDroneColor.Value, "#FF5A2A");
        }

        private void OnGUI()
        {
            if (!GeneralConfig.OutlineDrones.Value || Event.current.type != EventType.Repaint)
                return;

            try
            {
                Draw();
            }
            catch (Exception ex)
            {
                Plugin.Logger?.LogWarning($"Drone boxes stopped: {ex}");
                enabled = false;
            }
        }

        private void Draw()
        {
            Camera camera = CameraManager.Instance != null ? CameraManager.Instance.Camera : null;
            if (!camera)
                return;

            GameWorld world = Singleton<GameWorld>.Instance;
            IPlayer local = world != null ? world.MainPlayer : null;
            if (_label == null)
                _label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };

            Color before = GUI.color;
            foreach (BaseDroneController dc in BotDroneListener.ActiveDrones)
            {
                if (dc == null || dc.IsInInventory || dc.IsAboutToBeDestroyed) continue;
                bool mine = dc.Owner != null && ReferenceEquals(dc.Owner, local);
                if (mine && dc.IsBeingControlled) continue; // the player is looking out of it

                // Viewport, not screen point: the camera may render below the screen's resolution (DLSS, FSR).
                Vector3 view = camera.WorldToViewportPoint(dc.transform.position);
                if (view.z <= 0f) continue;

                float distance = Vector3.Distance(camera.transform.position, dc.transform.position);
                float size = ViewRules.BoxPixels(ViewRules.BoxWorldSize, distance, camera.fieldOfView, Screen.height);

                // Seen through the strike drone's lens, the box follows the bent picture.
                float bend = FisheyeLens.CurrentBend;
                if (bend > 0f)
                {
                    Vector2 onScreen = FisheyeRules.Screen(view, bend);
                    view = new Vector3(onScreen.x, onScreen.y, view.z);
                    size = Mathf.Max(ViewRules.BoxMinPixels, size * FisheyeRules.Magnify(onScreen, bend));
                }

                float left = view.x * Screen.width - size * 0.5f;
                float top = (1f - view.y) * Screen.height - size * 0.5f;

                GUI.color = mine ? _own : _other;
                GUI.DrawTexture(new Rect(left, top, size, Line), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(left, top + size - Line, size, Line), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(left, top, Line, size), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(left + size - Line, top, Line, size), Texture2D.whiteTexture);
                GUI.Label(new Rect(left - 30f, top + size, size + 60f, 22f), Mathf.RoundToInt(distance) + " m", _label);
            }
            GUI.color = before;
        }

        private static Color Parse(string hex, string fallback)
        {
            if (!ColorUtility.TryParseHtmlString(string.IsNullOrWhiteSpace(hex) ? fallback : hex, out Color color))
                ColorUtility.TryParseHtmlString(fallback, out color);
            return color;
        }
    }
}
