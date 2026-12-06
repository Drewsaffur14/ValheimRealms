using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Towns
{
    /// <summary>Build pieces for shops and towns (Hammer).</summary>
    internal static class RealmPieces
    {
        public const string TradingPostName = "EPR_TradingPost";
        public const string TownBannerName = "EPR_TownBanner";

        public static void Register()
        {
            RegisterTradingPost();
            RegisterTownBanner();
        }

        private static void RegisterTradingPost()
        {
            GameObject src = PrefabManager.Instance.GetPrefab("piece_chest_wood");
            if (src == null) { Logger.LogError("Trading Post: 'piece_chest_wood' not found."); return; }

            GameObject post = PrefabManager.Instance.CreateClonedPrefab(TradingPostName, src);
            Container c = post.GetComponent<Container>();
            c.m_name = "Trading Post";
            c.m_width = 6;
            c.m_height = 4;
            c.m_privacy = Container.PrivacySetting.Private;
            post.AddComponent<Shops.TradingPost>();

            PieceManager.Instance.AddPiece(new CustomPiece(post, false, new PieceConfig
            {
                Name = "Trading Post",
                Description = "Your own shop. Fill this chest with goods and set prices; a shopkeeper sells to other players, even while you're away.",
                PieceTable = "Hammer",
                Category = "Furniture",
                CraftingStation = "piece_workbench",
                Requirements = new[]
                {
                    new RequirementConfig("FineWood", 10, 0, true),
                    new RequirementConfig("Bronze", 1, 0, true),
                    new RequirementConfig("Coins", 50, 0, false)
                }
            }));
        }

        private static void RegisterTownBanner()
        {
            GameObject src = PrefabManager.Instance.GetPrefab("piece_banner01");
            if (src == null) { Logger.LogError("Town Banner: 'piece_banner01' not found."); return; }

            GameObject banner = PrefabManager.Instance.CreateClonedPrefab(TownBannerName, src);
            banner.AddComponent<TownBanner>();
            if (banner.GetComponent<HoverText>() == null) banner.AddComponent<HoverText>().m_text = "Town Banner";

            PieceManager.Instance.AddPiece(new CustomPiece(banner, false, new PieceConfig
            {
                Name = "Town Banner",
                Description = "Founds a town. Guards patrol it, villagers move in (one per bed), an innkeeper opens by a fire and a blacksmith by a forge.",
                PieceTable = "Hammer",
                Category = "Furniture",
                CraftingStation = "piece_workbench",
                Requirements = new[]
                {
                    new RequirementConfig("FineWood", 10, 0, true),
                    new RequirementConfig("LeatherScraps", 6, 0, true),
                    new RequirementConfig("Coins", 100, 0, false)
                }
            }));
        }
    }
}
