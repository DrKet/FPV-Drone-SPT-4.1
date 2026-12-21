# Trees after launch, and the drone hitbox

George, 2026-12-20.

## Not caught on trees after launch

The FPV strike drone used to climb out at 25 degrees with W only (forward 17.2 m/s, up 8.0 m/s): it spent 43 m
of horizontal flight below 20 m of height, most of it at trunk and branch level. Now:

- `StrikeClimbPitchDegrees` 25 -> **34** (the model's nose-up limit, `FlightAim.PitchMax`). Since the slower flight
  path (2026-12-20, docs/bot-drone-ai.md) the takeoff input is `Forward = 0.5, Climb = 0.6`: the same steep path out
  of the trees at a little over half the speed.
- **Unstick** (all FPV orders): replaced 2026-12-20. Pushing forward and up held a drone against a wall or under a
  roof. See "Going round things, and getting unstuck" in docs/bot-drone-ai.md.

## Bullet box (bots' drones)

The first try (834e4ab) grew each drone's own convex hulls by 1.35. Those meshes can't be read in the game
("Not allowed to access vertices on mesh 'DroneCollider' (isReadable is false)"), so the hulls came out empty and no
drone could be hit at all. The hulls are now left alone.

`Helpers/Hitbox.cs` `AddBulletBox` (called by `BotPilot.TakeControl`): a child object `BulletBox` of the body's
ballistic collider object with a `BoxCollider`, on the `Deadbody` layer like the hulls. The game's bullets look for the
ballistic collider on the hit object or its parent, so a hit on the box counts as a hit on the drone. Its size is the
body's bounds twice over, the thinnest side at least 20 cm (`ViewRules.HitboxSize`): about 70 x 70 x 20 cm for the FPV
frame. It is a trigger when the game's raycasts hit triggers (`Physics.queriesHitTriggers`), so it doesn't collide with
anything; the log line "Bullet box on a bot's drone: ..." says which. The local player taking the drone removes it.
