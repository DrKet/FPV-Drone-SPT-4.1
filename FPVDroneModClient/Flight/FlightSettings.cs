namespace FPVDroneModClient.Flight
{
    // The numbers behind Defilade flight (docs/defilade-flight.md). The defaults are Defilade's own tuning;
    // DefiladeFlightConfig fills them from the F12 settings.
    public sealed class FlightSettings
    {
        public float CruiseSpeed = 19f;       // m/s with W
        public float BoostSpeed = 33f;        // m/s with W and boost; also the top speed
        public float StrafeSpeed = 9f;        // m/s with A or D
        public float ClimbSpeed = 7f;         // m/s with Space or C
        public float ReverseSpeed = 5f;       // m/s with S
        public float Response = 0.42f;        // seconds to close the gap to the wanted speed
        public float MaxAcceleration = 30f;   // m/s²
        public float Coast = 0.55f;           // share of level speed still wanted with no move key held
        public float MaxTiltDegrees = 48f;
        public float Wind = 0.7f;             // m/s; 0 is calm
        public float MouseSensitivity = 1.5f; // degrees per Unity mouse unit
        public bool InvertMouseY;
        public float KeyTurnSpeed = 109f;     // degrees per second
        public float KeyAimSpeed = 69f;       // degrees per second
        public float CameraFollow = 15f;      // per second
        public float CameraLean = 1f;         // multipliers; 0 turns one off
        public float CameraDip = 1f;
        public float CameraShake = 1f;
    }
}
