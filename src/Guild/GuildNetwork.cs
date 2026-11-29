using System;
using EngagedProductions.ValheimRealms.Ui;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>
    /// Guild traffic. Clients send actions and ask for the current list; the server validates,
    /// saves and broadcasts. Lives on the plugin's GameObject on clients, hosts and dedicated servers.
    /// </summary>
    internal class GuildNetwork : MonoBehaviour
    {
        private const string RpcAction = "EPR_GuildAction";   // client -> server (json)
        private const string RpcState = "EPR_GuildState";     // server -> everyone (json)
        private const string RpcRequest = "EPR_GuildRequest"; // client -> server
        private const string RpcReply = "EPR_GuildReply";     // server -> client (message)

        private const float RequestInterval = 10f;

        private static ZRoutedRpc _registeredFor;
        private static float _lastRequest;

        private void Update()
        {
            ZRoutedRpc rpc = ZRoutedRpc.instance;
            if (rpc != null && rpc != _registeredFor)
            {
                rpc.Register<string>(RpcAction, RPC_Action);
                rpc.Register<string>(RpcState, RPC_State);
                rpc.Register(RpcRequest, RPC_Request);
                rpc.Register<string>(RpcReply, RPC_Reply);
                _registeredFor = rpc;
                _lastRequest = 0f;
            }

            if (rpc == null || ZNet.instance == null) return;

            // The server (host or dedicated) keeps its local copy in step with the saved store.
            if (ZNet.instance.IsServer())
            {
                GuildStore.EnsureLoaded();
                if (Time.time - _lastRequest >= 5f)
                {
                    _lastRequest = Time.time;
                    GuildManager.Apply(JsonUtility.ToJson(GuildStore.State));
                }
                return;
            }

            if (ZNet.GetConnectionStatus() != ZNet.ConnectionStatus.Connected) return;
            if (Time.time - _lastRequest < RequestInterval) return;
            _lastRequest = Time.time;
            RequestState();
        }

        /// <summary>Client: ask the server for the current guild list.</summary>
        public static void RequestState()
        {
            if (ZRoutedRpc.instance == null) return;
            if (ZNet.GetConnectionStatus() != ZNet.ConnectionStatus.Connected) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcRequest);
        }

        /// <summary>Client (or host) -> server. On a host the action is applied locally and broadcast.</summary>
        public static void Submit(GuildAction action)
        {
            if (action == null) return;
            Player player = Player.m_localPlayer;
            if (player == null) { GuildWindow.SetStatus("You need to be in a world."); return; }

            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                string result = GuildStore.Apply(player.GetPlayerID(), action);
                Broadcast();
                GuildWindow.SetStatus(result);
                return;
            }

            if (ZRoutedRpc.instance == null ||
                ZNet.GetConnectionStatus() != ZNet.ConnectionStatus.Connected)
            {
                GuildWindow.SetStatus("Not connected.");
                return;
            }

            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcAction, JsonUtility.ToJson(action));
        }

        private static void Broadcast()
        {
            string json = JsonUtility.ToJson(GuildStore.State);
            GuildManager.Apply(json);
            if (ZRoutedRpc.instance != null)
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcState, json);
        }

        // ------------------------------------------------------------------ server

        private static void RPC_Action(long sender, string json)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

            GuildAction action = null;
            try { action = JsonUtility.FromJson<GuildAction>(json); }
            catch (Exception e) { Logger.LogWarning($"Guild action could not be read: {e.Message}"); }
            if (action == null) return;

            string result = GuildStore.Apply(sender, action);
            Broadcast();
            if (ZRoutedRpc.instance != null)
                ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcReply, result);
        }

        private static void RPC_Request(long sender)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            GuildStore.EnsureLoaded();
            if (ZRoutedRpc.instance != null)
                ZRoutedRpc.instance.InvokeRoutedRPC(sender, RpcState, JsonUtility.ToJson(GuildStore.State));
        }

        // ------------------------------------------------------------------ client

        private static void RPC_State(long sender, string json) => GuildManager.Apply(json);

        private static void RPC_Reply(long sender, string message) => GuildWindow.SetStatus(message);
    }
}
