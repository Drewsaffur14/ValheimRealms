using System.Collections.Generic;
using System.Linq;
using EngagedProductions.ValheimRealms.Npc;
using UnityEngine;
using Logger = Jotunn.Logger;
using Object = UnityEngine.Object;

namespace EngagedProductions.ValheimRealms.Towns
{
    /// <summary>
    /// Raise a Town Banner and the place comes alive. Within the town radius:
    ///   - 2 guards patrol and fight off monsters
    ///   - an innkeeper moves in when a fire is burning (sells mead and food)
    ///   - a blacksmith moves in when there's a forge (repairs gear for Coins)
    ///   - one villager per bed (up to 8) wanders the streets and chats
    /// Townsfolk who die come back after a while. Walking in shows "Welcome to (town)".
    /// </summary>
    internal class TownBanner : MonoBehaviour, Interactable
    {
        public enum Role { Villager = 0, Guard = 1, Innkeeper = 2, Blacksmith = 3 }

        public const string KeyName = "EPR_TownName";
        public const string KeyOwnerName = "EPR_OwnerName";
        private const string RpcRename = "EPR_TownRename";
        private const int MaxVillagers = 8;
        private const int SlotCount = 4 + MaxVillagers;

        public static readonly List<TownBanner> Loaded = new List<TownBanner>();

        private ZNetView _nview;
        private Piece _piece;
        private float _nextTick;
        private bool _localInside;

        public bool IsValid => _nview != null && _nview.IsValid();
        public long OwnerId => _piece != null ? _piece.GetCreator() : 0L;
        public float Radius => Plugin.TownRadius.Value;
        public ZDOID Id => IsValid ? _nview.GetZDO().m_uid : ZDOID.None;

        public string TownName
        {
            get
            {
                string n = IsValid ? _nview.GetZDO().GetString(KeyName, "") : "";
                if (!string.IsNullOrEmpty(n)) return n;
                string owner = IsValid ? _nview.GetZDO().GetString(KeyOwnerName, "") : "";
                return string.IsNullOrEmpty(owner) ? "a Viking town" : $"{owner}'s Town";
            }
        }

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _piece = GetComponent<Piece>();
            Loaded.Add(this);
            if (_nview != null && _nview.GetZDO() != null) _nview.Register<ZPackage>(RpcRename, RPC_Rename);
        }

        private void OnDestroy() => Loaded.Remove(this);

        private void Update()
        {
            if (!IsValid) return;
            WelcomeCheck();
            if (!_nview.IsOwner() || Time.time < _nextTick) return;
            _nextTick = Time.time + 5f;
            try { Tick(); }
            catch (System.Exception e) { Logger.LogWarning($"Town Banner: {e.Message}"); }
        }

