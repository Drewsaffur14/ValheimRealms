using System;
using System.Collections.Generic;
using System.Linq;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>One player inside a guild. Stored in the guild save so it survives restarts.</summary>
    [Serializable]
    internal class GuildMember
    {
        public long PlayerId;
        public string Name;
        public bool Officer;
    }

    /// <summary>
    /// A guild: name, colour, banner design, leader and members. The server owns this data and
    /// broadcasts it to every client; it is saved per world.
    /// </summary>
    [Serializable]
    internal class Guild
    {
        public string Id;
        public string Name;
        public int ColorIndex;
        public int BannerIndex;
        public bool IsPrivate;
        public long LeaderId;
        public string LeaderName;
        public List<GuildMember> Members = new List<GuildMember>();
        public List<long> Invited = new List<long>();

        public GuildMember Find(long playerId) =>
            Members.FirstOrDefault(m => m != null && m.PlayerId == playerId);

        public bool HasMember(long playerId) => Find(playerId) != null;

        public bool IsLeader(long playerId) => LeaderId == playerId;

        public bool IsOfficer(long playerId) =>
            IsLeader(playerId) || (Find(playerId)?.Officer ?? false);

        public int MemberCount => Members?.Count ?? 0;

        public string LeaderDisplay =>
            string.IsNullOrEmpty(LeaderName) ? "Unknown" : LeaderName;
    }

    /// <summary>Everything the server knows, serialised to guilds-&lt;world&gt;.json.</summary>
    [Serializable]
    internal class GuildState
    {
        public List<Guild> Guilds = new List<Guild>();
    }

    /// <summary>A request from a client to the server. Serialised with Unity's JsonUtility.</summary>
    [Serializable]
    internal class GuildAction
    {
        public string Op;       // create, join, leave, invite, accept, decline, setcolor, setbanner, setprivate, kick, disband
        public string GuildId;  // guild id for list joins / accepts
        public string Name;     // guild name for create / join-by-name, or player name for invite
        public int Color;
        public int Banner;
        public bool Private;
        public long TargetId;   // kick target
    }
}
