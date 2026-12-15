using System.Collections.Generic;
using FPVDroneModClient.Helpers;

// Which drone becomes yours when yours is gone: the last one picked or dropped that can still be flown.
static class PairingChecks
{
    class Drone
    {
        public string Name;
        public bool Out = true;
        public override string ToString() => Name;
    }

    static string Next(List<Drone> paired) => DronePairing.PickNext(paired, d => d.Out)?.Name ?? "none";

    public static void Run()
    {
        var a = new Drone { Name = "a" };
        var b = new Drone { Name = "b" };
        var c = new Drone { Name = "c" };

        Check.That("pairing: no drones, none", Next(new List<Drone>()) == "none");
        Check.That("pairing: no list, none", DronePairing.PickNext<Drone>(null, d => true) == null);
        Check.That("pairing: the last one picked or dropped", Next(new List<Drone> { a, b, c }) == "c", Next(new List<Drone> { a, b, c }));

        c.Out = false;
        Check.That("pairing: skips one that is gone", Next(new List<Drone> { a, b, c }) == "b", Next(new List<Drone> { a, b, c }));
        Check.That("pairing: a drone picked again counts from then", Next(new List<Drone> { a, b, c, a }) == "a", Next(new List<Drone> { a, b, c, a }));
        Check.That("pairing: skips empty entries", Next(new List<Drone> { a, null }) == "a");

        a.Out = false;
        b.Out = false;
        Check.That("pairing: all gone, none", Next(new List<Drone> { a, b, c }) == "none");
    }
}
