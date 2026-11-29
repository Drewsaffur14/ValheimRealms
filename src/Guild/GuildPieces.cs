using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>
    /// Registers the Guild Door build piece. It reuses a vanilla door model and adds GuildDoor,
    /// which binds it to the builder's guild on placement.
    /// </summary>
    internal static class GuildPieces
    {
        public const string DoorPrefabName = "EPR_GuildDoor";

        private static readonly string[] DoorSources =
        {
            "piece_wooddoor", "piece_dvergr_door", "piece_ashwood_door",
            "piece_woodgate", "piece_irongate"
        };

        public static void Register()
        {
            GameObject source = null;
            string sourceName = null;
            foreach (string candidate in DoorSources)
            {
                source = PrefabManager.Instance.GetPrefab(candidate);
                if (source != null) { sourceName = candidate; break; }
            }
            if (source == null)
            {
                Logger.LogWarning("Guild Door: no vanilla door prefab found; guild doors are disabled.");
                return;
            }

            GameObject door = PrefabManager.Instance.CreateClonedPrefab(DoorPrefabName, source);
            door.AddComponent<GuildDoor>();

            var config = new PieceConfig
            {
                Name = "Guild Door",
                Description = "Only members of the guild that built it can open it. Build it while in your guild to lock it to that guild.",
                PieceTable = "Hammer",
                Category = "Building",
                CraftingStation = "piece_workbench",
                Requirements = new[]
                {
                    new RequirementConfig("Wood", 10, 0, true),
                    new RequirementConfig("Bronze", 2, 0, true)
                }
            };

            PieceManager.Instance.AddPiece(new CustomPiece(door, true, config));
            Logger.LogInfo($"Registered piece '{DoorPrefabName}' (from {sourceName}).");
        }
    }
}
