using EngagedProductions.ValheimRealms.Guild;
using Jotunn.Entities;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Commands
{
    /// <summary>
    /// ep_banner - puts a Guild Banner in your inventory. Useful for testing and as a guaranteed
    /// way to get the item if the crafting recipe is not visible yet.
    /// </summary>
    internal class BannerCommand : ConsoleCommand
    {
        public override string Name => "ep_banner";
        public override string Help =>
            "ep_banner - gives you a Guild Banner in your guild's colours";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null) { Print("You need to be in a world."); return; }

            if (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab(GuildBanner.ItemPrefabName) == null)
            {
                Print($"The guild banner item ('{GuildBanner.ItemPrefabName}') is not loaded.");
                return;
            }

            Inventory inventory = player.GetInventory();
            if (inventory == null) { Print("Your inventory is not available."); return; }

            ItemDrop.ItemData added = inventory.AddItem(
                GuildBanner.ItemPrefabName, 1, 1, 0, player.GetPlayerID(), player.GetPlayerName(), true, false);
            if (added == null) { Print("Your inventory is full."); return; }

            Print("Guild Banner added to your inventory. Equip it to carry your guild's mark.");
        }

        private static void Print(string msg) => Console.instance?.Print(msg);
    }
}
