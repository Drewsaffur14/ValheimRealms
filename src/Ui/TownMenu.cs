using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EngagedProductions.ValheimRealms.Npc;
using EngagedProductions.ValheimRealms.Towns;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Ui
{
    /// <summary>Town windows: the inn (buy food and mead), the smithy (repair gear) and the banner (town info).</summary>
    internal class TownMenu : MonoBehaviour
    {
        private enum Mode { Inn, Smith, Banner }

        public static bool IsOpen { get; private set; }
        private static TownMenu _instance;

        private const int WindowId = 0x45505254;
        private Rect _window = new Rect(0, 0, 560, 620);
        private bool _centered;
        private Mode _mode;
        private Component _anchor;      // the NPC or banner the window belongs to
        private Vector2 _scroll;
        private string _status = "";
        private string _nameEdit = "";

        private void Awake() => _instance = this;

        public static void OpenInn(TownNpc npc) => Open(Mode.Inn, npc);
        public static void OpenSmith(TownNpc npc) => Open(Mode.Smith, npc);
        public static void OpenBanner(TownBanner banner)
        {
            Open(Mode.Banner, banner);
            if (_instance != null) _instance._nameEdit = banner.TownName;
        }

        private static void Open(Mode mode, Component anchor)
        {
            if (_instance == null || Menus.AnyOpen) return;
            _instance._mode = mode;
            _instance._anchor = anchor;
            _instance._status = "";
            IsOpen = true;
        }

        private void Close()
        {
            IsOpen = false;
            _anchor = null;
            GUIUtility.keyboardControl = 0;
        }

        private void Update()
        {
            if (!IsOpen) return;
            Player p = Player.m_localPlayer;
            if (p == null || _anchor == null || Input.GetKeyDown(KeyCode.Escape) ||
                Vector3.Distance(p.transform.position, _anchor.transform.position) > 8f)
                Close();
        }

        private void OnGUI()
        {
            if (!IsOpen) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EpStyle.Ensure();
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), EpStyle.DimTex);
            if (!_centered)
            {
                _window.x = (Screen.width - _window.width) / 2f;
                _window.y = (Screen.height - _window.height) / 2f;
                _centered = true;
            }
            _window = GUILayout.Window(WindowId, _window, Draw, GUIContent.none, EpStyle.Window);
        }

        private void Draw(int id)
        {
            Player p = Player.m_localPlayer;
            if (p == null || _anchor == null) return;

            string title = _mode == Mode.Inn ? "THE INN" : _mode == Mode.Smith ? "THE SMITHY" : "TOWN";
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("ENGAGED PRODUCTIONS", EpStyle.Brand);
            GUILayout.Label(title, EpStyle.Title);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", EpStyle.Secondary, GUILayout.Width(40), GUILayout.Height(36))) Close();
            GUILayout.EndHorizontal();

            if (_mode != Mode.Banner) GUILayout.Label($"Your Coins: {Coins.Count(p)}", EpStyle.Value);
            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Space(6);
                GUILayout.Label(_status, EpStyle.Status);
            }

            _scroll = GUILayout.BeginScrollView(_scroll, GUIStyle.none, GUIStyle.none, GUILayout.ExpandHeight(true));
            if (_mode == Mode.Inn) DrawInn(p);
            else if (_mode == Mode.Smith) DrawSmith(p);
            else DrawBanner(p);
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            GUILayout.Label("Esc to close", new GUIStyle(EpStyle.Small) { alignment = TextAnchor.MiddleCenter });
            GUI.DragWindow(new Rect(0, 0, 10000, 70));
        }

        // ---------------------------------------------------------------- inn

        private class Offer { public string Prefab; public int Price; }

        private static List<Offer> InnMenu()
        {
            var list = new List<Offer>();
            foreach (string raw in Plugin.InnMenu.Value.Split(','))
            {
                string[] kv = raw.Trim().Split(':');
                if (kv.Length != 2 || !int.TryParse(kv[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int price)) continue;
                if (ObjectDB.instance.GetItemPrefab(kv[0]) == null) continue;
                list.Add(new Offer { Prefab = kv[0], Price = price });
            }
            return list;
        }

        private void DrawInn(Player p)
        {
            GUILayout.Label("FOOD & MEAD", EpStyle.Section);
            foreach (Offer offer in InnMenu())
            {
                string prefab = offer.Prefab;
                int price = offer.Price;
                GUILayout.BeginHorizontal(EpStyle.Row);
                ShopMenu.DrawIcon(prefab);
                GUILayout.BeginVertical();
                GUILayout.Label(Items.DisplayName(prefab), new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold });
                GUILayout.Label($"{price} Coins", EpStyle.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                bool afford = Coins.Count(p) >= price;
                if (GUILayout.Button("Buy", afford ? EpStyle.ChoiceOn : EpStyle.Disabled, GUILayout.Width(90), GUILayout.Height(38)) && afford)
                {
                    Coins.Take(p, price);
                    Items.Give(p, prefab, 1);
                    _status = $"Bought {Items.DisplayName(prefab)}.";
                }
                GUILayout.EndHorizontal();
            }
        }

        // ---------------------------------------------------------------- smithy

        private static int RepairCost(ItemDrop.ItemData item)
        {
            float max = item.GetMaxDurability();
            if (max <= 0f) return 0;
            float worn = 1f - item.m_durability / max;
            return Mathf.Max(1, Mathf.CeilToInt(worn * Plugin.RepairCost.Value * item.m_quality));
        }

        private void DrawSmith(Player p)
        {
            List<ItemDrop.ItemData> worn = p.GetInventory().GetAllItems()
                .Where(i => i.m_shared.m_useDurability && i.m_durability < i.GetMaxDurability() - 0.5f)
                .OrderByDescending(RepairCost).ToList();

            GUILayout.Label("REPAIRS", EpStyle.Section);
            if (worn.Count == 0)
            {
                GUILayout.Label("Nothing of yours needs mending.", EpStyle.Small);
                return;
            }

            int total = worn.Sum(RepairCost);
            bool affordAll = Coins.Count(p) >= total;
            if (GUILayout.Button($"REPAIR EVERYTHING  ({total} COINS)", affordAll ? EpStyle.Primary : EpStyle.Disabled, GUILayout.Height(44)) && affordAll)
            {
                Coins.Take(p, total);
                foreach (ItemDrop.ItemData i in worn) i.m_durability = i.GetMaxDurability();
                _status = $"Repaired {worn.Count} items for {total} Coins.";
                return;
            }
            GUILayout.Space(8);

            foreach (ItemDrop.ItemData item in worn)
            {
                int cost = RepairCost(item);
                GUILayout.BeginHorizontal(EpStyle.Row);
                string prefab = Items.PrefabOf(item);
                if (prefab != null) ShopMenu.DrawIcon(prefab);
                GUILayout.BeginVertical();
                GUILayout.Label(Localization.instance.Localize(item.m_shared.m_name), new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold });
                GUILayout.Label($"{Mathf.RoundToInt(100f * item.m_durability / item.GetMaxDurability())}% condition  -  {cost} Coins", EpStyle.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                bool afford = Coins.Count(p) >= cost;
                if (GUILayout.Button("Repair", afford ? EpStyle.ChoiceOn : EpStyle.Disabled, GUILayout.Width(90), GUILayout.Height(38)) && afford)
                {
                    Coins.Take(p, cost);
                    item.m_durability = item.GetMaxDurability();
                    _status = $"Repaired {Localization.instance.Localize(item.m_shared.m_name)}.";
                }
                GUILayout.EndHorizontal();
            }
        }

        // ---------------------------------------------------------------- banner

        private void DrawBanner(Player p)
        {
            var banner = _anchor as TownBanner;
            if (banner == null || !banner.IsValid) return;
            TownBanner.Census c = banner.Count();
            bool owner = p.GetPlayerID() == banner.OwnerId;

            GUILayout.Label(banner.TownName.ToUpperInvariant(), EpStyle.Section);
            if (owner)
            {
                GUILayout.BeginHorizontal();
                _nameEdit = GUILayout.TextField(_nameEdit ?? "", 32, EpStyle.Field, GUILayout.Height(36));
                if (GUILayout.Button("Rename", EpStyle.Secondary, GUILayout.Width(100), GUILayout.Height(36)))
                {
                    banner.Rename(p, _nameEdit);
                    _status = "Town renamed.";
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Label("TOWNSFOLK", EpStyle.Section);
            Line("Guards", $"{Plugin.TownGuards.Value}", "Patrol the town and fight off monsters.");
            Line("Villagers", $"{Mathf.Min(c.Beds, 8)}", c.Beds == 0 ? "Build beds in town: one villager moves in per bed (up to 8)." : "One per bed, up to 8.");
            Line("Innkeeper", c.Fire ? "Open" : "Closed", c.Fire ? "Sells food and mead." : "Needs a burning fire in town.");
            Line("Blacksmith", c.Forge ? "Open" : "Closed", c.Forge ? "Repairs gear for Coins." : "Needs a forge in town.");
            GUILayout.Label($"The town reaches {banner.Radius:0} m from the banner. Townsfolk who fall come back after {Plugin.TownRespawnMinutes.Value:0} minutes.", EpStyle.Small);
        }

        private static void Line(string what, string value, string note)
        {
            GUILayout.BeginHorizontal(EpStyle.Row);
            GUILayout.BeginVertical();
            GUILayout.Label(what, new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold });
            GUILayout.Label(note, EpStyle.Small);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.Label(value, EpStyle.Status, GUILayout.Width(80));
            GUILayout.EndHorizontal();
        }
    }
}
