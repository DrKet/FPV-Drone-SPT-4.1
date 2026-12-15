using BepInEx.Configuration;
using FPVDroneModClient.Enum;
using FPVDroneModClient.Flight;
using FPVDroneModClient.Globals;
using FPVDroneModClient.Helpers;
using UnityEngine;

namespace FPVDroneModClient.Config
{
    // Sections "6. Defilade Flight" and "7. Defilade Flight Keybinds" (docs/defilade-flight.md).
    // The defaults come from FlightSettings, so there is one place for the numbers.
    public static class DefiladeFlightConfig
    {
        public static ConfigEntry<EFlightMode> FlightMode;
        public static ConfigEntry<float> CruiseSpeed;
        public static ConfigEntry<float> BoostSpeed;
        public static ConfigEntry<float> StrafeSpeed;
        public static ConfigEntry<float> ClimbSpeed;
        public static ConfigEntry<float> ReverseSpeed;
        public static ConfigEntry<float> Response;
        public static ConfigEntry<float> MaxAcceleration;
        public static ConfigEntry<float> Coast;
        public static ConfigEntry<float> MaxTilt;
        public static ConfigEntry<float> Wind;
        public static ConfigEntry<float> MouseSensitivity;
        public static ConfigEntry<bool> InvertMouseY;
        public static ConfigEntry<float> KeyTurnSpeed;
        public static ConfigEntry<float> KeyAimSpeed;
        public static ConfigEntry<float> CameraFollow;
        public static ConfigEntry<float> CameraLean;
        public static ConfigEntry<float> CameraDip;
        public static ConfigEntry<float> CameraShake;

        public static ConfigEntry<KeyCode> Forward;
        public static ConfigEntry<KeyCode> Back;
        public static ConfigEntry<KeyCode> Left;
        public static ConfigEntry<KeyCode> Right;
        public static ConfigEntry<KeyCode> Climb;
        public static ConfigEntry<KeyCode> Sink;
        public static ConfigEntry<KeyCode> Boost;
        public static ConfigEntry<KeyCode> TurnLeft;
        public static ConfigEntry<KeyCode> TurnRight;
        public static ConfigEntry<KeyCode> TurnLeft2;
        public static ConfigEntry<KeyCode> TurnRight2;
        public static ConfigEntry<KeyCode> AimUp;
        public static ConfigEntry<KeyCode> AimDown;

        public static void Bind(int order, string category, ConfigFile cfg)
        {
            string section = Category.Format(order, category);
            var d = new FlightSettings();
            int o = 1000;

            FlightMode = cfg.Bind(section, "Flight Mode", EFlightMode.Defilade, new ConfigDescription(
                "Defilade: the mouse aims, W flies toward the aim, and the drone holds still when no key is held. "
                + "Original: the mod's own flying. Applies the next time you take control.",
                null, new ConfigurationManagerAttributes { Order = o }));
            o -= 10;

            CruiseSpeed = Number(cfg, section, "Cruise Speed", d.CruiseSpeed, 1f, 60f, "Speed with W held, in m/s (19 = 68 km/h).", ref o);
            BoostSpeed = Number(cfg, section, "Boost Speed", d.BoostSpeed, 1f, 80f, "Speed with W and boost held, in m/s (33 = 119 km/h). Also the top speed.", ref o);
            StrafeSpeed = Number(cfg, section, "Strafe Speed", d.StrafeSpeed, 0f, 40f, "Sideways speed with A or D, in m/s.", ref o);
            ClimbSpeed = Number(cfg, section, "Climb Speed", d.ClimbSpeed, 0f, 30f, "Up and down speed with Space or C, in m/s.", ref o);
            ReverseSpeed = Number(cfg, section, "Reverse Speed", d.ReverseSpeed, 0f, 30f, "Backwards speed with S, in m/s.", ref o);
            Response = Number(cfg, section, "Response", d.Response, 0.05f, 3f, "Seconds to close the gap to the speed you ask for. Lower is snappier.", ref o);
            MaxAcceleration = Number(cfg, section, "Max Acceleration", d.MaxAcceleration, 1f, 100f, "Hardest it can speed up, slow down or turn, in m/s² (30 is about 3 g).", ref o);
            Coast = Number(cfg, section, "Coast", d.Coast, 0f, 1f, "Share of its level speed it keeps asking for with no move key held. Lower stops sooner.", ref o);
            MaxTilt = Number(cfg, section, "Max Tilt", d.MaxTiltDegrees, 0f, 80f, "Most the drone body tilts into its moves, in degrees.", ref o);
            Wind = Number(cfg, section, "Wind", d.Wind, 0f, 5f, "Strength of the wind wobble in m/s. 0 is calm.", ref o);
            MouseSensitivity = Number(cfg, section, "Mouse Sensitivity", d.MouseSensitivity, 0.05f, 10f, "Degrees of aim per mouse unit.", ref o);
            InvertMouseY = cfg.Bind(section, "Invert Mouse Y", d.InvertMouseY, new ConfigDescription(
                "Off: mouse up aims up.", null, new ConfigurationManagerAttributes { Order = o }));
            o -= 10;
            KeyTurnSpeed = Number(cfg, section, "Key Turn Speed", d.KeyTurnSpeed, 10f, 360f, "Degrees per second when turning with keys.", ref o);
            KeyAimSpeed = Number(cfg, section, "Key Aim Speed", d.KeyAimSpeed, 10f, 360f, "Degrees per second when aiming up or down with keys.", ref o);
            CameraFollow = Number(cfg, section, "Camera Follow", d.CameraFollow, 1f, 60f, "How quickly the view catches up with the aim, per second.", ref o);
            CameraLean = Number(cfg, section, "Camera Lean", d.CameraLean, 0f, 3f, "How much the view leans into sideways moves and turns. 0 is off.", ref o);
            CameraDip = Number(cfg, section, "Camera Dip", d.CameraDip, 0f, 3f, "How much the view dips when speeding up and lifts when braking. 0 is off.", ref o);
            CameraShake = Number(cfg, section, "Camera Shake", d.CameraShake, 0f, 3f, "How much the view shakes. 0 is off.", ref o);
        }

