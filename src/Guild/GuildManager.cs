using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>
    /// The client's copy of the guild list. The server owns the truth; GuildNetwork overwrites
    /// this whenever the server broadcasts. The door and banner code read from here.
    /// </summary>
    internal static class GuildManager
    {
        private static GuildState _state = new GuildState();

        /// <summary>False until the first server sync arrives; doors stay open meanwhile so nobody is trapped.</summary>
        public static bool HasState { get; private set; }

        public static List<Guild> Guilds => _state.Guilds;

        public static void Apply(string json)
        {
            try
            {
                GuildState state = JsonUtility.FromJson<GuildState>(json);
                if (state == null) return;
                if (state.Guilds == null) state.Guilds = new List<Guild>();
                state.Guilds.RemoveAll(g => g == null);
                foreach (Guild guild in state.Guilds)
                {
                    if (guild.Members == null) guild.Members = new List<GuildMember>();
                    if (guild.Invited == null) guild.Invited = new List<long>();
                }
                _state = state;
                HasState = true;
            }
            catch (Exception e)
            {
                Logger.LogWarning($"Guild state could not be read: {e.Message}");
            }
        }

        public static Guild Find(string id) =>
            string.IsNullOrEmpty(id) ? null : _state.Guilds.FirstOrDefault(g => g != null && g.Id == id);

        public static Guild FindByName(string name) =>
            string.IsNullOrEmpty(name)
                ? null
                : _state.Guilds.FirstOrDefault(g => g != null &&
                    string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));

        public static Guild GuildOf(long playerId) =>
            playerId == 0L ? null : _state.Guilds.FirstOrDefault(g => g != null && g.HasMember(playerId));

        public static Guild MyGuild()
        {
            Player player = Player.m_localPlayer;
            return player == null ? null : GuildOf(player.GetPlayerID());
        }

        public static bool IsMember(long playerId, string guildId)
        {
            Guild guild = Find(guildId);
            return guild != null && guild.HasMember(playerId);
        }

        public static string GuildName(string guildId) => Find(guildId)?.Name ?? "";

        public static List<Guild> InvitesFor(long playerId) =>
            _state.Guilds.Where(g => g != null && g.Invited != null && g.Invited.Contains(playerId)).ToList();

        public static List<Guild> OpenGuilds() =>
            _state.Guilds.Where(g => g != null && !g.IsPrivate).ToList();
    }
}
