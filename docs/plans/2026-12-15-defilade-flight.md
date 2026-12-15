# Defilade Flight Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give the FPV drone a second way of flying, "Defilade flight": the mouse aims, W flies toward the aim, the drone
holds still when no key is held, and the camera leans and dips with its moves. The mod's original flying stays as a setting.

**Architecture:** The flight math lives in five plain C# files under `FPVDroneModClient/Flight/` that use only Unity's
managed math, so a console project (`Checks/FlightChecks`) can test them outside the game. `FPVDroneController` uses
them when the new `Flight Mode` setting is Defilade: each frame it reads the input once and moves the aim and camera,
each physics step it pushes the rigidbody toward the wanted speed and tilts the body. `CameraPositionPatch` shows the
flight camera's rotation. Everything for Original flight and the recon drone stays as it is.

**Tech Stack:** C# (netstandard2.1, LangVersion latest), Unity 2022.3 (`UnityEngine.Modules` 2022.3.43), BepInEx 5
config, SPT 4.1.6 dev install. Checks: .NET 10 console referencing the dev install's `UnityEngine.CoreModule.dll`.

The design is `docs/defilade-flight.md` (approved by George 2026-12-15). Read it first.

## Global Constraints

- Repo: `E:\SPT ALL\SPT MOD Dev\Dev\SPTFPVDroneMod`, local git only (no remote, never push). Base commit 4607df9 is
  peinwastaken's untouched `4.1-dev` at 20a6e69.
- Install only into the dev install `E:\SPT ALL\SPT MOD Dev`. Never `E:\SPT ALL\4`.
- Don't install while the game or the server runs: `tasklist //FI "IMAGENAME eq EscapeFromTarkov.exe" //NH` and
  `tasklist //FI "IMAGENAME eq SPT.Server.exe" //NH` must both say no tasks are running.
- With Flight Mode = Original the FPV drone behaves exactly as before. The recon drone (`ReconDroneController`,
  `ReconBindsConfig`, `ReconDroneConfig`) is not touched.
- Existing config sections keep their numbers 0 to 5. The new sections are `6. Defilade Flight` and
  `7. Defilade Flight Keybinds`.
- `Flight/*.cs` use only `Vector3`, `Mathf`, and `Quaternion`'s constructor, `identity` and multiplication.
  Checked 2026-12-15 in a .NET 10 console: `Quaternion.Euler`, `AngleAxis`, `LookRotation`, `Inverse` and
  `eulerAngles` throw `SecurityException` outside the game (engine calls); the rest above runs.
- No Defilade code is copied. Its tuning numbers are the defaults.
- An error in Defilade flight is logged once per flight with `Plugin.Logger.LogError`, the drone's motors stop and it
  falls, and the game keeps running.
- Commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Git prints "LF will be replaced
  by CRLF" warnings on every add; they are harmless (filter with `2>&1 | grep -v "LF will be"`).