        public static void BindKeys(int order, string category, ConfigFile cfg)
        {
            string section = Category.Format(order, category);
            int o = 1000;
            Forward = Key(cfg, section, "Forward", KeyCode.W, "Fly toward the aim.", ref o);
            Back = Key(cfg, section, "Back", KeyCode.S, "Brake, then back away slowly.", ref o);
            Left = Key(cfg, section, "Left", KeyCode.A, "Slide left.", ref o);
            Right = Key(cfg, section, "Right", KeyCode.D, "Slide right.", ref o);
            Climb = Key(cfg, section, "Climb", KeyCode.Space, "Climb.", ref o);
            Sink = Key(cfg, section, "Sink", KeyCode.C, "Sink.", ref o);
            Boost = Key(cfg, section, "Boost", KeyCode.LeftShift, "Boost to diving speed.", ref o);
            TurnLeft = Key(cfg, section, "Turn Left", KeyCode.Q, "Turn left.", ref o);
            TurnRight = Key(cfg, section, "Turn Right", KeyCode.E, "Turn right.", ref o);
            TurnLeft2 = Key(cfg, section, "Turn Left 2", KeyCode.LeftArrow, "Turn left (second key).", ref o);
            TurnRight2 = Key(cfg, section, "Turn Right 2", KeyCode.RightArrow, "Turn right (second key).", ref o);
            AimUp = Key(cfg, section, "Aim Up", KeyCode.UpArrow, "Aim up.", ref o);
            AimDown = Key(cfg, section, "Aim Down", KeyCode.DownArrow, "Aim down.", ref o);
        }

        public static FlightSettings ToSettings()
        {
            return new FlightSettings
            {
                CruiseSpeed = CruiseSpeed.Value,
                BoostSpeed = BoostSpeed.Value,
                StrafeSpeed = StrafeSpeed.Value,
                ClimbSpeed = ClimbSpeed.Value,
                ReverseSpeed = ReverseSpeed.Value,
                Response = Response.Value,
                MaxAcceleration = MaxAcceleration.Value,
                Coast = Coast.Value,
                MaxTiltDegrees = MaxTilt.Value,
                Wind = Wind.Value,
                MouseSensitivity = MouseSensitivity.Value,
                InvertMouseY = InvertMouseY.Value,
                KeyTurnSpeed = KeyTurnSpeed.Value,
                KeyAimSpeed = KeyAimSpeed.Value,
                CameraFollow = CameraFollow.Value,
                CameraLean = CameraLean.Value,
                CameraDip = CameraDip.Value,
                CameraShake = CameraShake.Value
            };
        }

        private static ConfigEntry<float> Number(ConfigFile cfg, string section, string key, float value, float min, float max, string text, ref int order)
        {
            ConfigEntry<float> entry = cfg.Bind(section, key, value, new ConfigDescription(
                text, new AcceptableValueRange<float>(min, max), new ConfigurationManagerAttributes { Order = order }));
            order -= 10;
            return entry;
        }

        private static ConfigEntry<KeyCode> Key(ConfigFile cfg, string section, string key, KeyCode value, string text, ref int order)
        {
            ConfigEntry<KeyCode> entry = cfg.Bind(section, key, value, new ConfigDescription(
                text, null, new ConfigurationManagerAttributes { Order = order }));
            order -= 10;
            return entry;
        }
    }
}
