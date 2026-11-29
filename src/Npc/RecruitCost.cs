using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// The price of one recruit, parsed from config: "Coins:150" or "Coins:100,TrophyDeer:2".
    /// Uses item prefab names (the same names as spawn commands).
    /// </summary>
    internal static class RecruitCost
    {
        internal class Entry
        {
            public string Prefab;
            public int Amount;
            public string SharedName;   // e.g. "$item_coins", used to count/remove from inventory
            public string DisplayName;  // e.g. "Coins"
        }

        private static string _parsedFrom;
        private static List<Entry> _entries = new List<Entry>();

        public static List<Entry> Entries
        {
            get
            {
                string cfg = Plugin.RecruitCostConfig.Value ?? "";
                if (cfg != _parsedFrom && ObjectDB.instance != null) Parse(cfg);
                return _entries;
            }
        }

        private static void Parse(string cfg)
        {
            _parsedFrom = cfg;
            _entries = new List<Entry>();
            foreach (string raw in cfg.Split(','))
            {
                string[] p = raw.Trim().Split(':');
                if (p[0].Length == 0) continue;
                int amount = 1;
                if (p.Length > 1) int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out amount);
                if (amount <= 0) continue;

                GameObject prefab = ObjectDB.instance.GetItemPrefab(p[0]);
                ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null)
                {
                    Jotunn.Logger.LogWarning($"RecruitCost: unknown item '{p[0]}', ignored.");
                    continue;
                }
                string shared = drop.m_itemData.m_shared.m_name;
                _entries.Add(new Entry
                {
                    Prefab = p[0],
                    Amount = amount,
                    SharedName = shared,
                    DisplayName = Localization.instance.Localize(shared)
                });
            }
        }

        public static string Describe()
        {
            var e = Entries;
            return e.Count == 0 ? "Free" : string.Join(", ", e.Select(x => $"{x.Amount} {x.DisplayName}"));
        }

        public static bool CanAfford(Player player, out string missing)
        {
            missing = "";
            Inventory inv = player.GetInventory();
            var lacking = new List<string>();
            foreach (Entry e in Entries)
            {
                int have = inv.CountItems(e.SharedName);
                if (have < e.Amount) lacking.Add($"{e.Amount - have} {e.DisplayName}");
            }
            if (lacking.Count == 0) return true;
            missing = string.Join(", ", lacking);
            return false;
        }

        public static void Take(Player player)
        {
            Inventory inv = player.GetInventory();
            foreach (Entry e in Entries) inv.RemoveItem(e.SharedName, e.Amount);
        }
    }
}
