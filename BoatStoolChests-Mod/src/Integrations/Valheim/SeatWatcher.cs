// SeatWatcher.cs - server MonoBehaviour: remembers which boat seat every player sits on (D-023).

using System.Collections.Generic;
using BoatStoolChests.Core;
using BoatStoolChests.Features.StoolChests.Domain;
using KydlCore.Common;
using UnityEngine;

namespace BoatStoolChests.Integrations.Valheim;

/// <summary>
///     D-023: twice a second the server reads every player's ZDO; a player seated on a stool or the mast of a supported
///     ship is remembered, so a player without the mod can pick a stool beyond reach of the boat chest by sitting on
///     it, standing up and opening the boat chest (VanillaChestViews uses the memory once).
/// </summary>
internal sealed class SeatWatcher : MonoBehaviour
{
    private const float Interval = 0.5f;
    private float _next;
    private int _seated;
    private ZDOMan _world;

    private void Update()
    {
        if (Time.time >= _next && ZNet.instance != null && ZNet.instance.IsServer() && ZDOMan.instance != null)
        {
            _next = Time.time + Interval;
            if (_world != ZDOMan.instance)
            {
                _world = ZDOMan.instance;
                BoatLedger.ResetForWorld();
                VanillaChestViews.ResetForWorld();
            }

            _seated = 0;
            BoatLedger.Poll();
            var connected = new List<long> { ZDOMan.GetSessionID() };
            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                connected.Add(peer.m_uid);
                Look(peer.m_uid, ZDOMan.instance.GetZDO(peer.m_characterID));
            }

            StoolWindowServer.Tick(connected);

            if (Player.m_localPlayer != null)
            {
                Look(ZDOMan.GetSessionID(), Player.m_localPlayer.GetComponent<ZNetView>()?.GetZDO());
            }
        }

        if (ZNet.instance != null && ZNet.instance.IsServer())

        {
            BoatVault.Tick();
        }


        if (ModLog.IsDue("SeatWatcher.Update", RuleLog.DetailSeconds))
        {
            ModLog.Every("SeatWatcher.Update", RuleLog.DetailSeconds, $"SeatWatcher.Update: {_seated} players seated");
        }
    }

    private void Look(long peer, ZDO player)
    {
        ZDOID shipId = player != null
            ? player.GetConnectionZDOID(ZDOExtraData.ConnectionType.SyncTransform)
            : ZDOID.None;
        ZDO ship = shipId.IsNone() ? null : ZDOMan.instance.GetZDO(shipId);
        ShipLayout layout = ship != null ? VanillaChestViews.LayoutOf(ship) : null;
        int view = VanillaChestViews.SeatView(player, ship, layout);
        if (view != ViewChoice.NoView)
        {
            _seated++;
            VanillaChestViews.RememberSeat(peer, shipId, view);
        }

        if (ModLog.IsDue($"SeatWatcher.Look.{peer}", RuleLog.DetailSeconds))
        {
            ModLog.Every($"SeatWatcher.Look.{peer}", RuleLog.DetailSeconds,
                $"SeatWatcher.Look: peer {peer}, ship {shipId}, view {view}");
        }
    }
}
