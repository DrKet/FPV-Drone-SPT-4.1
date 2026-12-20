# Trees after launch, and the drone hitbox

George, 2026-12-20.

## Not caught on trees after launch

The FPV strike drone used to climb out at 25 degrees with W only (forward 17.2 m/s, up 8.0 m/s): it spent 43 m
of horizontal flight below 20 m of height, most of it at trunk and branch level. Now:

- `StrikeClimbPitchDegrees` 25 -> **34** (the model's nose-up limit, `FlightAim.PitchMax`) and the takeoff input is
  `Forward = 1, Climb = 1`: W gives 19 m/s along the nose (up 10.6, forward 15.7) and Space adds 7 m/s of climb, so
  it goes up at ~17.6 m/s and forward at ~15.7 m/s (a ~48 degree path): cruise height 15 to 30 m is reached in 0.9
  to 1.7 s over 13 to 27 m instead of 2 to 3.75 s over 32 to 64 m.
- **Unstick** (all FPV orders, `BotDroneAutopilot.Unstick` + `AutopilotRules.Stuck`): every `StuckSeconds` 0.8 s the
  autopilot compares the drone's position with the last check. If it was told to move (`FlightInput.Moving`), is
  powered (not `MotorCut`, not destroyed) and not grounded, and moved less than `StuckDistance` 0.8 m, it is stuck
  on something (a trunk, a wall, a cranny): the autopilot aims straight along the model's nose-up limit
  (`UnstickPitch` = `FlightAim.PitchMax`) with `UnstickInput` (W + Space), keeping the heading it had, until it has
  climbed `UnstickClimb` 8 m above where it stuck or `UnstickSeconds` 2.5 s pass, then goes back to the order.
  Log: `Drone stuck at (x, y, z): climbing out`. Hovering and landed drones are never "stuck" (no move input, or
  grounded); `Land` is excluded.

## Hitbox a little bigger

`Helpers/Hitbox.cs`: the drone's ballistic colliders - the body (`DroneBody`, mesh `DroneCollider`), the battery
(`Model`) and the payload (`Payload`) on both drone types - are convex `MeshCollider`s. `Hitbox.Enlarge` copies each
hull's mesh and pushes its vertices out around the hull centre by `Hitbox.Scale` **1.35** (e.g. the FPV frame's
0.33 x 0.35 x 0.034 m hull becomes about 0.45 x 0.47 x 0.046 m), then assigns it as the collider's `sharedMesh`
(Unity recooks the convex hull). The bullet target and the physics shape grow together. It also handles
Sphere/Capsule/Box colliders if a drone ever uses them. Called from `BaseDroneController.GetReferences` for the
body and, when present, the battery and payload hulls; idempotent - a grown mesh's name ends in " (hitbox)" and is
skipped. The tree fix above is what keeps the slightly larger hull from mattering near branches.
