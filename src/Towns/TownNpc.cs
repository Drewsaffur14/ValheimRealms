using EngagedProductions.ValheimRealms.Npc;
using UnityEngine;
using Role = EngagedProductions.ValheimRealms.Towns.TownBanner.Role;

namespace EngagedProductions.ValheimRealms.Towns
{
    /// <summary>
    /// A townsperson. Same body and brain as the warband, with a job:
    ///   Villager   - wanders near home, chats with passers-by
    ///   Guard      - patrols the whole town in bronze, fights monsters
    ///   Innkeeper  - stays by the fire, sells mead and food
    ///   Blacksmith - stays by the forge, repairs gear for Coins
    /// </summary>
    internal class TownNpc : MonoBehaviour, Interactable, INpcHover
    {
        public const string KeyTown = "EPR_Town";
        public const string KeyRole = "EPR_Role";
        public const string KeyName = "EPR_Name";
        public const string KeyAppearance = "EPR_Appearance";
        public const string KeySpot = "EPR_Spot";
        private const string RpcSay = "EPR_Say";

        private static readonly string[] VillagerDay =
        {
            "Good day to you!", "Fine weather for it.", "Mind the boars, they've been in the turnips again.",
            "Have you tried the inn? Best mead this side of the Black Forest.", "My cousin went to the Swamp. Never came back.",
            "They say trolls walk the forest at dusk.", "If you need gear mended, the smith's your man.",
            "Lovely town, isn't it?", "Heard there's a trader selling fine things.", "Watch yourself out there, traveller."
        };
        private static readonly string[] VillagerNight =
        {
            "Late to be wandering, friend.", "Stay near the fire tonight.", "Can't sleep. Something's howling out there.",
            "The guards keep us safe. Mostly.", "Off to bed soon."
        };
        private static readonly string[] GuardLines =
        {
            "Move along.", "All quiet.", "Keep your weapon sheathed in town.", "I've got my eye on the tree line.",
            "Trouble? Come to me.", "Nothing gets past us."
        };
        private static readonly string[] InnLines = { "Pull up a bench!", "Mead's fresh today.", "Hungry? I've just the thing." };
        private static readonly string[] SmithLines = { "Bring me your dented gear.", "Hot forge, fair prices.", "Let me look at that blade." };

        private ZNetView _nview;
        private Humanoid _humanoid;
        private MonsterAI _ai;
        private float _missingSince = -1f, _nextCheck, _nextChatter, _nextTalk;

        public ZNetView NView => _nview;
        private bool IsValid => _nview != null && _nview.IsValid();
        public Role JobRole => IsValid ? (Role)_nview.GetZDO().GetInt(KeyRole, 0) : Role.Villager;
        public string DisplayName => IsValid ? _nview.GetZDO().GetString(KeyName, "Villager") : "Villager";

        public TownBanner Town
        {
            get
            {
                ZDOID id = IsValid ? _nview.GetZDO().GetZDOID(KeyTown) : ZDOID.None;
                GameObject go = id.IsNone() ? null : ZNetScene.instance.FindInstance(id);
                return go != null ? go.GetComponent<TownBanner>() : null;
            }
        }

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _humanoid = GetComponent<Humanoid>();
            _ai = GetComponent<MonsterAI>();
            if (_nview != null && _nview.GetZDO() != null) _nview.Register<string>(RpcSay, RPC_Say);
            _nextChatter = Time.time + Random.Range(5f, 25f);
        }

        public void Initialize(TownBanner town, Role role, Vector3 spot)
        {
            ZDO zdo = _nview.GetZDO();
            bool female = role != Role.Guard ? Random.value < 0.5f : Random.value < 0.25f;
            zdo.Set(KeyTown, town.Id);
            zdo.Set(KeyRole, (int)role);
            zdo.Set(KeyName, NpcSpawn.RandomName(female));
            zdo.Set(KeyAppearance, NpcAppearance.Random(female).Serialize());
            zdo.Set(KeySpot, spot);
        }

