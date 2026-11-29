using System.Collections.Generic;
using EngagedProductions.ValheimRealms.Guild;
using UnityEngine;
using GuildInfo = EngagedProductions.ValheimRealms.Guild.Guild;

namespace EngagedProductions.ValheimRealms.Ui
{
    /// <summary>
    /// The guild window (G by default, or the Guild button in the Warband window).
    /// Create or join a guild, switch guilds, invite players, and pick the guild colour and banner.
    /// </summary>
    internal class GuildWindow : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        private static GuildWindow _instance;

        private const int WindowId = 0x45505247;
        private Rect _window = new Rect(0, 0, 660, 720);
        private bool _centered;
        private Vector2 _scroll;
        private string _status = "";

        // create form
        private string _newName = "";
        private int _newColor;
        private int _newBanner;
        private bool _newPrivate;

        // join / invite
        private string _joinName = "";
        private string _inviteName = "";

        private bool _confirmDisband;

        private static readonly Dictionary<string, Texture2D> Swatches = new Dictionary<string, Texture2D>();
        private static GUIStyle _bold;

        private void Awake() => _instance = this;

        // ------------------------------------------------------------------ open / close

        public static void Open()
        {
            if (_instance == null) return;
            if (SquadMenu.IsOpen) SquadMenu.CloseFromGuild();
            _instance.OpenInternal();
        }

        public static void Close()
        {
            IsOpen = false;
            GUIUtility.keyboardControl = 0;
        }

        public static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public static void SetStatus(string message)
        {
            if (_instance != null) _instance._status = message ?? "";
        }

        private void OpenInternal()
        {
            IsOpen = true;
            _status = "";
            _confirmDisband = false;

            // On a host the store is local; on a client ask the server for the latest list.
            if (ZNet.instance != null && ZNet.instance.IsServer())
            {
                GuildStore.EnsureLoaded();
                GuildManager.Apply(JsonUtility.ToJson(GuildStore.State));
            }
            else
            {
                GuildNetwork.RequestState();
            }
        }

        private void Update()
        {
            if (Player.m_localPlayer == null)
            {
                if (IsOpen) Close();
                return;
            }

            if (Plugin.GuildMenuKey.Value.IsDown() && GUIUtility.keyboardControl == 0)
            {
                if (IsOpen) Close();
                else if (CanOpen()) Open();
            }
            else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }

        private static bool CanOpen()
        {
            if (Console.IsVisible() || InventoryGui.IsVisible() || Menu.IsVisible() ||
                TextInput.IsVisible() || Minimap.IsOpen()) return false;
            if (Chat.instance != null && Chat.instance.HasFocus()) return false;
            return true;
        }

        // ------------------------------------------------------------------ drawing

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

