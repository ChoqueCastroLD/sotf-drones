# Drones

Craft an FPV drone and its controller. Fly it through its own camera, send it to hover, follow you, circle a spot or watch from high above, record a patrol route, and drop grenades, molotovs and time bombs on whatever is below.

![Flying through the drone's camera](screenshots/01-fpv.jpg)

Single player and multiplayer. Every player needs the mod. Requires [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.

## Crafting

Both are crafted on the inventory mat, from parts you already find on the island:

| Item | Ingredients |
|---|---|
| Drone | 1 circuit board, 2 wire, 1 duct tape, 1 battery pack |
| Drone controller | 1 circuit board, 1 wire, 1 battery pack |

The drone and the controller are built from the drone and controller props found on the island.

## The controller

Equip the controller and you hold it in both hands, like the binoculars. Its screen shows what the drone sees, live. Under the picture, a small strip shows the mode, the battery and the height.

![The controller in your hands](screenshots/02-controller.jpg)

| Key | With the controller in hand |
|---|---|
| **Left click** | Launch the drone (with no drone out), or fly it |
| **R** | Change the drone's mode |
| **Right click** | Drop what the drone carries |

Launching takes the drone from your backpack, sets it on the ground in front of you, and it unfolds its arms, spins up and lifts off.

### Modes

| Mode | What it does |
|---|---|
| Hover | Stays where it is |
| Follow me | Flies behind you and a little above, wherever you go |
| Orbit | Circles the spot it was looking at, camera on the middle |
| Bird's eye | Climbs high above you and looks straight down |
| Return | Comes back and lands at your feet |
| Patrol | Flies the route you recorded, over and over, camera included (only once a route is recorded) |

## Flying

Left click with the controller in hand to see through the drone. Your body stays where it stands, holding the controller.

| Key | While flying |
|---|---|
| **W A S D** | Move |
| **Space / Ctrl** | Up / down |
| **Shift** | Boost |
| **Mouse** | Turn and tilt the camera |
| **Left click** | Drop one payload |
| **Hold left click** | Detonate everything on board, drone included |
| **R** | Record a route, and press again to save it (the drone then patrols it) |
| **E** | Back to your body |

The camera view shows the mode, battery, signal, height, speed and distance, what the drone carries, and a marker where a drop would land. The link cuts out with a burst of static: when you leave, when the drone goes too far (signal fades past about 400 m, lost at 550 m) and when it is destroyed. If you take damage while flying, you snap back to your body.

When the signal is lost, the drone flies back to you on its own.

## Payloads

Hold a **grenade**, **molotov** or **time bomb**, look at the drone and press **E** to hang it under the drone. It carries up to three of one kind.

![Two grenades on board](screenshots/03-payload.jpg)

Dropped payloads fall with the drone's speed and are the real thing: a grenade bursts where it lands, a molotov breaks and burns, a time bomb keeps its own fuse. Hold left click while flying and everything on board goes off at once, drone and all.

![A molotov dropped from the drone](screenshots/05-molotov.jpg)

## Battery

A full battery lasts about 10 minutes of flight, and boosting drains it faster. When it runs low, the drone's lights blink red and the camera view warns you. An empty drone lands where it is. Once it is on the ground and below 60 %, hold a battery pack, look at it and press **E** to put in a fresh one.

## Picking it up

Look at a landed or hovering drone and press **E**: it stops its propellers, folds its arms and comes back into your backpack, along with anything it still carries.

![Bird's eye view on the controller](screenshots/04-birds-eye.jpg)

## Notes

- In multiplayer each player can have their own drone out. Everyone sees every drone fly and every payload fall. A drone left behind by a player who leaves lands and can be flown or picked up by anyone.
- Drones, their payloads, battery and recorded routes are saved with your game. A drone still flying when you save is on the ground when you load.
- Console commands: `drones_status` lists the drones, `drones_give` gives a drone, a controller and some payloads (for testing).

## Install

1. Install [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.
2. Get the mod from [sotf-mods.com](https://sotf-mods.com/), or build it from this repository.
3. Put `Drones.dll` and the `Drones` folder (with `manifest.json`) in the game's `Mods` folder.

## Building

Requires the .NET 6 SDK and the game with RedLoader installed, since the project references the game's assemblies.

```
dotnet build -c Release
```
