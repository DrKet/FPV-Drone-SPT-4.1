using EFT.CameraControl;
using FPVDroneModClient.Components;
using FPVDroneModClient.Config;
using FPVDroneModClient.Helpers;
using HarmonyLib;
using SPT.Reflection.Patching;
using System.Reflection;
using FPVDroneModClient.Components.Drone;
using UnityEngine;

namespace FPVDroneModClient.Patches
{
    public class CameraPositionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(PlayerCameraController), nameof(PlayerCameraController.LateUpdate));
        }

        [PatchPostfix]
        private static void PatchPostfix(PlayerCameraController __instance)
        {
            if (DroneHelper.CurrentController != null && DroneHelper.IsControllingDrone)
            {
                Transform cameraTransform = DroneHelper.CurrentController.CameraPos.transform;
                Vector3 dronePos = cameraTransform.position;
                Quaternion droneAng = cameraTransform.rotation;

                // The strike drone's lens: a wide view, bent (docs/fisheye.md). ControlDrone puts the player's view back.
                if (DroneHelper.CurrentController is FPVDroneController)
                {
                    __instance.Camera.fieldOfView = FPVDroneConfig.CameraFieldOfView.Value;
                    FisheyeLens.Show();
                }

                // Mouse-aim flight: the view follows the pilot's aim, with its lean, dip and shake.
                if (DroneHelper.CurrentController is FPVDroneController fpv && fpv.HasFlightCamera)
                {
                    __instance.Camera.transform.position = dronePos;
                    __instance.Camera.transform.rotation = fpv.FlightCameraRotation;
                    return;
                }
                float configAngleOffset = FPVDroneConfig.DroneCameraAngleOffset.Value;

                Quaternion offset = Quaternion.AngleAxis(configAngleOffset, cameraTransform.right);

                if (DroneHelper.CurrentController is ReconDroneController controller)
                {
                    offset = Quaternion.AngleAxis(controller.CameraPitch, cameraTransform.right);
                    __instance.Camera.fieldOfView = Mathf.Lerp(90f, 10f, controller.CameraZoom);
                }
                
                droneAng = offset * droneAng;

                __instance.Camera.transform.position = dronePos;
                __instance.Camera.transform.rotation = droneAng;
            }
        }
    }
}

