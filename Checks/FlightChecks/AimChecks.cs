using FPVDroneModClient.Flight;
using UnityEngine;

static class AimChecks
{
    const float Dt = 0.02f;

    static float Deg(float radians) => radians * Mathf.Rad2Deg;

    public static FlightAim Level()
    {
        var aim = new FlightAim();
        aim.Reset(0f);
        aim.Pitch = 0f;
        return aim;
    }

    public static void Run()
    {
        Defaults();
        Rotations();
        Aim();
    }

    static void Defaults()
    {
        var s = new FlightSettings();
        Check.That("settings: the design's numbers by default",
            s.CruiseSpeed == 19f && s.BoostSpeed == 33f && s.StrafeSpeed == 9f && s.ClimbSpeed == 7f
            && s.ReverseSpeed == 5f && s.Response == 0.42f && s.MaxAcceleration == 30f && s.Coast == 0.55f
            && s.MaxTiltDegrees == 48f && s.Wind == 0.7f && s.MouseSensitivity == 1.5f && !s.InvertMouseY
            && s.KeyTurnSpeed == 109f && s.KeyAimSpeed == 69f && s.CameraFollow == 15f && s.CameraLean == 1f
            && s.CameraDip == 1f && s.CameraShake == 1f);
    }

    static void Rotations()
    {
        var rng = new System.Random(3);
        float worst = 0f;
        for (int i = 0; i < 1000; i++)
        {
            var aim = new FlightAim
            {
                Yaw = (float)(rng.NextDouble() * 6.2 - 3.1),
                Pitch = (float)(rng.NextDouble() * 2.4 - 1.4)
            };
            Vector3 viaRotation = FlightMath.YawPitchRoll(aim.Yaw, aim.Pitch, 0f) * Vector3.forward;
            worst = Mathf.Max(worst, (viaRotation - aim.Nose).magnitude);
        }
        Check.That("math: the yaw-pitch rotation points along the nose", worst < 1e-4f, worst.ToString("E2"));

        Vector3 rolled = FlightMath.YawPitchRoll(0f, 0f, 0.3f) * Vector3.right;
        Check.That("math: a positive roll lowers the right side", rolled.y < -0.29f, rolled.ToString());

        Vector3 turnedRight = FlightMath.Yaw(Mathf.PI / 2f) * Vector3.forward;
        Check.That("math: a positive yaw turns right", turnedRight.x > 0.999f, turnedRight.ToString());

        Vector3 target = new Vector3(0.3f, 0.8f, -0.5f).normalized;
        Vector3 turned = FlightMath.FromTo(Vector3.up, target) * Vector3.up;
        Check.That("math: from-to turns up onto the target", (turned - target).magnitude < 1e-4f, turned.ToString());

        Vector3 flipped = FlightMath.FromTo(Vector3.up, Vector3.down) * Vector3.up;
        Check.That("math: from-to handles opposite vectors", (flipped - Vector3.down).magnitude < 1e-4f, flipped.ToString());

        Vector3 same = FlightMath.FromTo(Vector3.up, Vector3.up) * Vector3.forward;
        Check.That("math: from-to does nothing for equal vectors", (same - Vector3.forward).magnitude < 1e-6f, same.ToString());

        float wrapped = FlightMath.WrapPi(3f * Mathf.PI);
        Check.That("math: wrap keeps angles within half a turn", Mathf.Abs(Mathf.Abs(wrapped) - Mathf.PI) < 1e-4f, wrapped.ToString("F4"));

        float delta = FlightMath.AngleDelta(3f, -3f);
        Check.That("math: angle delta goes the short way", Mathf.Abs(delta - (2f * Mathf.PI - 6f)) < 1e-4f, delta.ToString("F4"));

        float eased = FlightMath.EaseAngle(3f, -3f, 15f, 1f);
        Check.That("math: eased angles cross the wrap the short way", Mathf.Abs(eased - (-3f)) < 1e-3f, eased.ToString("F4"));
    }

    static void Aim()
    {
        var s = new FlightSettings();

        var up = Level();
        up.Apply(new FlightInput { MouseY = 1f }, s, Dt);
        Check.That("aim: mouse up aims up", up.Pitch > 0f, Deg(up.Pitch).ToString("F2"));

        var inverted = Level();
        inverted.Apply(new FlightInput { MouseY = 1f }, new FlightSettings { InvertMouseY = true }, Dt);
        Check.That("aim: inverted, mouse up aims down", inverted.Pitch < 0f, Deg(inverted.Pitch).ToString("F2"));

        var right = Level();
        right.Apply(new FlightInput { MouseX = 1f }, s, Dt);
        Check.That("aim: mouse right turns right", right.Yaw > 0f && right.Flat.x > 0f, right.Flat.ToString());

        var low = Level();
        low.Apply(new FlightInput { MouseY = -1000f }, s, Dt);
        Check.That("aim: stops at -80 degrees", Mathf.Abs(Deg(low.Pitch) + 80f) < 0.01f, Deg(low.Pitch).ToString("F2"));

        var high = Level();
        high.Apply(new FlightInput { MouseY = 1000f }, s, Dt);
        Check.That("aim: stops at +34 degrees", Mathf.Abs(Deg(high.Pitch) - 34f) < 0.01f, Deg(high.Pitch).ToString("F2"));

        var wrap = Level();
        wrap.Yaw = Mathf.PI - 0.01f;
        wrap.Apply(new FlightInput { Turn = 1f }, s, 0.1f);
        Check.That("aim: yaw wraps", wrap.Yaw < 0f && wrap.Yaw > -Mathf.PI, wrap.Yaw.ToString("F3"));

        var key = Level();
        for (int i = 0; i < 50; i++) key.Apply(new FlightInput { Turn = 1f }, s, Dt);
        Check.That("aim: E held 1 s turns 109 degrees", Mathf.Abs(Deg(key.Yaw) - 109f) < 0.1f, Deg(key.Yaw).ToString("F2"));

        var arrows = Level();
        for (int i = 0; i < 25; i++) arrows.Apply(new FlightInput { Aim = 1f }, s, Dt);
        Check.That("aim: up arrow held 0.5 s aims 34.5 degrees up, stopped at 34",
            Mathf.Abs(Deg(arrows.Pitch) - 34f) < 0.01f, Deg(arrows.Pitch).ToString("F2"));

        var start = new FlightAim();
        start.Reset(1f);
        Check.That("aim: taking control keeps the heading and aims 17 degrees down",
            Mathf.Abs(start.Yaw - 1f) < 1e-5f && Mathf.Abs(Deg(start.Pitch) + 17f) < 0.01f,
            start.Yaw.ToString("F3") + " " + Deg(start.Pitch).ToString("F2"));

        var level = Level();
        Check.That("aim: nose, flat and right agree at yaw 0",
            (level.Nose - Vector3.forward).magnitude < 1e-6f && (level.Flat - Vector3.forward).magnitude < 1e-6f
            && (level.Right - Vector3.right).magnitude < 1e-6f);
    }
}
