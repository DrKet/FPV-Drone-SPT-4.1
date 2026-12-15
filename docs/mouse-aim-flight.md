# Mouse-aim flight for the FPV drone

A second way of flying the FPV drone in George's dev copy of the FPV Drone Mod (peinwastaken, MIT,
`4.1-dev` at 20a6e69). Design approved by George on 2026-12-15.

## Why

George, 2026-12-15, flying the FPV drone at a Senezh squad: "the controls for aiming up and down are
inverted ... and the physics/flight model arent very good so its a little hard to just hover/near impossible."
He likes how drones fly in the game Defilade, and has its unpacked demo files.

What the mod does today (read from `FPVDroneController` and `DroneInput`):
- It is acro flying. The mouse and arrow keys turn the drone itself, and it stays at whatever angle you leave it.
- W is the only throttle, full or nothing, smoothed at 4/s. Thrust 25 m/s² against gravity's 9.81 means hovering
  needs 39% held steady, which a key can't do.
- Turning is done in `Update` by writing `RigidBody.rotation` directly, so it follows the frame rate, not physics.
- Out of the box, mouse up and the down arrow tip the nose up, which George found inverted. This was flipped in
  `BepInEx/config/com.pein.fpvdronemod.cfg` on 2026-12-15 (`Pitch Up = UpArrow`, `Pitch Down = DownArrow`,
  `Mouse Sensitivity Y = -3`). That only matters for the original flying.

How Defilade's piloted drone flies (read from the demo's `scripts/weapons/fpv_pilot.gd` and `fpv_drone.gd`):
- The mouse aims, like a shooter. W flies toward where you look, S backs off slowly, A and D slide, Space and C
  climb and sink, Shift boosts.
- From the keys and aim it works out the speed you want, and each step moves the drone's speed toward it, never
  faster than a set acceleration. With no move keys held it keeps only part of its sideways speed, so it slows
  down and hangs at its height.
- Most of the feel is the camera: it follows the aim smoothly, leans into sideways moves and turns, dips when
  speeding up, and shakes more when fast or near the ground. A little wind is added to the wanted speed.

This is written fresh in C# for Tarkov from that idea. No Defilade code is copied; Defilade's tuning numbers are
used as the starting settings.

## George's decisions (2026-12-15)

- Mouse-aim style, not a realistic self-levelling mode.
- Leaving the drone mid-air (Backspace) drops it, as now.
- The original flying stays available as a setting. Mouse-aim flight is the default in his dev install.
- Only the FPV drone. The recon drone is not touched.

## What the pilot gets

Keys, while flying the FPV drone with mouse-aim flight on (all rebindable in F12):
- Mouse: aim. Mouse up aims up. `Invert Mouse Y` is off.
- W: fly toward the aim. Aiming down and pressing W dives, aiming up climbs.
- S: brake hard, then back away slowly, level.
- A and D: slide sideways.
- Space: climb. C: sink.
- Left Shift: boost to diving speed.
- Q and E, or the left and right arrows: turn. Up and down arrows: aim up and down.
- K (arm) and Backspace (leave) are the mod's existing binds and work as before.
- Gamepad: left stick moves (forward and sideways), right stick aims, right trigger climbs, left trigger sinks,
  RB boosts. Y arms and B leaves, as before.

How it flies:
- Let go of the move keys: it loses most of its speed within about a second and is still a second or two later,
  holding its height.
- Speeds: cruise 19 m/s (68 km/h), boost 33 m/s (119 km/h), sideways 9 m/s, up and down 7 m/s, backwards 5 m/s.
  The original flying tops out at 25 m/s.
- It reaches the asked-for speed in about half a second and never accelerates harder than 30 m/s² (about 3 g),
  so it carries momentum.
- The drone body tilts up to 48° toward where it is accelerating and faces the aim. That is what others see.
- Gravity still acts. With an empty battery or no signal the motors stop and it falls. Leaving mid-air drops it.
- It still collides: walls and trees knock it about and the flying pulls it back. An armed drone still explodes
  on contact (`DroneDetonator`, unchanged).
- Wind: a slow wobble of up to about 1.5 m/s, stronger below 2.5 m (prop wash).
- On the ground with no move key held, the motors idle and it sits. Any move key starts them. While it still
  touches the ground it never pushes itself down into it.

Camera:
- Looks where you aim and follows it smoothly.
- Leans into sideways moves and turns, dips when speeding up, lifts when braking.
- Shakes a little, more at speed and near the ground.
- The mod's static, HUD, signal and battery display are unchanged.
- The drone's own model (frame, propellers, payload) is hidden from the pilot while flying; its shadow stays and others
  still see it. George, 2026-12-15, after the first flight: because the view turns on its own while the body tilts,
  parts of the model clipped into view. Its renderers draw shadows only until the pilot lets go.

## Settings

