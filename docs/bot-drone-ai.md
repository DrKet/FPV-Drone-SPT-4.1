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
battery, makes its sound (3D from the drone, full volume within 8 m, silent from 255 m (recon, heard to about 175 m) or 200 m (strike)) and takes damage as always.
A bullet makes an FPV drone's payload a dud and cuts its motors (`CutMotors`), so it falls; `Dud(drone)` says so.

## Orders

`BotPilot.TakeControl(drone)` starts the drone for a bot and adds the autopilot. Then one order at a time:

- `Attack(drone, target)` — **FPV strike drone only**. Call it again with a new point to follow a moving target.
  Changed 2026-12-20 (George: not the same straight line every time). Each drone rolls one of four ways in, never
  the last drone's again (`Bots/AttackRules.cs`, `AttackPlan`):

  | Style | The way in |
  |---|---|
  | Swing | Curves round to a side or behind; the arc's distance and height drift. 15 to 30 m up. |
  | Low run | 3 to 6 m off the ground, then pops up 12 m and dives. |
  | High drop | 38 to 52 m up, bowing out to one side, creeps nearly overhead, drops steeply. |
  | Fly-by | Passes about 15 m to one side as if it missed, carries on, loops round and hits from the far side. |

  Common to all: a steep climb-out first (out of the trees), a speed rolled per drone (about 14 to 19 m/s) that
  comes and goes, a weave that is gone for the last 20 m, a nose that comes round at a rate instead of snapping, and a
  full-speed dive with boost for the last 25 m. A contact payload is armed only in the dive, within 30 m; an airburst
  (`TriggerPayload`) is set off within 2.5 m. After 90 s the attack is given up and the drone holds.
  Log: `Bot strike drone: LowRun attack, speed 0.72`.
- `ComeFrom(drone, direction, spreadDegrees)` — FPV only: the final run comes from this direction (world), give or
  take the spread. Senezh passes "behind the target" with 90 degrees. Before or during an attack. A spread under 45
  degrees (Senezh's dive on a doorway) is flown as a plain swing. The fly-by keeps its own geometry.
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
either type, but never a strike drone a bot has already flown (tracked by item id: it is lying where it got stuck,
landed or was shot down).

## Going round things, and getting unstuck

George, 2026-12-20: the drone got stuck and would not path round them. `Bots/Avoidance.cs`, every strike drone order
that moves (takeoff, the four attacks, the dive, circling, `FlyTo`). This is looking ahead, not route finding.

- **Ahead:** a cast 0.6 m wide, 8 to 26 m along the way it will really fly (further the faster it goes). Blocked, it
  takes the closest clear way: 35 degrees to a side, over the top, level out from under something, 70 degrees, straight
  up, wider still. It keeps to the side it chose, and flies the detour at three quarters speed (0.4 with it within 6 m) with no weave
  or boost. The casts skip the drone's own battery and warhead. In an attack the log gets a line every 2 s:
  `Drone flight: Swing Cruise 0, 60 m to target, 20 m up, 17 m/s, going round <thing> (<layer>) 4.0 m`.
- **What counts:** every layer that physically collides with this drone's colliders, plus the solid world. Not players.
- **In the dive:** it never looks past the target. With a clear line to the target, within 12 m, or after 6 s of getting
  round things, it goes straight in.
- **Stuck** (told to move, 0.8 m in 0.8 s): straight up if there is 10 m of room, else the most open of 16
  directions, until 6 m clear or 2.5 s. Caught a fourth time within 6 m it gives up: the attack reads `Attack:Done`
  and Senezh lands it.
- Log: `Drone stuck at (x, y, z): heading out (dir); next to <thing> (<layer>)`, `... again: giving it up`.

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

`Checks/FlightChecks/BotAiChecks.cs`: the recon stick/climb cases; the four attacks (their legs, goals, inputs, weave,
boost, the timeout), arm and airburst distances, aim limits and turn rate, avoidance and escape, landing push,
the bullet box, screen box and sound numbers, and source checks of the game-side code. Run: `dotnet run -c Release` in
`Checks/FlightChecks` (289 checks in all).

## Not yet seen in a raid

- The four attacks have pure-rule checks and were flown in a throwaway simulation with the mod's flight math over flat
  open ground (all reached a standing target). Tune the numbers in `AttackRules` after the first raids.
- Avoidance was flown the same way round box obstacles (a wall, a building, a corner, a low roof, thin trees): all
  reached the target. The game's real trees, rocks and buildings are not boxes; unseen in a raid.
- `DropFresh` (the fresh copy for an unlimited supply) is built from the drone's own item templates and dropped
  through the game's own `ThrowItem`; it has not been run in a raid yet.
- The recon drone does not use `FlyTo` yet: the Senezh signaller still computes its sticks with `Steer`.
