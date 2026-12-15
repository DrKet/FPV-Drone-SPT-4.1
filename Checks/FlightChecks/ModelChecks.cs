using System;
using FPVDroneModClient.Flight;
using UnityEngine;

static class ModelChecks
{
    const float Dt = 0.02f;
    static readonly Vector3 G = new Vector3(0f, -9.81f, 0f);

    static float Deg(float radians) => radians * Mathf.Rad2Deg;
    static FlightSettings Calm() => new FlightSettings { Wind = 0f };

    // Steps the drone the way FPVDroneController does: the force cancels gravity, so the net acceleration is a.
    static Vector3 Fly(FlightInput input, FlightAim aim, Vector3 velocity, float seconds, FlightSettings s)
    {
        int steps = Mathf.RoundToInt(seconds / Dt);
        for (int i = 0; i < steps; i++)
        {
            Vector3 wanted = FlightModel.WantedVelocity(input, aim, velocity, false, Vector3.zero, s);
            velocity += FlightModel.Acceleration(wanted, velocity, Dt, s) * Dt;
        }
        return velocity;
    }

    public static void Run()
    {
        Hover();
        Speeds();
        Dive();
        Coast();
        Brake();
        Limits();
        Body();
        Ground();
        Wind();
    }

    static void Hover()
    {
        var s = Calm();
        Vector3 wanted = FlightModel.WantedVelocity(default, AimChecks.Level(), Vector3.zero, false, Vector3.zero, s);
        Vector3 a = FlightModel.Acceleration(wanted, Vector3.zero, Dt, s);
        Check.That("hover: no input at rest asks for nothing", a.magnitude < 1e-5f, a.ToString());
        float thrust = FlightModel.Thrust(a, G, 25f);
        Check.That("hover: thrust 0.39", Mathf.Abs(thrust - 0.3924f) < 0.002f, thrust.ToString("F4"));
        Vector3 up = FlightModel.BodyUp(a, G, 48f);
        Check.That("hover: body upright", Vector3.Dot(up, Vector3.up) > 0.9999f, up.ToString());
    }

    static void Speeds()
    {
        var s = Calm();
        void Reach(string name, FlightInput input, float expected)
        {
            Vector3 v = Fly(input, AimChecks.Level(), Vector3.zero, 5f, s);
            Check.That("speed: " + name, Mathf.Abs(v.magnitude - expected) < 0.15f, v.magnitude.ToString("F2"));
        }
        Reach("cruise 19", new FlightInput { Forward = 1f }, 19f);
        Reach("boost 33", new FlightInput { Forward = 1f, Boost = true }, 33f);
        Reach("sideways 9", new FlightInput { Side = 1f }, 9f);
        Reach("climb 7", new FlightInput { Climb = 1f }, 7f);
        Reach("backwards 5", new FlightInput { Forward = -1f }, 5f);

        Vector3 right = Fly(new FlightInput { Side = 1f }, AimChecks.Level(), Vector3.zero, 5f, s);
        Check.That("speed: D goes right", right.x > 8.8f, right.ToString());
        Vector3 back = Fly(new FlightInput { Forward = -1f }, AimChecks.Level(), Vector3.zero, 5f, s);
        Check.That("speed: S goes back", back.z < -4.8f, back.ToString());
        Vector3 sink = Fly(new FlightInput { Climb = -1f }, AimChecks.Level(), Vector3.zero, 5f, s);
        Check.That("speed: C sinks", sink.y < -6.8f, sink.ToString());
    }

    static void Dive()
    {
        var aim = AimChecks.Level();
        aim.Pitch = FlightAim.PitchMin;
        Vector3 v = Fly(new FlightInput { Forward = 1f }, aim, Vector3.zero, 3f, Calm());
        Check.That("dive: aiming down with W falls faster than 15 m/s", v.y < -15f, v.ToString());
    }

    static void Coast()
    {
        var s = Calm();
        var start = new Vector3(0f, 0f, 19f);
        Vector3 after1 = Fly(default, AimChecks.Level(), start, 1f, s);
        Check.That("coast: at most 40% left after 1 s", after1.magnitude <= 0.4f * 19f, after1.magnitude.ToString("F2"));
        Vector3 after35 = Fly(default, AimChecks.Level(), start, 3.5f, s);
        Check.That("coast: under 0.6 m/s after 3.5 s", after35.magnitude < 0.6f, after35.magnitude.ToString("F2"));
        Check.That("coast: height unchanged", Mathf.Abs(after35.y) < 1e-4f, after35.y.ToString("F5"));
    }

    static void Brake()
    {
        var s = Calm();
        var input = new FlightInput { Forward = -1f };
        Vector3 v = new Vector3(0f, 0f, 19f);
        float t = 0f;
        while (v.z > 0f && t < 3f)
        {
            v = Fly(input, AimChecks.Level(), v, Dt, s);
            t += Dt;
        }
        Check.That("brake: S stops from 19 m/s in under 0.8 s", t < 0.8f, t.ToString("F2"));
    }

