using System.Collections.Generic;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// Makes sure every player on the server runs Valheim Realms, the same version as the server.
    ///
    /// Jotunn's NetworkCompatibility already rejects modded clients that lack the mod or have the wrong
    /// version. This guard also catches completely unmodded (vanilla) clients: every client running the
    /// mod says hello to the server with its version; anyone who hasn't within the grace period is kicked
    /// with Valheim's "incompatible version" error.
    ///
    /// Lives on the plugin's GameObject on clients, hosts and the dedicated server.
    /// </summary>
    internal class ModGuard : MonoBehaviour
    {
        private const string RpcHello = "EPR_Hello";   // client -> server (version)
        private const float GraceSeconds = 30f;        // time a joining client has to say hello
        private const float CheckInterval = 2f;

        private static ZRoutedRpc _registeredFor;
        private static bool _helloSent;

        // Server side
        private static readonly Dictionary<long, float> FirstSeen = new Dictionary<long, float>();
        private static readonly HashSet<long> Verified = new HashSet<long>();
        private float _nextCheck;

        private void Update()
        {
            ZRoutedRpc rpc = ZRoutedRpc.instance;
            if (rpc == null || ZNet.instance == null) return;

            if (rpc != _registeredFor)
            {
                rpc.Register<string>(RpcHello, RPC_Hello);
                _registeredFor = rpc;
                _helloSent = false;
                FirstSeen.Clear();
                Verified.Clear();
            }

            if (ZNet.instance.IsServer()) ServerCheck();
            else SendHelloOnce(rpc);
        }

        // ------------------------------------------------------------ client

        private static void SendHelloOnce(ZRoutedRpc rpc)
        {
            if (_helloSent || ZNet.GetConnectionStatus() != ZNet.ConnectionStatus.Connected) return;
            rpc.InvokeRoutedRPC(ZRoutedRpc.Everybody, RpcHello, Plugin.PluginVersion);
            _helloSent = true;
        }

        // ------------------------------------------------------------ server

        private static void RPC_Hello(long sender, string version)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

            if (version == Plugin.PluginVersion)
            {
                Verified.Add(sender);
                return;
            }

            ZNetPeer peer = ZNet.instance.GetPeer(sender);
            if (peer == null) return;
            Logger.LogWarning($"Kicking {peer.m_playerName}: Valheim Realms {version}, server has {Plugin.PluginVersion}.");
            Kick(peer);
        }

        private void ServerCheck()
        {
            if (!Plugin.RequireModOnClients.Value || Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckInterval;

            List<ZNetPeer> peers = ZNet.instance.GetPeers();
            var connected = new HashSet<long>();
            foreach (ZNetPeer peer in peers)
            {
                if (peer == null || peer.m_uid == 0) continue;
                connected.Add(peer.m_uid);
                if (Verified.Contains(peer.m_uid)) continue;

                if (!FirstSeen.TryGetValue(peer.m_uid, out float since))
                {
                    FirstSeen[peer.m_uid] = Time.time;
                    continue;
                }

                if (Time.time - since > GraceSeconds)
                {
                    Logger.LogWarning($"Kicking {peer.m_playerName}: Valheim Realms is not installed.");
                    Kick(peer);
                    FirstSeen.Remove(peer.m_uid);
                }
            }

            // Forget players who left.
            var gone = new List<long>();
            foreach (long id in FirstSeen.Keys) if (!connected.Contains(id)) gone.Add(id);
            foreach (long id in gone) FirstSeen.Remove(id);
            Verified.RemoveWhere(id => !connected.Contains(id));
        }

        /// <summary>Shows the player Valheim's "incompatible version" error, then disconnects them.</summary>
        private static void Kick(ZNetPeer peer)
        {
            try { peer.m_rpc.Invoke("Error", (int)ZNet.ConnectionStatus.ErrorVersion); }
            catch { /* still disconnect below */ }
            ZNet.instance.Disconnect(peer);
        }
    }
}
