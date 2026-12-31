# PMC bots with strike drones

Design, 2026-12-30, approved by George the same day. Built, and seen in one raid (below).
What changed while building is under "Built differently".

Points marked **(for George)** were my picks; he took them as they are.

## Goal

Now and then a BEAR or USEC bot carries an FPV strike drone and uses it. He has to have seen you first. Then he gets out
of sight, lies down, launches, and the drone comes for you. Shoot it down, get indoors, or find him: he is lying still
and not shooting. It should be a rare scare, not something that happens every fight.

It is part of the drone mod, so it works without Senezh and without SAIN, and works with both.

## In the raid

### Who has one

- BEAR and USEC bots, level 15 and up. Not scavs, bosses or Senezh. SPT picks PMC levels around yours, so a new profile
  meets few or none.
- **Chance: 5% per PMC (for George).** SPT's waves add up to about 22 PMCs a raid on most maps, and about 5% of those
  is one drone PMC a raid, sometimes none, sometimes two. 10% would be about two.
- Not on Factory, Labs or the Labyrinth: there is no open sky.
- **Kit (for George):** 1 or 2 drones (70% one, 30% two), each with the fragmentation payload and a LiPo battery, plus
  the controller, in his backpack. No HEAT and no airburst.
- He needs a backpack with room. About 1 in 7 PMCs has none, or one that is too small. They simply get no drone.
- **You can loot what he didn't use.** A drone sells for a lot (about 343,000 roubles on the flea), so finding him first
  pays off.

### When he launches

All of these at once:

- He **saw** the target himself in the last 20 seconds. Hearing alone is not enough.
- The target is outdoors, 40 to 150 m away.
- No enemy is within 40 m of him, nobody has hit him or shot close to him for 8 seconds, and he isn't badly hurt or
  bleeding.
- There is a spot within 15 m that is out of the target's sight and under open sky.
- No other bot of his group has a drone up, and fewer than two PMC drones are up in the whole raid.

He then goes to the spot, lies down (crouches if he can't), waits 1.5 seconds and launches. If he can't get there in 12
seconds he drops the idea and may try again 30 seconds later.

### What the drone knows

This is the big difference from Senezh. The Senezh operator always knows where every enemy near him is, also through
walls. For PMCs that would feel like cheating, so **(for George)**:

- The drone flies to where he last saw you.
- It only follows you while the **drone** can see you: within 80 m of it, with a clear line.
- Lose it and it goes for the last place it saw you, looks around there for 10 seconds, then lands.
- So breaking its line of sight, or moving after he saw you, works.

### Indoors

No launch at somebody indoors. If you go in while it is up, it circles outside for 15 seconds, then lands. It does not
dive on the doorway as Senezh's does.

### While he flies

- He lies still and doesn't shoot.
- He lets go of the controls if he is hit or shot at, if an enemy comes within 40 m, or if somebody else's drone comes at
  him. The drone hovers 3 seconds, lands, and counts as used. He goes back to fighting normally.
- If he dies, the drone lands. A dive that has already started finishes.
- With a second drone, he waits at least 60 seconds before using it.

### What already works and stays the same

- The flight: one of four ways in, weaving, going round things, the boosted dive.
- You hear it from 200 m and see the outline box if that is on. One bullet makes it a dud.
- Your jammers and Senezh's signaller cut its signal.
- Other bots run from it or shoot at it if its pilot is their enemy.

## Settings

| Where | Setting | Default |
|---|---|---|
| Server, `config/pmcdrones.json` | `chance` (percent per PMC, 0 = none) | 5 |
| Server, `config/pmcdrones.json` | `minLevel` | 15 |
| Server, `config/pmcdrones.json` | `secondDroneChance` | 30 |
| F12, `8. PMC Drones` | PMC Bots Use Strike Drones | on |
| F12, `8. PMC Drones` | Most PMC Drones At Once | 2 |

The chance is on the server because the server makes the bots, so it needs a server restart. Off in F12 means they still
carry drones but never launch. For testing, the dev install gets `chance` 100.

The build copies `Resources` over the installed mod, which would reset a settings file kept there. So
`pmcdrones.json` is not in `Resources`: the server writes it with the defaults the first time it starts, and nothing
overwrites it after that.

## How it is built

### Server

- `Services/PmcDroneKitService.cs`: decides who gets a kit and puts it in the backpack.
- `Patches/PmcDroneKitPatch.cs`: a prefix on SPT's `BotLootGenerator.GenerateLoot`, so the drone gets its room before the
  loot. Senezh does the same for its operator and only touches its own roles, so the two don't clash.
- Uses `BotGenerationDetails.IsPmc`, `BotLevel` and `Location`, and SPT's own `AddItemWithChildrenToEquipmentSlot`.

### Client

| File | Job |
|---|---|
| `Bots/Pmc/PmcStrikeRules.cs` | All the decisions and numbers above. Pure, so `Checks/FlightChecks` can test them. |
| `Bots/Pmc/PmcDronePilot.cs` | On a PMC that carries a kit: the steps from waiting to landing. |
| `Bots/Pmc/PmcHideSpot.cs` | Finds the spot: walkable, hidden from the target, open sky. |
| `Bots/Pmc/DroneEyes.cs` | What the drone can see. |
| `Bots/Layers/PmcPilotLayer.cs`, `Bots/Logic/PmcPilotAction.cs` | Takes the bot over, walks him to the spot, holds him still. |
| `Bots/SainHandOff.cs` | Tells SAIN to let go of him. By reflection, so SAIN isn't required. |

The flight itself is the existing `BotPilot` and `BotDroneAutopilot`, unchanged.

The hiding spot and the holding still are ported from Senezh, where they have already been through raids. Senezh keeps
its own copy for now; moving it onto this one is a separate job.

### Working with SAIN

SAIN runs the PMCs' fighting through BigBrain layers. Its highest for normal play is 85 (flashed), then 80 (avoid
threat), and combat is far lower. The pilot layer is **90**: above those, so SAIN doesn't pull him up mid-flight, and
below the drone mod's own reaction to an enemy drone (9999), so he still dodges one. A pilot's own drone doesn't scare
him: the drone mod already treats a drone as friendly when its pilot isn't the bot's enemy.