            _window = GUILayout.Window(WindowId, _window, DrawWindow, GUIContent.none, EpStyle.Window);
        }

        private void DrawWindow(int id)
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("ENGAGED PRODUCTIONS", EpStyle.Brand);
            GUILayout.Label("GUILDS", EpStyle.Title);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", EpStyle.Secondary, GUILayout.Width(40), GUILayout.Height(36))) Close();
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_status))
            {
                GUILayout.Space(6);
                GUILayout.Label(_status, EpStyle.Status);
            }

            GuildInfo mine = GuildManager.MyGuild();
            _scroll = GUILayout.BeginScrollView(_scroll, GUIStyle.none, GUIStyle.none, GUILayout.ExpandHeight(true));

            if (mine == null)
            {
                DrawInvitations(player);
                DrawCreate();
                DrawFind();
            }
            else
            {
                DrawMyGuild(player, mine);
            }

            GUILayout.EndScrollView();

            GUILayout.Space(8);
            GUILayout.Label($"{Plugin.GuildMenuKey.Value} or Esc to close",
                new GUIStyle(EpStyle.Small) { alignment = TextAnchor.MiddleCenter });

            GUI.DragWindow(new Rect(0, 0, 10000, 70));
        }

        private static void DrawInvitations(Player player)
        {
            List<GuildInfo> invites = GuildManager.InvitesFor(player.GetPlayerID());
            if (invites.Count == 0) return;

            GUILayout.Label("INVITATIONS", EpStyle.Section);
            foreach (GuildInfo g in invites)
            {
                if (g == null) continue;
                GUILayout.BeginHorizontal(EpStyle.Row);
                GUILayout.BeginVertical();
                GUILayout.Label(g.Name, Bold);
                GUILayout.Label($"Invited by {g.LeaderDisplay}  -  {g.MemberCount} member(s)", EpStyle.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Join", EpStyle.Primary, GUILayout.Width(90), GUILayout.Height(38)))
                    Submit(new GuildAction { Op = "accept", GuildId = g.Id });
                if (GUILayout.Button("Decline", EpStyle.Secondary, GUILayout.Width(100), GUILayout.Height(38)))
                    Submit(new GuildAction { Op = "decline", GuildId = g.Id });
                GUILayout.EndHorizontal();
            }
        }

        private void DrawCreate()
        {
            GUILayout.Label("CREATE A GUILD", EpStyle.Section);
            GUILayout.Label("Free to create. You become the leader and can invite players.", EpStyle.Small);

            GUILayout.BeginHorizontal(EpStyle.Row);
            GUILayout.Label("Name", EpStyle.Label, GUILayout.Width(70), GUILayout.Height(36));
            _newName = GUILayout.TextField(_newName, 24, EpStyle.Field, GUILayout.Height(36));
            GUILayout.EndHorizontal();

            DrawColourPicker(_newColor, i => _newColor = i);
            DrawBannerPicker(_newBanner, i => _newBanner = i);

            GUILayout.BeginHorizontal(EpStyle.Row);
            GUILayout.Label("Access", EpStyle.Label, GUILayout.Width(70), GUILayout.Height(36));
            if (GUILayout.Button(_newPrivate ? "Invite only" : "Open to all",
                    _newPrivate ? EpStyle.ChoiceOn : EpStyle.Choice, GUILayout.Height(36)))
                _newPrivate = !_newPrivate;
            GUILayout.EndHorizontal();

            bool valid = (_newName ?? "").Trim().Length >= 3;
            if (GUILayout.Button(valid ? "CREATE GUILD" : "NAME NEEDS 3+ CHARACTERS",
                    valid ? EpStyle.Primary : EpStyle.Disabled, GUILayout.Height(46)) && valid)
            {
                Submit(new GuildAction
                {
                    Op = "create",
                    Name = _newName.Trim(),
                    Color = _newColor,
                    Banner = _newBanner,
                    Private = _newPrivate
                });
                _newName = "";
            }
        }

        private void DrawFind()
        {
            GUILayout.Label("FIND A GUILD", EpStyle.Section);

            GUILayout.BeginHorizontal(EpStyle.Row);
            GUILayout.Label("Join by name", EpStyle.Label, GUILayout.Width(90), GUILayout.Height(36));
            _joinName = GUILayout.TextField(_joinName, 24, EpStyle.Field, GUILayout.Height(36));
            if (GUILayout.Button("Join", EpStyle.Primary, GUILayout.Width(80), GUILayout.Height(36)) &&
                !string.IsNullOrEmpty(_joinName.Trim()))
            {
                Submit(new GuildAction { Op = "join", Name = _joinName.Trim() });
                _joinName = "";
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("Private guilds are not listed. Join one by its exact name.", EpStyle.Small);

            List<GuildInfo> open = GuildManager.OpenGuilds();
            if (open.Count == 0)
            {
                GUILayout.Label("No open guilds yet. Create the first one!", EpStyle.Small);
                return;
            }

            foreach (GuildInfo g in open)
            {
                if (g == null) continue;
                GUILayout.BeginHorizontal(EpStyle.Row);
                GUILayout.BeginVertical();
                GUILayout.Label(g.Name, Bold);
                GUILayout.Label(
                    $"{g.MemberCount} member(s)  -  {GuildPalette.Name(g.ColorIndex)}  -  {GuildBanners.Name(g.BannerIndex)} banner",
                    EpStyle.Small);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Join", EpStyle.Primary, GUILayout.Width(90), GUILayout.Height(38)))
                    Submit(new GuildAction { Op = "join", GuildId = g.Id });
                GUILayout.EndHorizontal();
            }
        }

        private void DrawMyGuild(Player player, GuildInfo guild)
        {
            long playerId = player.GetPlayerID();
            bool leader = guild.IsLeader(playerId);

            GUILayout.BeginVertical(EpStyle.Row);
            GUILayout.BeginHorizontal();
            GUILayout.Label(guild.Name, new GUIStyle(EpStyle.Title) { fontSize = 22 });
            GUILayout.FlexibleSpace();
            GUILayout.Label(leader ? "LEADER" : "MEMBER", EpStyle.Section);
            GUILayout.EndHorizontal();
            GUILayout.Label($"Leader: {guild.LeaderDisplay}   -   {guild.MemberCount} member(s)", EpStyle.Small);
            GUILayout.Label(
                $"Colour: {GuildPalette.Name(guild.ColorIndex)}   -   Banner: {GuildBanners.Name(guild.BannerIndex)}",
                EpStyle.Small);
            GUILayout.EndVertical();

            GUILayout.Label("MEMBERS", EpStyle.Section);
            if (guild.Members != null)
                foreach (GuildMember m in guild.Members)
                {
                    if (m == null) continue;
                    GUILayout.BeginHorizontal(EpStyle.Row);
                    GUILayout.Label(m.Name, EpStyle.Value);
                    GUILayout.FlexibleSpace();
                    string tag = m.PlayerId == guild.LeaderId ? "Leader" : m.Officer ? "Officer" : "Member";
                    GUILayout.Label(tag, EpStyle.Small, GUILayout.Width(70));
                    if (leader && m.PlayerId != playerId &&
                        GUILayout.Button("Kick", EpStyle.Danger, GUILayout.Width(70), GUILayout.Height(32)))
                        Submit(new GuildAction { Op = "kick", TargetId = m.PlayerId });
                    GUILayout.EndHorizontal();
                }

            if (leader)
            {
                GUILayout.Label("GUILD SETTINGS", EpStyle.Section);
                DrawColourPicker(guild.ColorIndex, i => Submit(new GuildAction { Op = "setcolor", Color = i }));
                DrawBannerPicker(guild.BannerIndex, i => Submit(new GuildAction { Op = "setbanner", Banner = i }));

                GUILayout.BeginHorizontal(EpStyle.Row);
                GUILayout.Label("Access", EpStyle.Label, GUILayout.Width(70), GUILayout.Height(36));
                if (GUILayout.Button(guild.IsPrivate ? "Invite only" : "Open to all",
                        guild.IsPrivate ? EpStyle.ChoiceOn : EpStyle.Choice, GUILayout.Height(36)))
                    Submit(new GuildAction { Op = "setprivate", Private = !guild.IsPrivate });
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal(EpStyle.Row);
                GUILayout.Label("Invite", EpStyle.Label, GUILayout.Width(70), GUILayout.Height(36));
                _inviteName = GUILayout.TextField(_inviteName, 24, EpStyle.Field, GUILayout.Height(36));
                if (GUILayout.Button("Invite", EpStyle.Primary, GUILayout.Width(90), GUILayout.Height(36)) &&
                    !string.IsNullOrEmpty(_inviteName.Trim()))
                {
                    Submit(new GuildAction { Op = "invite", Name = _inviteName.Trim() });
                    _inviteName = "";
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(12);
            if (_confirmDisband)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Confirm disband", EpStyle.Danger, GUILayout.Height(42)))
                {
                    Submit(new GuildAction { Op = "disband" });
                    _confirmDisband = false;
                }
                if (GUILayout.Button("Cancel", EpStyle.Secondary, GUILayout.Height(42)))
                    _confirmDisband = false;
                GUILayout.EndHorizontal();
            }
            else
            {
                if (GUILayout.Button("LEAVE GUILD", EpStyle.Danger, GUILayout.Height(42)))
                    Submit(new GuildAction { Op = "leave" });

                if (leader && GUILayout.Button("DISBAND GUILD", EpStyle.Danger, GUILayout.Height(42)))
                    _confirmDisband = true;

                if (leader && guild.MemberCount > 1)
                    GUILayout.Label("Leaving passes leadership to the next member. Disband ends the guild for everyone.",
                        EpStyle.Small);
            }
        }

        // ------------------------------------------------------------------ widgets

        private static void DrawColourPicker(int selected, System.Action<int> onPick)
        {
            GUILayout.BeginHorizontal(EpStyle.Row);
            GUILayout.Label("Colour", EpStyle.Label, GUILayout.Width(70), GUILayout.Height(36));
            for (int i = 0; i < GuildPalette.Count; i++)
            {
                var style = new GUIStyle(EpStyle.Choice)
                {
                    margin = new RectOffset(0, 4, 0, 0),
                    padding = new RectOffset(0, 0, 0, 0)
                };
                style.normal.background = Swatch(GuildPalette.Color(i), i == selected);
                style.hover.background = style.normal.background;
                style.active.background = style.normal.background;
                if (GUILayout.Button("", style, GUILayout.Width(30), GUILayout.Height(30))) onPick(i);
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(GuildPalette.Name(selected), EpStyle.Small);
        }

        private static void DrawBannerPicker(int selected, System.Action<int> onPick)
        {
            GUILayout.BeginHorizontal(EpStyle.Row);
            GUILayout.Label("Banner", EpStyle.Label, GUILayout.Width(70), GUILayout.Height(36));
            for (int i = 0; i < GuildBanners.Count; i++)
                if (GUILayout.Button((i + 1).ToString(), i == selected ? EpStyle.ChoiceOn : EpStyle.Choice,
                        GUILayout.Width(40), GUILayout.Height(34)))
                    onPick(i);
            GUILayout.EndHorizontal();
            GUILayout.Label(GuildBanners.Name(selected), EpStyle.Small);
        }

        private static Texture2D Swatch(Color color, bool selected)
        {
            string key = $"{(int)(color.r * 255)},{(int)(color.g * 255)},{(int)(color.b * 255)},{selected}";
            if (Swatches.TryGetValue(key, out Texture2D cached)) return cached;

            const int size = 16;
            var texture = new Texture2D(size, size)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color border = selected ? Color.white : new Color(0.25f, 0.25f, 0.25f, 1f);
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    bool edge = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
                    texture.SetPixel(x, y, edge ? border : color);
                }
            texture.Apply();
            Swatches[key] = texture;
            return texture;
        }

        private static GUIStyle Bold =>
            _bold ?? (_bold = new GUIStyle(EpStyle.Value) { fontStyle = FontStyle.Bold });

        private static void Submit(GuildAction action) => GuildNetwork.Submit(action);
    }
}
