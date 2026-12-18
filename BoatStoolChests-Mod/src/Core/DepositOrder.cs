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
