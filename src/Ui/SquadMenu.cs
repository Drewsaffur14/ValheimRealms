using System.Collections.Generic;
using EngagedProductions.ValheimRealms.Npc;
using EngagedProductions.ValheimRealms.Warband;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Ui
{
    /// <summary>
    /// The squad window (F7 by default). Built with Unity's immediate-mode GUI so it needs no
    /// asset bundles. It's a working menu now and can be re-skinned to match Valheim later.
    /// </summary>
    internal class SquadMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        private static SquadMenu _instance;

        private const float RecruiterRange = 6f;
        private Recruiter _recruiter;   // set when opened by talking to a recruiter

        private const int WindowId = 0x45505251;
        private Rect _window = new Rect(0, 0, 460, 600);
        private bool _centered;

        private string _name = "";
        private bool _female;
        private bool _copyLook;
        private Vector2 _scroll;
        private string _status = "";
        private SquadMember _confirmDismiss;

        private GUIStyle _header, _small, _status_, _cost;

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
            GUIUtility.keyboardControl = 0;
        }

        private void OnGUI()
        {
            if (!IsOpen) return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (_header == null)
            {
                _header = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
                _small = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
                _status_ = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
                _status_.normal.textColor = new Color(1f, 0.85f, 0.4f);
                _cost = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            }

            if (!_centered)
            {
                _window.x = (Screen.width - _window.width) / 2f;
                _window.y = (Screen.height - _window.height) / 2f;
                _centered = true;
            }

            _window = GUILayout.Window(WindowId, _window, DrawWindow,
                $"Warband  ({Plugin.MenuKey.Value} or Esc to close)");
        }

        private void DrawWindow(int id)
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            List<SquadMember> squad = SquadService.OwnedBy(player);
            int max = SquadService.MaxSquad;

            // ------------------------------------------------ recruit (only at a Warband Hall)
            if (AtRecruiter(player))
            {
                GUILayout.Label($"Recruit  -  {_recruiter.DisplayName}'s table", _header);

                GUILayout.BeginHorizontal();
                GUILayout.Label("Name", GUILayout.Width(60));
                _name = GUILayout.TextField(_name, 20);
                if (GUILayout.Button("Roll", GUILayout.Width(50))) RollName();
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Look", GUILayout.Width(60));
                _copyLook = GUILayout.Toolbar(_copyLook ? 1 : 0, new[] { "Random Viking", "Look like me" }) == 1;
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Gear", GUILayout.Width(60));
                GUILayout.Label("Random mercenary kit", _small);
                GUILayout.EndHorizontal();

                bool affordable = RecruitCost.CanAfford(player, out string missing);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Cost", GUILayout.Width(60));
                _cost.normal.textColor = affordable ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.5f, 0.45f);
                GUILayout.Label(affordable ? RecruitCost.Describe() : $"{RecruitCost.Describe()}  (need {missing})", _cost);
                GUILayout.EndHorizontal();

                bool full = squad.Count >= max;
                bool waiting = SquadNetwork.IsWaiting;
                string label = waiting ? "Asking the server..."
                    : full ? $"Warband full ({squad.Count}/{max})"
                    : !affordable ? "Can't afford a recruit"
                    : $"Recruit  ({squad.Count}/{max} nearby)";

                GUI.enabled = !full && affordable && !waiting;
                if (GUILayout.Button(label, GUILayout.Height(34)))
                {
                    _status = "Asking the server...";
                    SquadService.RequestRecruit(player, _name, _copyLook, msg =>
                    {
                        _status = msg;
                        RollName(); // new name for the next hire
                    }, _female);
                }
                GUI.enabled = true;

            }
            else
            {
                GUILayout.Label("Recruit", _header);
                GUILayout.Label("Warriors are hired at a Warband Hall. Talk to a recruiter there.", _small);
            }

            GUILayout.Space(10);

            // ------------------------------------------------ squad list
            GUILayout.Label("Your warband", _header);
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(260));

            if (squad.Count == 0)
                GUILayout.Label("No squad members nearby.", _small);

            foreach (SquadMember m in squad)
            {
                float dist = Vector3.Distance(player.transform.position, m.transform.position);
                string state = m.IsFollowing ? "Following" : "Holding position";

                GUILayout.BeginHorizontal("box");
                GUILayout.Label($"{m.DisplayName}\n{state} - {dist:0} m", _small, GUILayout.Width(190));

                if (_confirmDismiss == m)
                {
                    if (GUILayout.Button("Confirm", GUILayout.Width(80), GUILayout.Height(36)))
                    {
                        _status = SquadService.Dismiss(m);
                        _confirmDismiss = null;
                    }
                    if (GUILayout.Button("Cancel", GUILayout.Width(80), GUILayout.Height(36)))
                        _confirmDismiss = null;
                }
                else
                {
                    if (GUILayout.Button(m.IsFollowing ? "Stay" : "Follow", GUILayout.Width(80), GUILayout.Height(36)))
                        m.SendCommand(player);
                    if (GUILayout.Button("Dismiss", GUILayout.Width(80), GUILayout.Height(36)))
                        _confirmDismiss = m;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            // ------------------------------------------------ footer
            if (!string.IsNullOrEmpty(_status))
                GUILayout.Label(_status, _status_);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", GUILayout.Height(28))) Close();

            GUI.DragWindow();
        }
    }
}
