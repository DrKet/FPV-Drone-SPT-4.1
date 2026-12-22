using System;
using System.Collections.Generic;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Config;
using FPVDroneModClient.Enum;
using FPVDroneModClient.Flight;
using FPVDroneModClient.Helpers;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVDroneModClient.Components.Drone
{
    public class FPVDroneController : BaseDroneController
    {
        public bool IsArmed { get; set; }

        // Mouse-aim flight (George's dev copy, 2026-12-15, docs/mouse-aim-flight.md). True while the local pilot
        // flies this drone with Flight Mode = MouseAim, and for a bot-flown drone (docs/bot-drone-ai.md).
        public bool UsesMouseAimFlight { get; private set; }
        public bool HasFlightCamera => UsesMouseAimFlight && !IsBotPiloted && !_flightFailed;
        public Quaternion FlightCameraRotation => _camera.Rotation;

        // True while a bot flies this drone (the drone mod's BotDroneAutopilot, through its mouse-aim flight model).
        // A bot gets no camera and no hidden model: the drone looks the same to everyone.
        public bool IsBotPiloted { get; private set; }

        // Shot down (BaseDroneController.OnHit, George 2026-12-20): the motors are cut and it falls as it is.
        public bool MotorCut { get; private set; }

        // Height (m) of the body above the ground from the last physics step, for the bot's landing.
        public float HeightNow => _height;

        private FlightSettings _flight = new FlightSettings();
        private readonly FlightAim _aim = new FlightAim();
        private readonly FlightCamera _camera = new FlightCamera();
        private FlightInput _input;
        private Vector3 _windPhase;
        private float _bodyHeading;
        private float _height = 999f;
        private float _prefabDrag = -1f;
        private bool _flightFailed;

        // The drone's own model is hidden from the pilot in mouse-aim flight, its shadow kept: the view turns on its own
        // while the body tilts, which brought the frame and propellers into view (George, 2026-12-15).
        private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
        private readonly List<ShadowCastingMode> _hiddenShadowModes = new List<ShadowCastingMode>();

        public override void OnPilotEnter(bool isDoneLocally = true)
        {
            base.OnPilotEnter(isDoneLocally);
            MotorCut = false;

            HudController.CustomizedText.enabled = FPVDroneConfig.EnableCustomizedText.Value;
            HudController.CustomizedText.enableWordWrapping = FPVDroneConfig.CustomizedTextWrapping.Value;
            HudController.SetCustomizedText(FPVDroneConfig.CustomizedText.Value);

            // A bot-flown drone always flies with the mouse-aim model; the player's Flight Mode setting is his own.
            UsesMouseAimFlight = isDoneLocally ? FlightConfig.FlightMode.Value == EFlightMode.MouseAim : true;
            if (UsesMouseAimFlight)
            {
                if (isDoneLocally)
                    StartFlight();
                else
                    StartBotFlight();
            }
        }

        public override void OnPilotExit(bool isDoneLocally = true)
        {
            base.OnPilotExit(isDoneLocally);
            UsesMouseAimFlight = false;
            IsBotPiloted = false;
            ShowModel();
            // It drops as before, with its own drag.
            if (_prefabDrag >= 0f && RigidBody)
            {
                RigidBody.drag = _prefabDrag;
            }
        }

        protected override void Start()
        {
            base.Start();

            if (Armable != null)
            {
                HudController.SetArmedTextVisible(Armable.IsArmed);
            }
        }

        // Shot down: no force from the flight model from here on, so it falls as it is (George, 2026-12-20).
        public override void CutMotors()
        {
            MotorCut = true;
            Thrust = 0f;
            _input = default;
            // The motor loop would idle on as it falls (George, 2026-12-22). Taking the drone again starts it.
            if (DroneSoundController && DroneSoundController.AudioSource)
                DroneSoundController.AudioSource.Stop();
        }

        public override void ApplyPitch(float amount)
        {
            RigidBody.rotation *= Quaternion.Euler(amount, 0, 0);
        }

        public override void ApplyYaw(float amount)
        {
            RigidBody.rotation *= Quaternion.Euler(0, amount, 0);
        }

        public override void ApplyRoll(float amount)
        {
            RigidBody.rotation *= Quaternion.Euler(0, 0, amount);
        }

        public override void ApplyThrust(float amount)
        {
            amount = Mathf.Clamp01(amount);
            float thrustForce = ThrustForce * amount;

            Vector3 velocity = RigidBody.velocity;
            Vector3 upForce = transform.up * thrustForce;
            Vector3 counterForce = Vector3.zero;

            if (velocity.magnitude > MaxVelocity && Thrust > 0f)
            {
                Vector3 excess = velocity.normalized * (velocity.magnitude - MaxVelocity);
                counterForce = -excess * RigidBody.mass / Time.fixedDeltaTime;
            }

            RigidBody.AddForce(upForce + counterForce, ForceMode.Acceleration);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();

            if (UsesMouseAimFlight)
            {
                FlyStep();
                return;
            }

            Thrust = Mathf.Lerp(Thrust, MotorCut ? 0f : DroneInput.ThrottleInput, PropellerAccelerationSpeed * Time.fixedDeltaTime);
            ApplyThrust(Thrust);
        }

        protected override void Update()
        {
            base.Update();

            if (UsesMouseAimFlight)
            {
                FlyFrame();
                return;
            }

            float dt = Time.deltaTime;
            if (!DroneInput)
            {
                DebugLogger.LogError("DRONEINPUT IS NULL");
            }

            if (BatteryResource?.Value > 0f && !MotorCut)
            {
                if (DroneInput.RollInput != 0f) ApplyRoll(DroneInput.RollInput * RollSpeed * dt);
                if (DroneInput.PitchInput != 0f) ApplyPitch(DroneInput.PitchInput * PitchSpeed * dt);
                if (DroneInput.YawInput != 0f) ApplyYaw(DroneInput.YawInput * YawSpeed * dt);
            }
        }

        protected override void UpdateFromConfig()
        {
            RigidBody.mass = FPVDroneConfig.DroneMass.Value;
            RigidBody.angularDrag = 15f;

            ThrustForce = FPVDroneConfig.DroneThrustForce.Value;
            MaxVelocity = FPVDroneConfig.DroneMaxVelocity.Value;

            PitchSpeed = FPVDroneConfig.DronePitchSpeed.Value;
            YawSpeed = FPVDroneConfig.DroneYawSpeed.Value;
            RollSpeed = FPVDroneConfig.DroneRollSpeed.Value;

            PropellerAccelerationSpeed = FPVDroneConfig.DronePropellerAccelerationSpeed.Value;
            MinPropellerSpeed = FPVDroneConfig.DroneMinPropellerSpeed.Value;
            MaxPropellerSpeed = FPVDroneConfig.DroneMaxPropellerSpeed.Value;

            BatteryDecayRateIdle = FPVDroneConfig.DroneBatteryDecayIdle.Value;
            BatteryDecayRateAccel = FPVDroneConfig.DroneBatteryDecayAccel.Value;

            // Mouse-aim flight: its numbers, and the prefab's drag kept for Original flight and for dropping.
            if (_prefabDrag < 0f)
            {
                _prefabDrag = RigidBody.drag;
            }
            RigidBody.drag = _prefabDrag;
            _flight = FlightConfig.ToSettings();
        }

        public override void OnToggleArmed(bool newState)
        {
            HudController.SetArmedTextVisible(newState);
        }

        // Taking control in mouse-aim flight: aim where the drone faces, a little down.
        private void StartFlight()
        {
            try
            {
                _flightFailed = false;
                _input = default;
                _height = 999f;
                RigidBody.drag = 0f; // the flying does its own slowing down
                HideModel();
                Vector3 forward = transform.forward;
                _bodyHeading = Mathf.Atan2(forward.x, forward.z);
                _aim.Reset(_bodyHeading);
                _windPhase = new Vector3(
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI),
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI),
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI));
                _camera.Reset(_aim, CameraPos.position);
            }
            catch (Exception ex)
            {
                FailFlight(ex);
            }
        }

        // Taking control as a bot: the flight model, with the aim starting where the drone faces, no camera and no
        // hidden model. BotDroneAutopilot sets the input and the aim with BotSteer from here on.
        private void StartBotFlight()
        {
            try
            {
                _flightFailed = false;
                _input = default;
                _height = 999f;
                RigidBody.drag = 0f; // the flying does its own slowing down
                Vector3 forward = transform.forward;
                _bodyHeading = Mathf.Atan2(forward.x, forward.z);
                _aim.Reset(_bodyHeading);
                _windPhase = new Vector3(
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI),
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI),
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI));
                IsBotPiloted = true;
            }
            catch (Exception ex)
            {
                FailFlight(ex);
            }
        }

        // A bot's stick and aim for the next physics step, in the mouse-aim flight model the player flies.
        public void BotSteer(FlightInput input, float aimYaw, float aimPitch)
        {
            if (!IsBotPiloted) return;
            _input = input;
            _aim.Yaw = FlightMath.WrapPi(aimYaw);
            _aim.Pitch = Mathf.Clamp(aimPitch, FlightAim.PitchMin, FlightAim.PitchMax);
        }

        // Hover on the spot: no stick, level aim.
        public void BotHold()
        {
            if (!IsBotPiloted) return;
            _input = default;
            _aim.Pitch = 0f;
        }

        // Each frame: read the input once, move the aim and the camera. A bot's autopilot sets the input itself.
        private void FlyFrame()
        {
            if (_flightFailed || IsBotPiloted) return;
            try
            {
                float dt = Time.deltaTime;
                _input = MotorCut ? default : DroneInput.ReadFlightInput();
                _aim.Apply(_input, _flight, dt);
                _camera.Update(_aim, CameraPos.position, _height, dt, Time.time, _flight);
            }
            catch (Exception ex)
            {
                FailFlight(ex);
            }
        }

        // Each physics step: push toward the wanted speed and tilt the body.
        private void FlyStep()
        {
            if (_flightFailed)
            {
                Thrust = 0f;
                return;
            }
            try
            {
                float dt = Time.fixedDeltaTime;
                _height = HeightAboveGround();

                bool powered = !MotorCut && BatteryResource != null && BatteryResource.Value > 0f && SignalController.HasSignal;
                if (!powered || (Grounded && !_input.Moving))
                {
                    // Motors idle: no force, so it sits on the ground or falls.
                    Thrust = Mathf.Lerp(Thrust, 0f, PropellerAccelerationSpeed * dt);
                    return;
                }

                Vector3 gravity = RigidBody.useGravity ? Physics.gravity : Vector3.zero;
                Vector3 velocity = RigidBody.velocity;
                Vector3 wind = FlightModel.Wind(Time.time, _windPhase, _height, _flight);
                Vector3 wanted = FlightModel.WantedVelocity(_input, _aim, velocity, Grounded, wind, _flight);
                Vector3 accel = FlightModel.Acceleration(wanted, velocity, dt, _flight);
                RigidBody.AddForce(accel - gravity, ForceMode.Acceleration);

                _bodyHeading = FlightMath.EaseAngle(_bodyHeading, _aim.Yaw, _flight.CameraFollow, dt);
                RigidBody.MoveRotation(FlightModel.BodyRotation(_bodyHeading, accel, gravity, _flight.MaxTiltDegrees));
                RigidBody.angularVelocity = Vector3.zero;

                Thrust = FlightModel.Thrust(accel, gravity, ThrustForce);
            }
            catch (Exception ex)
            {
                FailFlight(ex);
            }
        }

        private float HeightAboveGround()
        {
            return Physics.Raycast(RigidBody.position, Vector3.down, out RaycastHit hit, 50f, LayersMaskController.HighPolyWithTerrainMask)
                ? hit.distance
                : 999f;
        }

        // Only the pilot's view changes: the renderers draw shadows only until he lets go. The HUD is left alone.
        private void HideModel()
        {
            ShowModel();
            try
            {
                foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
                {
                    if (!part || (HudController && part.transform.IsChildOf(HudController.transform)))
                        continue;

                    _hiddenRenderers.Add(part);
                    _hiddenShadowModes.Add(part.shadowCastingMode);
                    part.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger?.LogError($"Could not hide the drone's model from the pilot; flying on. {ex}");
            }
        }

        private void ShowModel()
        {
            try
            {
                for (int i = 0; i < _hiddenRenderers.Count; i++)
                {
                    if (_hiddenRenderers[i])
                    {
                        _hiddenRenderers[i].shadowCastingMode = _hiddenShadowModes[i];
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger?.LogError($"Could not show the drone's model again. {ex}");
            }
            _hiddenRenderers.Clear();
            _hiddenShadowModes.Clear();
        }

        // Logged once per flight. The motors stop and it falls; the camera goes back to the drone's own.
        private void FailFlight(Exception ex)
        {
            _flightFailed = true;
            Thrust = 0f;
            Plugin.Logger?.LogError($"Mouse-aim flight stopped after an error; the drone will fall. {ex}");
        }
    }
}
