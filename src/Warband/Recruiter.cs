using EngagedProductions.ValheimRealms.Npc;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Warband
{
    /// <summary>
    /// The Warband Hall's recruiter. Same body/brain as squad members, but stays behind the table
    /// and never joins a squad. Talking to them opens recruiting.
    /// </summary>
    internal class Recruiter : MonoBehaviour, Interactable
    {
        public const string KeyTable = "EPR_Table";        // ZDOID of the table
        public const string KeyName = "EPR_Name";
        public const string KeyAppearance = "EPR_Appearance";
        public const string KeySpot = "EPR_Spot";               // Vector3 where it stands

        private const string RpcSay = "EPR_Say";

        private static readonly string[] Names =
            { "Hakon", "Sigrun", "Ulfr", "Astrid", "Thorgrim", "Brynja", "Ketil", "Ragnhild" };
        private static readonly string[] Greetings =
            { "Looking for blades?", "Good fighters, fair prices.", "Who do you need?", "These warriors want glory." };
        private static readonly string[] Closed =
            { "No warrior signs on in a cold, dark hall.", "Get this hall in order first.", "Not recruiting yet." };

        private ZNetView _nview;
        private Humanoid _humanoid;
        private MonsterAI _ai;
        private float _missingTableSince = -1f;
        private float _nextCheck;
        private float _nextGreet;

        public ZNetView NView => _nview;
        public string DisplayName => IsValid ? _nview.GetZDO().GetString(KeyName, "Recruiter") : "Recruiter";
        private bool IsValid => _nview != null && _nview.IsValid();

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _humanoid = GetComponent<Humanoid>();
            _ai = GetComponent<MonsterAI>();
            if (_nview != null && _nview.GetZDO() != null)
                _nview.Register<string>(RpcSay, RPC_Say);
        }

        public void Initialize(WarbandTable table)
        {
            ZDO zdo = _nview.GetZDO();
            zdo.Set(KeyTable, table.GetComponent<ZNetView>().GetZDO().m_uid);
            zdo.Set(KeyName, Names[Random.Range(0, Names.Length)]);
            zdo.Set(KeyAppearance, NpcAppearance.Random().Serialize());
            zdo.Set(KeySpot, table.RecruiterSpot);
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

            // Step back behind the table if pushed away.
            Vector3 spot = zdo.GetVec3(KeySpot, transform.position);
            if (Vector3.Distance(transform.position, spot) > 2f)
            {
                transform.position = spot + Vector3.up * 0.1f;
                _ai.SetPatrolPoint();
            }

            // If the table was torn down, the recruiter leaves too.
            ZDOID tableId = zdo.GetZDOID(KeyTable);
            bool tableExists = !tableId.IsNone() && ZDOMan.instance.GetZDO(tableId) != null;
            if (tableExists) { _missingTableSince = -1f; return; }
            if (_missingTableSince < 0f) _missingTableSince = Time.time;
            if (Time.time - _missingTableSince > 10f) _nview.Destroy();
        }

        private WarbandTable FindTable()
        {
            ZDOID id = _nview.GetZDO().GetZDOID(KeyTable);
            GameObject go = id.IsNone() ? null : ZNetScene.instance.FindInstance(id);
            return go != null ? go.GetComponent<WarbandTable>() : null;
        }

        // ---------------------------------------------------------------- hover / interact

        public string GetHoverText()
        {
            WarbandTable table = FindTable();
            string hall = table != null ? table.HallName : "Hall";
            return Localization.instance.Localize(
                $"{DisplayName}\n<color=#aaaaaa>Recruiter of {hall}</color>\n[<color=yellow><b>$KEY_Use</b></color>] Recruit warriors");
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || Time.time < _nextGreet) return false;
            _nextGreet = Time.time + 2f;

            WarbandTable table = FindTable();
            bool open = table != null && table.IsOpen;
            string line = open ? Greetings[Random.Range(0, Greetings.Length)] : Closed[Random.Range(0, Closed.Length)];
            _nview.InvokeRPC(ZNetView.Everybody, RpcSay, line);

            if (open && user is Player p && p == Player.m_localPlayer)
                Ui.SquadMenu.OpenAtRecruiter(this);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        private void RPC_Say(long sender, string line)
        {
            if (Chat.instance != null)
                Chat.instance.SetNpcText(gameObject, Vector3.up * 2.2f, 20f, 4f, "", line, false);
        }
    }
}
