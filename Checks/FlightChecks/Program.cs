static class Program
{
    static int Main()
    {
        AimChecks.Run();
        ModelChecks.Run();
        return Check.Finish();
    }
}
