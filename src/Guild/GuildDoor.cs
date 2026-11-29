using UnityEngine;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>
    /// A door that belongs to a guild. The guild is recorded when the door is built (the builder's
    /// guild at that moment) and only that guild's members - plus the builder - can open it.
    ///
    /// The guild id and builder id live in the ZDO, so they sync to every client and survive reloads.
    /// </summary>
    internal class GuildDoor : MonoBehaviour
    {
        public const string KeyGuild = "EPR_GuildDoorGuild";
        public const string KeyOwner = "EPR_GuildDoorOwner";

        private ZNetView _nview;
        private Piece _piece;
        private string _guildId = "";
        private long _ownerId;
        private float _nextCheck;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _piece = GetComponent<Piece>();
        }

        private void Start() => Refresh();

        private void Update()
        {
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + 2f;
            Refresh();
        }

        private void Refresh()
        {
            if (_nview == null || !_nview.IsValid()) return;
            ZDO zdo = _nview.GetZDO();
            if (zdo == null) return;

            _guildId = zdo.GetString(KeyGuild, "");
            _ownerId = zdo.GetLong(KeyOwner, 0L);

            // Only the ZDO owner may write. Resolve the builder and bind the guild once.
            if (!_nview.IsOwner()) return;

            if (_ownerId == 0L)
            {
                long creator = _piece != null ? _piece.GetCreator() : 0L;
                if (creator != 0L)
                {
                    _ownerId = creator;
                    zdo.Set(KeyOwner, creator);
                }
            }

            Player local = Player.m_localPlayer;
            if (string.IsNullOrEmpty(_guildId) && local != null && local.GetPlayerID() == _ownerId)
            {
                Guild guild = GuildManager.MyGuild();
                if (guild != null)
                {
                    _guildId = guild.Id;
                    zdo.Set(KeyGuild, _guildId);
                }
            }
        }

        public bool CanOpen(Player player)
        {
            if (player == null) return true;

            // Before the guild list arrives, don't trap anyone. Sync takes a second at most.
            if (!GuildManager.HasState) return true;

            long playerId = player.GetPlayerID();
            long creator = _piece != null ? _piece.GetCreator() : 0L;
            if (_ownerId != 0L && playerId == _ownerId) return true;
            if (creator != 0L && playerId == creator) return true;

            if (string.IsNullOrEmpty(_guildId)) return false; // no guild recorded: builder only
            return GuildManager.IsMember(playerId, _guildId);
        }

        public void NotifyLocked(Player player)
        {
            if (player == null) return;
            string name = GuildManager.GuildName(_guildId);
            string message = string.IsNullOrEmpty(name)
                ? "This door is locked to its builder."
                : $"Locked: only members of {name} may enter.";
            player.Message(MessageHud.MessageType.Center, message, 0, null, false);
        }

        public string BuildHoverText(string original)
        {
            if (string.IsNullOrEmpty(_guildId)) return $"{original}\n[owner only]";
            string name = GuildManager.GuildName(_guildId);
            return string.IsNullOrEmpty(name)
                ? $"{original}\n[guild locked]"
                : $"{original}\n[locked: {name}]";
        }
    }
}