    static void Limits()
    {
        var s = Calm();
        var rng = new System.Random(1);
        var aim = AimChecks.Level();
        Vector3 v = Vector3.zero;
        float maxA = 0f, maxV = 0f;
        for (int i = 0; i < 10000; i++)
        {
            if (i % 25 == 0)
            {
                aim.Yaw = (float)(rng.NextDouble() * 2.0 * Math.PI - Math.PI);
                aim.Pitch = Mathf.Lerp(FlightAim.PitchMin, FlightAim.PitchMax, (float)rng.NextDouble());
            }
            var input = new FlightInput
            {
                Forward = rng.Next(3) - 1,
                Side = rng.Next(3) - 1,
                Climb = rng.Next(3) - 1,
                Boost = rng.Next(2) == 0
            };
            Vector3 wanted = FlightModel.WantedVelocity(input, aim, v, false, Vector3.zero, s);
            Vector3 a = FlightModel.Acceleration(wanted, v, Dt, s);
            v += a * Dt;
            maxA = Mathf.Max(maxA, a.magnitude);
            maxV = Mathf.Max(maxV, v.magnitude);
        }
        Check.That("limits: never accelerates past 30 m/s²", maxA <= 30.001f, maxA.ToString("F3"));
        Check.That("limits: never flies past 33 m/s", maxV <= 33.001f, maxV.ToString("F3"));

        Vector3 slow = FlightModel.Acceleration(Vector3.zero, new Vector3(60f, 0f, 0f), Dt, s);
        Check.That("limits: knocked past top speed, it slows at most 30 m/s²", slow.magnitude <= 30.001f, slow.magnitude.ToString("F3"));
    }

    static void Body()
    {
        var rng = new System.Random(2);
        float worst = 0f;
        for (int i = 0; i < 2000; i++)
        {
            var a = new Vector3((float)(rng.NextDouble() * 60 - 30), (float)(rng.NextDouble() * 60 - 30), (float)(rng.NextDouble() * 60 - 30));
            Vector3 up = FlightModel.BodyUp(a, G, 48f);
            worst = Mathf.Max(worst, Deg(Mathf.Acos(Mathf.Clamp(up.y, -1f, 1f))));
        }
        Check.That("body: never tilts past 48 degrees", worst <= 48.01f, worst.ToString("F2"));

        Vector3 nose = FlightModel.BodyRotation(0f, new Vector3(0f, 0f, 10f), G, 48f) * Vector3.forward;
        Check.That("body: speeding up tips the nose down", nose.y < -0.1f, nose.ToString());

        Vector3 rightSide = FlightModel.BodyRotation(0f, new Vector3(10f, 0f, 0f), G, 48f) * Vector3.right;
        Check.That("body: accelerating right lowers the right side", rightSide.y < -0.1f, rightSide.ToString());

        Vector3 facing = FlightModel.BodyRotation(Mathf.PI / 2f, Vector3.zero, G, 48f) * Vector3.forward;
        Check.That("body: faces its heading", Vector3.Dot(facing, Vector3.right) > 0.999f, facing.ToString());

        float full = FlightModel.Thrust(new Vector3(0f, 30f, 0f), G, 25f);
        Check.That("body: thrust stays within 0 and 1", full == 1f && FlightModel.Thrust(G, G, 25f) == 0f, full.ToString("F2"));
    }

    static void Ground()
    {
        var s = Calm();
        var aim = AimChecks.Level();
        aim.Pitch = FlightAim.PitchMin;
        Vector3 w = FlightModel.WantedVelocity(new FlightInput { Forward = 1f, Climb = -1f }, aim, Vector3.zero, true, new Vector3(0f, -3f, 0f), s);
        Check.That("ground: never asks to go down while touching the ground", w.y >= 0f, w.ToString());
    }

    static void Wind()
    {
        var s = new FlightSettings();
        var phase = new Vector3(0.3f, 1.7f, 4.1f);
        float most = 0f, mostLow = 0f;
        for (int i = 0; i < 20000; i++)
        {
            float t = i * 0.01f;
            most = Mathf.Max(most, FlightModel.Wind(t, phase, 10f, s).magnitude);
            mostLow = Mathf.Max(mostLow, FlightModel.Wind(t, phase, 1f, s).magnitude);
        }
        Check.That("wind: within 1.52 m/s and not nothing", most <= 1.52f && most > 0.3f, most.ToString("F2"));
        Check.That("wind: 2.5 times stronger below 2.5 m", Mathf.Abs(mostLow - most * 2.5f) < 1e-3f, mostLow.ToString("F2"));
        Check.That("wind: none at 0", FlightModel.Wind(3f, phase, 10f, Calm()) == Vector3.zero);
    }
}
