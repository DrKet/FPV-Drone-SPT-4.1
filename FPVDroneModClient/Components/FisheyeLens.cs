using FPVDroneModClient.Config;
using FPVDroneModClient.Helpers;
using UnityEngine;

namespace FPVDroneModClient.Components
{
    // The strike drone's fisheye (docs/fisheye.md), with the game's own Hidden/FisheyeShader. It sits on its own camera
    // between the world and the drone's HUD, so the picture bends and the HUD stays straight.
    [RequireComponent(typeof(Camera))]
    public class FisheyeLens : MonoBehaviour
    {
        private const string ShaderName = "Hidden/FisheyeShader";
        private const float Depth = 50f; // the HUD camera is at 100, the static and scanlines at 200

        private static readonly int IntensityId = Shader.PropertyToID("intensity");
        private static FisheyeLens _instance;

        private Camera _camera;
        private Material _material;
        private float _bend;
        private int _shownFrame;

        /// <summary>The bend on screen now, for FisheyeRules. 0 when the picture is straight.</summary>
        public static float CurrentBend => _instance && _instance._camera.enabled ? _instance._bend : 0f;

        public static void Create()
        {
            if (_instance) return;

            Shader shader = Shader.Find(ShaderName);
            if (!shader || !shader.isSupported)
            {
                Plugin.Logger?.LogWarning($"No fisheye: the game's shader {ShaderName} was not found.");
                return;
            }

            GameObject go = new GameObject("DroneFisheyeCamera");
            DontDestroyOnLoad(go);

            Camera camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.Nothing;
            camera.cullingMask = 0;
            camera.depth = Depth;
            // Not quite full screen, like the drone's HUD camera. With a full-screen camera behind it, Unity has the game
            // draw into a texture instead of onto the screen, and the game's last pass then comes out upside down.
            camera.rect = new Rect(0f, 0f, 0.999f, 0.999f);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 10f;
            camera.allowHDR = false;
            camera.allowMSAA = false;

            _instance = go.AddComponent<FisheyeLens>();
            _instance._camera = camera;
            _instance._material = new Material(shader);
            Plugin.Logger?.LogInfo("Fisheye lens ready.");
        }

        /// <summary>Every frame while flying the strike drone, so the F12 sliders work in flight.</summary>
        public static void Show()
        {
            if (!_instance) return;

            _instance._bend = FisheyeRules.Bend(FPVDroneConfig.FisheyeStrength.Value);
            _instance._camera.enabled = _instance._bend > 0f;
            _instance._shownFrame = Time.frameCount;
        }

        public static void Hide()
        {
            if (_instance) _instance._camera.enabled = false;
        }

        // A raid can end mid-flight without ControlDrone(false): never leave the lens on over the menus.
        private void Update()
        {
            if (_camera.enabled && Time.frameCount - _shownFrame > 1) _camera.enabled = false;
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            // All four the same: the shader takes one for across and one for up and down.
            _material.SetVector(IntensityId, Vector4.one * _bend);

            // Through a texture, then a plain copy to the screen, as FPVScreenPostProcess does.
            RenderTexture bent = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
            Graphics.Blit(src, bent, _material);
            Graphics.Blit(bent, dest);
            RenderTexture.ReleaseTemporary(bent);
        }

        private void OnDestroy()
        {
            Destroy(_material);
        }
    }
}
