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
battery, makes its sound (3D from the drone, full volume within 8 m, heard to 250 m) and takes damage as always.
A bullet makes an FPV drone's payload a dud and cuts its motors (`CutMotors`), so it falls; `Dud(drone)` says so.

## Orders

`BotPilot.TakeControl(drone)` starts the drone for a bot and adds the autopilot. Then one order at a time:

- `Attack(drone, target)` — **FPV strike drone only** (new). Call it again with a new point to follow a moving
  target. Phases from `AutopilotRules` (changed 2026-12-19 after the first raid, George):
  1. **Takeoff**: climbs out **toward the target** at the model's 34 degree nose-up limit with W and Space held
     (`Forward = 1, Climb = 1`: up ~17.6 m/s, forward ~15.7 m/s), so it is above the canopy in about 1 to 1.7 s and
     still moving toward the target from the first second (George, 2026-12-20: caught on trees after launch). The
     cruise height is picked at random for each attack between `StrikeCruiseMin` 15 m and `StrikeCruiseMax` 30 m
     above the higher of launch and target. A target already within dive range skips straight to the dive.
  2. **Cruise**: level at the cruise height toward the point **short of the target**, `DiveDistance` =
     height x 1.5 (kept 25 to 60 m) from it — not to a point above the target.
  3. **Dive**: the dive starts `DiveDistance` out (25 to 45 m for the 15 to 30 m heights), aiming the nose down at
     the target (about a 32 degree dive). Boost is only switched on within 20 m (`StrikeBoostDistance`), so the
     drone does not overshoot while it turns down. A contact payload is armed once within 30 m; an airburst
     (`TriggerPayload`) is set off within 2.5 m.
  4. **Done**: after 90 s the attack is given up and the drone holds where it is.
  The drone keeps the mouse-aim model's wind and speed limits (the 0.42 s response and 30 m/s^2 cap are why the
  dive has to start well out); the dive is a straight ram, not a steer.
- `FlyTo(drone, point, turn)` — either type: fly to a point and hold there (recon: the stick rules below; FPV:
  aim at the point and fly forward until within 2 m, then hover).
- `Hover(drone)` — either type: hold position (FPV level hover; recon zeros the sticks and holds its height).
- `Land(drone)` — either type: go down and sit on the ground (recon: `AltitudeInput = -1` until grounded; FPV:
  `Climb` from the height above ground, easing off near the ground).
- `Release(drone)` — back to no order, so `Steer` can fly the recon drone by hand again.
- `State(drone)` — `"None"`, `"FlyTo"`, `"Land"`, `"Hover"` or `"Attack:<phase>"` for reading a raid.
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

`Checks/FlightChecks/BotAiChecks.cs` (80 checks): the recon stick/climb cases; strike phases, goals, inputs, arm and
airburst distances, the timeout; aim yaw/pitch and their limits; landing push; and source checks that `BotPilot`,
`BotSupply`, the autopilot and `FPVDroneController` still do all of the above. Run: `dotnet run -c Release` in
`Checks/FlightChecks` (217 checks in all with the rest: 7 the drone outline dev aid, docs/drone-outline.md; 11 shot feedback, sound and the dud that falls, docs/shot-drones-and-sound.md; 8 trees and hitboxes, docs/trees-and-hitbox.md).

## Not yet seen in a raid

- The strike drone's flight (takeoff under cover, cruise height, the dive, arming and going off) has only pure-rule
  and source checks. Tune the numbers in `AutopilotRules` after the first raids.
- `DropFresh` (the fresh copy for an unlimited supply) is built from the drone's own item templates and dropped
  through the game's own `ThrowItem`; it has not been run in a raid yet.
- The recon drone does not use `FlyTo` yet: the Senezh signaller still computes its sticks with `Steer`.
