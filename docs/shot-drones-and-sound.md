# Shot drones and drone sound

George, 2026-12-20 (after the second raid).

## A shot FPV drone is a dud that falls

- A bullet on any of the FPV drone's colliders — body, payload or battery — now goes to `BaseDroneController.OnHit`.
  It used to call `payload.Detonate()` (it exploded in the air on the first hit).
- What happens now (in order):
  1. `HitFeedback.Sparks(damageInfo, ...)` — the game's own bullet impact for the material that was hit (the
     drone's thin metal): sparks, the puff and the tink, at `HitPoint`, along `HitNormal`, no decal. It is
     `Effects.Get(material).Emit(point, normal, null, withDecal: false, volume: 1)`. Its own try/catch
     (`Drone hit feedback failed`), so a failure never stops the hit logic.
  2. `payload.MakeDud("was shot")` — from then on it can't go off or be armed (log: "A drone was shot: its
     payload is a dud"); the fuse event goes out disarmed.
  3. `CutMotors()` — `FPVDroneController.MotorCut` turns the mouse-aim flight model's force off (and the
     original flight's thrust and roll/pitch/yaw input); `BotDroneAutopilot` stops steering. Gravity takes it
     down. (The drone's drag is 0 in mouse-aim flight, so it drops properly.) It also stops the motor sound
  (2026-12-22: the loop idled on while it fell and lay there); taking the drone again starts it.
- A second hit does nothing more (the payload is already a dud; only the impact pops again).
- On the ground it stays a dud. Like a jammed drone, taking it again with signal clears the dud
  (`OnPilotEnter` → `ClearDud`, `MotorCut = false`), so a recovered drone can be armed and flown again.
- Senezh's drone operator sees it through `BotPilot.Dud(drone)`: `SquadStrike` counts the drone used ("was shot
  down") and the next one goes 13 s later.
- `BatteryController.OnHit` no longer destroys the battery object; it calls the drone's `OnHit` like the others.
- `BasePayloadController.OnHit` goes to the drone's `OnHit` when it has a `DroneController` (it used to detonate).

## A shot recon drone pops, then drops

The recon drone has no payload: `OnHit` pops the same `HitFeedback.Sparks` at the hit and then `DestroyDrone()`
as before. It used to vanish with no effect and no sound.

## Sound: louder, and in 3D from the drone

- `DroneSoundController.VolumeMin` 0.1 → 0.2 and `VolumeMax` 0.8 → 1.0: a drone moving and coming at you is a
  little louder (at cruise thrust ~0.4 that is about 0.37 → 0.52 of the mixer volume).
- `BotPilot.BotSoundMinDistance` 5 → 8 m (max 250 m unchanged): a bot's drone stays at full volume out to 8 m
  and fades to 250 m, so the approach is heard sooner.
- Direction: the AudioSource sits on the drone (its own position moves with it) and `DroneSoundController.Update`
  now sets `spatialBlend` every frame: 0 (2D, in the pilot's ears) only when the local player is flying that
  drone and it isn't bot-piloted; 1 (full 3D) for every other drone — a Senezh operator's strike drone, a
  recon drone, another player's in co-op. Before, `spatialBlend` was set once in `OnPilotEnter`, so it was
  right for bots (already 1), but nothing re-asserted it.

### Silent past the hearing range (2026-12-20)

Unity's logarithmic rolloff stops fading at `maxDistance` and stays faint forever, so George heard a recon drone from
over 400 m. `BotPilot.Quiet` now sets a custom rolloff curve from `ViewRules.Volume`: full within 8 m, the usual
1/distance falloff, and exactly 0 from 255 m for the recon drone (George hears it to about 175 m) and 200 m for the strike drone. This replaces the
250 m maximum above.
