// LocalOwnership.cs - ownership for a client-side value: the local player always owns it.

using KydlCore.Core;

namespace BoatStoolChests.Features.Example.Infrastructure;

/// <summary>
///     EXAMPLE: the example value is a local setting, so this client always owns it. A networked feature reads its
///     ZNetView / ZDO here.
/// </summary>
internal sealed class LocalOwnership : IOwnership
{
    private const bool IsLocal = true;
    public bool IsOwner => IsLocal;
    public long OwnerId => 0L;
}
