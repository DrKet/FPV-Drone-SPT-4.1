using FPVDroneModClient.Helpers;
using UnityEngine;

// The strike drone's lens: the middle stays put, the picture fills the screen, and points can be followed through it.
static class FisheyeChecks
{
    static bool Near(Vector2 a, Vector2 b, float by = 0.001f) => (a - b).magnitude <= by;

    public static void Run()
    {
        var middle = new Vector2(0.5f, 0.5f);
        Check.That("fisheye: strength 0 is no bend", FisheyeRules.Bend(0f) == 0f);
        Check.That("fisheye: strength is capped", FisheyeRules.Bend(5f) == FisheyeRules.MaxBend && FisheyeRules.Bend(-1f) == 0f);

        foreach (float strength in new[] { 0f, 0.25f, 0.5f, 1f })
        {
            float bend = FisheyeRules.Bend(strength);
            string at = " at " + strength;
            Check.That("fisheye: the middle stays put" + at, Near(FisheyeRules.Source(middle, bend), middle) && Near(FisheyeRules.Screen(middle, bend), middle));

            bool inside = true, back = true, grows = true;
            string worst = "";
            for (int i = 0; i <= 20; i++)
            {
                for (int j = 0; j <= 20; j++)
                {
                    var p = new Vector2(j / 20f, i / 20f);
                    Vector2 s = FisheyeRules.Source(p, bend);
                    if (s.x < -1e-5f || s.x > 1.00001f || s.y < -1e-5f || s.y > 1.00001f) inside = false;
                    if (!Near(FisheyeRules.Screen(s, bend), p)) { back = false; worst = p + " came back as " + FisheyeRules.Screen(s, bend); }
                    // Folded over = the picture is mirrored there: the area of a tiny step turns negative.
                    const float step = 0.002f;
                    Vector2 q = Vector2.Min(p, Vector2.one * (1f - step));
                    Vector2 o = FisheyeRules.Source(q, bend);
                    Vector2 dx = FisheyeRules.Source(q + new Vector2(step, 0f), bend) - o;
                    Vector2 dy = FisheyeRules.Source(q + new Vector2(0f, step), bend) - o;
                    if (dx.x * dy.y - dx.y * dy.x <= 0f) grows = false;
                }
            }
            Check.That("fisheye: no black corners, it never reads outside the picture" + at, inside);
            Check.That("fisheye: never folds over" + at, grows);
            Check.That("fisheye: a point can be followed through it" + at, back, worst);
        }

        float half = FisheyeRules.Bend(0.5f);
        Check.That("fisheye: things look bigger in the middle than in the corner",
            FisheyeRules.Magnify(middle, half) > 1.2f && Mathf.Abs(FisheyeRules.Magnify(Vector2.one, half) - 1f) < 0.001f);
        // A straight level line above the middle bows up: higher in the middle of the screen than at the sides.
        Check.That("fisheye: a straight line bows outward",
            FisheyeRules.Screen(new Vector2(0.5f, 0.7f), half).y > FisheyeRules.Screen(new Vector2(0.95f, 0.7f), half).y + 0.02f);
        Check.That("fisheye: off the side of the picture stays off the screen", FisheyeRules.Screen(new Vector2(1.2f, 0.5f), half).x > 1f);
    }
}
