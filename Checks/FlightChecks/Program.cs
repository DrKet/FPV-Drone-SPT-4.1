static class Program
{
    static int Main()
    {
        AimChecks.Run();
        ModelChecks.Run();
        CameraChecks.Run();
        PairingChecks.Run();
        ContactChecks.Run();
        JammingChecks.Run();
        BotAiChecks.Run();
        FisheyeChecks.Run();
        PmcKitChecks.Run();
        PmcStrikeChecks.Run();
        return Check.Finish();
    }
}
