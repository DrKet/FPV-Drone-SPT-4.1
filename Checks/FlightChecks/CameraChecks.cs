using FPVDroneModClient.Flight;
using UnityEngine;

static class CameraChecks
{
    const float Dt = 1f / 60f;

    static FlightSettings NoShake() => new FlightSettings { CameraShake = 0f };

    static FlightCamera Started(FlightAim aim)
    {
        var camera = new FlightCamera();
        camera.Reset(aim, Vector3.zero);
        return camera;
    }

    public static void Run()
    {
        var s = new FlightSettings();

        var aim = AimChecks.Level();
        var follow = Started(aim);
        aim.Yaw = 1f;
        aim.Pitch = 0.4f;
        for (int i = 1; i <= 18; i++) follow.Update(aim, Vector3.zero, 50f, Dt, i * Dt, NoShake());
        Check.That("camera: reaches the aim within 0.3 s",
            Mathf.Abs(follow.Yaw - 1f) < 0.02f && Mathf.Abs(follow.Pitch - 0.4f) < 0.01f,
            follow.Yaw.ToString("F3") + " " + follow.Pitch.ToString("F3"));

        var still = AimChecks.Level();
        var sideways = Started(still);
        Quaternion r = Quaternion.identity;
        for (int i = 1; i <= 30; i++)
        {
            float t = i * Dt;
            r = sideways.Update(still, new Vector3(5f * t * t, 0f, 0f), 50f, Dt, t, NoShake());
        }
        Check.That("camera: accelerating right lowers the right side", (r * Vector3.right).y < -0.05f, (r * Vector3.right).ToString());

        var turning = AimChecks.Level();
        var turn = Started(turning);
        for (int i = 1; i <= 30; i++)
        {
            turning.Yaw = FlightMath.WrapPi(turning.Yaw + Dt);
            r = turn.Update(turning, Vector3.zero, 50f, Dt, i * Dt, NoShake());
        }
        Check.That("camera: turning right lowers the right side", (r * Vector3.right).y < -0.02f, (r * Vector3.right).ToString());

        var hard = AimChecks.Level();
        var leaning = Started(hard);
        float worst = 0f;
        for (int i = 1; i <= 120; i++)
        {
            float t = i * Dt;
            leaning.Update(hard, new Vector3(200f * t * t, 0f, 0f), 50f, Dt, t, s);
            worst = Mathf.Max(worst, Mathf.Abs(leaning.Lean));
        }
        Check.That("camera: never leans past 34 degrees", worst <= FlightCamera.LeanMax + 1e-4f, (worst * Mathf.Rad2Deg).ToString("F2"));

        var ahead = AimChecks.Level();
        var dipping = Started(ahead);
        for (int i = 1; i <= 30; i++)
        {
            float t = i * Dt;
            r = dipping.Update(ahead, new Vector3(0f, 0f, 5f * t * t), 50f, Dt, t, NoShake());
        }
        Check.That("camera: speeding up dips the view", (r * Vector3.forward).y < -0.05f, (r * Vector3.forward).ToString());

        var down = AimChecks.Level();
        down.Pitch = FlightAim.PitchMin;
        var steep = Started(down);
        for (int i = 1; i <= 60; i++)
        {
            float t = i * Dt;
            r = steep.Update(down, new Vector3(0f, 0f, 50f * t * t), 50f, Dt, t, NoShake());
        }
        // Aim -80 plus a full dip asks for -100 degrees; without the clamp at -86 the view would tip over backwards.
        Vector3 steepView = r * Vector3.forward;
        Check.That("camera: stops at -86 degrees and never tips over", steepView.z > 0f && steepView.y < -0.99f, steepView.ToString("F4"));

        float ShakeAt(float speed, float height)
        {
            var a = AimChecks.Level();
            var c = Started(a);
            for (int i = 1; i <= 10; i++) c.Update(a, new Vector3(0f, 0f, speed * i * Dt), height, Dt, i * Dt, s);
            return c.Shake;
        }
        Check.That("camera: shakes more at speed", ShakeAt(30f, 50f) > ShakeAt(0f, 50f) * 2f, ShakeAt(30f, 50f).ToString("F5"));
        Check.That("camera: shakes more near the ground", ShakeAt(0f, 1f) > ShakeAt(0f, 50f) * 2f, ShakeAt(0f, 1f).ToString("F5"));

        var off = new FlightSettings { CameraLean = 0f, CameraDip = 0f, CameraShake = 0f };
        var plain = AimChecks.Level();
        var quiet = Started(plain);
        for (int i = 1; i <= 30; i++)
        {
            float t = i * Dt;
            plain.Yaw += Dt;
            quiet.Update(plain, new Vector3(5f * t * t, 0f, 5f * t * t), 1f, Dt, t, off);
        }
        Check.That("camera: no lean, dip or shake at 0", quiet.Lean == 0f && quiet.Dip == 0f && quiet.Shake == 0f,
            quiet.Lean + " " + quiet.Dip + " " + quiet.Shake);

        var reset = new FlightCamera();
        var resetAim = AimChecks.Level();
        resetAim.Yaw = 0.5f;
        reset.Reset(resetAim, Vector3.zero);
        Vector3 resetNose = reset.Rotation * Vector3.forward;
        Check.That("camera: reset looks along the aim", (resetNose - resetAim.Nose).magnitude < 1e-4f, resetNose.ToString());
    }
}
