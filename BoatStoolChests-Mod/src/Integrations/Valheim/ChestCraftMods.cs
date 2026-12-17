// ChestCraftMods.cs - is a mod loaded that crafts or builds from chests (any of them, D-035)?

using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     Such a mod has to change both how the game counts crafting material and how it takes it, so a foreign patch on
///     both methods is taken as one. Mods that only make crafting free (devcommands) are left out.
/// </summary>
internal static class ChestCraftMods
{
    private static readonly string[] NotCrafting = { "com.kydldev.", "server_devcommands", "com.drakemods." };

    internal static bool Present()
    {
        bool counts = Foreign(AccessTools.Method(typeof(Player), "HaveRequirementItems")) ||
                      Foreign(AccessTools.Method(typeof(Player), "HaveRequirements",
                          new[] { typeof(Piece), typeof(Player.RequirementMode) }));
        bool takes = Foreign(AccessTools.Method(typeof(Player), "ConsumeResources"));
        bool present = AzuBoxes.Present || (counts && takes);
        ModLog.Verbose($"ChestCraftMods.Present: counts {counts}, takes {takes}, returns {present}");
        return present;
    }

    private static bool Foreign(MethodBase method)
    {
        ReadOnlyCollection<string> owners = method != null ? HarmonyLib.Harmony.GetPatchInfo(method)?.Owners : null;
        bool foreign = owners != null && owners.Any(o => !NotCrafting.Any(n => o.StartsWith(n)));
        ModLog.Verbose($"ChestCraftMods.Foreign: {method?.Name}, returns {foreign}");
        return foreign;
    }
}
