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
- The FPV strike drone has a fisheye lens and a wider view (F12, `1. FPV Drone`: Fisheye Strength, Camera Field Of
  View). The HUD stays straight. See `docs/fisheye.md`.

**No goggles, and pairing** (F12, `0. General`)
- The FPV goggles are gone: holding the controller is enough to fly.
- **Updating from a version with the goggles?** Sell or throw away every pair first, on every profile, while the old
  version is still installed. Then delete the old `FPVDroneModClient` and `FPVDroneModServer` folders before copying in
  the new ones, or the old goggles files stay behind.
- **Pair Dropped Drones**, on by default: a drone you drop is paired at once. When it's gone, the last drone you
  dropped or picked that's still out takes over. Use still switches between drones.

**Payloads and jamming**
- Contact payloads now go off when the drone flies into a person. Before, a fast drone could pass through a body
  and only go off on the ground behind it.
- Jamming works again: a jammer is set up every raid, and a drone gets its signal back once it's out of range.
- A drone that loses its signal carries a dud from then on. A pilot who takes it back with signal can arm it
  again.

**Models**
- New models and textures for both drones, the batteries, the three payloads and the radio controller. The recon
  battery has its own model instead of the game's energy accumulator. The prefabs they sit in (scripts, colliders,
  sounds, animations) are peinwastaken's, and so are the BTR wrecks, the HUD and the quests.

**Quests**
- Remote Business starts at level 15 (it asked for level 99), and any drone hit counts for First Deployment, not
  only head hits.

**PMC bots with strike drones**
- About one PMC bot a raid carries one or two FPV strike drones and launches them at somebody he has seen. The drone only
  follows what it can see, so breaking its line of sight shakes it off. How many carry one is set in the server mod's
  `config/pmcdrones.json` (`chance`, percent); F12, `8. PMC Drones` turns their use off. See `docs/pmc-strike-drones.md`.

**For other mods**
- A bot can fly either drone (`Bots/BotPilot.cs`, `Bots/BotDroneAutopilot.cs`, `docs/bot-drone-ai.md`): the
  recon drone on sticks or `FlyTo`/`Hover`/`Land`, and the FPV strike drone with the mouse-aim flight model
  (`Attack`: climb out, then one of four ways in (a swing round, a low run with a pop-up, a high drop, a fly-by that
  comes back), a weaving approach and a boosted dive; `ComeFrom` picks the side, `Circle` waits over a point). A jammer can spare its own squad's drones. The Senezh faction mod (not public
  yet) uses this for its recon drone and its drone operator's strike drones.
- A bot's strike drone climbs steeply out of the trees, and if it stops moving while it should be flying it climbs
  8 m straight out before carrying on. See `docs/trees-and-hitbox.md`.
- A bot's drone can be heard in 3D from where it is: full volume within 8 m, silent from 255 m (recon) or 200 m
  (strike). Only the local pilot's own drone plays in the pilot's ears (2D).
- A bot's drone is easier to shoot: bullets hit a box about twice the size of its body.
- A shot FPV drone no longer explodes: the hit pops the game's own impact for the drone's material (sparks and
  the tink), the payload becomes a dud and the motors cut, and it falls. A shot recon drone pops the same burst
  and then drops (it used to just vanish).

**Dev aid: drone boxes** (F12, `0. General` → `Show Drone Outlines`)
- Every deployed drone — yours and the bots' (a Senezh operator's strike drone) — gets a box on screen, through walls,
  with the distance in metres. Yours are cyan (`#33E0FF`), everyone else's orange (`#FF5A2A`); both colours are
  configurable. The box never gets smaller than 24 pixels. See `docs/drone-outline.md`.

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
