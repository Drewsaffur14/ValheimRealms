using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// Identity + commands for one NPC. Everything important is stored in the ZDO (Valheim's networked,
    /// saved object data), so it syncs to all clients and persists in the world save.
    /// Think of the ZDO like a row in your FiveM database, keyed by the entity.
    /// </summary>
    internal class SquadMember : MonoBehaviour, Interactable
    {
        // ZDO keys (prefixed so they never collide with vanilla or other mods)
        public const string KeyOwner = "EPR_Owner";           // long  - owner's player ID
        public const string KeyOwnerName = "EPR_OwnerName";   // string
        public const string KeyName = "EPR_Name";             // string
        public const string KeyAppearance = "EPR_Appearance"; // string (NpcAppearance)
        public const string KeyGear = "EPR_Gear";             // string, "Prefab:quality,Prefab:quality"
        public const string KeyFollowing = "EPR_Following";   // long  - player ID being followed, 0 = staying

        public const string KeyGreeted = "EPR_Greeted";       // bool  - has said its recruit line

        private const string RpcCommand = "EPR_Command";
        private const string RpcSay = "EPR_Say";

        private bool _wasAlerted;
        private float _nextCombatLine;
        private float _nextIdleLine;

        /// <summary>All squad members loaded on this client.</summary>
        public static readonly List<SquadMember> Loaded = new List<SquadMember>();

        private ZNetView _nview;
        private Humanoid _humanoid;
        private MonsterAI _ai;
        private SquadBoarding _boarding;

        public ZNetView NView => _nview;
        public long OwnerId => IsValid ? _nview.GetZDO().GetLong(KeyOwner, 0L) : 0L;
        public string OwnerName => IsValid ? _nview.GetZDO().GetString(KeyOwnerName, "") : "";
        public string DisplayName => IsValid ? _nview.GetZDO().GetString(KeyName, "Squad Member") : "Squad Member";
        public bool IsFollowing => IsValid && _nview.GetZDO().GetLong(KeyFollowing, 0L) != 0L;
        private bool IsValid => _nview != null && _nview.IsValid();

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _humanoid = GetComponent<Humanoid>();
            _ai = GetComponent<MonsterAI>();
            _boarding = GetComponent<SquadBoarding>();
            Loaded.Add(this);

            if (_nview != null && _nview.GetZDO() != null)
            {
                _nview.Register<long>(RpcCommand, RPC_Command);
                _nview.Register<string>(RpcSay, RPC_Say);
            }
        }

        private void OnDestroy() => Loaded.Remove(this);

        private void Start()
        {
            if (!IsValid) return;
            ZDO zdo = _nview.GetZDO();

            // Runs on every client, so everyone sees the right name and face.
            _humanoid.m_name = zdo.GetString(KeyName, "Squad Member");
            if (NpcAppearance.TryParse(zdo.GetString(KeyAppearance, ""), out NpcAppearance look))
                look.ApplyTo(GetComponent<VisEquipment>());

            // Only the owning client (whoever is simulating this zone) changes state.
            if (_nview.IsOwner())
            {
                if (!_humanoid.IsTamed()) _humanoid.SetTamed(true);
                EnsureGear(zdo.GetString(KeyGear, ""));
                RestoreFollow();

                if (!zdo.GetBool(KeyGreeted, false))
                {
                    zdo.Set(KeyGreeted, true);
                    Say(SquadVoice.Pick(SquadVoice.Recruited));
                }
                _nextIdleLine = Time.time + Random.Range(60f, 150f);
            }
        }

        /// <summary>
        /// Called right after Instantiate (Awake has run, Start has not) to write the NPC's identity.
        /// </summary>
        public void Initialize(Player owner, string npcName, NpcAppearance look, string gear)
        {
            ZDO zdo = _nview.GetZDO();
            zdo.Set(KeyOwner, owner.GetPlayerID());
            zdo.Set(KeyOwnerName, owner.GetPlayerName());
            zdo.Set(KeyName, npcName);
            zdo.Set(KeyAppearance, look.Serialize());
            zdo.Set(KeyGear, gear ?? "");
            zdo.Set(KeyFollowing, owner.GetPlayerID());
        }

        // ---------------------------------------------------------------- hover / interact

        /// <summary>Shown when you look at the NPC (wired in through a Harmony patch on Character).</summary>
        public string GetHoverText()
        {
            if (!IsValid) return "";
            string text = DisplayName;
            Player local = Player.m_localPlayer;
            if (local != null && local.GetPlayerID() == OwnerId)
            {
                string action = IsFollowing ? "Stay" : "Follow";
                text += $"\n[<color=yellow><b>$KEY_Use</b></color>] {action}";
            }
            else if (!string.IsNullOrEmpty(OwnerName))
            {
                text += $"\n<color=#aaaaaa>Squad of {OwnerName}</color>";
            }
            return Localization.instance.Localize(text);
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid) return false;
            return SendCommand(user as Player);
        }

        /// <summary>Toggle follow / stay. Used by pressing E and by the squad menu.</summary>
        public bool SendCommand(Player player)
        {
            if (player == null || !IsValid) return false;

            if (player.GetPlayerID() != OwnerId)
            {
                player.Message(MessageHud.MessageType.Center, $"{DisplayName} only takes orders from {OwnerName}.");
                return false;
            }

            bool willFollow = !IsFollowing;

            // The AI runs on whichever client owns this NPC, so send the order there.
            _nview.InvokeRPC(RpcCommand, player.GetPlayerID());

            player.Message(MessageHud.MessageType.Center,
                willFollow ? $"{DisplayName} is following you." : $"{DisplayName} is holding position.");
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        private void RPC_Command(long sender, long playerId)
        {
            if (!_nview.IsOwner()) return;
            if (playerId != OwnerId) return;

            ZDO zdo = _nview.GetZDO();
            if (zdo.GetLong(KeyFollowing, 0L) != 0L)
            {
                zdo.Set(KeyFollowing, 0L);
                _ai.SetFollowTarget(null);
                _ai.SetPatrolPoint(); // hold this spot
                Say(SquadVoice.Pick(SquadVoice.Stay));
            }
            else
            {
                zdo.Set(KeyFollowing, playerId);
                Player p = FindPlayer(playerId);
                bool aboard = _boarding != null && _boarding.IsAboard;
                if (p != null && !aboard) _ai.SetFollowTarget(p.gameObject);
                Say(SquadVoice.Pick(SquadVoice.Follow));
            }
        }

        // ---------------------------------------------------------------- speech

        /// <summary>Owner-side: say a line so every nearby player sees it over this NPC's head.</summary>
        public void Say(string line)
        {
            if (!IsValid || string.IsNullOrEmpty(line)) return;
            _nview.InvokeRPC(ZNetView.Everybody, RpcSay, line);
        }

        private void RPC_Say(long sender, string line)
        {
            if (Chat.instance == null) return;
            Chat.instance.SetNpcText(gameObject, Vector3.up * 2.2f, 20f, 4f, "", line, false);
        }

        private void UpdateChatter()
        {
            bool alerted = _ai.IsAlerted();
            if (alerted && !_wasAlerted && Time.time >= _nextCombatLine)
            {
                Say(SquadVoice.Pick(SquadVoice.Combat));
                _nextCombatLine = Time.time + 20f;
            }
            _wasAlerted = alerted;

            if (!alerted && Time.time >= _nextIdleLine)
            {
                if (Random.value < 0.35f) Say(SquadVoice.Pick(SquadVoice.Idle));
                _nextIdleLine = Time.time + Random.Range(60f, 150f);
            }
        }

        private void RestoreFollow()
        {
            long id = _nview.GetZDO().GetLong(KeyFollowing, 0L);
            if (id == 0L) { _ai.SetPatrolPoint(); return; }
            Player p = FindPlayer(id);
            if (p != null) _ai.SetFollowTarget(p.gameObject);
        }

        private void Update()
        {
            // Re-acquire the follow target if the player logged in / came back into range after load.
            if (!IsValid || !_nview.IsOwner() || _ai == null) return;
            UpdateChatter();
            if (_boarding != null && _boarding.IsAboard) return; // riding a boat: boarding code drives position
            if (_ai.GetFollowTarget() != null) return;
            long id = _nview.GetZDO().GetLong(KeyFollowing, 0L);
            if (id == 0L) return;
            if (Time.frameCount % 60 != 0) return; // about once a second is plenty
            Player p = FindPlayer(id);
            if (p != null) _ai.SetFollowTarget(p.gameObject);
        }

        private static Player FindPlayer(long playerId)
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p != null && p.GetPlayerID() == playerId) return p;
            return null;
        }

        // ---------------------------------------------------------------- gear

        /// <summary>
        /// Gives and equips the stored gear if the NPC has none. Gear is both the look and the stats,
        /// and later it will come from player shops instead of config.
        /// Format: "Prefab" or "Prefab:quality", comma-separated.
        /// </summary>
        private void EnsureGear(string gear)
        {
            Inventory inv = _humanoid.GetInventory();
            if (inv == null || inv.NrOfItems() > 0 || string.IsNullOrEmpty(gear)) return;

            foreach (string raw in gear.Split(','))
            {
                string entry = raw.Trim();
                if (entry.Length == 0) continue;

                string prefabName = entry;
                int quality = 1;
                int colon = entry.IndexOf(':');
                if (colon > 0)
                {
                    prefabName = entry.Substring(0, colon);
                    int.TryParse(entry.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out quality);
                    if (quality < 1) quality = 1;
                }

                GameObject prefab = ObjectDB.instance.GetItemPrefab(prefabName);
                ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null)
                {
                    Logger.LogWarning($"Squad gear '{prefabName}' not found, skipping.");
                    continue;
                }

                ItemDrop.ItemData item = drop.m_itemData.Clone();
                item.m_dropPrefab = prefab;
                item.m_stack = 1;
                item.m_quality = quality;
                item.m_durability = item.GetMaxDurability();
                if (inv.AddItem(item)) _humanoid.EquipItem(item, false);
            }
        }

        public static int CountOwnedBy(long playerId)
        {
            int n = 0;
            foreach (SquadMember m in Loaded)
                if (m != null && m.OwnerId == playerId) n++;
            return n;
        }
    }
}
