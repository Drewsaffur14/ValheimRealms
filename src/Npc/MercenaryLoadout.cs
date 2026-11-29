using System.Collections.Generic;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// Rolls a random mercenary kit so every hire looks different: a weapon, maybe a shield,
    /// and a mix-and-match set of armor pieces from early-game tiers. Every slot rolls on its
    /// own, so you get leather boots with a bronze chest, a troll hood with a rag shirt, etc.
    /// Item names that don't exist in this game version are skipped.
    /// </summary>
    internal static class MercenaryLoadout
    {
        private struct Pick
        {
            public string Prefab;
            public int Weight;       // higher = more common
            public bool TwoHanded;   // no shield with these
            public Pick(string prefab, int weight, bool twoHanded = false)
            { Prefab = prefab; Weight = weight; TwoHanded = twoHanded; }
        }

        private static readonly Pick[] Weapons =
        {
            new Pick("AxeBronze", 6), new Pick("SwordBronze", 5), new Pick("MaceBronze", 4),
            new Pick("SpearBronze", 4), new Pick("KnifeCopper", 2), new Pick("AxeFlint", 2),
            new Pick("Club", 1), new Pick("AtgeirBronze", 3, twoHanded: true),
            new Pick("Battleaxe", 1, twoHanded: true)
        };

        private static readonly Pick[] Shields =
        {
            new Pick("ShieldWood", 4), new Pick("ShieldBronzeBuckler", 3), new Pick("ShieldWoodTower", 2)
        };

        private static readonly Pick[] Helmets =
        {
            new Pick("", 3), new Pick("HelmetLeather", 4), new Pick("HelmetTrollLeather", 3),
            new Pick("HelmetBronze", 3)
        };

        private static readonly Pick[] Chests =
        {
            new Pick("ArmorRagsChest", 2), new Pick("ArmorLeatherChest", 4),
            new Pick("ArmorTrollLeatherChest", 3), new Pick("ArmorBronzeChest", 3)
        };

        private static readonly Pick[] Legs =
        {
            new Pick("ArmorRagsLegs", 2), new Pick("ArmorLeatherLegs", 4),
            new Pick("ArmorTrollLeatherLegs", 3), new Pick("ArmorBronzeLegs", 3)
        };

        private static readonly Pick[] Capes =
        {
            new Pick("", 5), new Pick("CapeDeerHide", 3), new Pick("CapeTrollHide", 2)
        };

        /// <summary>Returns a gear string in the SquadMember format: "Prefab:quality,...".</summary>
        public static string Roll()
        {
            var gear = new List<string>();

            Pick weapon = Choose(Weapons, true);
            Add(gear, weapon, RollQuality());
            if (!weapon.TwoHanded && Random.value < 0.7f) Add(gear, Choose(Shields, true), RollQuality());

            Add(gear, Choose(Helmets, false), RollQuality());
            Add(gear, Choose(Chests, true), RollQuality());
            Add(gear, Choose(Legs, true), RollQuality());
            Add(gear, Choose(Capes, false), 1);

            return string.Join(",", gear);
        }

        // Mostly quality 1, sometimes a veteran with upgraded gear.
        private static int RollQuality()
        {
            float r = Random.value;
            return r < 0.70f ? 1 : r < 0.92f ? 2 : 3;
        }

        private static void Add(List<string> gear, Pick pick, int quality)
        {
            if (!string.IsNullOrEmpty(pick.Prefab)) gear.Add($"{pick.Prefab}:{quality}");
        }

        /// <summary>Weighted random pick, skipping items this game version doesn't have.</summary>
        private static Pick Choose(Pick[] options, bool mustExist)
        {
            var valid = new List<Pick>();
            int total = 0;
            foreach (Pick p in options)
            {
                bool exists = string.IsNullOrEmpty(p.Prefab) ||
                              (ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab(p.Prefab) != null);
                if (!exists) continue;
                valid.Add(p);
                total += p.Weight;
            }
            if (valid.Count == 0) return new Pick("", 1);

            int roll = Random.Range(0, total);
            foreach (Pick p in valid)
            {
                if (roll < p.Weight) return p;
                roll -= p.Weight;
            }
            return valid[valid.Count - 1];
        }

        private static readonly string[] MaleNames =
        {
            "Bjorn", "Ulf", "Sigurd", "Ragnar", "Gunnar", "Leif", "Ivar", "Halfdan", "Hrolf", "Orm",
            "Thorvald", "Eystein", "Snorri", "Grim", "Kolbjorn", "Arne", "Vali", "Sten", "Asmund", "Toki"
        };

        private static readonly string[] FemaleNames =
        {
            "Astrid", "Freydis", "Sigrid", "Gunnhild", "Thyra", "Ragnhild", "Solveig", "Hilda", "Ylva", "Runa",
            "Brynhild", "Eira", "Inga", "Torunn", "Dagny", "Sassa", "Alfhild", "Halla", "Svala", "Ketilrid"
        };

        private static readonly string[] Bynames =
        {
            "the Bold", "Ironside", "the Red", "Wolfsbane", "Half-Hand", "the Quiet", "Stormborn",
            "Ravensworn", "the Tall", "Oathkeeper", "Bonebreaker", "the Grey", "Shieldbiter", "the Lucky"
        };

        /// <summary>A random mercenary name; sometimes with a byname ("Ulf the Red").</summary>
        public static string RandomName(bool female)
        {
            string[] pool = female ? FemaleNames : MaleNames;
            string n = pool[Random.Range(0, pool.Length)];
            if (Random.value < 0.35f)
            {
                string full = $"{n} {Bynames[Random.Range(0, Bynames.Length)]}";
                if (full.Length <= 20) n = full;
            }
            return n;
        }
    }
}
