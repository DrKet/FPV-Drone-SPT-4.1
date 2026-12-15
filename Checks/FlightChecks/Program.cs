static class Program
{
    static int Main()
    {
        AimChecks.Run();
        ModelChecks.Run();
        CameraChecks.Run();
        return Check.Finish();
    }
}
