// ViewChoice.cs - pure rule: which chest view a player gets when opening the boat chest (seat now or seat just left).

using BoatStoolChests.Core;

namespace BoatStoolChests.Features.StoolChests.Domain;

/// <summary>
///     D-023: a player without the mod picks a stool chest by sitting on the stool. Seated within reach of the boat
///     chest, that view opens directly. A stool beyond reach is picked by sitting on it, standing up and opening the
///     boat chest within <see cref="RememberSeconds" />; the remembered seat is used once. Views: 0 boat chest, k + 1
///     stool k, -1 mast overview. Pure: no Unity / Valheim types.
/// </summary>
internal static class ViewChoice
{
    internal const float RememberSeconds = 60f;
    internal const int NoView = int.MinValue;

    /// The view to open: the seat the player is on, else a remembered seat that is fresh enough, else the boat chest.
    internal static int Pick(int seatedView, int rememberedView, float rememberedAge)
    {
        int view = 0;
        if (seatedView != NoView)
        {
            view = seatedView;
        }
        else if (rememberedView != NoView && rememberedAge >= 0f && rememberedAge <= RememberSeconds)
        {
            view = rememberedView;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Verbose(
                $"ViewChoice.Pick(seated={seatedView}, remembered={rememberedView}, age={rememberedAge}): " +
                $"returns {view}");
        }

        return view;
    }
}
