using FPVDroneModClient.Components.Base;
using UnityEngine;
using Audio.NPC;
using Comfort.Common;
using FPVDroneModClient.Helpers;

namespace FPVDroneModClient.Components.Drone
{
    public class DroneSoundController : MonoBehaviour
    {
        public float VolumeMin = 0.2f;
        public float VolumeMax = 1f;
        public float PitchMin = 0.9f;
        public float PitchMax = 1.5f;

        public AudioClip DroneSound;
        public AudioSource AudioSource;
        public BaseDroneController DroneController;

        public void SetBlend(float pos)
        {
            DroneController = GetComponent<BaseDroneController>();
        }

        private void Start()
        {
            DroneController = GetComponent<BaseDroneController>();

            AudioSource = gameObject.AddComponent<AudioSource>();
            AudioSource.clip = DroneSound;
            AudioSource.loop = true;
            AudioSource.volume = 0.2f;
            AudioSource.minDistance = 1f;
            AudioSource.maxDistance = 150f;
            AudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            AudioSource.spatialBlend = 0f;
            AudioSource.playOnAwake = false;
            AudioSource.Stop();
        }

        private void Update()
        {
            if (AudioSource)
            {
                float volume = Mathf.Lerp(VolumeMin, VolumeMax, DroneController.Thrust);
                float pitch = Mathf.Lerp(PitchMin, PitchMax, DroneController.Thrust);
                AudioSource.volume = volume;
                AudioSource.pitch = pitch;

                // George, 2026-12-20: the drone is heard where it is. Only the local pilot's own drone plays in his
                // ears (2D); every other drone - a Senezh operator's strike drone, a recon drone, another player's in
                // co-op - is full 3D from the drone's own position, so the direction it comes from is the right one.
                AudioSource.spatialBlend = LocalPilot() ? 0f : 1f;
            }
        }

        private bool LocalPilot()
        {
            BaseDroneController drone = DroneController;
            return drone != null && drone.IsBeingControlled && drone.Owner != null && drone.Owner.IsYourPlayer
                && !(drone is Components.Drone.FPVDroneController fpv && fpv.IsBotPiloted);
        }
    }
}

