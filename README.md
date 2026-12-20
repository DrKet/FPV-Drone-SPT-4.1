# FPV Drone Mod for SPT 4.1

An unofficial build of [peinwastaken's FPV Drone Mod](https://github.com/peinwastaken/SPTFPVDroneMod) for
SPT 4.1.6, with changes to how the drone flies and a set of fixes. It started from the original's `4.1-dev`
branch (commit 20a6e69, mod version 0.9.0), because the original has no SPT 4.1 release yet.

All credit for the mod itself goes to peinwastaken. This repo only adds the changes listed below. It is not an
official release; for the original, use the link above.

## What's different from the original

**Flying**
- **Mouse-aim flight** (the default): the mouse aims, W flies toward where you aim, and the drone hovers when no
  key is held. The original flying is still there as a fallback: F12, `6. Flight`, Flight Mode `Original`.
- The pilot no longer sees parts of the drone's own model clipping into the camera view. Other players still see
  the drone.

**Goggles and pairing** (F12, `0. General`)
- **Require FPV Goggles**, off by default: holding the controller is enough to fly. Turn it on for the original
  behavior.
- **Pair Dropped Drones**, on by default: a drone you drop is paired at once. When it's gone, the last drone you
  dropped or picked that's still out takes over. Use still switches between drones.

**Payloads and jamming**
- Contact payloads now go off when the drone flies into a person. Before, a fast drone could pass through a body
  and only go off on the ground behind it.
- Jamming works again: a jammer is set up every raid, and a drone gets its signal back once it's out of range.
- A drone that loses its signal carries a dud from then on. A pilot who takes it back with signal can arm it
  again.

**For other mods**
- A bot can fly either drone (`Bots/BotPilot.cs`, `Bots/BotDroneAutopilot.cs`, `docs/bot-drone-ai.md`): the
  recon drone on sticks or `FlyTo`/`Hover`/`Land`, and the FPV strike drone with the mouse-aim flight model
  (`Attack`: climb out toward the target, cruise at 15 to 30 m, dive from short of the target, arm the
  payload). A jammer can spare its own squad's drones. The Senezh faction mod (not public yet) uses this for
  its recon drone and its drone operator's strike drones.
- A bot's strike drone doesn't get caught in trees after launch: it climbs out steeply (34 degrees, W and
  Space), and if it stops moving while it should be flying it climbs 8 m straight out before carrying on. See
  `docs/trees-and-hitbox.md`.
- A bot's drone can be heard in 3D from where it is, and a little louder: full volume within 8 m, fading out
  to 250 m. Only the local pilot's own drone plays in the pilot's ears (2D).
- Drones are a little easier to hit: their hitboxes (body, battery and payload) are 1.35 times their size.
- A shot FPV drone no longer explodes: the hit pops the game's own impact for the drone's material (sparks and
  the tink), the payload becomes a dud and the motors cut, and it falls. A shot recon drone pops the same burst
  and then drops (it used to just vanish).

**Dev aid: drone outlines** (F12, `0. General` → `Show Drone Outlines`)
- Every deployed drone — yours and the bots' (a Senezh operator's strike drone) — is drawn as a solid
  silhouette through walls, the same chams recipe Dev Tools uses for bots. Yours are cyan (`#33E0FF`),
  everyone else's orange (`#FF5A2A`); both colours are configurable. Drones in a pack are not outlined,
  and with the toggle off the original materials go back exactly. See `docs/drone-outline.md`.

Design notes for each change are in `docs/`. The flight math has its own checks in `Checks/FlightChecks`.

## Requirements

- SPT 4.1.6
- BigBrain
- WTT-ClientCommonLib and WTT-ServerCommonLib (3.0.3 or newer; tested with 3.0.8)

## Building

The client project builds against the game's own DLLs, so it needs an SPT install:

```
dotnet build FPVDroneModClient/FPVDroneModClient.csproj -c Release -p:SPTPath="<your SPT folder>" -p:SolutionDir=<this folder>/
dotnet build FPVDroneModServer/FPVDroneModServer.csproj -c Release -p:SPTPath="<your SPT folder>"
```

Both copy their output into that SPT install: `BepInEx\plugins\FPVDroneModClient` and
`SPT_Runtime\user\mods\FPVDroneModServer`. There is no Fika part in this build.

## License

MIT, as the original. See `LICENSE` for peinwastaken's copyright notice.