Commands used below (run from Git Bash):
- Checks: `cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod/Checks/FlightChecks" && dotnet build -c Release -v q 2>&1 | grep -E " error |rror\(s\)" | sed 's/\[.*//' | sort -u | head; ./bin/Release/net10.0/FlightChecks.exe`
- Client build into a scratch folder (nothing installed):
  `cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod" && dotnet build FPVDroneModClient/FPVDroneModClient.csproj -c Release -v q -p:SPTPath="C:/Users/gtdal/AppData/Local/Temp/claude/s/182019032462/scratchpad/droneinstall" -p:SolutionDir="E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod/" 2>&1 | grep -E " error |rror\(s\)" | sed 's/\[.*//' | sort -u`
  (The project's game references are relative paths, so `SPTPath` only decides where `Directory.Build.targets` copies
  the result. `SolutionDir` keeps its `Release` copy in the repo's ignored `Release/`.)

---

### Task 1: Aim, rotation helpers, settings, and the checks project

**Files:**
- Create: `Checks/Directory.Build.props`, `Checks/Directory.Build.targets` (empty, so the repo's copy-to-SPT targets
  don't apply to the checks)
- Create: `Checks/FlightChecks/FlightChecks.csproj`, `Checks/FlightChecks/Check.cs`, `Checks/FlightChecks/Program.cs`,
  `Checks/FlightChecks/AimChecks.cs`
- Create: `FPVDroneModClient/Flight/FlightSettings.cs`, `FPVDroneModClient/Flight/FlightInput.cs`,
  `FPVDroneModClient/Flight/FlightMath.cs`, `FPVDroneModClient/Flight/FlightAim.cs`

**Interfaces:**
- Produces:
  - `FlightSettings` (sealed class, public float fields with defaults: `CruiseSpeed` 19, `BoostSpeed` 33, `StrafeSpeed` 9,
    `ClimbSpeed` 7, `ReverseSpeed` 5, `Response` 0.42, `MaxAcceleration` 30, `Coast` 0.55, `MaxTiltDegrees` 48, `Wind` 0.7,
    `MouseSensitivity` 1.5, `KeyTurnSpeed` 109, `KeyAimSpeed` 69, `CameraFollow` 15, `CameraLean` 1, `CameraDip` 1,
    `CameraShake` 1; bool `InvertMouseY` false).
  - `FlightInput` (struct: float `Forward`, `Side`, `Climb`, `Turn`, `Aim`, `MouseX`, `MouseY`; bool `Boost`;
    property bool `Moving`).
  - `FlightMath` (static): `float Ease(float rate, float dt)`, `float WrapPi(float radians)`,
    `float AngleDelta(float from, float to)`, `float EaseAngle(float from, float to, float rate, float dt)`,
    `Quaternion AxisAngle(Vector3 axis, float radians)`, `Quaternion Yaw(float radians)`,
    `Quaternion YawPitchRoll(float yaw, float pitch, float rollRight)`, `Quaternion FromTo(Vector3 from, Vector3 to)`.
  - `FlightAim` (sealed class): consts `PitchMin`, `PitchMax`, `StartPitch` (radians); fields float `Yaw`, `Pitch`;
    properties `Vector3 Nose`, `Flat`, `Right`; `void Reset(float heading)`;
    `void Apply(FlightInput input, FlightSettings settings, float dt)`.
  - Checks: `Check.That(string name, bool ok, string detail = "")`, `int Check.Finish()`, `AimChecks.Level()` (a
    `FlightAim` at yaw 0, pitch 0).
  - All in namespace `FPVDroneModClient.Flight`. Checks are in the global namespace.

- [ ] **Step 1: Write the checks project and the aim checks**

`Checks/Directory.Build.props`:
```xml
<Project>
</Project>
```

`Checks/Directory.Build.targets`:
```xml
<Project>
</Project>
```

`Checks/FlightChecks/FlightChecks.csproj`:
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>disable</Nullable>
    <NoWarn>$(NoWarn);MSB3277</NoWarn>
    <SptPath Condition="'$(SptPath)' == ''">E:\SPT ALL\SPT MOD Dev</SptPath>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="..\..\FPVDroneModClient\Flight\*.cs" Link="Flight\%(Filename)%(Extension)" />
    <Reference Include="UnityEngine.CoreModule">
      <HintPath>$(SptPath)\EscapeFromTarkov_Data\Managed\UnityEngine.CoreModule.dll</HintPath>
    </Reference>
  </ItemGroup>
</Project>
```

`Checks/FlightChecks/Check.cs`:
```csharp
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
```

`Checks/FlightChecks/Program.cs`:
```csharp
static class Program
{
    static int Main()
    {
        AimChecks.Run();
        return Check.Finish();
    }
}
```

`Checks/FlightChecks/AimChecks.cs`:
```csharp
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
        Check.That("settings: Defilade's numbers by default",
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
```

- [ ] **Step 2: Run the checks to see them fail**

Run the Checks command from Global Constraints.
Expected: the build fails with errors like `CS0246: The type or namespace name 'FlightAim' could not be found` and
`FlightChecks.exe` doesn't exist.

- [ ] **Step 3: Write the four Flight files**

`FPVDroneModClient/Flight/FlightSettings.cs`:
```csharp
namespace FPVDroneModClient.Flight
{
    // The numbers behind Defilade flight (docs/defilade-flight.md). The defaults are Defilade's own tuning;
    // DefiladeFlightConfig fills them from the F12 settings.
    public sealed class FlightSettings
    {
        public float CruiseSpeed = 19f;       // m/s with W
        public float BoostSpeed = 33f;        // m/s with W and boost; also the top speed
        public float StrafeSpeed = 9f;        // m/s with A or D
        public float ClimbSpeed = 7f;         // m/s with Space or C
        public float ReverseSpeed = 5f;       // m/s with S
        public float Response = 0.42f;        // seconds to close the gap to the wanted speed
        public float MaxAcceleration = 30f;   // m/s²
        public float Coast = 0.55f;           // share of level speed still wanted with no move key held
        public float MaxTiltDegrees = 48f;
        public float Wind = 0.7f;             // m/s; 0 is calm
        public float MouseSensitivity = 1.5f; // degrees per Unity mouse unit
        public bool InvertMouseY;
        public float KeyTurnSpeed = 109f;     // degrees per second
        public float KeyAimSpeed = 69f;       // degrees per second
        public float CameraFollow = 15f;      // per second
        public float CameraLean = 1f;         // multipliers; 0 turns one off
        public float CameraDip = 1f;
        public float CameraShake = 1f;
    }
}
```

`FPVDroneModClient/Flight/FlightInput.cs`:
```csharp
namespace FPVDroneModClient.Flight
{
    // One frame of the pilot's input. Axes run from -1 to 1.
    public struct FlightInput
    {
        public float Forward; // W +, S -
        public float Side;    // D +, A -
        public float Climb;   // Space +, C -
        public bool Boost;
        public float Turn;    // E or the right arrow +
        public float Aim;     // the up arrow +
        public float MouseX;  // Unity "Mouse X", right +
        public float MouseY;  // Unity "Mouse Y", up +

        public bool Moving => Forward != 0f || Side != 0f || Climb != 0f;
    }
}
```

`FPVDroneModClient/Flight/FlightMath.cs`:
```csharp
using UnityEngine;

namespace FPVDroneModClient.Flight
{
    // Angle and rotation helpers in plain C#. Quaternion.Euler, AngleAxis, LookRotation and Inverse are engine
    // calls that throw outside the game (checked 2026-12-15), and Checks/FlightChecks runs outside it.
    // Unity is left-handed with +Y up and +Z forward: a positive yaw turns right.
    public static class FlightMath
    {
        // Share of a gap closed in dt when easing at rate per second.
        public static float Ease(float rate, float dt)
        {
            return 1f - Mathf.Exp(-rate * dt);
        }

        public static float WrapPi(float radians)
        {
            return Mathf.Repeat(radians + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
        }

        public static float AngleDelta(float from, float to)
        {
            return WrapPi(to - from);
        }

        public static float EaseAngle(float from, float to, float rate, float dt)
        {
            return WrapPi(from + AngleDelta(from, to) * Ease(rate, dt));
        }

        public static Quaternion AxisAngle(Vector3 axis, float radians)
        {
            Vector3 a = axis.normalized;
            float s = Mathf.Sin(radians * 0.5f);
            return new Quaternion(a.x * s, a.y * s, a.z * s, Mathf.Cos(radians * 0.5f));
        }

        public static Quaternion Yaw(float radians)
        {
            return AxisAngle(Vector3.up, radians);
        }

        // Yaw (right +), then pitch (up +), then roll (right side down +). A rotation about +X by a positive
        // angle tips the nose down, and one about +Z lifts the right side, hence the minus signs.
        public static Quaternion YawPitchRoll(float yaw, float pitch, float rollRight)
        {
            return Yaw(yaw) * AxisAngle(Vector3.right, -pitch) * AxisAngle(Vector3.forward, -rollRight);
        }

        // The shortest rotation that turns from onto to.
        public static Quaternion FromTo(Vector3 from, Vector3 to)
        {
            Vector3 f = from.normalized;
            Vector3 t = to.normalized;
            float dot = Mathf.Clamp(Vector3.Dot(f, t), -1f, 1f);
            Vector3 axis = Vector3.Cross(f, t);
            if (axis.sqrMagnitude < 1e-12f)
            {
                if (dot > 0f) return Quaternion.identity;
                Vector3 side = Mathf.Abs(f.x) < 0.9f ? Vector3.right : Vector3.forward;
                return AxisAngle(Vector3.Cross(f, side), Mathf.PI);
            }
            return AxisAngle(axis, Mathf.Acos(dot));
        }
    }
}
```

`FPVDroneModClient/Flight/FlightAim.cs`:
```csharp
using UnityEngine;

namespace FPVDroneModClient.Flight
{
    // Where the pilot aims, in radians. Yaw turns right as it grows; pitch is up as it grows.
    public sealed class FlightAim
    {
        public const float PitchMin = -80f * Mathf.Deg2Rad;
        public const float PitchMax = 34f * Mathf.Deg2Rad;
        public const float StartPitch = -17f * Mathf.Deg2Rad;

        public float Yaw;
        public float Pitch;

        public Vector3 Nose => new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch));
        public Vector3 Flat => new Vector3(Mathf.Sin(Yaw), 0f, Mathf.Cos(Yaw));
        public Vector3 Right => new Vector3(Mathf.Cos(Yaw), 0f, -Mathf.Sin(Yaw));

        // Taking control: keep the drone's heading, aim a little down.
        public void Reset(float heading)
        {
            Yaw = FlightMath.WrapPi(heading);
            Pitch = StartPitch;
        }

        public void Apply(FlightInput input, FlightSettings settings, float dt)
        {
            float perUnit = settings.MouseSensitivity * Mathf.Deg2Rad;
            float invert = settings.InvertMouseY ? -1f : 1f;
            Yaw += input.MouseX * perUnit + input.Turn * settings.KeyTurnSpeed * Mathf.Deg2Rad * dt;
            Pitch += input.MouseY * perUnit * invert + input.Aim * settings.KeyAimSpeed * Mathf.Deg2Rad * dt;
            Yaw = FlightMath.WrapPi(Yaw);
            Pitch = Mathf.Clamp(Pitch, PitchMin, PitchMax);
        }
    }
}
```

- [ ] **Step 4: Run the checks to see them pass**

Run the Checks command. Expected: `0 Error(s)` and `ALL PASS (20 checks)`.

- [ ] **Step 5: Check the client still builds**

Run the client build into the scratch folder. Expected: `0 Error(s)`.

- [ ] **Step 6: Commit**

```bash
cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod" && git add Checks FPVDroneModClient/Flight && git commit -q -m "Defilade flight: aim, rotation helpers, settings, and their checks

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>" 2>&1 | grep -v "LF will be"
```

---

### Task 2: The flight model

**Files:**
- Create: `FPVDroneModClient/Flight/FlightModel.cs`
- Create: `Checks/FlightChecks/ModelChecks.cs`
- Modify: `Checks/FlightChecks/Program.cs` (add `ModelChecks.Run();`)

**Interfaces:**
- Consumes: `FlightSettings`, `FlightInput`, `FlightAim`, `FlightMath`, `AimChecks.Level()`, `Check.That` from Task 1.
- Produces: `FlightModel` (static): consts float `WashHeight` 2.5, `WashFactor` 2.5;
  `Vector3 WantedVelocity(FlightInput input, FlightAim aim, Vector3 velocity, bool grounded, Vector3 wind, FlightSettings s)`,
  `Vector3 Wind(float time, Vector3 phase, float height, FlightSettings s)`,
  `Vector3 Acceleration(Vector3 wanted, Vector3 velocity, float dt, FlightSettings s)`,
  `Vector3 BodyUp(Vector3 acceleration, Vector3 gravity, float maxTiltDegrees)`,
  `Quaternion BodyRotation(float heading, Vector3 acceleration, Vector3 gravity, float maxTiltDegrees)`,
  `float Thrust(Vector3 acceleration, Vector3 gravity, float thrustForce)`.

- [ ] **Step 1: Write the model checks**

`Checks/FlightChecks/ModelChecks.cs`:
```csharp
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
```

In `Checks/FlightChecks/Program.cs`, replace `        AimChecks.Run();` with:
```csharp
        AimChecks.Run();
        ModelChecks.Run();
```

- [ ] **Step 2: Run the checks to see them fail**

Run the Checks command. Expected: build errors `CS0103: The name 'FlightModel' does not exist in the current context`.

- [ ] **Step 3: Write the flight model**

`FPVDroneModClient/Flight/FlightModel.cs`:
```csharp
using UnityEngine;

namespace FPVDroneModClient.Flight
{
    // Defilade flight, one physics step at a time (docs/defilade-flight.md, "How it works").
    public static class FlightModel
    {
        public const float WashHeight = 2.5f; // below this the wind and the camera shake are stronger
        public const float WashFactor = 2.5f;

        // The speed the pilot is asking for.
        public static Vector3 WantedVelocity(FlightInput input, FlightAim aim, Vector3 velocity, bool grounded, Vector3 wind, FlightSettings s)
        {
            Vector3 v = Vector3.zero;
            if (input.Forward > 0f)
            {
                v += aim.Nose * (input.Forward * (input.Boost ? s.BoostSpeed : s.CruiseSpeed));
            }
            else if (input.Forward < 0f)
            {
                v += aim.Flat * (input.Forward * s.ReverseSpeed);
            }
            v += aim.Right * (input.Side * s.StrafeSpeed);
            v.y += input.Climb * s.ClimbSpeed;
            if (input.Forward == 0f && input.Side == 0f)
            {
                v += new Vector3(velocity.x, 0f, velocity.z) * s.Coast;
            }
            v += wind;
            if (grounded && v.y < 0f)
            {
                v.y = 0f;
            }
            return v;
        }

        // A slow wobble of sines; phase is random per flight.
        public static Vector3 Wind(float time, Vector3 phase, float height, FlightSettings s)
        {
            if (s.Wind <= 0f) return Vector3.zero;
            var w = new Vector3(
                Mathf.Sin(time * 1.3f + phase.x) + 0.5f * Mathf.Sin(time * 2.9f + phase.y),
                0.4f * Mathf.Sin(time * 1.7f + phase.z),
                Mathf.Sin(time * 1.1f + phase.y) + 0.5f * Mathf.Sin(time * 3.3f + phase.x));
            return w * (s.Wind * (height < WashHeight ? WashFactor : 1f));
        }

        // The net acceleration for this step: toward the wanted speed, at most MaxAcceleration, and never faster
        // than BoostSpeed (or than the current speed, if something knocked it past that).
        public static Vector3 Acceleration(Vector3 wanted, Vector3 velocity, float dt, FlightSettings s)
        {
            Vector3 a = (wanted - velocity) / Mathf.Max(s.Response, 0.01f);
            a = Vector3.ClampMagnitude(a, s.MaxAcceleration);
            if (dt <= 0f) return a;
            float cap = Mathf.Max(s.BoostSpeed, velocity.magnitude);
            Vector3 next = Vector3.ClampMagnitude(velocity + a * dt, cap);
            return (next - velocity) / dt;
        }

        // Where the drone's top points: along the thrust (acceleration minus gravity), at most maxTilt from vertical.
        public static Vector3 BodyUp(Vector3 acceleration, Vector3 gravity, float maxTiltDegrees)
        {
            Vector3 thrust = acceleration - gravity;
            var level = new Vector3(thrust.x, 0f, thrust.z);
            if (level.sqrMagnitude < 1e-8f) return Vector3.up;
            float tilt = Mathf.Min(Mathf.Atan2(level.magnitude, thrust.y), maxTiltDegrees * Mathf.Deg2Rad);
            return Vector3.up * Mathf.Cos(tilt) + level.normalized * Mathf.Sin(tilt);
        }

        public static Quaternion BodyRotation(float heading, Vector3 acceleration, Vector3 gravity, float maxTiltDegrees)
        {
            return FlightMath.FromTo(Vector3.up, BodyUp(acceleration, gravity, maxTiltDegrees)) * FlightMath.Yaw(heading);
        }

        // How hard the motors work, 0 to 1. Drives the propellers, the motor sound and the battery drain.
        public static float Thrust(Vector3 acceleration, Vector3 gravity, float thrustForce)
        {
            if (thrustForce <= 0f) return 0f;
            return Mathf.Clamp01((acceleration - gravity).magnitude / thrustForce);
        }
    }
}
```

- [ ] **Step 4: Run the checks to see them pass**

Run the Checks command. Expected: `ALL PASS (48 checks)`.

- [ ] **Step 5: Check the client still builds**

Run the client build into the scratch folder. Expected: `0 Error(s)`.

- [ ] **Step 6: Commit**

```bash
cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod" && git add Checks FPVDroneModClient/Flight && git commit -q -m "Defilade flight: the flight model and its checks

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>" 2>&1 | grep -v "LF will be"
```

---

### Task 3: The flight camera

**Files:**
- Create: `FPVDroneModClient/Flight/FlightCamera.cs`
- Create: `Checks/FlightChecks/CameraChecks.cs`
- Modify: `Checks/FlightChecks/Program.cs` (add `CameraChecks.Run();`)

**Interfaces:**
- Consumes: `FlightSettings`, `FlightAim`, `FlightMath`, `FlightModel.WashHeight`, `AimChecks.Level()`, `Check.That`.
- Produces: `FlightCamera` (sealed class): consts float `AccelEase` 10, `LeanEase` 8, `LeanPerAccel` 0.045,
  `LeanPerTurn` 0.11, `LeanMax` 0.6, `DipPerAccel` 0.013, `DipMax` 0.35, `ShakeBase` 0.0055, `ShakeNearGround` 2.2,
  `PitchMin` -1.5, `PitchMax` 1.2; fields float `Yaw`, `Pitch`, `Lean`, `Dip`, `Shake`; Vector3 `ViewVelocity`,
  `ViewAcceleration`; Quaternion `Rotation`; `void Reset(FlightAim aim, Vector3 position)`;
  `Quaternion Update(FlightAim aim, Vector3 position, float height, float dt, float time, FlightSettings s)`.

- [ ] **Step 1: Write the camera checks**

`Checks/FlightChecks/CameraChecks.cs`:
```csharp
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
```

In `Checks/FlightChecks/Program.cs`, replace `        ModelChecks.Run();` with:
```csharp
        ModelChecks.Run();
        CameraChecks.Run();
```

- [ ] **Step 2: Run the checks to see them fail**

Run the Checks command. Expected: build errors `CS0246: The type or namespace name 'FlightCamera' could not be found`.

- [ ] **Step 3: Write the flight camera**

`FPVDroneModClient/Flight/FlightCamera.cs`:
```csharp
using UnityEngine;

namespace FPVDroneModClient.Flight
{
    // The pilot's view in Defilade flight: follows the aim, leans into sideways moves and turns, dips when
    // speeding up, and shakes. Updated once per frame from where CameraPos is.
    public sealed class FlightCamera
    {
        public const float AccelEase = 10f;      // per second, smoothing the measured acceleration
        public const float LeanEase = 8f;        // per second, for lean and dip
        public const float LeanPerAccel = 0.045f; // rad per m/s² of sideways acceleration
        public const float LeanPerTurn = 0.11f;  // rad per rad/s of turning
        public const float LeanMax = 0.6f;       // rad (34 degrees)
        public const float DipPerAccel = 0.013f; // rad per m/s² of forward acceleration
        public const float DipMax = 0.35f;       // rad
        public const float ShakeBase = 0.0055f;  // rad
        public const float ShakeNearGround = 2.2f;
        public const float PitchMin = -1.5f;     // rad (-86 degrees)
        public const float PitchMax = 1.2f;      // rad (69 degrees)

        public float Yaw;
        public float Pitch;
        public float Lean;  // right side down +
        public float Dip;   // view down +
        public float Shake;
        public Vector3 ViewVelocity;
        public Vector3 ViewAcceleration;
        public Quaternion Rotation = Quaternion.identity;

        private Vector3 _lastPosition;
        private bool _started;

        public void Reset(FlightAim aim, Vector3 position)
        {
            Yaw = aim.Yaw;
            Pitch = aim.Pitch;
            Lean = 0f;
            Dip = 0f;
            Shake = 0f;
            ViewVelocity = Vector3.zero;
            ViewAcceleration = Vector3.zero;
            _lastPosition = position;
            _started = true;
            Rotation = FlightMath.YawPitchRoll(Yaw, Pitch, 0f);
        }

        public Quaternion Update(FlightAim aim, Vector3 position, float height, float dt, float time, FlightSettings s)
        {
            if (!_started) Reset(aim, position);
            if (dt <= 0f) return Rotation;

            Vector3 velocity = (position - _lastPosition) / dt;
            _lastPosition = position;
            ViewAcceleration = Vector3.Lerp(ViewAcceleration, (velocity - ViewVelocity) / dt, FlightMath.Ease(AccelEase, dt));
            ViewVelocity = velocity;

            float lastYaw = Yaw;
            Yaw = FlightMath.EaseAngle(Yaw, aim.Yaw, s.CameraFollow, dt);
            Pitch += (aim.Pitch - Pitch) * FlightMath.Ease(s.CameraFollow, dt);
            float yawRate = FlightMath.AngleDelta(lastYaw, Yaw) / dt;

            var flat = new Vector3(Mathf.Sin(Yaw), 0f, Mathf.Cos(Yaw));
            var right = new Vector3(Mathf.Cos(Yaw), 0f, -Mathf.Sin(Yaw));
            float ease = FlightMath.Ease(LeanEase, dt);
            float leanTarget = Mathf.Clamp(
                (Vector3.Dot(ViewAcceleration, right) * LeanPerAccel + yawRate * LeanPerTurn) * s.CameraLean,
                -LeanMax, LeanMax);
            Lean += (leanTarget - Lean) * ease;
            float dipTarget = Mathf.Clamp(Vector3.Dot(ViewAcceleration, flat) * DipPerAccel * s.CameraDip, -DipMax, DipMax);
            Dip += (dipTarget - Dip) * ease;

            float speed = ViewVelocity.magnitude;
            Shake = ShakeBase * s.CameraShake * (0.4f + speed / Mathf.Max(s.BoostSpeed, 1f))
                * (height < FlightModel.WashHeight ? ShakeNearGround : 1f);

            float pitch = Mathf.Clamp(Pitch - Dip + Mathf.Sin(time * 31f) * Shake, PitchMin, PitchMax);
            float roll = Lean + Mathf.Cos(time * 27f) * Shake;
            Rotation = FlightMath.YawPitchRoll(Yaw, pitch, roll);
            return Rotation;
        }
    }
}
```

- [ ] **Step 4: Run the checks to see them pass**

Run the Checks command. Expected: `ALL PASS (58 checks)`.

- [ ] **Step 5: Check the client still builds**

Run the client build into the scratch folder. Expected: `0 Error(s)`.

- [ ] **Step 6: Commit**

```bash
cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod" && git add Checks FPVDroneModClient/Flight && git commit -q -m "Defilade flight: the camera and its checks

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>" 2>&1 | grep -v "LF will be"
```

---

### Task 4: Settings and keys

**Files:**
- Create: `FPVDroneModClient/Enum/EFlightMode.cs`
- Create: `FPVDroneModClient/Config/DefiladeFlightConfig.cs`
- Modify: `FPVDroneModClient/Globals/Category.cs` (two new section names)
- Modify: `FPVDroneModClient/Plugin.cs:42` (bind the two sections after `PostProcessConfig.Bind(5, Category.PP, Config);`)
- Modify: `FPVDroneModClient/Components/Drone/DroneInput.cs` (`ReadFlightInput`, `KeyAxis`, `ApplyDefiladeButtons`,
  the `ApplyInput` branch)

**Interfaces:**
- Consumes: `FlightSettings`, `FlightInput` (Task 1).
- Produces:
  - `enum EFlightMode { Defilade, Original }` in namespace `FPVDroneModClient.Enum`.
  - `DefiladeFlightConfig` (static, namespace `FPVDroneModClient.Config`): `ConfigEntry<EFlightMode> FlightMode`,
    the float/bool entries named as the `FlightSettings` fields (`MaxTilt` for `MaxTiltDegrees`), `ConfigEntry<KeyCode>`
    `Forward`, `Back`, `Left`, `Right`, `Climb`, `Sink`, `Boost`, `TurnLeft`, `TurnRight`, `TurnLeft2`, `TurnRight2`,
    `AimUp`, `AimDown`; `void Bind(int order, string category, ConfigFile cfg)`,
    `void BindKeys(int order, string category, ConfigFile cfg)`, `FlightSettings ToSettings()`.
  - `DroneInput.ReadFlightInput()` returning `FlightInput`.
  - `DroneInput.ApplyInput` calls `ApplyDefiladeButtons()` when `((FPVDroneController)DroneController).UsesDefiladeFlight`
    is true. **That property is added in Task 5**; until then this task adds it as a stub so the build passes (Step 3).

- [ ] **Step 1: Add the mode enum and the section names**

`FPVDroneModClient/Enum/EFlightMode.cs`:
```csharp
namespace FPVDroneModClient.Enum
{
    public enum EFlightMode
    {
        Defilade,
        Original
    }
}
```

In `FPVDroneModClient/Globals/Category.cs`, after `public static string Explosion = "Explosions";` add:
```csharp
        public static string Flight = "Defilade Flight";
        public static string FlightBinds = "Defilade Flight Keybinds";
```

- [ ] **Step 2: Write the config sections**

`FPVDroneModClient/Config/DefiladeFlightConfig.cs`:
```csharp
using BepInEx.Configuration;
using FPVDroneModClient.Enum;
using FPVDroneModClient.Flight;
using FPVDroneModClient.Globals;
using FPVDroneModClient.Helpers;
using UnityEngine;

namespace FPVDroneModClient.Config
{
    // Sections "6. Defilade Flight" and "7. Defilade Flight Keybinds" (docs/defilade-flight.md).
    // The defaults come from FlightSettings, so there is one place for the numbers.
    public static class DefiladeFlightConfig
    {
        public static ConfigEntry<EFlightMode> FlightMode;
        public static ConfigEntry<float> CruiseSpeed;
        public static ConfigEntry<float> BoostSpeed;
        public static ConfigEntry<float> StrafeSpeed;
        public static ConfigEntry<float> ClimbSpeed;
        public static ConfigEntry<float> ReverseSpeed;
        public static ConfigEntry<float> Response;
        public static ConfigEntry<float> MaxAcceleration;
        public static ConfigEntry<float> Coast;
        public static ConfigEntry<float> MaxTilt;
        public static ConfigEntry<float> Wind;
        public static ConfigEntry<float> MouseSensitivity;
        public static ConfigEntry<bool> InvertMouseY;
        public static ConfigEntry<float> KeyTurnSpeed;
        public static ConfigEntry<float> KeyAimSpeed;
        public static ConfigEntry<float> CameraFollow;
        public static ConfigEntry<float> CameraLean;
        public static ConfigEntry<float> CameraDip;
        public static ConfigEntry<float> CameraShake;

        public static ConfigEntry<KeyCode> Forward;
        public static ConfigEntry<KeyCode> Back;
        public static ConfigEntry<KeyCode> Left;
        public static ConfigEntry<KeyCode> Right;
        public static ConfigEntry<KeyCode> Climb;
        public static ConfigEntry<KeyCode> Sink;
        public static ConfigEntry<KeyCode> Boost;
        public static ConfigEntry<KeyCode> TurnLeft;
        public static ConfigEntry<KeyCode> TurnRight;
        public static ConfigEntry<KeyCode> TurnLeft2;
        public static ConfigEntry<KeyCode> TurnRight2;
        public static ConfigEntry<KeyCode> AimUp;
        public static ConfigEntry<KeyCode> AimDown;

        public static void Bind(int order, string category, ConfigFile cfg)
        {
            string section = Category.Format(order, category);
            var d = new FlightSettings();
            int o = 1000;

            FlightMode = cfg.Bind(section, "Flight Mode", EFlightMode.Defilade, new ConfigDescription(
                "Defilade: the mouse aims, W flies toward the aim, and the drone holds still when no key is held. "
                + "Original: the mod's own flying. Applies the next time you take control.",
                null, new ConfigurationManagerAttributes { Order = o }));
            o -= 10;

            CruiseSpeed = Number(cfg, section, "Cruise Speed", d.CruiseSpeed, 1f, 60f, "Speed with W held, in m/s (19 = 68 km/h).", ref o);
            BoostSpeed = Number(cfg, section, "Boost Speed", d.BoostSpeed, 1f, 80f, "Speed with W and boost held, in m/s (33 = 119 km/h). Also the top speed.", ref o);
            StrafeSpeed = Number(cfg, section, "Strafe Speed", d.StrafeSpeed, 0f, 40f, "Sideways speed with A or D, in m/s.", ref o);
            ClimbSpeed = Number(cfg, section, "Climb Speed", d.ClimbSpeed, 0f, 30f, "Up and down speed with Space or C, in m/s.", ref o);
            ReverseSpeed = Number(cfg, section, "Reverse Speed", d.ReverseSpeed, 0f, 30f, "Backwards speed with S, in m/s.", ref o);
            Response = Number(cfg, section, "Response", d.Response, 0.05f, 3f, "Seconds to close the gap to the speed you ask for. Lower is snappier.", ref o);
            MaxAcceleration = Number(cfg, section, "Max Acceleration", d.MaxAcceleration, 1f, 100f, "Hardest it can speed up, slow down or turn, in m/s² (30 is about 3 g).", ref o);
            Coast = Number(cfg, section, "Coast", d.Coast, 0f, 1f, "Share of its level speed it keeps asking for with no move key held. Lower stops sooner.", ref o);
            MaxTilt = Number(cfg, section, "Max Tilt", d.MaxTiltDegrees, 0f, 80f, "Most the drone body tilts into its moves, in degrees.", ref o);
            Wind = Number(cfg, section, "Wind", d.Wind, 0f, 5f, "Strength of the wind wobble in m/s. 0 is calm.", ref o);
            MouseSensitivity = Number(cfg, section, "Mouse Sensitivity", d.MouseSensitivity, 0.05f, 10f, "Degrees of aim per mouse unit.", ref o);
            InvertMouseY = cfg.Bind(section, "Invert Mouse Y", d.InvertMouseY, new ConfigDescription(
                "Off: mouse up aims up.", null, new ConfigurationManagerAttributes { Order = o }));
            o -= 10;
            KeyTurnSpeed = Number(cfg, section, "Key Turn Speed", d.KeyTurnSpeed, 10f, 360f, "Degrees per second when turning with keys.", ref o);
            KeyAimSpeed = Number(cfg, section, "Key Aim Speed", d.KeyAimSpeed, 10f, 360f, "Degrees per second when aiming up or down with keys.", ref o);
            CameraFollow = Number(cfg, section, "Camera Follow", d.CameraFollow, 1f, 60f, "How quickly the view catches up with the aim, per second.", ref o);
            CameraLean = Number(cfg, section, "Camera Lean", d.CameraLean, 0f, 3f, "How much the view leans into sideways moves and turns. 0 is off.", ref o);
            CameraDip = Number(cfg, section, "Camera Dip", d.CameraDip, 0f, 3f, "How much the view dips when speeding up and lifts when braking. 0 is off.", ref o);
            CameraShake = Number(cfg, section, "Camera Shake", d.CameraShake, 0f, 3f, "How much the view shakes. 0 is off.", ref o);
        }

        public static void BindKeys(int order, string category, ConfigFile cfg)
        {
            string section = Category.Format(order, category);
            int o = 1000;
            Forward = Key(cfg, section, "Forward", KeyCode.W, "Fly toward the aim.", ref o);
            Back = Key(cfg, section, "Back", KeyCode.S, "Brake, then back away slowly.", ref o);
            Left = Key(cfg, section, "Left", KeyCode.A, "Slide left.", ref o);
            Right = Key(cfg, section, "Right", KeyCode.D, "Slide right.", ref o);
            Climb = Key(cfg, section, "Climb", KeyCode.Space, "Climb.", ref o);
            Sink = Key(cfg, section, "Sink", KeyCode.C, "Sink.", ref o);
            Boost = Key(cfg, section, "Boost", KeyCode.LeftShift, "Boost to diving speed.", ref o);
            TurnLeft = Key(cfg, section, "Turn Left", KeyCode.Q, "Turn left.", ref o);
            TurnRight = Key(cfg, section, "Turn Right", KeyCode.E, "Turn right.", ref o);
            TurnLeft2 = Key(cfg, section, "Turn Left 2", KeyCode.LeftArrow, "Turn left (second key).", ref o);
            TurnRight2 = Key(cfg, section, "Turn Right 2", KeyCode.RightArrow, "Turn right (second key).", ref o);
            AimUp = Key(cfg, section, "Aim Up", KeyCode.UpArrow, "Aim up.", ref o);
            AimDown = Key(cfg, section, "Aim Down", KeyCode.DownArrow, "Aim down.", ref o);
        }

        public static FlightSettings ToSettings()
        {
            return new FlightSettings
            {
                CruiseSpeed = CruiseSpeed.Value,
                BoostSpeed = BoostSpeed.Value,
                StrafeSpeed = StrafeSpeed.Value,
                ClimbSpeed = ClimbSpeed.Value,
                ReverseSpeed = ReverseSpeed.Value,
                Response = Response.Value,
                MaxAcceleration = MaxAcceleration.Value,
                Coast = Coast.Value,
                MaxTiltDegrees = MaxTilt.Value,
                Wind = Wind.Value,
                MouseSensitivity = MouseSensitivity.Value,
                InvertMouseY = InvertMouseY.Value,
                KeyTurnSpeed = KeyTurnSpeed.Value,
                KeyAimSpeed = KeyAimSpeed.Value,
                CameraFollow = CameraFollow.Value,
                CameraLean = CameraLean.Value,
                CameraDip = CameraDip.Value,
                CameraShake = CameraShake.Value
            };
        }

        private static ConfigEntry<float> Number(ConfigFile cfg, string section, string key, float value, float min, float max, string text, ref int order)
        {
            ConfigEntry<float> entry = cfg.Bind(section, key, value, new ConfigDescription(
                text, new AcceptableValueRange<float>(min, max), new ConfigurationManagerAttributes { Order = order }));
            order -= 10;
            return entry;
        }

        private static ConfigEntry<KeyCode> Key(ConfigFile cfg, string section, string key, KeyCode value, string text, ref int order)
        {
            ConfigEntry<KeyCode> entry = cfg.Bind(section, key, value, new ConfigDescription(
                text, null, new ConfigurationManagerAttributes { Order = order }));
            order -= 10;
            return entry;
        }
    }
}
```

In `FPVDroneModClient/Plugin.cs`, after the line `            PostProcessConfig.Bind(5, Category.PP, Config);` add:
```csharp
            DefiladeFlightConfig.Bind(6, Category.Flight, Config);
            DefiladeFlightConfig.BindKeys(7, Category.FlightBinds, Config);
```
(`Plugin.cs` already has `using FPVDroneModClient.Config;` and `using FPVDroneModClient.Globals;`; check, and add
them if not.)

- [ ] **Step 3: Read the flight input in DroneInput**

In `FPVDroneModClient/Components/Drone/DroneInput.cs`:

Add `using FPVDroneModClient.Flight;` to the usings.

Replace the whole `ApplyInput` method:
```csharp
        private void ApplyInput()
        {
            if (DroneController is FPVDroneController)
            {
                ApplyFpvInput();
            }
            else if (DroneController is ReconDroneController)
            {
                ApplyReconInput();
            }
        }
```
with:
```csharp
        private void ApplyInput()
        {
            if (DroneController is FPVDroneController fpv)
            {
                // Defilade flight reads its keys through ReadFlightInput, once per frame from the controller.
                if (fpv.UsesDefiladeFlight)
                {
                    ApplyDefiladeButtons();
                }
                else
                {
                    ApplyFpvInput();
                }
            }
            else if (DroneController is ReconDroneController)
            {
                ApplyReconInput();
            }
        }

        // Leave and arm, as in ApplyFpvInput. The acro inputs stay at zero.
        private void ApplyDefiladeButtons()
        {
            ThrottleInput = 0f;
            PitchInput = 0f;
            YawInput = 0f;
            RollInput = 0f;
            if (Input.GetKeyDown(FPVBindsConfig.ExitDrone.Value))
            {
                DroneHelper.ControlDrone(false);
            }
            if (Input.GetKeyDown(FPVBindsConfig.ToggleArmed.Value))
            {
                DroneController.Armable?.ToggleArmed();
            }
            if (ControllerConnected)
            {
                if (ButtonY && !_prevY)
                {
                    DroneController.Armable?.ToggleArmed();
                }
                if (ButtonB && !_prevB)
                {
                    DroneHelper.ControlDrone(false);
                }
                _prevA = ButtonA;
                _prevB = ButtonB;
                _prevX = ButtonX;
                _prevY = ButtonY;
                _prevRb = ButtonRB;
                _prevLb = ButtonLB;
            }
        }

        // Keys, mouse and gamepad for Defilade flight, for this frame.
        public FlightInput ReadFlightInput()
        {
            var input = new FlightInput
            {
                Forward = KeyAxis(DefiladeFlightConfig.Forward.Value, DefiladeFlightConfig.Back.Value),
                Side = KeyAxis(DefiladeFlightConfig.Right.Value, DefiladeFlightConfig.Left.Value),
                Climb = KeyAxis(DefiladeFlightConfig.Climb.Value, DefiladeFlightConfig.Sink.Value),
                Boost = Input.GetKey(DefiladeFlightConfig.Boost.Value),
                Turn = KeyAxis(DefiladeFlightConfig.TurnRight.Value, DefiladeFlightConfig.TurnLeft.Value)
                    + KeyAxis(DefiladeFlightConfig.TurnRight2.Value, DefiladeFlightConfig.TurnLeft2.Value),
                Aim = KeyAxis(DefiladeFlightConfig.AimUp.Value, DefiladeFlightConfig.AimDown.Value)
            };
            if (FPVBindsConfig.MouseEnabled.Value)
            {
                input.MouseX = Input.GetAxis("Mouse X");
                input.MouseY = Input.GetAxis("Mouse Y");
            }
            if (ControllerConnected)
            {
                input.Forward += LeftStickY;
                input.Side += LeftStickX;
                input.Climb += RightTrigger - LeftTrigger;
                input.Boost |= ButtonRB;
                input.Turn += RightStickX;
                input.Aim += RightStickY;
            }
            input.Forward = Mathf.Clamp(input.Forward, -1f, 1f);
            input.Side = Mathf.Clamp(input.Side, -1f, 1f);
            input.Climb = Mathf.Clamp(input.Climb, -1f, 1f);
            input.Turn = Mathf.Clamp(input.Turn, -1f, 1f);
            input.Aim = Mathf.Clamp(input.Aim, -1f, 1f);
            return input;
        }

        private static float KeyAxis(KeyCode positive, KeyCode negative)
        {
            return (Input.GetKey(positive) ? 1f : 0f) - (Input.GetKey(negative) ? 1f : 0f);
        }
```

So this task builds on its own, add to `FPVDroneModClient/Components/Drone/FPVDroneController.cs`, right after
`public bool IsArmed { get; set; }`:
```csharp
        public bool UsesDefiladeFlight { get; private set; }
```
(Task 5 sets it.)

- [ ] **Step 4: Build**

Run the client build into the scratch folder. Expected: `0 Error(s)`. Then run the Checks command: still
`ALL PASS (58 checks)`.

- [ ] **Step 5: Commit**

```bash
cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod" && git add FPVDroneModClient && git commit -q -m "Defilade flight: settings, keys and the flight input

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>" 2>&1 | grep -v "LF will be"
```

---

### Task 5: Fly the drone and show the flight camera

**Files:**
- Modify: `FPVDroneModClient/Components/Drone/FPVDroneController.cs` (whole file below)
- Modify: `FPVDroneModClient/Patches/CameraPositionPatch.cs` (the Defilade branch)

**Interfaces:**
- Consumes: everything from Tasks 1 to 4: `FlightSettings`, `FlightInput`, `FlightAim`, `FlightMath.EaseAngle`,
  `FlightModel.Wind/WantedVelocity/Acceleration/BodyRotation/Thrust`, `FlightCamera.Reset/Update/Rotation`,
  `DefiladeFlightConfig.FlightMode/ToSettings()`, `EFlightMode`, `DroneInput.ReadFlightInput()`.
- Produces: on `FPVDroneController`: `bool UsesDefiladeFlight { get; private set; }` (true while the local pilot flies
  it in Defilade flight), `bool HasFlightCamera`, `Quaternion FlightCameraRotation`.

- [ ] **Step 1: Rewrite FPVDroneController**

Replace the whole of `FPVDroneModClient/Components/Drone/FPVDroneController.cs` with the code below. Everything the
original file did is kept: `IsArmed`, the HUD text in `OnPilotEnter`, `Start`, `ApplyPitch`/`ApplyYaw`/`ApplyRoll`,
`ApplyThrust`, the Original branches of `FixedUpdate` and `Update`, `UpdateFromConfig`'s settings and
`OnToggleArmed`. Compare with `git show HEAD:FPVDroneModClient/Components/Drone/FPVDroneController.cs` before saving.

```csharp
using System;
using FPVDroneModClient.Components.Base;
using FPVDroneModClient.Config;
using FPVDroneModClient.Enum;
using FPVDroneModClient.Flight;
using FPVDroneModClient.Helpers;
using UnityEngine;

namespace FPVDroneModClient.Components.Drone
{
    public class FPVDroneController : BaseDroneController
    {
        public bool IsArmed { get; set; }

        // Defilade flight (George's dev copy, 2026-12-15, docs/defilade-flight.md). True while the local pilot
        // flies this drone with Flight Mode = Defilade.
        public bool UsesDefiladeFlight { get; private set; }
        public bool HasFlightCamera => UsesDefiladeFlight && !_flightFailed;
        public Quaternion FlightCameraRotation => _camera.Rotation;

        private FlightSettings _flight = new FlightSettings();
        private readonly FlightAim _aim = new FlightAim();
        private readonly FlightCamera _camera = new FlightCamera();
        private FlightInput _input;
        private Vector3 _windPhase;
        private float _bodyHeading;
        private float _height = 999f;
        private float _prefabDrag = -1f;
        private bool _flightFailed;

        public override void OnPilotEnter(bool isDoneLocally = true)
        {
            base.OnPilotEnter(isDoneLocally);

            HudController.CustomizedText.enabled = FPVDroneConfig.EnableCustomizedText.Value;
            HudController.CustomizedText.enableWordWrapping = FPVDroneConfig.CustomizedTextWrapping.Value;
            HudController.SetCustomizedText(FPVDroneConfig.CustomizedText.Value);

            UsesDefiladeFlight = isDoneLocally && DefiladeFlightConfig.FlightMode.Value == EFlightMode.Defilade;
            if (UsesDefiladeFlight)
            {
                StartFlight();
            }
        }

        public override void OnPilotExit(bool isDoneLocally = true)
        {
            base.OnPilotExit(isDoneLocally);
            UsesDefiladeFlight = false;
            // It drops as before, with its own drag.
            if (_prefabDrag >= 0f && RigidBody)
            {
                RigidBody.drag = _prefabDrag;
            }
        }

        protected override void Start()
        {
            base.Start();

            if (Armable != null)
            {
                HudController.SetArmedTextVisible(Armable.IsArmed);
            }
        }

        public override void ApplyPitch(float amount)
        {
            RigidBody.rotation *= Quaternion.Euler(amount, 0, 0);
        }

        public override void ApplyYaw(float amount)
        {
            RigidBody.rotation *= Quaternion.Euler(0, amount, 0);
        }

        public override void ApplyRoll(float amount)
        {
            RigidBody.rotation *= Quaternion.Euler(0, 0, amount);
        }

        public override void ApplyThrust(float amount)
        {
            amount = Mathf.Clamp01(amount);
            float thrustForce = ThrustForce * amount;

            Vector3 velocity = RigidBody.velocity;
            Vector3 upForce = transform.up * thrustForce;
            Vector3 counterForce = Vector3.zero;

            if (velocity.magnitude > MaxVelocity && Thrust > 0f)
            {
                Vector3 excess = velocity.normalized * (velocity.magnitude - MaxVelocity);
                counterForce = -excess * RigidBody.mass / Time.fixedDeltaTime;
            }

            RigidBody.AddForce(upForce + counterForce, ForceMode.Acceleration);
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();

            if (UsesDefiladeFlight)
            {
                FlyStep();
                return;
            }

            Thrust = Mathf.Lerp(Thrust, DroneInput.ThrottleInput, PropellerAccelerationSpeed * Time.fixedDeltaTime);
            ApplyThrust(Thrust);
        }

        protected override void Update()
        {
            base.Update();

            if (UsesDefiladeFlight)
            {
                FlyFrame();
                return;
            }

            float dt = Time.deltaTime;
            if (!DroneInput)
            {
                DebugLogger.LogError("DRONEINPUT IS NULL");
            }

            if (BatteryResource?.Value > 0f)
            {
                if (DroneInput.RollInput != 0f) ApplyRoll(DroneInput.RollInput * RollSpeed * dt);
                if (DroneInput.PitchInput != 0f) ApplyPitch(DroneInput.PitchInput * PitchSpeed * dt);
                if (DroneInput.YawInput != 0f) ApplyYaw(DroneInput.YawInput * YawSpeed * dt);
            }
        }

        protected override void UpdateFromConfig()
        {
            RigidBody.mass = FPVDroneConfig.DroneMass.Value;
            RigidBody.angularDrag = 15f;

            ThrustForce = FPVDroneConfig.DroneThrustForce.Value;
            MaxVelocity = FPVDroneConfig.DroneMaxVelocity.Value;

            PitchSpeed = FPVDroneConfig.DronePitchSpeed.Value;
            YawSpeed = FPVDroneConfig.DroneYawSpeed.Value;
            RollSpeed = FPVDroneConfig.DroneRollSpeed.Value;

            PropellerAccelerationSpeed = FPVDroneConfig.DronePropellerAccelerationSpeed.Value;
            MinPropellerSpeed = FPVDroneConfig.DroneMinPropellerSpeed.Value;
            MaxPropellerSpeed = FPVDroneConfig.DroneMaxPropellerSpeed.Value;

            BatteryDecayRateIdle = FPVDroneConfig.DroneBatteryDecayIdle.Value;
            BatteryDecayRateAccel = FPVDroneConfig.DroneBatteryDecayAccel.Value;

            // Defilade flight: its numbers, and the prefab's drag kept for Original flight and for dropping.
            if (_prefabDrag < 0f)
            {
                _prefabDrag = RigidBody.drag;
            }
            RigidBody.drag = _prefabDrag;
            _flight = DefiladeFlightConfig.ToSettings();
        }

        public override void OnToggleArmed(bool newState)
        {
            HudController.SetArmedTextVisible(newState);
        }

        // Taking control in Defilade flight: aim where the drone faces, a little down.
        private void StartFlight()
        {
            try
            {
                _flightFailed = false;
                _input = default;
                _height = 999f;
                RigidBody.drag = 0f; // the flying does its own slowing down
                Vector3 forward = transform.forward;
                _bodyHeading = Mathf.Atan2(forward.x, forward.z);
                _aim.Reset(_bodyHeading);
                _windPhase = new Vector3(
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI),
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI),
                    UnityEngine.Random.Range(0f, 2f * Mathf.PI));
                _camera.Reset(_aim, CameraPos.position);
            }
            catch (Exception ex)
            {
                FailFlight(ex);
            }
        }

        // Each frame: read the input once, move the aim and the camera.
        private void FlyFrame()
        {
            if (_flightFailed) return;
            try
            {
                float dt = Time.deltaTime;
                _input = DroneInput.ReadFlightInput();
                _aim.Apply(_input, _flight, dt);
                _camera.Update(_aim, CameraPos.position, _height, dt, Time.time, _flight);
            }
            catch (Exception ex)
            {
                FailFlight(ex);
            }
        }

        // Each physics step: push toward the wanted speed and tilt the body.
        private void FlyStep()
        {
            if (_flightFailed)
            {
                Thrust = 0f;
                return;
            }
            try
            {
                float dt = Time.fixedDeltaTime;
                _height = HeightAboveGround();

                bool powered = BatteryResource != null && BatteryResource.Value > 0f && SignalController.HasSignal;
                if (!powered || (Grounded && !_input.Moving))
                {
                    // Motors idle: no force, so it sits on the ground or falls.
                    Thrust = Mathf.Lerp(Thrust, 0f, PropellerAccelerationSpeed * dt);
                    return;
                }

                Vector3 gravity = RigidBody.useGravity ? Physics.gravity : Vector3.zero;
                Vector3 velocity = RigidBody.velocity;
                Vector3 wind = FlightModel.Wind(Time.time, _windPhase, _height, _flight);
                Vector3 wanted = FlightModel.WantedVelocity(_input, _aim, velocity, Grounded, wind, _flight);
                Vector3 accel = FlightModel.Acceleration(wanted, velocity, dt, _flight);
                RigidBody.AddForce(accel - gravity, ForceMode.Acceleration);

                _bodyHeading = FlightMath.EaseAngle(_bodyHeading, _aim.Yaw, _flight.CameraFollow, dt);
                RigidBody.MoveRotation(FlightModel.BodyRotation(_bodyHeading, accel, gravity, _flight.MaxTiltDegrees));
                RigidBody.angularVelocity = Vector3.zero;

                Thrust = FlightModel.Thrust(accel, gravity, ThrustForce);
            }
            catch (Exception ex)
            {
                FailFlight(ex);
            }
        }

        private float HeightAboveGround()
        {
            return Physics.Raycast(RigidBody.position, Vector3.down, out RaycastHit hit, 50f, LayersMaskController.HighPolyWithTerrainMask)
                ? hit.distance
                : 999f;
        }

        // Logged once per flight. The motors stop and it falls; the camera goes back to the drone's own.
        private void FailFlight(Exception ex)
        {
            _flightFailed = true;
            Thrust = 0f;
            Plugin.Logger?.LogError($"Defilade flight stopped after an error; the drone will fall. {ex}");
        }
    }
}
```

Note on `_prefabDrag`: `UpdateFromConfig` is only called at the end of `base.OnPilotEnter` (checked 2026-12-15: no
setting change calls it), before `StartFlight`, so the prefab's drag is read before Defilade flight first sets it to 0,
and each new flight starts from the prefab's drag. `UsesDefiladeFlight` is decided on each entry and cleared on exit.

- [ ] **Step 2: Show the flight camera**

In `FPVDroneModClient/Patches/CameraPositionPatch.cs`, replace:
```csharp
                Quaternion droneAng = cameraTransform.rotation;
