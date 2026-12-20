# Drone outlines (dev aid)

The Dev Tools mod draws bots as through-walls silhouettes (its ESP Chams). The drone mod now does the same
for drones, so you can keep track of your own drone and a Senezh operator's strike drone in a test raid
without the Dev Tools source.

## Using it

F12 → `0. General` → **Show Drone Outlines** (off by default).

- Your drones: cyan, `#33E0FF` (`Drone Outline Color (yours)`).
- Everyone else's drones — a Senezh drone operator's strike drone, another player's in co-op: orange,
  `#FF5A2A` (`Drone Outline Color (others)`).
- Both are hex strings; an unreadable value falls back to the default colour.

## How it works (`Components/DroneOutline.cs`)

- Runs on the `GameWorld` object, added in `GameStartedPatch` (raid lifetime, its own try/catch; on an error
  it logs `Drone outlines stopped` and restores every material it touched).
- Every 0.25 s it walks `BotDroneListener.ActiveDrones` — every drone in the raid, the player's and the
  bots' — and skips `IsInInventory` (packed) or `IsAboutToBeDestroyed` drones.
- For a new drone it swaps the `sharedMaterials` of its `MeshRenderer`/`SkinnedMeshRenderer` children to one
  material made with `Shader.Find("Hidden/Internal-Colored")`: `_ZTest` Always (8), `_ZWrite` 0, `_Cull` off
  (2), `_SrcBlend` One, `_DstBlend` Zero, `renderQueue` 4000 — Dev Tools' Chams recipe, a solid silhouette
  seen through walls. Particle/trail/line renderers are left alone.
- Originals are saved per renderer and put back when the toggle goes off, or the drone goes back in a pack,
  is about to be destroyed or is gone.
- Like Dev Tools' chams, this changes what is drawn on the client only; it is a test aid, not a gameplay
  feature.

## Checks

`Checks/FlightChecks/BotAiChecks.cs` (7 source checks): the chams recipe, the active-drone walk and its
skips, the two colours, restoring the originals, own meshes only, the raid hook and the F12 config.