New section `6. Flight` in the F12 menu. Existing sections keep their numbers, so George's saved
settings stay where they are. Like all FPV settings, changes apply the next time you take control of the drone
(`UpdateFromConfig` runs in `OnPilotEnter`).
- Flight Mode: MouseAim or Original. Default MouseAim.
- Cruise Speed 19, Boost Speed 33, Strafe Speed 9, Climb Speed 7, Reverse Speed 5 (m/s).
- Response 0.42 s (how fast it reaches the asked-for speed), Max Acceleration 30 m/s², Coast 0.55 (the share of its
  level speed it keeps asking for with no move key held; lower stops sooner), Max Tilt 48°.
- Wind 0.7 m/s (0 turns it off).
- Mouse Sensitivity 1.5 degrees per mouse unit (a guess; tune in game), Invert Mouse Y off, Key Turn Speed 109°/s,
  Key Aim Speed 69°/s.
- Camera Follow 15 per second; Camera Lean, Camera Dip and Camera Shake 1 each (multipliers; 0 turns one off).

New section `7. Flight Keybinds`: Forward W, Back S, Left A, Right D, Climb Space, Sink C, Boost
LeftShift, Turn Left Q, Turn Right E, Turn Left 2 LeftArrow, Turn Right 2 RightArrow, Aim Up UpArrow,
Aim Down DownArrow. Arm and Exit stay in `2. FPV Drone Keybinds`.

## How it works

Directions (Unity: +Y up, +Z north, left-handed). Yaw ψ turns right as it grows, pitch θ is up as it grows:
- nose = (sin ψ cos θ, sin θ, cos ψ cos θ), flat = (sin ψ, 0, cos ψ), right = (cos ψ, 0, −sin ψ).

Aim, every frame:
- ψ += mouse X × sensitivity + turn × key turn speed × dt; θ += mouse Y × sensitivity × (−1 if inverted)
  + aim × key aim speed × dt. Gamepad right stick counts as turn and aim.
- θ stays within −80° and +34°; ψ wraps. Taking control sets ψ to the drone's heading and θ to −17°.

