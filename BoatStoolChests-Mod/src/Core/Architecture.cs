// Architecture.cs - the architecture marker the lab wrapper checks before it tests this DLL.

namespace BoatStoolChests.Core;

/// <summary>
///     Which architecture this DLL is built with. The lab wrapper refuses a DLL without the tag
///     (lessons\scripts\lab-guarded.ps1 -Marker), so a TestLab run can never test an old build by mistake. Logged once
///     at startup.
/// </summary>
internal static class Architecture
{
    /// KydlDev spec layout.
    internal const int Version = 1;

    /// The marker text searched for in the DLL (UTF-16): "BoatStoolChests-KYDL-SPEC-V1".
    internal static readonly string Tag = "BoatStoolChests-KYDL-SPEC-V1";
}
