# Changelog

## 1.0.0
- Unit tests: 154
- Integration tests: 91
- TestLab tests: 84
- Visual tests: 1
- A boat chest that another mod resizes while the game runs is noticed within two seconds, in both directions: the stool chests, the F6 page and the server follow.
- On a dedicated server without the mod that enlarges the boat chest, an admin's game tells the server the size of the boat chest. The server takes it only from an admin and keeps it, so the stool chests get the same size there.
- General > Stool Chest Size Follows Boat Chest (default on): off keeps the stool chests at the smallest size of the boat. Items that no longer fit go into cargo crates after you confirm.
- General > Enable Stool Chest Crafting is always in the config; it only works while a mod that crafts from chests is active.
- General > Deposit Order: items stored without a chosen cell go to the first free cell from the top (default), from the bottom, or as the game decides.
- The key that opens a stool chest is your own setting (Controls > Open Stool Chest Key, default Shift+E).
- First version: one chest per stool on the Karve, Longship and Ashlands longship, Shift+E to open it, a mast overview called Boat inventory (all chests), a lock per stool chest, console players served through the boat chest, cargo crates when the boat breaks, a journal of every chest (with the world id) and an admin restore button.
- Stool chests are at least 5x2 and copy the size of the boat chest when a mod makes it bigger.
- A chest is tidied when you close it.
- A journal snapshot per world save, so a loaded world backup is not mistaken for lost items.
- With a mod that crafts from chests: an option (off by default) to use the stool chests too.
- Boat chests another mod enlarged are followed; stool chests have at most 8 columns.
- Players without the mod can join a server that has it.
