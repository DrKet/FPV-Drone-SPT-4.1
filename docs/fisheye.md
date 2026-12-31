# Fisheye lens

George's dev copy of the FPV Drone Mod, 2026-12-30. Approved by George the same day: bent picture, wider view, straight
HUD, two F12 sliders, strike drone only.

## What it does

- The strike drone's picture bulges in the middle and bends toward the edges. It still fills the screen.
- The strike drone sees wider: 110 degrees, in the same degrees as the game's own field of view setting. The player's
  own view comes back on leaving the drone.
- The HUD stays straight, as on a real FPV drone, where it is drawn over the video.
- The recon drone is unchanged.

F12, `1. FPV Drone`, both live in flight:

- **Fisheye Strength**, 0 to 1, default 0.6. 0 turns it off.
- **Camera Field Of View**, 50 to 130, default 110. Wider can cost FPS.

## How it works

- `Components/FisheyeLens.cs` uses the game's own shader, `Hidden/FisheyeShader`, on its own camera at depth 50: after
  the world, before the HUD (100) and the static and scanlines (200). If the shader isn't found, it logs a warning and
  there is no bend; the wide view still works.
- That camera covers 0.999 of the screen, like the HUD camera, not all of it. George's first flight (2026-12-30) was
  upside down: with a full-screen camera behind it, Unity has the game draw into a texture
  instead of onto the screen, and the game's last pass (`SSAAImpl`) then comes out flipped. Reproduced and fixed in a
  small Unity 2022.3.43f1 player with the same cameras.
- `CameraPositionPatch` sets the field of view and shows the lens every frame. `ControlDrone(false)` hides it, and it
  turns itself off if nothing showed it for a frame (a raid that ends mid-flight).
- `Helpers/FisheyeRules.cs` is the shader's formula and its reverse. The drone outline boxes use it to follow the bent
  picture. The formula is Unity's published one; the game's compiled copy was not read. If the boxes sit off near the
  edges, look there first.
- Strength 1 is a bend of 0.22. From 0.25 the picture folds over itself in the corners (`Checks/FlightChecks`,
  `FisheyeChecks.cs`).

## To check in game

- The picture bends, is the right way up, and the HUD is straight and readable.
- The normal view comes back after flying, crashing and dying.
- FPS at 110 degrees.