```
with:
```csharp
                Quaternion droneAng = cameraTransform.rotation;

                // Defilade flight: the view follows the pilot's aim, with its lean, dip and shake.
                if (DroneHelper.CurrentController is FPVDroneController fpv && fpv.HasFlightCamera)
                {
                    __instance.Camera.transform.position = dronePos;
                    __instance.Camera.transform.rotation = fpv.FlightCameraRotation;
                    return;
                }
```

- [ ] **Step 3: Build**

Run the client build into the scratch folder. Expected: `0 Error(s)`. Run the Checks command: `ALL PASS (58 checks)`.

- [ ] **Step 4: Check the Original path is unchanged**

Run:
```bash
cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod" && git diff -w -U0 HEAD -- FPVDroneModClient/Components/Drone/FPVDroneController.cs | grep -E "^[-+]" | grep -vE "^(\+\+\+|---)"
```
Expected: only added lines (`+`). No line of the original methods is removed or altered (`-w` hides lines that only
lost trailing spaces).

- [ ] **Step 5: Commit**

```bash
cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod" && git add FPVDroneModClient && git commit -q -m "Defilade flight: fly the FPV drone and show the flight camera

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>" 2>&1 | grep -v "LF will be"
```

---

### Task 6: Install and notes

**Files:**
- Modify: `E:\SPT ALL\SPT MOD Dev\Dev\Senezh\CLAUDE.md` ("Notes for phase 2 (FPV)", one bullet)
- Append: `C:\Users\gtdal\_claude-mem\logs\2026-12-15.md` (read the vault's `CLAUDE.md` first)

- [ ] **Step 1: Make sure nothing is running**

Run `tasklist //FI "IMAGENAME eq EscapeFromTarkov.exe" //NH; tasklist //FI "IMAGENAME eq SPT.Server.exe" //NH`.
Expected: "No tasks are running" twice. If either runs, stop and wait for George.

