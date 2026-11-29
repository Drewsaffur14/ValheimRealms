using EngagedProductions.ValheimRealms.Npc;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EngagedProductions.ValheimRealms.Warband
{
    /// <summary>
    /// The heart of a Warband Hall. Whoever builds it owns the hall. When the hall around it meets
    /// the WarbandHallRules, a recruiter takes their place behind the table.
    /// </summary>
    internal class WarbandTable : MonoBehaviour, Interactable
    {
        public const string KeyOwnerName = "EPR_HallOwnerName";
        public const string KeyRecruiter = "EPR_HallRecruiter";   // ZDOID of the recruiter
        public const string KeyOpen = "EPR_HallOpen";         // bool, synced for other players

        private const float CheckInterval = 2f;

        private ZNetView _nview;
        private Piece _piece;
        private float _nextCheck;
        private WarbandHallRules.Result _last;
        private bool _hasResult;

        public long OwnerId => _piece != null ? _piece.GetCreator() : 0L;
        public string OwnerName => IsValid ? _nview.GetZDO().GetString(KeyOwnerName, "") : "";
        public string HallName => string.IsNullOrEmpty(OwnerName) ? "Warband Hall" : $"{OwnerName}'s Warband Hall";
        public bool IsOpen => IsValid && _nview.GetZDO().GetBool(KeyOpen, false);
        private bool IsValid => _nview != null && _nview.IsValid();

        /// <summary>Where the recruiter stands: behind the table, facing customers.</summary>
        public Vector3 RecruiterSpot => transform.position - transform.forward * 1.3f;
        public Quaternion RecruiterFacing => Quaternion.LookRotation(transform.forward, Vector3.up);

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _piece = GetComponent<Piece>();
        }

        private void Update()
        {
            if (!IsValid || Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckInterval;
            try { Tick(); }
            catch (System.Exception e) { WarbandHallRules.LogOnce("hall update", e); }
        }

        private void Tick()
        {
            _last = WarbandHallRules.Check(transform.position);
            _hasResult = true;

            if (!_nview.IsOwner()) return;
            ZDO zdo = _nview.GetZDO();

            // Remember the owner's name the first time the builder is around.
            if (string.IsNullOrEmpty(zdo.GetString(KeyOwnerName, "")))
            {
                Player local = Player.m_localPlayer;
                if (local != null && local.GetPlayerID() == OwnerId)
                    zdo.Set(KeyOwnerName, local.GetPlayerName());
            }

            zdo.Set(KeyOpen, _last.IsOpen);
            if (_last.IsOpen) EnsureRecruiter(zdo);
        }

        private void EnsureRecruiter(ZDO zdo)
        {
            ZDOID existing = zdo.GetZDOID(KeyRecruiter);
            if (!existing.IsNone() && ZDOMan.instance.GetZDO(existing) != null) return;

            GameObject prefab = ZNetScene.instance.GetPrefab(NpcPrefabFactory.RecruiterPrefabName);
            if (prefab == null) return;

            GameObject go = Object.Instantiate(prefab, RecruiterSpot + Vector3.up * 0.2f, RecruiterFacing);
            Recruiter keep = go.GetComponent<Recruiter>();
            keep.Initialize(this);
            zdo.Set(KeyRecruiter, keep.NView.GetZDO().m_uid);
        }

        // ---------------------------------------------------------------- hover / interact

        /// <summary>Shown when looking at the table (via Valheim's HoverText component + a patch).</summary>
        public string GetHoverText()
        {
            try { return BuildHoverText(); }
            catch (System.Exception e)
            {
                WarbandHallRules.LogOnce("hover text", e);
                return "Warband Table\n<color=#FF7A6A>Error - see BepInEx log</color>";
            }
        }

        private string BuildHoverText()
        {
            if (!IsValid) return "Warband Table";
            if (!_hasResult) _last = WarbandHallRules.Check(transform.position);

            string text = $"<b>{HallName}</b>";
            text += _last.IsOpen ? "\n<color=#7CFC7C>Recruiting</color>" : "\n<color=#FF7A6A>Not ready</color>";

            Player local = Player.m_localPlayer;
            bool isOwner = local != null && local.GetPlayerID() == OwnerId;
            if (isOwner || !_last.IsOpen) text += "\n" + _last.Checklist();
            if (isOwner) text += "\n[<color=yellow><b>$KEY_Use</b></color>] Hall status";
            return Localization.instance.Localize(text);
        }

        public string GetHoverName() => HallName;

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            try { return DoInteract(user, hold); }
            catch (System.Exception e)
            {
                WarbandHallRules.LogOnce("interact", e);
                return false;
            }
        }

        private bool DoInteract(Humanoid user, bool hold)
        {
            if (hold) return false;
            Player player = user as Player;
            if (player == null) return false;

            _last = WarbandHallRules.Check(transform.position);
            if (_last.IsOpen)
                player.Message(MessageHud.MessageType.Center, $"{HallName} is recruiting. Talk to the recruiter.");
            else
                player.Message(MessageHud.MessageType.Center, $"{HallName} needs:\n{_last.Checklist()}");
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }
}
