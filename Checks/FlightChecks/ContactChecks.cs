using System.IO;
using FPVDroneModClient.Flight;
using FPVDroneModClient.Helpers;
using UnityEngine;

// A contact payload goes off when its path since the last physics step touches a living player who isn't its pilot.
static class ContactChecks
{
    public static void Run()
    {
        bool moved = ContactRule.Stretch(new Vector3(0, 1, 0), new Vector3(0, 1, 0.6f), out var direction, out var distance);
        Check.That("contact: a 0.6 m step is checked along its whole length", moved && Mathf.Abs(distance - 0.6f) < 1e-4f, distance.ToString());
        Check.That("contact: ... in the direction it moved", (direction - Vector3.forward).magnitude < 1e-4f, direction.ToString());
        Check.That("contact: no movement, check where it is", !ContactRule.Stretch(Vector3.one, Vector3.one, out _, out var none) && none == 0f);

        Check.That("contact: a living bot counts", ContactRule.Counts(true, "bot", "pilot"));
        Check.That("contact: a dead one doesn't", !ContactRule.Counts(false, "bot", "pilot"));
        Check.That("contact: its own pilot doesn't", !ContactRule.Counts(true, "pilot", "pilot"));
        Check.That("contact: nobody known doesn't", !ContactRule.Counts(true, null, "pilot"));
        Check.That("contact: with no pilot known, a living bot still counts", ContactRule.Counts(true, "bot", null));

        // Why the path and not the moment: at boost speed a physics step (1/60 s) covers more than a body is wide,
        // so the payload can be in front of a bot at one step and past it at the next.
        Check.That("contact: at 40 m/s a step is wider than a body (0.7 m)", 40f / 60f - ContactRule.Radius * 2f > 0.3f);

        // George, 2026-12-22: a bot's armed drone that misses must go off where it hits, not bounce and come back.
        var fast = new Vector3(0, 0, 33f);
        var turned = fast + FlightModel.Acceleration(-fast, fast, 0.02f, new FlightSettings()) * 0.02f;
        Check.That("impact: the hardest the flying can change speed in one step is not a hit", !ContactRule.Impact(fast, turned));
        Check.That("impact: bouncing off the ground at dive speed is", ContactRule.Impact(new Vector3(0, -15f, 20f), new Vector3(0, 6f, 14f)));
        Check.That("impact: a shallow strike on the ground at speed is", ContactRule.Impact(new Vector3(20f, -4f, 0), new Vector3(19f, 0, 0)));
        Check.That("impact: stopped dead on a wall is", ContactRule.Impact(new Vector3(18f, 0, 0), Vector3.zero));
    }
}
