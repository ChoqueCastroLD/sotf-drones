# Drones

Craft an FPV drone and its controller. Fly it through its own camera, send it to hover, follow you, circle a spot or watch from high above, and drop grenades, molotovs and time bombs on whatever is below. Fly it carefully: it hits trees, breaks in crashes and drowns in water, and the cannibals notice it.

![Flying through the drone's camera](screenshots/01-fpv.jpg)

Single player and multiplayer. Every player needs the mod. Requires [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.

## Crafting

Both are crafted on the inventory mat, from parts you already find on the island:

| Item | Ingredients |
|---|---|
| Drone | 1 circuit board, 2 wire, 1 duct tape, 1 battery pack |
| Drone controller | 1 circuit board, 1 battery pack, 2 sticks |

The drone and the controller are built from the drone and controller props found on the island.

### Found on the island

Endnight left a few drones and a controller lying around the island. Look at one and press **E** to take it, ready to fly. There are three drones and a controller at a camp in the west, and one more drone in a flat in one of the bunkers. Each can be taken once per world. In multiplayer the first player to press **E** gets it, and it is gone for everyone.

## The controller

Equip the controller and you hold it in both hands, like the binoculars. Its little LCD screen shows the drone's state live: the link strength, the mode, the height, a compass needle pointing at the drone, how far away it is, and the battery and speed as stepped bars.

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

![Looking straight down from high above, with the drop marker](screenshots/04-birds-eye.jpg)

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
| **E** | Back to your body |

The island comes alive around the drone, not only around your body: far camps show their tents, fires and cannibals, trees and grass are the real ones, and bombs hurt whoever is below. In multiplayer this works for every player.

The camera view shows the mode, battery, signal, height, speed and distance, what the drone carries, and a marker where a drop would land. The link cuts out with a burst of static: when you leave, when the drone goes too far (signal fades past about 400 m, lost at 550 m) and when it is destroyed. If you take damage while flying, you snap back to your body.

When the signal is lost, the drone flies back to you on its own.

## Damage

The drone is light and fragile, and the camera view shows a blinking **DAMAGED** warning once it is hurt.

- **Trees** stop it: trunks and the solid part of the crowns, anywhere on the island and at any height.
- **Scrapes and crashes** hurt it. Hit something hard at full boost and it blows up.
- **Flying into a creature** hurts the creature and the drone.
- **Water** (rivers, lakes, the sea) kills it at once.
- **Shooting it** or hitting it with a weapon blows it up.

A broken drone lies where it fell, smoking. Hold duct tape, look at it and press **E** to tape it back together; the same repairs a drone that is only damaged (once it has landed). One that sank, or that you would rather take apart, can be salvaged for a circuit board and some wire, plus whatever it still carried.

![A broken drone, smoking where it fell](screenshots/06-wreck.jpg)

## Cannibals

A buzzing drone draws attention. Cannibals that hear it stop, wonder what that was, come to look and call the others over. Fly into one and it gets hurt, and so does the drone.

## Payloads

Hold a **grenade**, **molotov** or **time bomb**, look at the drone and press **E** to hang it under the drone. It carries up to three of one kind.

![Two grenades on board](screenshots/03-payload.jpg)

Dropped payloads fall with the drone's speed and are the real thing: a grenade bursts where it lands, a molotov breaks and burns, a time bomb keeps its own fuse. Hold left click while flying and everything on board goes off at once, drone and all.

![A molotov dropped from the drone](screenshots/05-molotov.jpg)

## Battery

A full battery lasts about 10 minutes of flight, and boosting drains it faster. When it runs low, the drone's lights blink red and the camera view warns you. An empty drone lands where it is. Once it is on the ground and below 60 %, hold a battery pack, look at it and press **E** to put in a fresh one.

## Picking it up

Look at a landed or hovering drone and press **E**: it stops its propellers, folds its arms and comes back into your backpack, along with anything it still carries.

## Notes

- In multiplayer each player can have their own drone out. Everyone sees every drone fly and every payload fall. A drone left behind by a player who leaves lands and can be flown or picked up by anyone.
- Drones, their payloads, battery and damage are saved with your game. A drone still flying when you save is on the ground when you load.
- Dedicated servers are supported: install the mod on the server and on every player.

## Console commands

Open the console with **F1**. They act on your drone, else the nearest one.

| Command | What it does |
|---|---|
| `drones_help` | Lists the commands |
| `drones_give` | A drone, a controller, payloads and batteries |
| `drones_status` | Lists every drone: mode, position, battery, damage |
| `drones_recall` | The drone flies back and lands at your feet |
| `drones_here` | The drone appears in front of you, hovering (stuck or lost) |
| `drones_mode <hover\|follow\|orbit\|bird\|return\|land>` | Sets its mode |
| `drones_land` | Lands where it is |
| `drones_charge` | Full battery |
| `drones_fix` | Repairs it completely |
| `drones_hurt [amount\|boom]` | Damages it (0 to 1), or blows it up |
| `drones_arm <grenade\|molotov\|bomb> [1-3]` | Loads payloads without spending items |
| `drones_pickup` | Packs it into your backpack from wherever it is |
| `drones_infinite` | Toggles an endless battery |
| `drones_clear` | Removes every drone in the world (host only) |

## Install

1. Install [RedLoader](https://github.com/ToniMacaroni/RedLoader) 0.8.6.
2. Get the mod from [sotf-mods.com](https://sotf-mods.com/), or build it from this repository.
3. Put `Drones.dll` and the `Drones` folder (with `manifest.json`) in the game's `Mods` folder.

## Building

Requires the .NET 6 SDK and the game with RedLoader installed, since the project references the game's assemblies.

```
dotnet build -c Release
```
