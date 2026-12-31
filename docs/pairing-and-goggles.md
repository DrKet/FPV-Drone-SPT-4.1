# Goggles and pairing

George's dev copy of the FPV Drone Mod, 2026-12-15. Approved by George the same day.

## Why

- The FPV goggles were required to fly, and George finds them annoying. The future Senezh drone operator won't wear
  them either.
- A dropped drone had to be picked with Use before it could be flown. George: it should pair automatically, and Use
  should only be needed to switch to another drone on the ground.

## What changes

Two settings in F12, section `0. General`:

- **Require FPV Goggles**, off by default. Off: holding the controller is enough to fly. On: the goggles are needed,
  as in the original mod. The goggles work the same as before when worn.
- **Pair Dropped Drones**, on by default. Off: only Use picks a drone, as in the original mod.

With Pair Dropped Drones on:

- A drone you drop becomes your drone at once ("SELECTED DRONE", as with Use). Pull the trigger to fly it.
- Drop another one and the newest is yours. Use on any of your drones still switches to it, and the controller's
  drone list shows every drone you picked or dropped.
- When your drone is gone (blown up, shot down and destroyed, or picked up), the last one you picked or dropped that is
  still out takes over. If none is out, nothing is paired.
- Only your own drones, and only for you: bots dropping a drone pair nothing.
- This works for the recon drone too.

The flying itself is unchanged: mouse-aim flight is the default (`docs/mouse-aim-flight.md`, George: the original
flying was "terrible"). Its F12 setting still offers Original as a fallback.

## How it works

- `GeneralConfig.RequireGoggles` and `GeneralConfig.PairDroppedDrones`.
- `DroneHelper.CanPilotDrone` skips the goggles check when Require FPV Goggles is off.
- `DropItemPatch` calls `DroneHelper.PairDropped` for a drone the local player drops.
- `BaseDroneController.DestroyDrone` and `PoolItemReturnToPoolPatch` call `DroneHelper.PairNext` when the drone that
  was yours goes. It picks with `DronePairing.PickNext` (no game types, tested in `Checks/FlightChecks`): the last entry
  in `SelectedControllers` that is out, active, not being destroyed and yours. Pairing keeps each drone once in that
  list, so its order is who was picked last.
- Not while the raid ends (no game world) or while you are dead. Errors are logged and swallowed: at worst you press
  Use as before.

## Update, 2026-12-30: the goggles are removed

George: they aren't needed and are annoying to use. The item, its model and view mask, Mechanic's offer, both quest
rewards, the Require FPV Goggles setting and the eyewear code are gone. The controller alone flies the drone. Pairing
is unchanged. A profile that still holds the goggles has to get rid of them before updating.