What he has seen comes from the game's own `EnemyInfo` (`PersonalLastSeenTime`, `PersonalLastPos`). SAIN replaces parts
of bot vision, so the first step of the build is to log these for a few PMCs in a raid and make sure they are still
filled in with SAIN installed. If not, the same facts come from SAIN when it is there.

### If something breaks

An error logs once and switches that bot's drone use off for the raid. He goes on as a normal PMC. A server error leaves
him without a kit, and the bot is still made.

## Build order

Each step ends with something to try.

1. **Kits.** PMCs carry drones as loot. Checked on the server by making a few hundred PMCs and counting.
2. **Launch.** At `chance` 100: he spots you, hides, lies down, launches at where he saw you.
3. **Drone sight.** Following, losing you, indoors, letting go of the controls.
4. **Balance.** Back to 5%, a few normal raids, tune the numbers.

## Checks

- Pure rules: who gets a kit, when he launches, when he lets go, target choice, what the drone does when it loses you,
  both limits on drones in the air.
- Server: a few hundred PMCs per map. The share with a kit, nothing on the closed maps, no missing parts, nobody but
  PMCs.
- In raids, for George: he hides before launching; breaking line of sight shakes the drone off; rushing him makes him
  drop the controls; unused drones can be looted; normal PMC fighting is unchanged; about one drone PMC a raid at 5%.

## Risks

- **SAIN.** Holding a SAIN bot still took several rounds for Senezh. PMCs use the same method, but their brains
  differ and it hasn't been tried on them.
- **Friends of the pilot.** His group may move on while he lies there. He catches up afterwards.
- **Trees.** On Woods he often won't find open sky, so expect fewer launches there.
- **Quests.** A PMC killed at the controls counts as a normal PMC kill. Nothing changes for quests.
- **Fika.** Not covered, as in the rest of this build.

## Left out

PMCs with recon drones, two pilots working together, drones for scavs or bosses, other payloads, and drones hunting
players by sound.

## Built differently

- **Sneaking up on him.** The design said any enemy within 40 m makes him let go. He would then sense somebody behind him,
  so now he has to know they are there: seen in the last 20 seconds, or within 10 m.
- **No blind dives.** Some attacks start their dive from up to 65 m, before the drone could look for anybody. On its way to a
  last known place the drone breaks such a dive off and looks round instead. Only a drone that sees somebody dives.
- **SAIN and sight.** Read in SAIN's code: it runs the game's own look check, so `PersonalLastSeenTime` is filled in. The log
  line "sees his first enemy" shows it in a raid.
- No second class for the drone's kit on the client: the pilot switches himself off when he carries none.

## First raid, 2026-12-30

11 PMCs carried drones. Seven went for cover, five drones went up: two at George (both hit him), three at Partisan, Knight
and Big Pipe. SAIN did not get in the way. One drone switched between chasing and looking round eleven times and never
dived: any branch in its line of sight ended the chase and started the attack over. It now keeps chasing for 2 seconds.

## Reading a raid

`BepInEx/LogOutput.log`, lines starting with `PMC drone:`: carries, sees his first enemy, takes cover to launch, launches,
the drone sees / looks round / circles / lands, lets go of the controls and why, is gone / was shot down, and why he
doesn't launch (at most every 30 s).

Server test, 2026-12-30: at 100% every PMC with room had a kit (116 of 130 on Customs), none on Factory, Labs or the
Labyrinth, none below level 15, nobody but BEAR and USEC bots, every drone complete. At the default 5%: 64 of 1,400.
