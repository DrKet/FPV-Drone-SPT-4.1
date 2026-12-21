# Drone boxes (dev aid)

The Dev Tools mod draws boxes round bots through walls (its ESP). The drone mod does the same for drones, with the
distance, so you can keep track of your own drone and a Senezh operator's strike drone in a test raid.

## Using it

F12 → `0. General` → **Show Drone Outlines** (off by default).

- Your drones: cyan, `#33E0FF` (`Drone Outline Color (yours)`).
- Everyone else's drones — a Senezh drone operator's strike drone, another player's in co-op: orange,
  `#FF5A2A` (`Drone Outline Color (others)`).
- Both are hex strings; an unreadable value falls back to the default colour.
- Under the box: the distance in metres.

## How it works (`Components/DroneOutline.cs`)

- Runs on the `GameWorld` object, added in `GameStartedPatch` (raid lifetime, its own try/catch; on an error it logs
  `Drone boxes stopped` and switches off).
- `OnGUI`, repaint only. For each of `BotDroneListener.ActiveDrones` that is not in a pack or about to be destroyed
  (and not the one the local player is flying): the viewport position from the game's camera (viewport, so DLSS or FSR
  render scale doesn't shift it), and a square `ViewRules.BoxPixels` wide: 0.7 m at that distance, at least 24 pixels.
- Nothing on the drone changes.

The first version (2026-12-20) painted the drone's own meshes; on a drone a few pixels wide that was nearly invisible,
so George asked for the box (2026-12-20).

## Checks

`Checks/FlightChecks/BotAiChecks.cs`: the box size cases and source checks of the component, the raid hook and the F12
config.
