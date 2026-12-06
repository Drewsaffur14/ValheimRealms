using System.Globalization;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>Any NPC component that supplies its own hover text (wired in by CharacterHoverTextPatch).</summary>
    internal interface INpcHover
    {
        string GetHoverText();
    }

    /// <summary>Gives an NPC a list of items ("Prefab" or "Prefab:quality", comma separated) and equips them.</summary>
    internal static class NpcGear
    {
        public static void Equip(Humanoid humanoid, string gear)
        {
            Inventory inv = humanoid != null ? humanoid.GetInventory() : null;
            if (inv == null || inv.NrOfItems() > 0 || string.IsNullOrEmpty(gear)) return;

            foreach (string raw in gear.Split(','))
            {
                string entry = raw.Trim();
                if (entry.Length == 0) continue;
                string prefabName = entry;
                int quality = 1;
                int colon = entry.IndexOf(':');
                if (colon > 0)
                {
                    prefabName = entry.Substring(0, colon);
                    int.TryParse(entry.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out quality);
                    if (quality < 1) quality = 1;
                }

                ItemDrop.ItemData item = Items.Create(prefabName, 1, quality);
                if (item == null) { Logger.LogWarning($"NPC gear '{prefabName}' not found, skipping."); continue; }
                if (inv.AddItem(item)) humanoid.EquipItem(item, false);
            }
        }
    }

    /// <summary>Item helpers shared by shops, towns and squads.</summary>
    internal static class Items
    {
        public static ItemDrop.ItemData Create(string prefabName, int stack, int quality = 1)
        {
            GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null) return null;
            ItemDrop.ItemData item = drop.m_itemData.Clone();
            item.m_dropPrefab = prefab;
            item.m_stack = stack;
            item.m_quality = Mathf.Max(1, quality);
            item.m_durability = item.GetMaxDurability();
            return item;
        }

        /// <summary>Puts items in the player's inventory, in max-size stacks; anything that doesn't fit drops at their feet.</summary>
        public static void Give(Player p, string prefabName, int amount, int quality = 1)
        {
            GameObject prefab = ObjectDB.instance.GetItemPrefab(prefabName);
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null || amount <= 0) return;
            int max = Mathf.Max(1, drop.m_itemData.m_shared.m_maxStackSize);
            while (amount > 0)
            {
                int n = Mathf.Min(max, amount);
                amount -= n;
                ItemDrop.ItemData item = Create(prefabName, n, quality);
                if (!p.GetInventory().AddItem(item))
                    ItemDrop.DropItem(item, n, p.transform.position + p.transform.forward * 0.8f + Vector3.up, Quaternion.identity);
            }
        }

        public static string DisplayName(string prefabName)
        {
            GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            return drop != null ? Localization.instance.Localize(drop.m_itemData.m_shared.m_name) : prefabName;
        }

        public static Sprite Icon(string prefabName)
        {
            GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            return drop != null ? drop.m_itemData.GetIcon() : null;
        }

        public static string PrefabOf(ItemDrop.ItemData item) =>
            item?.m_dropPrefab != null ? item.m_dropPrefab.name : null;
    }

    internal static class Coins
    {
        private static string _shared;

        public static string SharedName
        {
            get
            {
                if (_shared != null) return _shared;
                GameObject coin = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("Coins") : null;
                _shared = coin != null ? coin.GetComponent<ItemDrop>().m_itemData.m_shared.m_name : "$item_coins";
                return _shared;
            }
        }

        public static int Count(Player p) => p.GetInventory().CountItems(SharedName);

        public static bool Take(Player p, int amount)
        {
            if (amount <= 0) return true;
            if (Count(p) < amount) return false;
            p.GetInventory().RemoveItem(SharedName, amount);
            return true;
        }

        public static void Give(Player p, int amount) => Items.Give(p, "Coins", amount);
    }

    /// <summary>Spawns, names and dresses NPCs built from the shared humanoid prefab.</summary>
    internal static class NpcSpawn
    {
        private static readonly string[] MaleNames =
            { "Bjorn", "Eirik", "Gunnar", "Halfdan", "Ivar", "Leif", "Orm", "Sven", "Torvald", "Ulf", "Arne", "Knut", "Rolf", "Asbjorn" };
        private static readonly string[] FemaleNames =
            { "Astrid", "Freydis", "Gudrun", "Helga", "Ingrid", "Sigrid", "Thora", "Yrsa", "Ragna", "Solveig", "Liv", "Dagny" };

        public static string RandomName(bool female) =>
            female ? FemaleNames[Random.Range(0, FemaleNames.Length)] : MaleNames[Random.Range(0, MaleNames.Length)];

        /// <summary>A point on the ground near <paramref name="center"/> (raycast down onto terrain or floors).</summary>
        public static Vector3 GroundPoint(Vector3 center, float radius)
        {
            int mask = LayerMask.GetMask("Default", "static_solid", "terrain", "piece", "Default_small");
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 top = center + new Vector3(r.x, 6f, r.y);
                if (Physics.Raycast(top, Vector3.down, out RaycastHit hit, 20f, mask))
                    return hit.point + Vector3.up * 0.2f;
            }
            return center + Vector3.up * 0.5f;
        }
    }
}
