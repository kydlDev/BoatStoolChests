// SetExampleValueCommand.cs - the example command: set the example value to a requested number.

using BoatStoolChests.Core;
using KydlCore.Core;

namespace BoatStoolChests.Features.Example.Application;

/// <summary>
///     EXAMPLE command: the player (hub slider) or a test hook asks for a new example value. Immutable data.
/// </summary>
internal sealed class SetExampleValueCommand : Command<float>
{
    internal SetExampleValueCommand(float requested)
    {
        Requested = requested;
        RuleLog.Verbose($"SetExampleValueCommand: created - requested={requested:0.###}");
    }

    internal float Requested { get; }
}
