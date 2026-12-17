# The mod seems to do nothing, what should I check?

1. The mod needs **KydlCore** (the mod manager installs it for you). Without it the mod does not start.
2. Open the F6 menu and look for the **Chests** page. If it is missing, the mod did not load: check `BepInEx/LogOutput.log`.
3. Make sure `[General] Enable Mod` is `true` in `com.kydldev.BoatStoolChests.cfg`.
4. Only the vanilla boats are supported: Karve, Longship and Ashlands longship. Other boats keep their normal chest.
5. For bug reports turn on `[DebugLog] Enable`, reproduce the problem and attach `BepInEx/LogOutput.log`.