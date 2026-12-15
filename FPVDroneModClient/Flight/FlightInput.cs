namespace FPVDroneModClient.Flight
{
    // One frame of the pilot's input. Axes run from -1 to 1.
    public struct FlightInput
    {
        public float Forward; // W +, S -
        public float Side;    // D +, A -
        public float Climb;   // Space +, C -
        public bool Boost;
        public float Turn;    // E or the right arrow +
        public float Aim;     // the up arrow +
        public float MouseX;  // Unity "Mouse X", right +
        public float MouseY;  // Unity "Mouse Y", up +

        public bool Moving => Forward != 0f || Side != 0f || Climb != 0f;
    }
}
