using EngagedProductions.ValheimRealms.Npc;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Shops
{
    /// <summary>The NPC behind a Trading Post. Talk to them to browse (or, for the owner, to manage) the shop.</summary>
    internal class ShopKeeper : MonoBehaviour, Interactable, INpcHover
    {
        public const string KeyPost = "EPR_Post";
        public const string KeyName = "EPR_Name";
        public const string KeyAppearance = "EPR_Appearance";
        public const string KeySpot = "EPR_Spot";
        private const string RpcSay = "EPR_Say";

        private static readonly string[] Greetings =
        {
            "Have a look, friend.", "Fair prices, honest goods.", "Coin in hand? Then we can talk.",
            "Fresh stock, straight from the chest.", "Don't haggle, I've a family to feed."
        };

        private ZNetView _nview;
        private Humanoid _humanoid;
        private MonsterAI _ai;
        private float _missingSince = -1f, _nextCheck, _nextGreet;

        public ZNetView NView => _nview;
        public string DisplayName => IsValid ? _nview.GetZDO().GetString(KeyName, "Shopkeeper") : "Shopkeeper";
        private bool IsValid => _nview != null && _nview.IsValid();

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _humanoid = GetComponent<Humanoid>();
            _ai = GetComponent<MonsterAI>();
            if (_nview != null && _nview.GetZDO() != null) _nview.Register<string>(RpcSay, RPC_Say);
        }

        public void Initialize(TradingPost post)
        {
            ZDO zdo = _nview.GetZDO();
            bool female = Random.value < 0.5f;
            zdo.Set(KeyPost, post.GetComponent<ZNetView>().GetZDO().m_uid);
            zdo.Set(KeyName, NpcSpawn.RandomName(female));
            zdo.Set(KeyAppearance, NpcAppearance.Random(female).Serialize());
            zdo.Set(KeySpot, post.KeeperSpot);
        }

        private void Start()
        {
            if (!IsValid) return;
            ZDO zdo = _nview.GetZDO();
            _humanoid.m_name = DisplayName;
            if (NpcAppearance.TryParse(zdo.GetString(KeyAppearance, ""), out NpcAppearance look))
                look.ApplyTo(GetComponent<VisEquipment>());
            if (_nview.IsOwner())
            {
                if (!_humanoid.IsTamed()) _humanoid.SetTamed(true);
                NpcGear.Equip(_humanoid, "KnifeCopper,ArmorLeatherChest,ArmorLeatherLegs");
                _ai.SetFollowTarget(null);
                _ai.SetPatrolPoint();
                _ai.m_randomMoveRange = 0f;
            }
        }

        private void Update()
        {
            if (!IsValid || !_nview.IsOwner() || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 2f;
            ZDO zdo = _nview.GetZDO();

            Vector3 spot = zdo.GetVec3(KeySpot, transform.position);
            if (Vector3.Distance(transform.position, spot) > 2f)
            {
                transform.position = spot + Vector3.up * 0.1f;
                _ai.SetPatrolPoint();
            }

            ZDOID postId = zdo.GetZDOID(KeyPost);
            if (!postId.IsNone() && ZDOMan.instance.GetZDO(postId) != null) { _missingSince = -1f; return; }
            if (_missingSince < 0f) _missingSince = Time.time;
            if (Time.time - _missingSince > 10f) _nview.Destroy();
        }

        public TradingPost FindPost()
        {
            ZDOID id = _nview.GetZDO().GetZDOID(KeyPost);
            GameObject go = id.IsNone() ? null : ZNetScene.instance.FindInstance(id);
            return go != null ? go.GetComponent<TradingPost>() : null;
        }

        public string GetHoverText()
        {
            TradingPost post = FindPost();
            string shop = post != null ? post.ShopName : "Trading Post";
            bool owner = post != null && post.IsOwnedBy(Player.m_localPlayer);
            return Localization.instance.Localize(
                $"{DisplayName}\n<color=#aaaaaa>Shopkeeper of {shop}</color>\n[<color=yellow><b>$KEY_Use</b></color>] {(owner ? "Manage shop" : "Trade")}");
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || Time.time < _nextGreet) return false;
            _nextGreet = Time.time + 1f;
            _nview.InvokeRPC(ZNetView.Everybody, RpcSay, Greetings[Random.Range(0, Greetings.Length)]);
            TradingPost post = FindPost();
            if (post != null && user is Player p && p == Player.m_localPlayer) Ui.ShopMenu.Open(post);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        private void RPC_Say(long sender, string line)
        {
            if (Chat.instance != null) Chat.instance.SetNpcText(gameObject, Vector3.up * 2.2f, 20f, 4f, "", line, false);
        }
    }
}
