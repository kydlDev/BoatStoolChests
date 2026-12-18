# BoatStoolChests

Gives every stool on the vanilla boats (Karve, Longship, Ashlands longship) its own storage chest, and adds a mast
overview that shows every chest of the boat as one inventory. **In development, not released yet.**

## Features
- **One chest per stool.** Look at a stool and press **Shift+E** to open that stool's chest. Each player can change this key: **Controls > Open Stool Chest Key**.
  Plain **E** still sits down as usual.
- **Own lock per chest.** Only one player can have a given chest open at a time, but two players can use two different
  stool chests of the same boat together.
- **Mast overview** (**Shift+E** at the mast, window **Boat inventory (all chests)**). Shows the boat chest and all stool chests as one inventory. It opens even while another player has a stool chest open; chests in use by others are left out and the window says how many. Every move is applied right away.
- **Size follows the boat.** A stool chest is at least 5x2 slots. When another mod makes the boat's chest bigger (say
  8x10) the stool chests copy that size exactly. The mod never adds cells for items: a full chest refuses more.
- **Works at any speed**, also while the boat sails at full speed.
- **Nothing is lost.** The items are stored with the boat, so they survive zone unloading, logging out and server
  restarts. A journal of every chest is kept in `BepInEx/cache/BoatStoolChests/journal.csv` (the mod never deletes it).
- **World backups:** with every world save the mod keeps a timestamped copy of the journal (the last 20, in
  `BepInEx/cache/BoatStoolChests/snapshots`) and uses the matching one when an older save is loaded.
- **Boat breaks:** all items of its chests drop into floating cargo crates.
- **Tidy on close:** when you close a chest, partial stacks of the same item are merged and the items move to the top
  left. Each chest is tidied on its own, and stacks that differ (quality, crafter, item data) stay apart.
- **Console players** (and players without the mod) reach the stool chests through the boat chest (see Multiplayer).
  Every chest keeps its own items; the mast view shows all of them.

## Admin: restore lost items
The F6 menu has a **Chests** page: the boat you are on and how full each chest is. Server admins see **Restore lost items** there only when a hidden stool chest lost items by a glitch. Items a player took out (through a chest or a crafting mod like AzuCraftyBoxes) are never given back, so the button cannot duplicate items.

## How to use
- Requires **KydlCore** (installed automatically by the mod manager).
- Stand next to a stool, look at it and press **Shift+E**. Look at the mast for the overview.

## Configuration
`BepInEx/config/com.kydldev.BoatStoolChests.cfg` (or the in-game config manager):

| Section | Setting | Default | What it does |
|---------|---------|---------|--------------|
| General | Enable Mod | true | Switches the whole mod on / off while playing |
| General | Deposit Order | From Top | Where an item goes in a stool chest or the boat overview when stored without picking a cell: From Top, From Bottom or Game (the game decides per item) |
| General | Enable Stool Chest Crafting | false | Always here, but it only does something while a mod that crafts from chests is active: that mod then also takes from the stool chests |
| General | Stool Chest Size Follows Boat Chest | true | On: stool chests are as big as the boat chest (up to 8 columns). Off: they stay at the smallest size of the boat (Karve 5x2, Longship 6x3, Ashlands longship 8x4). Switching it off asks first when items would not fit; they are then put into cargo crates that float where the boat is On a dedicated server that does not run the mod that enlarges the boat chest, an admin joining sends the chest size and the server keeps it. |
| DebugLog | Enable | false | Detailed lines in the BepInEx log for bug reports |

Edits to the file are picked up while the game runs.

## Multiplayer
With the mod **only on the server**, every player (also console players and players without the mod) gets the stool chests: sit on a stool and open the boat chest, and it shows that stool's chest. Sit at the mast and open the boat chest for the overview of all chests. A stool too far from the boat chest: sit on it, stand up and open the boat chest within a minute; it shows that stool's chest once. Only one such player per boat can have the boat chest open at a time, and the chest shows in the boat chest's width.

With the mod on the server **and** your PC you also get Shift+E on the stools and the mast overview without sitting down .

## Limitations
- Without the mod on your PC you open the stool chests through the boat chest. The game closes a chest window when you are more than 4 m away, so only some seats can open it directly (Karve: 2 stools and the mast; Longship: 2 stools; Ashlands longship: 6 stools). For the others, sit on the stool, stand up and open the boat chest within a minute.
- Without the mod on your PC only one player per boat can use the boat chest at a time, and it shows in the boat chest's width.

## FAQ
More answers (sizes, locks, console players, lost items) are in the FAQ on the mod page.

## Bug reports
Turn on `[DebugLog] Enable`, reproduce the problem, and attach `BepInEx/LogOutput.log`.

---

![KydlDev](https://raw.githubusercontent.com/kydlDev/.github/main/branding/KydlDev-banner-960x240.png)

## Get help and stay in touch
Questions, bug reports, ideas or mod requests? Come say hi in the **KydlDev Discord**: **https://discord.gg/tX2CcTNC4W**
Everyone is welcome, and it is the quickest way to reach me. Source code and issues: https://github.com/kydlDev
