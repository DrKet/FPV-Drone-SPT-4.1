# Bot drone AI (both drone types)

Written 2026-12-19, when Senezh undropped its drone operator (Senezh `docs/drone-operator.md`). The drone mod now
carries a small autopilot that can fly **either** drone for a bot: the recon drone and the FPV strike drone. Another
mod asks for it through `FPVDroneModClient.Bots.BotPilot` by reflection; nothing has to reference this assembly.

## What it is

| File | Role |
|---|---|
| `Bots/AutopilotRules.cs` | Pure decisions, testable outside the game (`Checks/FlightChecks/BotAiChecks.cs`). |
| `Bots/BotDroneAutopilot.cs` | A component on a bot-flown drone: turns an order into the pilot's inputs. |
| `Bots/BotPilot.cs` | The public API other mods call, by reflection (`FindDropped`, `TakeControl`, `Attack`, ...). |
| `Components/Drone/FPVDroneController.cs` | A bot pilot now gets the mouse-aim flight model (`IsBotPiloted`, `BotSteer`, `BotHold`). |

A bot-flown drone has no camera, no HUD and no keys: `DroneInput` stays disabled. The drone itself flies, drains its
battery, makes its sound (3D from the drone, full volume within 8 m, silent from 120 m or 200 m) and takes damage as always.
A bullet makes an FPV drone's payload a dud and cuts its motors (`CutMotors`), so it falls; `Dud(drone)` says so.

## Orders

`BotPilot.TakeControl(drone)` starts the drone for a bot and adds the autopilot. Then one order at a time:

- `Attack(drone, target)` — **FPV strike drone only**. Call it again with a new point to follow a moving target.
  Changed 2026-12-20 (George: it went up fast and flew straight at him). Phases from `AutopilotRules`, the path from
  `ApproachRules`:
  1. **Takeoff**: out of the trees along the model's 34 degree nose-up limit, W at half (`Forward = 0.5,
     Climb = 0.6`), already heading round the swing circle. The cruise height is picked at random for each attack,
     15 to 30 m above the higher of launch and target. A target within 15 m flat is dived at at once.
  2. **Cruise (swing)**: about 10.5 m/s round a circle about the target, radius 0.7 x the flat launch distance (kept
     30 to 55 m), toward the attack side, at the cruise height.
  3. **Dive**: once within 20 degrees of the attack side (or well inside the circle), nose at the target, full W, no
     boost. A contact payload is armed once within 30 m; an airburst (`TriggerPayload`) is set off within 2.5 m.
  4. **Done**: after 90 s the attack is given up and the drone holds where it is.
  With no side asked for, it is 90 to 150 degrees round from the launch line, left or right at random.
- `ComeFrom(drone, direction, spreadDegrees)` — FPV only: the final run comes from this direction (world), give or
  take the spread. Senezh passes "behind the target" with 90 degrees. Before or during an attack.
- `Circle(drone, centre, radius, height)` — FPV only: round and round the centre at that radius and height above it,
  about 8.5 m/s. Senezh uses it while its target is indoors.
- `FlyTo(drone, point, turn)` — either type: fly to a point and hold there (recon: the stick rules below; FPV:
  aim at the point and fly forward until within 2 m, then hover).
- `Hover(drone)` — either type: hold position (FPV level hover; recon zeros the sticks and holds its height).
- `Land(drone)` — either type: go down and sit on the ground (recon: `AltitudeInput = -1` until grounded; FPV:
  `Climb` from the height above ground, easing off near the ground).
- `Release(drone)` — back to no order, so `Steer` can fly the recon drone by hand again.
- `State(drone)` — `"None"`, `"FlyTo"`, `"Land"`, `"Hover"`, `"Circle"` or `"Attack:<phase>"` for reading a raid.
- `DropFresh(pilot, droneItem)` — drops a fresh copy of a drone item at the bot's feet (`BotSupply.cs`): a new
  `DroneItem` built from the source's templates with its payload and battery, thrown with `GameWorld.ThrowItem`, so
  the mod's own `DropItemPatch` gives it to the pilot like a drone a player drops. For a bot with an unlimited
  supply (Senezh's operator in test mode): the copy never has to sit in a backpack. Returns the new drone or null;
  its own try/catch.

`Steer(drone, climb, forward, side, turn)` is unchanged: the caller supplies the recon drone's sticks every tick (the
Senezh signaller's recon drone still does this). `TakeControl` now takes either drone type, and `FindDropped` returns
either type.

## Recon drone rules (moved here from Senezh)

`AutopilotRules.ReconStick` and `ReconClimb` are the same stick math the Senezh recon drone flew with
(`Senezh.Drones.ReconRules.Stick`/`Climb`): wanted speed toward the point capped at 6 m/s, stick gain 0.25 per m/s
of error, climb within a 1 m band, stop climbing at 4 m/s, stop sinking at 3 m/s. A mod that flies its recon drone
with `FlyTo` gets the same flight the signaller's drone has.

## FPV bot flight in `FPVDroneController`

- `OnPilotEnter(false)` (a bot) always uses the mouse-aim flight model, whatever `6. Flight` is set to for the player.
- `StartBotFlight()` initialises the flight like `StartFlight()` but leaves the model and the camera alone
  (nothing hidden, no flight camera: `HasFlightCamera` is false for a bot).
- `BotSteer(input, aimYaw, aimPitch)` sets the input and the aim for the next physics step; `BotHold()` zeroes the
  input and levels the aim. `FlyFrame()` skips the player's input/camera read for a bot.
- `HeightNow` exposes the ground distance from the last physics step, for landing.

## Checks

`Checks/FlightChecks/BotAiChecks.cs`: the recon stick/climb cases; the swing path, strike phases, goals, inputs, arm
and airburst distances, the timeout; aim yaw/pitch and their limits; landing push; the bullet box, screen box and
sound numbers; and source checks of the game-side code. Run: `dotnet run -c Release` in `Checks/FlightChecks` (234
checks in all).

## Not yet seen in a raid

- The swing, the circle, the slower takeoff and the no-boost dive have only pure-rule and source checks. Tune the
  numbers in `AutopilotRules` and `ApproachRules` after the first raids.
- `DropFresh` (the fresh copy for an unlimited supply) is built from the drone's own item templates and dropped
  through the game's own `ThrowItem`; it has not been run in a raid yet.
- The recon drone does not use `FlyTo` yet: the Senezh signaller still computes its sticks with `Steer`.
