// ModSettings.cs - the player config entries and the dev-only Tunable values of the mod.

using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using BoatStoolChests.Core;
using BoatStoolChests.Integrations.Valheim;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace BoatStoolChests.Configuration;

/// <summary>
///     All settings in one place (user rule, every mod):
///     * PLAYER CONFIG (BepInEx entries below, bound once from Plugin.Awake): only what a player should change. Clear
///     descriptions, ranges, drop-downs (enums). Descriptions never mention older versions, old names or old values.
///     * DEV-ONLY values (Tunable fields below): fixed values chosen by the user, NOT in the player's file. The user's
///     KydlTools mod (F7) finds every static Tunable here by itself and lets the user change it in game - nothing to
///     register. When the user settles a value in game, it becomes the new fixed value / default here.
/// </summary>
internal static class ModSettings
{
    // Old(...) takes its arguments as (section, key) pairs.
    private const int SectionKeyPair = 2;

    // --- dev-only fixed values (Tunables): not in the config file, KydlTools changes them for testing

    // [General]
    internal static ConfigEntry<bool> EnableMod { get; private set; }

    // no MenuKey: the mod's menu is a set of tabs in the KY hub (F6, KydlCore), see
    // src/Presentation/Hub/Registration/HubTabs.cs One functionality = one [General] switch "Enable <Category>"
    // (PROJECT_RULES 11), only when the mod has several of them, e.g.:
    //   public static ConfigEntry<bool> ColoursEnable; // bound in General as "Enable Colours" with the value of the
    //   old Colours Enable entry; on only when On && ColoursEnable.Value
    /// [General] Enable Stool Chest Crafting: always there; it only does something while a mod that crafts from chests
    /// is active.
    internal static ConfigEntry<bool> StoolCrafting { get; private set; }

    internal static bool StoolCraftingOn => On && StoolCrafting != null && StoolCrafting.Value;

    /// [General] Stool Chest Size Follows Boat Chest: on = the stool chests are as big as the boat chest (the old
    /// behaviour), off = they stay at the smallest size of the boat.
    internal static ConfigEntry<bool> StoolSizeFollows { get; private set; }

    internal static bool StoolSizeFollowsBoat => StoolSizeFollows == null || StoolSizeFollows.Value;

    /// [General] Deposit Order: where an item lands in a stool chest window when no cell is chosen.
    internal static ConfigEntry<string> DepositOrder { get; private set; }

    // [Controls] each player's own; not decided by the server
    internal static KyKey StoolChestKey { get; private set; }

    // [DebugLog]
    internal static ConfigEntry<bool> DebugLog { get; private set; }

    /// Is the mod switched on ([General] Enable Mod)? Off = inert: no effects; nothing built is removed.
    internal static bool On => EnableMod == null || EnableMod.Value;

    /// The gate of one feature (IFeature.IsEnabled): Enable Mod AND its own [General] Enable {Feature} (null = a mod
    /// with one feature: Enable Mod only). Read at call time, never cached, so a config change applies at once.
    internal static bool FeatureOn(ConfigEntry<bool> ownEnable)
    {
        bool on = On && (ownEnable == null || ownEnable.Value);
        if (ModLog.IsDue("ModSettings.FeatureOn", RuleLog.DetailSeconds))
        {
            ModLog.Every("ModSettings.FeatureOn", RuleLog.DetailSeconds,
                $"ModSettings.FeatureOn: returns {on} - enableMod={On}, " +
                $"own={(ownEnable == null ? "<none>" : ownEnable.Value.ToString())}");
        }

        return on;
    }

    /// The value the player had in an entry that moved (still in the file as an orphan before DropRemoved deletes it):
    /// the first of the given (section, key, section, key, ...) pairs that holds a bool; true when there is none.
    private static bool Old(ConfigFile c, params string[] sectionAndKey)
    {
        IDictionary dict = Orphans(c);
        bool found = false;
        bool value = true;
        for (int i = 0; dict != null && !found && i + 1 < sectionAndKey.Length; i += SectionKeyPair)
        {
            found = OrphanBool(dict, new ConfigDefinition(sectionAndKey[i], sectionAndKey[i + 1]), out bool b);
            value = found ? b : value;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"ModSettings.Old: returns {value} - found={found} in {sectionAndKey.Length / SectionKeyPair} " +
                $"section/key pair(s), orphans {(dict != null ? dict.Count : 0)} (no orphan holding a bool = true)");
        }