        private void Start()
        {
            if (!IsValid) return;
            ZDO zdo = _nview.GetZDO();
            _humanoid.m_name = DisplayName;
            if (NpcAppearance.TryParse(zdo.GetString(KeyAppearance, ""), out NpcAppearance look))
                look.ApplyTo(GetComponent<VisEquipment>());
            if (!_nview.IsOwner()) return;

            if (!_humanoid.IsTamed()) _humanoid.SetTamed(true);
            _ai.SetFollowTarget(null);
            _ai.SetPatrolPoint();
            switch (JobRole)
            {
                case Role.Guard:
                    NpcGear.Equip(_humanoid, Random.value < 0.5f
                        ? "SpearBronze,ShieldBronzeBuckler,HelmetBronze,ArmorBronzeChest,ArmorBronzeLegs,CapeDeerHide"
                        : "SwordBronze,ShieldWood,HelmetBronze,ArmorBronzeChest,ArmorBronzeLegs,CapeDeerHide");
                    _humanoid.SetMaxHealth(Plugin.SquadHealth.Value * 1.5f);
                    _ai.m_randomMoveRange = Mathf.Max(10f, Plugin.TownRadius.Value * 0.7f);
                    break;
                case Role.Innkeeper:
                    NpcGear.Equip(_humanoid, "KnifeCopper,ArmorRagsChest,ArmorRagsLegs");
                    _ai.m_randomMoveRange = 0f;
                    break;
                case Role.Blacksmith:
                    NpcGear.Equip(_humanoid, "MaceBronze,ArmorLeatherChest,ArmorLeatherLegs");
                    _ai.m_randomMoveRange = 0f;
                    break;
                default:
                    NpcGear.Equip(_humanoid, Random.value < 0.5f
                        ? "KnifeCopper,ArmorRagsChest,ArmorRagsLegs"
                        : "KnifeCopper,ArmorLeatherChest,ArmorLeatherLegs");
                    _ai.m_randomMoveRange = 12f;
                    break;
            }
        }

        private void Update()
        {
            if (!IsValid) return;
            Chatter();
            if (!_nview.IsOwner() || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 3f;
            ZDO zdo = _nview.GetZDO();

            // Shopkeepers stay put; others are walked back if they stray far from town.
            Vector3 spot = zdo.GetVec3(KeySpot, transform.position);
            float leash = JobRole == Role.Innkeeper || JobRole == Role.Blacksmith ? 3f : Plugin.TownRadius.Value + 15f;
            if (Vector3.Distance(transform.position, spot) > leash && !_ai.IsAlerted())
            {
                transform.position = spot + Vector3.up * 0.2f;
                _ai.SetPatrolPoint();
            }

            // The banner was taken down: everyone moves away.
            ZDOID town = zdo.GetZDOID(KeyTown);
            if (!town.IsNone() && ZDOMan.instance.GetZDO(town) != null) { _missingSince = -1f; return; }
            if (_missingSince < 0f) _missingSince = Time.time;
            if (Time.time - _missingSince > 10f) _nview.Destroy();
        }

        /// <summary>Now and then, say something to a nearby player (only that player sees it).</summary>
        private void Chatter()
        {
            if (Time.time < _nextChatter) return;
            _nextChatter = Time.time + Random.Range(25f, 50f);
            Player p = Player.m_localPlayer;
            if (p == null || Vector3.Distance(p.transform.position, transform.position) > 6f || _ai.IsAlerted()) return;
            ShowLine(PickLine());
        }

        private string PickLine()
        {
            switch (JobRole)
            {
                case Role.Guard: return Pick(GuardLines);
                case Role.Innkeeper: return Pick(InnLines);
                case Role.Blacksmith: return Pick(SmithLines);
                default:
                    float day = EnvMan.instance != null ? EnvMan.instance.GetDayFraction() : 0.5f;
                    bool night = day < 0.23f || day > 0.77f;
                    if (!night && Random.value < 0.25f && Town != null) return $"Welcome to {Town.TownName}!";
                    return Pick(night ? VillagerNight : VillagerDay);
            }
        }

        private static string Pick(string[] a) => a[Random.Range(0, a.Length)];

        private void ShowLine(string line)
        {
            if (Chat.instance != null) Chat.instance.SetNpcText(gameObject, Vector3.up * 2.2f, 20f, 5f, "", line, false);
        }

        // ---------------------------------------------------------------- hover / interact

        public string GetHoverText()
        {
            string job, action;
            switch (JobRole)
            {
                case Role.Guard: job = "Town guard"; action = "Talk"; break;
                case Role.Innkeeper: job = "Innkeeper"; action = "Buy food & mead"; break;
                case Role.Blacksmith: job = "Blacksmith"; action = "Repair gear"; break;
                default: job = "Villager"; action = "Talk"; break;
            }
            TownBanner town = Town;
            string where = town != null ? $" of {town.TownName}" : "";
            return Localization.instance.Localize(
                $"{DisplayName}\n<color=#aaaaaa>{job}{where}</color>\n[<color=yellow><b>$KEY_Use</b></color>] {action}");
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || Time.time < _nextTalk) return false;
            _nextTalk = Time.time + 1f;
            _nview.InvokeRPC(ZNetView.Everybody, RpcSay, PickLine());
            if (user is Player p && p == Player.m_localPlayer)
            {
                if (JobRole == Role.Innkeeper) Ui.TownMenu.OpenInn(this);
                else if (JobRole == Role.Blacksmith) Ui.TownMenu.OpenSmith(this);
            }
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        private void RPC_Say(long sender, string line) => ShowLine(line);
    }
}
