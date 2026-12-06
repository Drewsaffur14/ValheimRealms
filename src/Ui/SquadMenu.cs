using System.Collections.Generic;
using EngagedProductions.ValheimRealms.Npc;
using EngagedProductions.ValheimRealms.Warband;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Ui
{
    /// <summary>
    /// The Warband window (F7, or talk to a recruiter). Unity immediate-mode GUI styled in
    /// Engaged Productions colors (see EpStyle): solid panels, white text, toxic green accents.
    /// </summary>
    internal class SquadMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        private static SquadMenu _instance;

        private const float RecruiterRange = 6f;
        private Recruiter _recruiter;   // set when opened by talking to a recruiter

        private const int WindowId = 0x45505251;
        private Rect _window = new Rect(0, 0, 600, 660);
        private bool _centered;

        private string _name = "";
        private bool _female;
        private bool _copyLook;
        private Vector2 _scroll;
        private string _status = "";
        private SquadMember _confirmDismiss;
        private bool _confirmSell;   // true when the pending confirm is a sale, not a plain dismiss


        private void Awake() => _instance = this;

        /// <summary>Opened by talking to a Warband Hall recruiter: shows the recruit section.</summary>
        public static void OpenAtRecruiter(Recruiter recruiter)
        {
            if (_instance == null) return;
            _instance._recruiter = recruiter;
            _instance.Open();
        }

        private bool AtRecruiter(Player player) =>
            _recruiter != null && player != null &&
            Vector3.Distance(player.transform.position, _recruiter.transform.position) <= RecruiterRange;

        private void Update()
        {
            if (Player.m_localPlayer == null)
            {
                if (IsOpen) Close();
                return;
            }

            if (Plugin.MenuKey.Value.IsDown())
            {
                if (IsOpen) Close();
                else if (CanOpen()) { _recruiter = null; Open(); }
            }
            else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }

        private static bool CanOpen()
        {
            if (ShopMenu.IsOpen || TownMenu.IsOpen) return false;
            // Don't open on top of the chat, console, inventory, map, pause menu or a text prompt.
            if (Console.IsVisible() || InventoryGui.IsVisible() || Menu.IsVisible() ||
                TextInput.IsVisible() || Minimap.IsOpen()) return false;
            if (Chat.instance != null && Chat.instance.HasFocus()) return false;
            return true;
        }

        private void Open()
        {
            IsOpen = true;
            if (string.IsNullOrEmpty(_name)) RollName();
            _status = "";
            _confirmDismiss = null;
            _confirmSell = false;
        }

        /// <summary>Random mercenary name; the body type matches the name.</summary>
        private void RollName()
        {
            _female = Random.value < 0.5f;
            _name = MercenaryLoadout.RandomName(_female);
        }

        private void Close()
        {
            IsOpen = false;
            _recruiter = null;
            _confirmDismiss = null;
            _confirmSell = false;
            GUIUtility.keyboardControl = 0;
        }

        /// <summary>Called when the guild window opens so only one window is ever on screen.</summary>
        public static void CloseFromGuild()
        {
            if (_instance != null && IsOpen) _instance.Close();
        }

        private void OnGUI()
        {
            if (!IsOpen) return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EpStyle.Ensure();

            // Darken the game behind the window so the menu is easy to read.
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), EpStyle.DimTex);

            if (!_centered)
            {
                _window.x = (Screen.width - _window.width) / 2f;
                _window.y = (Screen.height - _window.height) / 2f;
                _centered = true;
            }

            _window = GUILayout.Window(WindowId, _window, DrawWindow, GUIContent.none, EpStyle.Window);
        }

        private void DrawWindow(int id)
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            List<SquadMember> squad = SquadService.OwnedBy(player);
            int max = SquadService.MaxSquad;

            // ------------------------------------------------ header
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("ENGAGED PRODUCTIONS", EpStyle.Brand);
            GUILayout.Label("WARBAND", EpStyle.Title);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Guild", EpStyle.Secondary, GUILayout.Width(80), GUILayout.Height(36)))
            {
                Close();
                GuildWindow.Open();
            }
            if (GUILayout.Button("X", EpStyle.Secondary, GUILayout.Width(40), GUILayout.Height(36))) Close();
            GUILayout.EndHorizontal();

            // ------------------------------------------------ recruit (only at a Warband Hall)
            if (AtRecruiter(player))
            {
                GUILayout.Label($"RECRUIT  -  {_recruiter.DisplayName.ToUpperInvariant()}'S TABLE", EpStyle.Section);

                Row("Name", () =>
                {
                    _name = GUILayout.TextField(_name, 20, EpStyle.Field, GUILayout.Height(36));
                    if (GUILayout.Button("Roll", EpStyle.Secondary, GUILayout.Width(70), GUILayout.Height(36))) RollName();
                });

                Row("Look", () =>
                {
                    if (GUILayout.Button("Random Viking", _copyLook ? EpStyle.Choice : EpStyle.ChoiceOn, GUILayout.Height(36)))
                        _copyLook = false;
                    if (GUILayout.Button("Look like me", _copyLook ? EpStyle.ChoiceOn : EpStyle.Choice, GUILayout.Height(36)))
                        _copyLook = true;
                });

                Row("Gear", () => GUILayout.Label("Random mercenary kit", EpStyle.Value, GUILayout.Height(30)));

                bool affordable = RecruitCost.CanAfford(player, out string missing);
                Row("Cost", () =>
                {
                    var cost = new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold };
                    cost.normal.textColor = affordable ? EpStyle.Toxic : EpStyle.Red;
                    GUILayout.Label(affordable ? RecruitCost.Describe() : $"{RecruitCost.Describe()}   (you need {missing} more)",
                        cost, GUILayout.Height(30));
                });

                bool full = squad.Count >= max;
                bool waiting = SquadNetwork.IsWaiting;
                bool canRecruit = !full && affordable && !waiting;
                string label = waiting ? "ASKING THE SERVER..."
                    : full ? $"WARBAND FULL  ({squad.Count}/{max})"
                    : !affordable ? "NOT ENOUGH COINS"
                    : $"RECRUIT  ({squad.Count}/{max})";

                GUILayout.Space(6);
                if (GUILayout.Button(label, canRecruit ? EpStyle.Primary : EpStyle.Disabled, GUILayout.Height(46)) && canRecruit)
                {
                    _status = "Asking the server...";
                    SquadService.RequestRecruit(player, _name, _copyLook, msg =>
                    {
                        _status = msg;
                        RollName(); // new name for the next hire
                    }, _female);
                }
            }
            else
            {
                GUILayout.Label("RECRUIT", EpStyle.Section);
                GUILayout.Label("Warriors are hired at a Warband Hall. Talk to a recruiter there.", EpStyle.Small);
            }

            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Space(8);
                GUILayout.Label(_status, EpStyle.Status);
            }

            // ------------------------------------------------ warband list
            GUILayout.Label($"YOUR WARBAND  ({squad.Count}/{max} NEARBY)", EpStyle.Section);
            if (AtRecruiter(player) && RecruitCost.RefundPercent > 0)
                GUILayout.Label($"Sell warriors back here for {RecruitCost.RefundPercent}% of their hire price.", EpStyle.Small);
            _scroll = GUILayout.BeginScrollView(_scroll, GUIStyle.none, GUIStyle.none, GUILayout.ExpandHeight(true));

            if (squad.Count == 0)
                GUILayout.Label("No warband members nearby.", EpStyle.Small);

            foreach (SquadMember m in squad)
            {
                float dist = Vector3.Distance(player.transform.position, m.transform.position);

                GUILayout.BeginHorizontal(EpStyle.Row);
                GUILayout.BeginVertical();
                GUILayout.Label(m.DisplayName, new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold });
                var state = new GUIStyle(EpStyle.Small);
                state.normal.textColor = m.IsFollowing ? EpStyle.Toxic : EpStyle.Gray;
                GUILayout.Label($"{(m.IsFollowing ? "Following" : "Holding position")}  -  {dist:0} m", state);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();

                bool canSell = AtRecruiter(player);

                if (_confirmDismiss == m)
                {
                    string confirmLabel = _confirmSell ? "Confirm sale" : "Confirm";
                    if (GUILayout.Button(confirmLabel, EpStyle.Danger, GUILayout.Width(120), GUILayout.Height(38)))
                    {
                        _status = _confirmSell ? SquadService.SellBack(m, player) : SquadService.Dismiss(m);
                        _confirmDismiss = null;
                        _confirmSell = false;
                    }
                    if (GUILayout.Button("Cancel", EpStyle.Secondary, GUILayout.Width(80), GUILayout.Height(38)))
                    {
                        _confirmDismiss = null;
                        _confirmSell = false;
                    }
                }
                else
                {
                    if (GUILayout.Button(m.IsFollowing ? "Stay" : "Follow", m.IsFollowing ? EpStyle.Secondary : EpStyle.ChoiceOn,
                            GUILayout.Width(90), GUILayout.Height(38)))
                        m.SendCommand(player);

                    if (canSell)
                    {
                        string refund = RecruitCost.DescribeRefund();
                        string sellLabel = string.IsNullOrEmpty(refund) ? "Sell back" : $"Sell back  +{refund}";
                        if (GUILayout.Button(sellLabel, EpStyle.Danger, GUILayout.Width(170), GUILayout.Height(38)))
                        {
                            _confirmDismiss = m;
                            _confirmSell = true;
                        }
                    }
                    else if (GUILayout.Button("Dismiss", EpStyle.Danger, GUILayout.Width(90), GUILayout.Height(38)))
                    {
                        _confirmDismiss = m;
                        _confirmSell = false;
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            // ------------------------------------------------ footer
            GUILayout.Space(8);
            GUILayout.Label($"{Plugin.MenuKey.Value} or Esc to close", new GUIStyle(EpStyle.Small) { alignment = TextAnchor.MiddleCenter });

            GUI.DragWindow(new Rect(0, 0, 10000, 70));
        }

        /// <summary>One labelled row: gray label on the left, controls on the right.</summary>
        private static void Row(string label, System.Action controls)
        {
            GUILayout.BeginHorizontal(GUILayout.MinHeight(38));
            GUILayout.Label(label, EpStyle.Label, GUILayout.Width(70), GUILayout.Height(36));
            controls();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }
    }
}
