using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Warband
{
    /// <summary>
    /// Registers the Warband Table build piece (Hammer > Furniture). It reuses the vanilla table
    /// model for now; a custom war table model from Blender can replace it later.
    /// </summary>
    internal static class WarbandPieces
    {
        public const string TablePrefabName = "EPR_WarbandTable";

        public static void Register()
        {
            GameObject source = PrefabManager.Instance.GetPrefab("piece_table");
            if (source == null)
            {
                Logger.LogError("Warband Table: vanilla 'piece_table' not found.");
                return;
            }

            GameObject table = PrefabManager.Instance.CreateClonedPrefab(TablePrefabName, source);
            table.AddComponent<WarbandTable>();

            var config = new PieceConfig
            {
                Name = "Warband Table",
                Description = "Turns your hall into a Warband Hall. Needs a roof, a fire, a weapon rack or armor stand, " +
                              "and seats for warriors. A recruiter will stand behind the table.",
                PieceTable = "Hammer",
                Category = "Furniture",
                CraftingStation = "piece_workbench",
                Requirements = new[]
                {
                    new RequirementConfig("FineWood", 10, 0, true),
                    new RequirementConfig("Bronze", 2, 0, true),
                    new RequirementConfig("Resin", 10, 0, true),
                    new RequirementConfig("Coins", 50, 0, false)
                }
            };

            PieceManager.Instance.AddPiece(new CustomPiece(table, true, config));
            Logger.LogInfo($"Registered piece '{TablePrefabName}'.");
        }
    }
}