Wanted speed v*, every physics step (v is the drone's current velocity):
- W (forward f > 0): nose × f × (boost ? boost speed : cruise speed).
- S (f < 0): flat × f × reverse speed.
- plus right × side × strafe speed, plus up × climb × climb speed.
- With no forward or sideways key: plus (v.x, 0, v.z) × coast.
- plus wind: wind × (sin(1.3t + p1) + 0.5 sin(2.9t + p2), 0.4 sin(1.7t + p3), sin(1.1t + p2) + 0.5 sin(3.3t + p1)),
  × 2.5 below 2.5 m above ground. p1 to p3 are random per flight; height comes from a raycast down on
  `HighPolyWithTerrainMask`.
- While grounded, v*.y is at least 0.

Acceleration:
- a = (v* − v) / response, cut to max acceleration, then cut again so the new speed doesn't pass boost speed.
- Applied as `AddForce(a − Physics.gravity, ForceMode.Acceleration)`, so the net acceleration is a, gravity
  included. `RigidBody.drag` is 0 in mouse-aim flight (the prefab's own drag would fight it) and the prefab's
  value in Original.

Body:
- The thrust direction is a − gravity. The body's up points along it, tilted at most max tilt from vertical, and
  its heading follows ψ at the camera's follow rate. Set with `MoveRotation`; angular velocity is zeroed each
  step, like a flight controller holding attitude.
- `Thrust` (which drives the propellers, motor sound and battery drain in `BaseDroneController.Update`) is
  |a − gravity| / `Drone Thrust Force` (25), cut to 0..1: about 0.39 hovering. Battery drain is the same as with
  the original flying while in the air.
- Motors idle (no force, `Thrust` eases to 0) on the ground with no move key held, and with an empty battery or
  no signal.

Camera, every frame (`Update`, after the rigidbody's interpolation):
- Its yaw and pitch ease toward ψ and θ at the follow rate (1 − e^(−15 dt)).
- Its acceleration is measured from `CameraPos` between frames and eased (1 − e^(−10 dt)).
- Lean: accelerating right or turning right lowers the right side. 0.045 rad per m/s² of sideways acceleration
  plus 0.11 rad per rad/s of turning, at most 0.6 rad (34°), eased at 8/s, × Camera Lean.
- Dip: speeding up tips the view down, braking up. 0.013 rad per m/s², at most 0.35 rad, eased at 8/s,
  × Camera Dip.
- Shake: 0.0055 rad × (0.4 + speed / boost speed), × 2.2 below 2.5 m, × Camera Shake, as sin(31t) on pitch and
  cos(27t) on roll.
- Pitch after dip and shake stays within −86° and +69°.
- `CameraPositionPatch` uses this rotation at `CameraPos` for an FPV drone in mouse-aim flight. Everything else
  (Original flight, the recon drone) is unchanged.

Code (in `FPVDroneModClient`):
- `Flight/FlightSettings.cs`: the numbers above, with the numbers read from the demo as defaults.
- `Flight/FlightInput.cs`: forward, side, climb, boost, turn, aim, mouse X and Y for one frame.
- `Flight/FlightAim.cs`: ψ and θ, and applying a frame's input.
- `Flight/FlightModel.cs`: wanted speed, acceleration, wind, body rotation, `Thrust`.
- `Flight/FlightCamera.cs`: the camera's state and its rotation each frame.
- These five use only `Vector3`, `Mathf` and `Quaternion`'s constructor, multiplication and vector rotation, which
  are plain C# in UnityEngine.CoreModule, so they run in the checks outside the game. Rotations are built with
  their own axis-angle helper, not `Quaternion.Euler` or `LookRotation` (engine calls).
- `Config/FlightConfig.cs`: the two new sections and `ToSettings()`. Bound in `Plugin.Awake` after the
  existing six.
- `FPVDroneController`: reads the mode in `UpdateFromConfig`. In mouse-aim flight its `Update` reads
  `DroneInput.ReadFlightInput()` once and updates the aim and camera, and its `FixedUpdate` flies; the original
  `ApplyPitch`/`ApplyYaw`/`ApplyRoll` and `ApplyThrust` paths run only in Original.
- `DroneInput`: `ReadFlightInput()` (keys, mouse, gamepad), and in mouse-aim flight its own `Update` only handles
  arm and leave.
- `CameraPositionPatch`: the branch above.

Errors: the mouse-aim parts of `Update` and `FixedUpdate` are in try/catch. The first error is logged with
`Plugin.Logger.LogError` (not `DebugLogger`, which is silent unless debug is on); after that the drone stops
flying for that flight, its motors idle and it falls, and the camera goes back to `CameraPos`. The game keeps
running.

Senezh: `DroneWatch` reads the drone's `RigidBody` (position and velocity), `Owner`, `IsBeingControlled`,
`Grounded`, `IsAboutToBeDestroyed` and `IsInInventory`. All stay real, so the squad needs no change. The drone
mod's own bot behavior (`DroneCombatLayer`, removed for Senezh roles) reads the same.

## Checks

A console project, `Checks/FlightChecks` (net10.0, not in `FPVDroneMod.sln`), compiles the five `Flight` files with
UnityEngine.CoreModule from the dev install and steps them at 50 Hz:
- Hovering: no input and no wind at rest gives a = 0 and `Thrust` 0.39.
- From rest, each key held for 5 s reaches its speed: cruise 19, boost 33, sideways 9, climb 7, backwards 5.
- Aiming down at −80° with W held dives (falling faster than 15 m/s after 3 s).
- Coasting from 19 m/s: at most 40% left after 1 s, under 0.6 m/s after 3.5 s, height unchanged.
- S from 19 m/s stops in under 0.8 s.
- Random input for 10,000 steps never passes max acceleration or boost speed.
- The body is upright when hovering, never tilts past 48°, tips its nose down when speeding up and its right side
  down when accelerating right.
- Mouse up raises the aim, inverted lowers it, mouse right turns right; the aim stops at −80° and +34° and wraps
  in yaw; E held 1 s turns 109°.
- Grounded never asks to go down. Wind stays within its bound and is zero at 0.
- The camera reaches the aim within 0.3 s, lowers its right side when accelerating or turning right, never leans
  past 34°, dips when speeding up, shakes more with speed and near the ground, and has no lean, dip or shake at 0.

Then: build with `-p:SPTPath="E:\SPT ALL\SPT MOD Dev"` (copies into the dev install), check the installed DLL
matches the build, and check BepInEx's log for errors at the next game start.

## In game (George)

- [ ] Take off with Space and hover hands-off.
- [ ] Fly around: cruise, boost, slide sideways, dive at the ground and pull up.
- [ ] Mouse up aims up.
- [ ] Leave mid-air with Backspace: it drops.
- [ ] Arm it with K and fly into something: it explodes.
- [ ] Fly at a Senezh squad: the breacher shoots it down.
- [ ] Switch Flight Mode to Original in F12, take control again: the old flying is back.
- [ ] Mouse speed feels right (tune Mouse Sensitivity in F12 if not).
- [ ] No part of the drone shows in the view, also looking straight down and while boosting.

## Not part of this

- The recon drone.
- Defilade's height ceiling, boost zoom, crash tumble and link-loss rules. The mod keeps its own signal and jamming.
- Fika: this install has no Fika part of the drone mod. A Fika version would need the new attitude synced.
- Offering this back to peinwastaken: George's call, later.

## Updates

- 2026-12-15: renamed (George): it is "mouse-aim flight", never named after the game. F12 sections `6. Flight` and
  `7. Flight Keybinds`, Flight Mode `MouseAim` or `Original`. Code: `FlightConfig`, `UsesMouseAimFlight`.