        return value;
    }

    /// <summary>
    ///     Expected outcome: the config file's orphaned entries (moved or removed settings still in the file), or null
    ///     when this BepInEx build does not have them.
    /// </summary>
    private static IDictionary Orphans(ConfigFile c)
    {
        // OrphanedEntries is not a public member of every BepInEx 5 build (ConfigTools.DropRemoved reaches it the same
        // way)
#pragma warning disable S3011 // false positive: OrphanedEntries has no public accessor
        PropertyInfo orphans = typeof(ConfigFile).GetProperty("OrphanedEntries",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
#pragma warning restore S3011
        IDictionary dict = orphans != null ? orphans.GetValue(c, null) as IDictionary : null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.Orphans: returns {(dict != null ? dict.Count + " entries" : "<none>")}");
        }

        return dict;
    }

    /// <summary>Expected outcome: true when the orphan <paramref name="def" /> holds a bool, given in value.</summary>
    private static bool OrphanBool(IDictionary dict, ConfigDefinition def, out bool value)
    {
        value = false;
        bool found = dict.Contains(def) && bool.TryParse((dict[def] as string ?? "").Trim(), out value);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.OrphanBool: returns {found} - [{def.Section}] {def.Key} = {value}");
        }

        return found;
    }

    /// Expected outcome: every player entry is bound (returns that check).
    internal static bool Bind(ConfigFile c)
    {
        string[]
            savedLines =
                ConfigTools.Capture(c); // before the first Bind: every Bind saves the file with what BepInEx parsed

        EnableMod = c.Bind("General", "Enable Mod", Old(c, "General", "Enable mod", "General", "EnableAll"),
            ConfigOrder.First(
                "Switches the whole mod on / off while playing. Off: no effects from this mod; things already built " +
                "stay in the world."));
        DepositOrder = c.Bind("General", "Deposit Order", DepositOrders.FromTop, new ConfigDescription(
            "Where an item goes in a stool chest or the boat overview when you store it without picking a cell " +
            "(store all, shift click, picking it up into the chest). From Top: the first free cell from the top. " +
            "From Bottom: the first free cell from the bottom. Game: the game decides per item.",
            new AcceptableValueList<string>(DepositOrders.Names)));
        StoolCrafting = ModSync.Share(c.Bind("General", "Enable Stool Chest Crafting", false,
            "Mods that craft and build from chests also take from the stool chests of boats near you. This only " +
            "works while such a mod is active, whatever this is set to. Chests another player has open are left out."));
        StoolSizeFollows = ModSync.Share(c.Bind("General", "Stool Chest Size Follows Boat Chest", true,
            "On: a stool chest is as big as the chest of its boat, up to 8 columns, so a mod that enlarges boat " +
            "chests enlarges the stool chests too. Off: the stool chests stay at the smallest size for the boat " +
            "(Karve 5x2, Longship 6x3, Ashlands longship 8x4). Switching it off asks first when a chest holds " +
            "more than the smaller size has room for: those items go into cargo crates that float where the boat " +
            "is."));
        StoolChestKey = KyKey.Bind(c, "Controls", "Open Stool Chest Key",
            new KeyboardShortcut(KeyCode.E, KeyCode.LeftShift),
            "Look at a stool or the mast of a boat and press this to open its chest. A controller uses the game's " +
            "alternative interact").BlockingVanillaUse();
        DebugLog = c.Bind("DebugLog", "Enable", false,
            "Writes detailed lines about everything the mod does to the BepInEx log (for bug reports). Leave off " +
            "while playing normally.");

        ConfigTools.ApplyCommaFix(c, savedLines); // after every Bind: "3,5" typed by hand means 3.5, not 35
        ConfigTools.DropRemoved(c);

        EnableMod.SettingChanged += (s, e) => ModLog.Info("Config: Enable Mod = " + EnableMod.Value +
                                                          (EnableMod.Value
                                                              ? ", the mod is on"
                                                              : ", the mod is inert (no effects)"));
        ModLog.Verbose("Config: bound (Enable Mod " + EnableMod.Value + ", debug log " + DebugLog.Value + ")");
        return EnableMod != null && DebugLog != null;
    }
}
