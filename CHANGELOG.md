# Changelog

## 1.1.8
- Fixed: picking up a drone, everything else you can do at one, and leaving its camera only reacted to a very quick tap of the key. A slower press works, too, now.
- Fixed: with something to pick up right at a drone, one press could do both. The item goes first now.

## 1.1.7
- Fixed: on some PCs the drone and controller recipes were missing for the whole session (an error about the crafting system in the log). The mod now waits for the game's crafting system and adds them as soon as it is there.
- If one part of the drone setup fails when a world loads, the rest (your saved drones, the island props, the trees) still loads.

## 1.1.6
- **The island now loads around the drone.** Flying to a distant camp showed only its smoke. Now you see the tents, the cannibals, the real trees and the grass, and bombs hurt whoever is below. It works in single player, for guests in multiplayer and on dedicated servers.
- **The drone controller has its own recipe:** 1 circuit board, 1 battery pack and 2 sticks. Its old parts were also part of the drone and of eight of the game's recipes, so the crafting mat could make the wrong thing.
- Your body stays safely where it stood while you look through a faraway drone.

If a drone still turns into a handheld radio, update Captives Colonies: its radio got a new recipe in 2.0.5.

In multiplayer, update everyone and the server too.

## 1.1.5
- A drone that lands on a raft or houseboat now stays where it set down while the raft moves, instead of being left hanging in the air. A wreck lying on a raft goes along with it too.
- Fixed: a grenade or other item hanging under a drone could keep its solid collider after a load. A raft the drone sat on ran into it, got stuck and could tip over.

## 1.1.4
- Runs only on the official RedLoader. On the Modstoke loader it now stays off and says so in the log: "This mod requires official RedLoader, you can install it using the SOTF Mods Launcher at https://sotf-mods.com/launcher".

## 1.1.3
- Multiplayer: a player joining asks the host again (a few times) until everything has arrived, instead of missing it when the first answer gets lost.
- Multiplayer: picking up a drone or controller from the island, salvaging, taping and swapping batteries as a guest can no longer lose the item when a network message gets lost. Requests are sent again and never applied twice.
- Multiplayer: a drone another player launched shows up even if its first message got lost.
- Multiplayer: fixed the "exception thrown while handling lost packet" errors that could fill the log during heavy network traffic.
- The host and every player need this version (the network messages changed).

## 1.1.2
- Loading a game is about 2.5 seconds faster: the mod finds Endnight's drone props by walking the island's scene roots instead of searching every object in memory (twice).
- Building the tree list for drone collisions no longer stalls single frames after loading; it works a few milliseconds per frame.

## 1.1.1
- The drone and controller now lie flat on the backpack mat, in view on the gravel beside the tool rack, instead of under the shovel.
- Their hitboxes match their shape, so pointing at them picks them (and not the club spot they were copied from, or their neighbours).
- With QuickInventory 1.0.6 they get painted icons in the 2D inventory.

## 1.1.0
- The drones and the controller Endnight left on the island can now be picked up: look at one and press E. There are three drones and a controller at a camp in the west, and one more drone in a bunker. In multiplayer the first player to press E gets it, everyone sees it gone, and the world remembers it.
- Dedicated servers: the mod now runs on them. Before, the server did not load it at all, so drones could not be picked up after landing and nothing was saved. Flying, picking up, payloads, repairs, batteries, wrecks and the island's drones all work there now, and the server's save keeps them.
- A drone that ended up under the ground (for example after a server restart) is put back on top.

## 1.0.4
- Multiplayer fix: two players loading grenades, molotovs or bombs onto the same drone at the same moment both get theirs on. Before, one of the two items vanished. If the drone fills up, whoever was second keeps their item.

## 1.0.3
- Multiplayer: when two players salvage the same wreck at once, only the first gets the parts; taping a drone or swapping its battery no longer costs both players an item.
- Smoother flying and controller screens: the on-screen numbers and the controls box are only redrawn when they change.
