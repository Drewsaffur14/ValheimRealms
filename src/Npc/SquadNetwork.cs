using System;
using System.Collections.Generic;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// Server-checked recruiting. The client asks the server "may player X recruit?", the server
    /// counts every squad member that player owns in the whole world (not just what's loaded
    /// nearby), and answers. Only then does the client pay and spawn.
    ///
    /// Lives on the plugin's GameObject on both clients and the dedicated server.
    /// </summary>
    internal class SquadNetwork : MonoBehaviour
    {
        private const string RpcRequest = "EPR_RecruitRequest"; // client -> server (requestId, playerId)
        private const string RpcReply = "EPR_RecruitReply";     // server -> client (requestId, allowed, ownedCount)
        private const float ReplyTimeout = 10f;
        private const float ReservationTime = 15f;

        private static ZRoutedRpc _registeredFor;
        private static int _nextRequestId = 1;

        // Client side: waiting for the server
        private static readonly Dictionary<int, Pending> PendingRequests = new Dictionary<int, Pending>();

        // Server side: recent approvals whose NPC may not have reached the server yet
        private static readonly Dictionary<long, List<Reservation>> Reservations = new Dictionary<long, List<Reservation>>();

        private struct Reservation
        {
            public float Time;
            public int ExpectedOwned; // world count once this recruit's NPC has reached the server
        }

        private class Pending
        {
            public float SentAt;
            public Action<bool, int> OnReply;
        }

        public static bool IsWaiting => PendingRequests.Count > 0;

        private void Update()
        {
            ZRoutedRpc rpc = ZRoutedRpc.instance;
            if (rpc != null && rpc != _registeredFor)
            {
                rpc.Register<int, long>(RpcRequest, RPC_Request);
                rpc.Register<int, bool, int>(RpcReply, RPC_Reply);
                _registeredFor = rpc;
                PendingRequests.Clear();
                Reservations.Clear();
            }

            if (PendingRequests.Count == 0) return;
            var expired = new List<int>();
            foreach (var kv in PendingRequests)
                if (Time.time - kv.Value.SentAt > ReplyTimeout) expired.Add(kv.Key);
            foreach (int id in expired)
            {
                Pending p = PendingRequests[id];
                PendingRequests.Remove(id);
                p.OnReply?.Invoke(false, -1); // -1 = no answer
            }
        }

        /// <summary>Client: ask the server whether this player may recruit one more.</summary>
        public static void AskServer(long playerId, Action<bool, int> onReply)
        {
            if (ZRoutedRpc.instance == null) { onReply(false, -1); return; }
            int id = _nextRequestId++;
            PendingRequests[id] = new Pending { SentAt = Time.time, OnReply = onReply };
            // Broadcast; only the server answers (RPC_Request ignores it everywhere else).
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcRequest, id, playerId);
        }

        // ---------------------------------------------------------------- server

        private static void RPC_Request(long sender, int requestId, long playerId)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

            int owned = CountOwnedInWorld(playerId);
            int reserved = ActiveReservations(playerId, owned);
            bool allowed = owned + reserved < Plugin.MaxSquadPerPlayer.Value;

            if (allowed)
            {
                if (!Reservations.TryGetValue(playerId, out List<Reservation> list))
                    Reservations[playerId] = list = new List<Reservation>();
                list.Add(new Reservation { Time = Time.time, ExpectedOwned = owned + reserved + 1 });
            }

            ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcReply, requestId, allowed, owned + reserved);
        }

        private static int CountOwnedInWorld(long playerId)
        {
            var zdos = new List<ZDO>();
            int index = 0;
            while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(NpcPrefabFactory.SquadPrefabName, zdos, ref index)) { }

            int n = 0;
            foreach (ZDO zdo in zdos)
                if (zdo != null && zdo.GetLong(SquadMember.KeyOwner, 0L) == playerId) n++;
            return n;
        }

        /// <summary>Approved recruits whose NPC hasn't shown up on the server yet.</summary>
        private static int ActiveReservations(long playerId, int owned)
        {
            if (!Reservations.TryGetValue(playerId, out List<Reservation> list)) return 0;
            list.RemoveAll(r => Time.time - r.Time > ReservationTime || owned >= r.ExpectedOwned);
            return list.Count;
        }

        // ---------------------------------------------------------------- client

        private static void RPC_Reply(long sender, int requestId, bool allowed, int ownedCount)
        {
            if (!PendingRequests.TryGetValue(requestId, out Pending p)) return;
            PendingRequests.Remove(requestId);
            p.OnReply?.Invoke(allowed, ownedCount);
        }
    }
}
