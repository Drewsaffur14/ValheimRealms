using System;
using System.Reflection;
using EngagedProductions.ValheimRealms.Guild;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Logger = Jotunn.Logger;
using Object = UnityEngine.Object;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// Builds the shared NPC prefab: Valheim's player body + creature AI + taming commands.
    ///
    ///   Body     = clone of the "Player" prefab (model, hair/beard, VisEquipment, animations)
    ///   Brain    = MonsterAI, settings copied from the Dverger (a humanoid that already fights well)
    ///   Commands = SquadMember (owner-only follow / stay on interact)
    ///   Identity = SquadMember (owner, name, appearance, gear - all saved in the ZDO)
    ///
    /// Shopkeepers and townsfolk will reuse this exact body later, with a different "brain".
    /// </summary>
    internal static class NpcPrefabFactory
    {
        public const string SquadPrefabName = "EPR_SquadMember";

        public const string RecruiterPrefabName = "EPR_Recruiter";
        public const string ShopkeeperPrefabName = "EPR_Shopkeeper";
        public const string TownsfolkPrefabName = "EPR_Townsfolk";

        public static void CreatePrefabs()
        {
            try
            {
                // Squad member: body + brain + squad identity + boat riding
                GameObject squad = BuildHumanoid(SquadPrefabName, "Squad Member", Plugin.SquadHealth.Value);
                if (squad != null)
                {
                    squad.AddComponent<SquadBoarding>(); // before SquadMember so its Awake can find it
                    squad.AddComponent<SquadMember>();
                    PrefabManager.Instance.AddPrefab(new CustomPrefab(squad, true));
                    Logger.LogInfo($"Registered NPC prefab '{SquadPrefabName}'.");
                }

                // Recruiter: same body + brain, but a hall identity instead of a squad one
                GameObject recruiter = BuildHumanoid(RecruiterPrefabName, "Recruiter", 1000f);
                if (recruiter != null)
                {
                    recruiter.AddComponent<Warband.Recruiter>();
                    PrefabManager.Instance.AddPrefab(new CustomPrefab(recruiter, true));
                    Logger.LogInfo($"Registered NPC prefab '{RecruiterPrefabName}'.");
                }

                // Shopkeeper (Trading Post) and townsfolk (Town Banner)
                GameObject keeper = BuildHumanoid(ShopkeeperPrefabName, "Shopkeeper", 1000f);
                if (keeper != null)
                {
                    keeper.AddComponent<Shops.ShopKeeper>();
                    PrefabManager.Instance.AddPrefab(new CustomPrefab(keeper, true));
                }
                GameObject folk = BuildHumanoid(TownsfolkPrefabName, "Villager", 200f);
                if (folk != null)
                {
                    folk.AddComponent<Towns.TownNpc>();
                    PrefabManager.Instance.AddPrefab(new CustomPrefab(folk, true));
                }

                // Build pieces
                Warband.WarbandPieces.Register();
                Towns.RealmPieces.Register();

                // Guild door piece and the held guild banner
                GuildContent.Register();
            }
            catch (Exception e)
            {
                Logger.LogError($"Failed to build NPC prefabs: {e}");
            }
            finally
            {
                // Only build once.
                PrefabManager.OnVanillaPrefabsAvailable -= CreatePrefabs;
            }
        }

        /// <summary>
        /// The shared NPC: Valheim's player body with creature AI. Every NPC role (squad member,
        /// recruiter, later townsfolk) starts from this and adds its own identity component.
        /// </summary>
        private static GameObject BuildHumanoid(string prefabName, string displayName, float health)
        {
            GameObject player = PrefabManager.Instance.GetPrefab("Player");
            GameObject aiSource = PrefabManager.Instance.GetPrefab("Dverger")
                                  ?? PrefabManager.Instance.GetPrefab("Skeleton");
            if (player == null || aiSource == null)
            {
                Logger.LogError("Could not find vanilla source prefabs (Player / Dverger). NPCs disabled.");
                return null;
            }

            GameObject npc = PrefabManager.Instance.CreateClonedPrefab(prefabName, player);

            // 1) Swap Player -> Humanoid, keeping all the body references (eye, visuals, effects...).
            Player playerComp = npc.GetComponent<Player>();
            Humanoid humanoid = npc.AddComponent<Humanoid>();
            CopyFieldsUpTo(typeof(Humanoid), playerComp, humanoid);

            // Remove player-only components. Controller first, it depends on Player.
            DestroyIfPresent<PlayerController>(npc);
            DestroyIfPresent<Talker>(npc);
            Object.DestroyImmediate(playerComp);
            DestroyIfPresent<Skills>(npc);

            // Creatures live on the "character" layer, not the "player" layer, so AI targeting works.
            npc.layer = aiSource.layer;

            // 2) Identity / stats
            humanoid.m_name = displayName;
            humanoid.m_faction = Character.Faction.Players;
            humanoid.m_health = health;
            humanoid.m_defaultItems = Array.Empty<GameObject>();
            humanoid.m_randomWeapon = Array.Empty<GameObject>();
            humanoid.m_randomArmor = Array.Empty<GameObject>();
            humanoid.m_randomShield = Array.Empty<GameObject>();
            humanoid.m_randomSets = Array.Empty<Humanoid.ItemSet>();

            // 3) Brain
            MonsterAI ai = npc.AddComponent<MonsterAI>();
            CopyFieldsUpTo(typeof(MonsterAI), aiSource.GetComponent<MonsterAI>(), ai);
            ai.m_enableHuntPlayer = false;
            ai.m_attackPlayerObjects = false;
            ai.m_consumeItems = new System.Collections.Generic.List<ItemDrop>();

            // Strip the Dverger's voice (idle chatter, alert barks).
            ClearEffectLists(ai);

            // 4) Persistence: players are NOT saved into the world, but our NPCs must be.
            npc.GetComponent<ZNetView>().m_persistent = true;

            return npc;
        }

        /// <summary>
        /// Copies every instance field from src to dst, walking from <paramref name="topType"/>
        /// down the inheritance chain until MonoBehaviour (e.g. MonsterAI -> BaseAI).
        /// </summary>
        private static void CopyFieldsUpTo(Type topType, Component src, Component dst)
        {
            if (src == null || dst == null) return;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                                       BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            for (Type t = topType; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                if (!t.IsInstanceOfType(src)) continue;
                foreach (FieldInfo f in t.GetFields(flags))
                {
                    if (f.IsLiteral || f.IsInitOnly) continue;
                    f.SetValue(dst, f.GetValue(src));
                }
            }
        }

        /// <summary>Replaces every EffectList field on the AI (and its base classes) with an empty one.</summary>
        private static void ClearEffectLists(Component c)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public |
                                       BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type t = c.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (FieldInfo f in t.GetFields(flags))
                    if (f.FieldType == typeof(EffectList) && !f.IsInitOnly)
                        f.SetValue(c, new EffectList());
        }

        private static void DestroyIfPresent<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            if (c != null) Object.DestroyImmediate(c);
        }
    }
}
