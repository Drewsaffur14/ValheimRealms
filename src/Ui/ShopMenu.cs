using System.Collections.Generic;
using EngagedProductions.ValheimRealms.Npc;
using EngagedProductions.ValheimRealms.Shops;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Ui
{
    /// <summary>The Trading Post window: buyers browse and buy; the owner also sets prices and empties the till.</summary>
    internal class ShopMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        private static ShopMenu _instance;

        private const int WindowId = 0x45505253;
        private Rect _window = new Rect(0, 0, 620, 700);
        private bool _centered;
        private TradingPost _post;
        private Vector2 _scroll;
        private string _status = "";
        private string _nameEdit;

        private void Awake() => _instance = this;

        public static void Open(TradingPost post)
        {
            if (_instance == null || post == null || Menus.AnyOpen) return;
            _instance._post = post;
            _instance._status = "";
            _instance._nameEdit = post.ShopName;
            IsOpen = true;
        }

        public static void SetStatus(string s)
        {
            if (_instance != null) _instance._status = s;
        }

        private void Close()
        {
            IsOpen = false;
            _post = null;
            GUIUtility.keyboardControl = 0;
        }

        private void Update()
        {
            if (!IsOpen) return;
            Player p = Player.m_localPlayer;
            if (p == null || _post == null || !_post.IsValid || Input.GetKeyDown(KeyCode.Escape) ||
                Vector3.Distance(p.transform.position, _post.transform.position) > 8f)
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
            if (p == null || _post == null) return;
            bool owner = _post.IsOwnedBy(p);

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("ENGAGED PRODUCTIONS", EpStyle.Brand);
            GUILayout.Label(_post.ShopName.ToUpperInvariant(), EpStyle.Title);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", EpStyle.Secondary, GUILayout.Width(40), GUILayout.Height(36))) Close();
            GUILayout.EndHorizontal();

            GUILayout.Label($"Your Coins: {Coins.Count(p)}", EpStyle.Value);

            if (owner)
            {
                GUILayout.Label("YOUR SHOP", EpStyle.Section);
                GUILayout.BeginHorizontal(EpStyle.Row);
                GUILayout.Label($"Till: {_post.Till} Coins", new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold }, GUILayout.Height(38));
                GUILayout.FlexibleSpace();
                bool any = _post.Till > 0;
                if (GUILayout.Button("Collect", any ? EpStyle.Primary : EpStyle.Disabled, GUILayout.Width(110), GUILayout.Height(38)) && any)
                    _post.Collect(p);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                _nameEdit = GUILayout.TextField(_nameEdit ?? "", 32, EpStyle.Field, GUILayout.Height(36));
                if (GUILayout.Button("Rename", EpStyle.Secondary, GUILayout.Width(100), GUILayout.Height(36)))
                {
                    _post.Rename(p, _nameEdit);
                    _status = "Shop renamed.";
                }
                GUILayout.EndHorizontal();
                GUILayout.Label("Stock the shop by putting items in the Trading Post chest. Set a price of 0 to keep an item off sale.", EpStyle.Small);
            }

            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Space(6);
                GUILayout.Label(_status, EpStyle.Status);
            }

            List<TradingPost.Listing> stock = _post.Stock();
            GUILayout.Label(owner ? "STOCK & PRICES" : "FOR SALE", EpStyle.Section);
            _scroll = GUILayout.BeginScrollView(_scroll, GUIStyle.none, GUIStyle.none, GUILayout.ExpandHeight(true));
            int shown = 0;
            foreach (TradingPost.Listing l in stock)
            {
                if (!owner && l.Price <= 0) continue;
                shown++;
                GUILayout.BeginHorizontal(EpStyle.Row);
                DrawIcon(l.Prefab);
                GUILayout.BeginVertical();
                string q = l.Quality > 1 ? $"  (level {l.Quality})" : "";
                GUILayout.Label(Items.DisplayName(l.Prefab) + q, new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold });
                GUILayout.Label($"{l.Count} in stock  -  {(l.Price > 0 ? l.Price + " Coins each" : "not for sale")}", EpStyle.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();

                if (owner)
                {
                    foreach (int step in new[] { -10, -1, 1, 10 })
                        if (GUILayout.Button(step > 0 ? "+" + step : step.ToString(), EpStyle.Secondary, GUILayout.Width(48), GUILayout.Height(38)))
                            _post.SetPrice(p, l.Prefab, Mathf.Max(0, l.Price + step));
                }
                else
                {
                    bool afford1 = Coins.Count(p) >= l.Price;
                    if (GUILayout.Button($"Buy 1", afford1 ? EpStyle.ChoiceOn : EpStyle.Disabled, GUILayout.Width(80), GUILayout.Height(38)) && afford1)
                        _status = _post.Buy(p, l, 1);
                    int ten = Mathf.Min(10, l.Count);
                    if (ten > 1)
                    {
                        bool afford = Coins.Count(p) >= l.Price * ten;
                        if (GUILayout.Button($"Buy {ten}", afford ? EpStyle.ChoiceOn : EpStyle.Disabled, GUILayout.Width(80), GUILayout.Height(38)) && afford)
                            _status = _post.Buy(p, l, ten);
                    }
                }
                GUILayout.EndHorizontal();
            }
            if (shown == 0)
                GUILayout.Label(owner ? "The chest is empty. Put items in it to sell them." : "Nothing for sale right now. Come back later.", EpStyle.Small);
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            GUILayout.Label("Esc to close", new GUIStyle(EpStyle.Small) { alignment = TextAnchor.MiddleCenter });
            GUI.DragWindow(new Rect(0, 0, 10000, 70));
        }

        /// <summary>The item's inventory icon, 40x40.</summary>
        internal static void DrawIcon(string prefab)
        {
            Rect r = GUILayoutUtility.GetRect(40, 40, GUILayout.Width(40), GUILayout.Height(40));
            Sprite s = Items.Icon(prefab);
            if (s == null || s.texture == null) return;
            Rect tr;
            try { tr = s.textureRect; } catch { tr = s.rect; }
            var uv = new Rect(tr.x / s.texture.width, tr.y / s.texture.height, tr.width / s.texture.width, tr.height / s.texture.height);
            GUI.DrawTextureWithTexCoords(r, s.texture, uv);
            GUILayout.Space(8);
        }
    }

    /// <summary>One place to ask "is any Valheim Realms window open?" (blocks movement, frees the mouse).</summary>
    internal static class Menus
    {
        public static bool AnyOpen => SquadMenu.IsOpen || ShopMenu.IsOpen || TownMenu.IsOpen || GuildWindow.IsOpen;
    }
}
