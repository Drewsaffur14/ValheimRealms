using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn;
using Jotunn.Managers;
using Jotunn.Utils;
using EngagedProductions.ValheimRealms.Commands;
using EngagedProductions.ValheimRealms.Guild;
using EngagedProductions.ValheimRealms.Npc;
using EngagedProductions.ValheimRealms.Ui;
using UnityEngine;

namespace EngagedProductions.ValheimRealms
{
    /// <summary>
    /// Entry point. BepInEx finds this class, creates it, and calls Awake() when the game starts.
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(Main.ModGuid)] // Jotunn must load first
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Patch)] // exact version on everyone
    internal class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.engagedproductions.valheimrealms";
        public const string PluginName = "ValheimRealms";
        public const string PluginVersion = "0.7.0";

        internal static Plugin Instance { get; private set; }

        // Server-synced config (admin-only values are pushed from the server to every client by Jotunn)
        internal static ConfigEntry<int> MaxSquadPerPlayer;
        internal static ConfigEntry<string> StarterGear;
        internal static ConfigEntry<float> SquadHealth;
        internal static ConfigEntry<KeyboardShortcut> MenuKey;
        internal static ConfigEntry<string> RecruitCostConfig;
        internal static ConfigEntry<int> SellRefundPercent;
        internal static ConfigEntry<KeyboardShortcut> GuildMenuKey;
        internal static ConfigEntry<bool> RequireModOnClients;
        internal static ConfigEntry<float> TownRadius;
        internal static ConfigEntry<int> TownGuards;
        internal static ConfigEntry<float> TownRespawnMinutes;
        internal static ConfigEntry<string> InnMenu;
        internal static ConfigEntry<int> RepairCost;

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            BindConfig();

            // Build our NPC prefab once the vanilla prefabs (Player, Dverger, Wolf...) exist.
            PrefabManager.OnVanillaPrefabsAvailable += NpcPrefabFactory.CreatePrefabs;

            // Console commands (open the console with F5).
            CommandManager.Instance.AddConsoleCommand(new RecruitCommand());
            CommandManager.Instance.AddConsoleCommand(new SquadListCommand());
            CommandManager.Instance.AddConsoleCommand(new DismissCommand());
            CommandManager.Instance.AddConsoleCommand(new SellCommand());
            CommandManager.Instance.AddConsoleCommand(new GuildCommand());
            CommandManager.Instance.AddConsoleCommand(new BannerCommand());

            // Harmony patches: attribute-based ones, plus the menu's input blockers.
            _harmony = new Harmony(PluginGuid);
            _harmony.PatchAll();
            MenuInputPatches.Apply(_harmony);

            // The squad menu (F7 by default).
            gameObject.AddComponent<SquadMenu>();

            // Player shops (Trading Post) and town windows (inn, smithy, banner).
            gameObject.AddComponent<ShopMenu>();
            gameObject.AddComponent<TownMenu>();

            // Server-checked recruiting (runs on clients and the dedicated server).
            gameObject.AddComponent<SquadNetwork>();

            // Kicks players who join without Valheim Realms (including unmodded players).
            gameObject.AddComponent<ModGuard>();

            // Guilds: server-authoritative list plus the guild window (G by default).
            gameObject.AddComponent<GuildNetwork>();
            gameObject.AddComponent<GuildWindow>();

            Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
        }

        private void BindConfig()
        {
            var adminOnly = new ConfigurationManagerAttributes { IsAdminOnly = true };

            MaxSquadPerPlayer = Config.Bind("Squads", "MaxSquadPerPlayer", 5,
                new ConfigDescription("How many squad members one player can own in the whole world (checked by the server).",
                    new AcceptableValueRange<int>(0, 20), adminOnly));

            StarterGear = Config.Bind("Squads", "StarterGear",
                "AxeBronze,ShieldBronzeBuckler,HelmetBronze,ArmorBronzeChest,ArmorBronzeLegs",
                new ConfigDescription("Fallback gear if a random mercenary kit cannot be rolled. Comma-separated item prefab names.",
                    null, adminOnly));

            SquadHealth = Config.Bind("Squads", "SquadHealth", 200f,
                new ConfigDescription("Base health for squad members.",
                    new AcceptableValueRange<float>(10f, 5000f), adminOnly));

            RecruitCostConfig = Config.Bind("Squads", "RecruitCost", "Coins:150",
                new ConfigDescription("Price of one recruit. Item prefab names with amounts, e.g. Coins:150 or Coins:100,TrophyDeer:2. Empty = free.",
                    null, adminOnly));

            SellRefundPercent = Config.Bind("Squads", "SellRefundPercent", 50,
                new ConfigDescription("Percentage of the recruit price you get back when selling a warrior to a recruiter. 0 = no refund.",
                    new AcceptableValueRange<int>(0, 100), adminOnly));

            RequireModOnClients = Config.Bind("Server", "RequireModOnClients", true,
                new ConfigDescription("Kick players who join without Valheim Realms installed (including unmodded players).",
                    null, adminOnly));

            TownRadius = Config.Bind("Towns", "TownRadius", 40f,
                new ConfigDescription("How far a town reaches from its banner (m).", new AcceptableValueRange<float>(15f, 100f), adminOnly));
            TownGuards = Config.Bind("Towns", "Guards", 2,
                new ConfigDescription("Guards per town.", new AcceptableValueRange<int>(0, 2), adminOnly));
            TownRespawnMinutes = Config.Bind("Towns", "RespawnMinutes", 10f,
                new ConfigDescription("Minutes before a fallen townsperson is replaced.", new AcceptableValueRange<float>(0.5f, 120f), adminOnly));
            InnMenu = Config.Bind("Towns", "InnMenu",
                "MeadTasty:40,MeadHealthMinor:30,MeadStaminaMinor:30,CookedMeat:10,BoarJerky:12,QueensJam:15,FishCooked:12,Bread:25",
                new ConfigDescription("What innkeepers sell: ItemPrefab:price in Coins, comma separated.", null, adminOnly));
            RepairCost = Config.Bind("Towns", "RepairCost", 10,
                new ConfigDescription("Coins a blacksmith charges to fully repair a level 1 item (scaled by wear and level).",
                    new AcceptableValueRange<int>(0, 500), adminOnly));

            MenuKey = Config.Bind("Menu", "SquadMenuKey", new KeyboardShortcut(KeyCode.F7),
                "Key that opens and closes the squad menu.");

            GuildMenuKey = Config.Bind("Guilds", "GuildMenuKey", new KeyboardShortcut(KeyCode.G),
                "Key that opens and closes the guild menu.");
        }
    }
}
