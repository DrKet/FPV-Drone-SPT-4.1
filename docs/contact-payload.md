# Contact payloads go off on bodies

George, 2026-12-15: a frag drone flew into a bot and didn't go off; it went off on the ground just behind him
(Raid Review: 1.5 m from the leader, 0.9 m above his feet, on a slope).

## Why

- A contact payload only learned about a body from its trigger, a small collider under the drone.
- The game has two ways of telling a trigger about a body, and neither suits a fast drone:
  - The physics engine reports it only at a physics step where the two overlap (60 a second). Triggers get no
    continuous checking, so at 20 to 40 m/s the drone covers a body's width in one or two steps and can skip it.
  - Each player also looks for triggers around itself (`TriggerColliderSearcher`): an overlap of its own bounds, sent
    off and read a frame later, only on the layers in `EFTHardSettings.TriggersCastLayerMask`, and only asked again
    once that player has moved.
- The ground works because the drone's body stops on it and the trigger stays inside it.
- Which of the two failed in that raid isn't known yet: the payload now logs it once per arming (below).

## What it does now

- `ContactPayload.FixedUpdate`: while armed, each physics step sweeps a 0.15 m sphere (`ContactRule.Radius`) along the
  whole stretch the payload covered since the last step (`Physics.SphereCastNonAlloc`, or an overlap when it hasn't
  moved), on the player layer and the body-part layer, triggers included.
- A hit counts when it belongs to a living player who isn't the pilot (`ContactRule.Counts`): the drone's owner, or the
  player at this computer when the owner isn't known. Body parts map to their player through `BodyPartCollider.Player`,
  the player's own collider through `GameWorld.GetPlayerByCollider`.
- The trigger still works as before, for the ground, water, walls and the BTR. A payload goes off once.
- A bot's armed drone also goes off on any hard jolt (2026-12-22): 3 m/s or more of velocity change in one physics
  step (`ContactRule.Impact`; the flight model itself stays under 1). Before, a miss could strike the ground on the
  frame, the small trigger underneath never touching, bounce, and fly back at the target. The player's own drone is
  unchanged. Log: "Contact payload went off on impact".
- If the sweep throws, it logs, stops, and the trigger alone is left.

## Log lines (always on, one or two per drone)

- "Contact payload armed: trigger ... on layer ...; bodies search that layer: ...; physics pairs it with bodies: ..."
- "Contact payload went off touching <name>" (the sweep) or "Contact payload went off on its trigger: <object> on layer
  <layer>" (the old way).

## Checks

`Checks/FlightChecks/ContactChecks.cs`: the stretch and who counts. The sweep itself needs the game.

## In-game

- [ ] Fly an armed frag drone into a standing bot: it goes off on him, not on the ground behind.
- [ ] Also at full speed, and grazing his shoulder.
- [ ] Arming it at your feet and taking off doesn't set it off on you.
- [ ] Hitting the ground, a wall, water still sets it off.