        private void WelcomeCheck()
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            bool inside = Vector3.Distance(p.transform.position, transform.position) < Radius;
            if (inside && !_localInside && MessageHud.instance != null)
                MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, $"Welcome to {TownName}");
            _localInside = inside;
        }

        // ---------------------------------------------------------------- population

        public struct Census
        {
            public bool Fire, Forge;
            public int Beds;
            public Vector3 FirePos, ForgePos;
        }

        public Census Count()
        {
            var c = new Census();
            var pieces = new List<Piece>();
            Piece.GetAllPiecesInRadius(transform.position, Radius, pieces);
            foreach (Piece piece in pieces)
            {
                if (piece == null) continue;
                if (piece.GetComponent<Bed>() != null) c.Beds++;
                Fireplace fire = piece.GetComponent<Fireplace>();
                if (!c.Fire && fire != null && fire.IsBurning()) { c.Fire = true; c.FirePos = piece.transform.position; }
                CraftingStation station = piece.GetComponent<CraftingStation>();
                if (!c.Forge && station != null && station.m_name == "$piece_forge") { c.Forge = true; c.ForgePos = piece.transform.position; }
            }
            return c;
        }

        private static Role SlotRole(int slot) =>
            slot == 0 ? Role.Innkeeper : slot == 1 ? Role.Blacksmith : slot <= 3 ? Role.Guard : Role.Villager;

        private void Tick()
        {
            ZDO zdo = _nview.GetZDO();
            Player local = Player.m_localPlayer;
            if (string.IsNullOrEmpty(zdo.GetString(KeyOwnerName, "")) && local != null && local.GetPlayerID() == OwnerId)
                zdo.Set(KeyOwnerName, local.GetPlayerName());

            Census census = Count();
            int villagers = Mathf.Min(census.Beds, MaxVillagers);
            double now = ZNet.instance.GetTimeSeconds();

            for (int slot = 0; slot < SlotCount; slot++)
            {
                Role role = SlotRole(slot);
                bool wanted = role == Role.Guard ? Plugin.TownGuards.Value > slot - 2
                    : role == Role.Innkeeper ? census.Fire
                    : role == Role.Blacksmith ? census.Forge
                    : slot - 4 < villagers;

                string key = "EPR_Slot" + slot, waitKey = "EPR_SlotWait" + slot, everKey = "EPR_SlotEver" + slot;
                ZDOID id = zdo.GetZDOID(key);
                bool alive = !id.IsNone() && ZDOMan.instance.GetZDO(id) != null;

                if (!wanted)
                {
                    if (alive) Dismiss(id);
                    zdo.Set(key, ZDOID.None);
                    continue;
                }
                if (alive) continue;

                // Missing: the first one arrives right away; replacements after the respawn delay.
                float waitUntil = zdo.GetFloat(waitKey, 0f);
                if (zdo.GetBool(everKey, false) && waitUntil <= 0f)
                {
                    zdo.Set(waitKey, (float)(now + Plugin.TownRespawnMinutes.Value * 60f));
                    continue;
                }
                if (waitUntil > 0f && now < waitUntil) continue;

                Vector3 spot = role == Role.Innkeeper ? NpcSpawn.GroundPoint(census.FirePos, 2.5f)
                    : role == Role.Blacksmith ? NpcSpawn.GroundPoint(census.ForgePos, 2.5f)
                    : NpcSpawn.GroundPoint(transform.position, Mathf.Min(Radius * 0.5f, 15f));
                TownNpc npc = Spawn(role, spot);
                if (npc == null) continue;
                zdo.Set(key, npc.NView.GetZDO().m_uid);
                zdo.Set(everKey, true);
                zdo.Set(waitKey, 0f);
            }
        }

        private TownNpc Spawn(Role role, Vector3 spot)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(NpcPrefabFactory.TownsfolkPrefabName);
            if (prefab == null) return null;
            GameObject go = Object.Instantiate(prefab, spot, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            TownNpc npc = go.GetComponent<TownNpc>();
            npc.Initialize(this, role, spot);
            return npc;
        }

        private static void Dismiss(ZDOID id)
        {
            GameObject go = ZNetScene.instance.FindInstance(id);
            ZNetView view = go != null ? go.GetComponent<ZNetView>() : null;
            if (view == null) return;
            view.ClaimOwnership();
            view.Destroy();
        }

        // ---------------------------------------------------------------- hover / interact / rename

        public string GetHoverText()
        {
            Census c = Count();
            string text = $"<b>{TownName}</b>\n<color=#aaaaaa>Town Banner</color>";
            text += $"\nGuards {Plugin.TownGuards.Value}  -  Villagers {Mathf.Min(c.Beds, MaxVillagers)}" +
                    $"{(c.Fire ? "  -  Inn" : "")}{(c.Forge ? "  -  Smithy" : "")}";
            text += "\n[<color=yellow><b>$KEY_Use</b></color>] Town info";
            return Localization.instance.Localize(text);
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || !(user is Player p) || p != Player.m_localPlayer) return false;
            Ui.TownMenu.OpenBanner(this);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        public void Rename(Player owner, string name)
        {
            if (owner == null || owner.GetPlayerID() != OwnerId) return;
            var pkg = new ZPackage();
            pkg.Write(owner.GetPlayerID());
            pkg.Write((name ?? "").Trim());
            _nview.InvokeRPC(RpcRename, pkg);
        }

        private void RPC_Rename(long sender, ZPackage pkg)
        {
            if (!_nview.IsOwner()) return;
            long pid = pkg.ReadLong();
            string name = pkg.ReadString();
            if (pid != OwnerId) return;
            if (name.Length > 32) name = name.Substring(0, 32);
            _nview.GetZDO().Set(KeyName, name);
        }

        public static TownBanner Nearest(Vector3 pos) =>
            Loaded.Where(b => b != null && b.IsValid).OrderBy(b => Vector3.Distance(b.transform.position, pos)).FirstOrDefault();
    }
}
