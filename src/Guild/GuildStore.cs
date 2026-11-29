using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>
    /// Server-authoritative guild list, saved per world in
    /// BepInEx/config/ValheimRealms/guilds-&lt;world&gt;.json.
    ///
    /// Only the server calls the mutating methods. Clients ask through GuildNetwork; the server
    /// validates, applies, saves and broadcasts the new list. Everyone can read it.
    /// </summary>
    internal static class GuildStore
    {
        private static GuildState _state = new GuildState();
        private static string _loadedWorld;
        private static bool _loaded;

        public static GuildState State => _state;

        public static void EnsureLoaded()
        {
            string world = ZNet.instance != null ? ZNet.instance.GetWorldName() : "";
            if (_loaded && _loadedWorld == world) return;
            _loadedWorld = world;
            _loaded = true;
            Load(world);
        }

        private static string PathFor(string world)
        {
            string safe = string.IsNullOrEmpty(world) ? "default" : world;
            foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
            string dir = Path.Combine(Paths.ConfigPath, "ValheimRealms");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, $"guilds-{safe}.json");
        }

        private static void Load(string world)
        {
            _state = new GuildState();
            try
            {
                string path = PathFor(world);
                if (!File.Exists(path))
                {
                    Logger.LogInfo($"Guilds: no save yet for '{world}'.");
                    return;
                }
                GuildState state = JsonUtility.FromJson<GuildState>(File.ReadAllText(path));
                if (state != null && state.Guilds != null)
                {
                    state.Guilds.RemoveAll(g => g == null);
                    foreach (Guild guild in state.Guilds)
                    {
                        if (guild.Members == null) guild.Members = new List<GuildMember>();
                        if (guild.Invited == null) guild.Invited = new List<long>();
                    }
                    _state = state;
                }
                Logger.LogInfo($"Guilds: loaded {_state.Guilds.Count} guild(s) for '{world}'.");
            }
            catch (Exception e)
            {
                Logger.LogWarning($"Guilds: could not load save: {e.Message}");
            }
        }

        public static void Save()
        {
            try
            {
                File.WriteAllText(PathFor(_loadedWorld), JsonUtility.ToJson(_state, true));
            }
            catch (Exception e)
            {
                Logger.LogWarning($"Guilds: could not save: {e.Message}");
            }
        }

        public static Guild Find(string id) =>
            string.IsNullOrEmpty(id) ? null : _state.Guilds.FirstOrDefault(g => g != null && g.Id == id);

        public static Guild FindByName(string name) =>
            string.IsNullOrEmpty(name) ? null : _state.Guilds.FirstOrDefault(g => g != null &&
                string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));

        public static Guild FindByMember(long playerId) =>
            _state.Guilds.FirstOrDefault(g => g != null && g.HasMember(playerId));

        // ------------------------------------------------------------------ actions

        public static string Apply(long playerId, GuildAction action)
        {
            EnsureLoaded();
            if (playerId == 0L) return "Could not identify you.";
            if (action == null || string.IsNullOrEmpty(action.Op)) return "Unknown action.";

            switch (action.Op)
            {
                case "create": return Create(playerId, action);
                case "join": return Join(playerId, action);
                case "leave": return Leave(playerId);
                case "invite": return Invite(playerId, action);
                case "accept": return Accept(playerId, action);
                case "decline": return Decline(playerId, action);
                case "setcolor": return SetColor(playerId, action.Color);
                case "setbanner": return SetBanner(playerId, action.Banner);
                case "setprivate": return SetPrivate(playerId, action.Private);
                case "kick": return Kick(playerId, action.TargetId);
                case "disband": return Disband(playerId);
                default: return "Unknown action.";
            }
        }

        private static string Create(long playerId, GuildAction action)
        {
            if (FindByMember(playerId) != null) return "You are already in a guild. Leave it first.";

            string name = (action.Name ?? "").Trim();
            if (name.Length < 3) return "Guild names need at least 3 characters.";
            if (name.Length > 24) return "Guild names can be at most 24 characters.";
            if (FindByName(name) != null) return "That guild name is already taken.";

            string playerName = PlayerName(playerId);
            var guild = new Guild
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 10),
                Name = name,
                ColorIndex = Mathf.Clamp(action.Color, 0, GuildPalette.Count - 1),
                BannerIndex = Mathf.Clamp(action.Banner, 0, GuildBanners.Count - 1),
                IsPrivate = action.Private,
                LeaderId = playerId,
                LeaderName = playerName,
                Members = new List<GuildMember>(),
                Invited = new List<long>()
            };
            guild.Members.Add(new GuildMember { PlayerId = playerId, Name = playerName, Officer = true });
            _state.Guilds.Add(guild);
            Save();
            return $"Guild '{guild.Name}' created. You are its leader.";
        }

        private static string Join(long playerId, GuildAction action)
        {
            if (FindByMember(playerId) != null) return "You are already in a guild. Leave it first.";

            Guild guild = !string.IsNullOrEmpty(action.GuildId) ? Find(action.GuildId) : FindByName(action.Name);
            if (guild == null) return "No such guild.";

            bool invited = guild.Invited != null && guild.Invited.Contains(playerId);
            if (guild.IsPrivate && !invited) return $"'{guild.Name}' is private. You need an invitation.";

            guild.Members.Add(new GuildMember { PlayerId = playerId, Name = PlayerName(playerId) });
            guild.Invited?.Remove(playerId);
            Save();
            return $"You joined '{guild.Name}'.";
        }

        private static string Leave(long playerId)
        {
            Guild guild = FindByMember(playerId);
            if (guild == null) return "You are not in a guild.";

            guild.Members.RemoveAll(m => m != null && m.PlayerId == playerId);
            if (guild.Members.Count == 0)
            {
                _state.Guilds.Remove(guild);
                Save();
                return $"You left '{guild.Name}'. The guild was disbanded.";
            }

            if (guild.LeaderId == playerId)
            {
                GuildMember next = guild.Members[0];
                guild.LeaderId = next.PlayerId;
                guild.LeaderName = next.Name;
                next.Officer = true;
            }
            Save();
            return $"You left '{guild.Name}'.";
        }

        private static string Invite(long playerId, GuildAction action)
        {
            Guild guild = FindByMember(playerId);
            if (guild == null) return "You are not in a guild.";
            if (!guild.IsOfficer(playerId)) return "Only the leader can invite players.";

            string target = (action.Name ?? "").Trim();
            if (target.Length == 0) return "Type a player name to invite.";

            Player player = Player.GetAllPlayers().FirstOrDefault(p =>
                p != null && string.Equals(p.GetPlayerName(), target, StringComparison.OrdinalIgnoreCase));
            if (player == null) return $"No player named '{target}' is online.";
            if (guild.HasMember(player.GetPlayerID())) return $"{target} is already in the guild.";

            guild.Invited ??= new List<long>();
            if (!guild.Invited.Contains(player.GetPlayerID())) guild.Invited.Add(player.GetPlayerID());
            Save();
            return $"Invited {target} to '{guild.Name}'.";
        }

        private static string Accept(long playerId, GuildAction action)
        {
            Guild guild = Find(action.GuildId);
            if (guild == null || guild.Invited == null || !guild.Invited.Contains(playerId))
                return "That invitation is no longer valid.";
            action.GuildId = guild.Id;
            return Join(playerId, action);
        }

        private static string Decline(long playerId, GuildAction action)
        {
            Guild guild = Find(action.GuildId);
            if (guild?.Invited == null || !guild.Invited.Remove(playerId)) return "No invitation to decline.";
            Save();
            return $"Declined the invitation to '{guild.Name}'.";
        }

        private static string SetColor(long playerId, int color)
        {
            Guild guild = FindByMember(playerId);
            if (guild == null) return "You are not in a guild.";
            if (!guild.IsLeader(playerId)) return "Only the leader can change the colour.";
            guild.ColorIndex = Mathf.Clamp(color, 0, GuildPalette.Count - 1);
            Save();
            return $"Guild colour set to {GuildPalette.Name(guild.ColorIndex)}.";
        }

        private static string SetBanner(long playerId, int banner)
        {
            Guild guild = FindByMember(playerId);
            if (guild == null) return "You are not in a guild.";
            if (!guild.IsLeader(playerId)) return "Only the leader can change the banner.";
            guild.BannerIndex = Mathf.Clamp(banner, 0, GuildBanners.Count - 1);
            Save();
            return $"Guild banner set to {GuildBanners.Name(guild.BannerIndex)}.";
        }

        private static string SetPrivate(long playerId, bool isPrivate)
        {
            Guild guild = FindByMember(playerId);
            if (guild == null) return "You are not in a guild.";
            if (!guild.IsLeader(playerId)) return "Only the leader can change who may join.";
            guild.IsPrivate = isPrivate;
            Save();
            return isPrivate ? "Guild is now invite-only." : "Guild is now open to everyone.";
        }

        private static string Kick(long playerId, long targetId)
        {
            Guild guild = FindByMember(playerId);
            if (guild == null) return "You are not in a guild.";
            if (!guild.IsLeader(playerId)) return "Only the leader can remove members.";
            if (targetId == playerId) return "You cannot remove yourself. Use Leave instead.";
            int removed = guild.Members.RemoveAll(m => m != null && m.PlayerId == targetId);
            if (removed == 0) return "That player is not in the guild.";
            Save();
            return "Member removed.";
        }

        private static string Disband(long playerId)
        {
            Guild guild = FindByMember(playerId);
            if (guild == null) return "You are not in a guild.";
            if (!guild.IsLeader(playerId)) return "Only the leader can disband the guild.";
            _state.Guilds.Remove(guild);
            Save();
            return $"'{guild.Name}' has been disbanded.";
        }

        private static string PlayerName(long playerId)
        {
            Player player = Player.GetAllPlayers().FirstOrDefault(p => p != null && p.GetPlayerID() == playerId);
            if (player != null) return player.GetPlayerName();
            ZNetPeer peer = ZNet.instance != null ? ZNet.instance.GetPeer(playerId) : null;
            return peer != null ? peer.m_playerName : "Unknown";
        }
    }
}
