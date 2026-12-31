using FPVDroneModServer.Services;

// Which bots may carry strike drones (docs/pmc-strike-drones.md).
static class PmcKitChecks
{
    public static void Run()
    {
        Check.That("pmc kit: a BEAR on Customs", PmcDroneRules.MayCarry(true, "pmcBEAR", 20, "bigmap", 15));
        Check.That("pmc kit: a USEC, whatever the case", PmcDroneRules.MayCarry(true, "pmcusec", 15, "Woods", 15));
        Check.That("pmc kit: map unknown is allowed", PmcDroneRules.MayCarry(true, "pmcBEAR", 20, null, 15));
        Check.That("pmc kit: too low a level", !PmcDroneRules.MayCarry(true, "pmcBEAR", 14, "bigmap", 15));
        foreach (string map in new[] { "factory4_day", "factory4_night", "laboratory", "Labyrinth" })
            Check.That("pmc kit: no sky on " + map, !PmcDroneRules.MayCarry(true, "pmcUSEC", 40, map, 15));
        foreach (string role in new[] { "assault", "pmcBot", "exUsec", "bossKnight", "senezhDroneOperator", null })
            Check.That("pmc kit: not for " + role, !PmcDroneRules.MayCarry(true, role, 40, "bigmap", 15));
        Check.That("pmc kit: only real PMCs", !PmcDroneRules.MayCarry(false, "pmcBEAR", 40, "bigmap", 15));
    }
}
