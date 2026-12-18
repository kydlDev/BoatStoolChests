// DepositOrder.cs - where an item that is put into a stool chest window without a chosen cell lands.

namespace BoatStoolChests.Core;

/// <summary>The cell an item takes when the game picks it (store all, shift click, pick up into the chest).</summary>
internal enum DepositOrder
{
    /// The first free cell from the top.
    FromTop,

    /// The first free cell from the bottom.
    FromBottom,

    /// The game decides per item (most items from the bottom, weapons and tools from the top).
    Game
}

/// <summary>The names of the drop-down in the config (a name with a space shows better than FromTop).</summary>
internal static class DepositOrders
{
    internal const string FromTop = "From Top";
    internal const string FromBottom = "From Bottom";
    internal const string Game = "Game";

    /// The drop-down values, in the order they are listed.
    internal static readonly string[] Names = { FromTop, FromBottom, Game };

    /// The order a config value names (the game's own choice for anything unknown).
    internal static DepositOrder Parse(string name)
    {
        DepositOrder order = name switch
        {
            FromTop => DepositOrder.FromTop,
            FromBottom => DepositOrder.FromBottom,
            _ => DepositOrder.Game
        };
        RuleLog.Verbose($"DepositOrders.Parse(name={RuleLog.Shown(name)}): returns {order}");
        return order;
    }
}