- [ ] **Step 2: Install**

Run:
```bash
cd "E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod" && dotnet build FPVDroneModClient/FPVDroneModClient.csproj -c Release -v q -p:SPTPath="E:\SPT ALL\SPT MOD Dev" -p:SolutionDir="E:/SPT ALL/SPT MOD Dev/Dev/SPTFPVDroneMod/" 2>&1 | grep -E " error |rror\(s\)" | sed 's/\[.*//' | sort -u
cmp FPVDroneModClient/bin/Release/netstandard2.1/FPVDroneModClient.dll "E:/SPT ALL/SPT MOD Dev/BepInEx/plugins/FPVDroneModClient/FPVDroneModClient.dll" && echo "installed DLL matches the build"
```
Expected: `0 Error(s)` and `installed DLL matches the build`. Senezh's test config is not touched by this build.

- [ ] **Step 3: Senezh's notes**

In `E:\SPT ALL\SPT MOD Dev\Dev\Senezh\CLAUDE.md`, under "## Notes for phase 2 (FPV)", after the bullet that starts
"- The FPV Drone Mod has no SPT 4.1 release", add:
```markdown
- **The dev install's FPV drone flies differently since 2026-12-15 (George):** "Defilade flight", the mouse aims, W flies
  toward the aim and it hovers with no key held. Built in `Dev\SPTFPVDroneMod`, which now has a local git history (base
  commit 4607df9 is the untouched 20a6e69); design `docs/defilade-flight.md`, plan `docs/plans/2026-12-15-defilade-flight.md`,
  checks `Checks/FlightChecks`. F12 `6. Defilade Flight` switches back to the mod's own flying. Rebuild with
  `dotnet build FPVDroneModClient/FPVDroneModClient.csproj -c Release -p:SPTPath="E:\SPT ALL\SPT MOD Dev" -p:SolutionDir=<that folder>/`.
  The drone's rigidbody, owner and flags that `DroneWatch` reads are unchanged, so Senezh needs nothing.
```
Then commit and push Senezh, and wait for CI:
```bash
cd "E:/SPT ALL/SPT MOD Dev/Dev/Senezh" && git add CLAUDE.md && git commit -q -m "Note the dev install's Defilade drone flight

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>" 2>&1 | grep -v "LF will be"; git push -q origin main; H=$(git rev-parse HEAD); for i in 1 2 3 4 5 6 7 8 9; do id=$(gh run list --repo DrKet/Senezh --commit "$H" --limit 1 --json databaseId -q '.[0].databaseId'); [ -n "$id" ] && break; sleep 5; done; gh run watch "$id" --repo DrKet/Senezh --exit-status > /dev/null 2>&1; gh run view "$id" --repo DrKet/Senezh --json conclusion,headSha -q '.conclusion + " " + .headSha'
```
Expected: `success <sha>`.

- [ ] **Step 4: Vault log**

Append one line to `C:\Users\gtdal\_claude-mem\logs\2026-12-15.md` (append only): what was built, where, that the checks
pass, and that it waits on George's flight.

- [ ] **Step 5: Hand over to George**

Tell George, from his side, what to try (the design's "In game" list), and that F12 `6. Defilade Flight` has the
numbers and the switch back. After his flight, read `E:\SPT ALL\SPT MOD Dev\BepInEx\LogOutput.log` (with `grep -a`)
for "Defilade flight stopped" and for other drone mod errors, and tick the design's "In game" items he confirms.

Watch for: when aiming steeply down, the drone's own frame or propellers may show at the edge of the view (the mod
hides only `CameraBody`). If George sees that, hiding the airframe while piloting is a follow-up.
