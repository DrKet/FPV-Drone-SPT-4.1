using System;

static class Check
{
    static int bad, total;

    public static void That(string name, bool ok, string detail = "")
    {
        total++;
        if (ok) return;
        bad++;
        Console.WriteLine("FAIL " + name + (detail.Length > 0 ? " (" + detail + ")" : ""));
    }

    public static int Finish()
    {
        Console.WriteLine(bad == 0 ? "ALL PASS (" + total + " checks)" : bad + " FAILED of " + total);
        return bad == 0 ? 0 : 1;
    }
}
