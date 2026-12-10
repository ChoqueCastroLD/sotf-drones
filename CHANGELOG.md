# Changelog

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
