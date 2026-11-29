using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// What an NPC looks like. Serialized into one ZDO string so every client draws the same
    /// person and it survives server restarts.
    /// Format: model|hair|beard|skinR,skinG,skinB|hairR,hairG,hairB
    /// </summary>
    internal struct NpcAppearance
    {
        public int ModelIndex;      // 0 = male body, 1 = female body
        public string Hair;         // item prefab name, e.g. "Hair5"
        public string Beard;        // e.g. "Beard3" or "BeardNone"
        public Vector3 SkinColor;
        public Vector3 HairColor;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public string Serialize() =>
            string.Join("|", ModelIndex.ToString(Inv), Hair ?? "", Beard ?? "", V(SkinColor), V(HairColor));

        public static bool TryParse(string s, out NpcAppearance a)
        {
            a = default;
            if (string.IsNullOrEmpty(s)) return false;
            string[] p = s.Split('|');
            if (p.Length != 5) return false;
            if (!int.TryParse(p[0], NumberStyles.Integer, Inv, out a.ModelIndex)) return false;
            a.Hair = p[1];
            a.Beard = p[2];
            return TryV(p[3], out a.SkinColor) && TryV(p[4], out a.HairColor);
        }

        public void ApplyTo(VisEquipment vis)
        {
            if (vis == null) return;
            vis.SetModel(ModelIndex);
            vis.SetHairItem(ToHash(Hair));
            vis.SetBeardItem(ToHash(ModelIndex == 1 ? "BeardNone" : Beard));
            vis.SetSkinColor(SkinColor);
            vis.SetHairColor(HairColor);
        }

        /// <summary>Copy the look of an existing player (the "make one like me" option).</summary>
        public static NpcAppearance FromPlayer(Player player)
        {
            // These are private fields on VisEquipment. Check the names in ILSpy if a game update breaks this.
            var t = Traverse.Create(player.GetComponent<VisEquipment>());
            return new NpcAppearance
            {
                ModelIndex = t.Field("m_modelIndex").GetValue<int>(),
                Hair = AsString(t.Field("m_hairItem").GetValue()),
                Beard = AsString(t.Field("m_beardItem").GetValue()),
                SkinColor = t.Field("m_skinColor").GetValue<Vector3>(),
                HairColor = t.Field("m_hairColor").GetValue<Vector3>()
            };
        }

        /// <summary>A random Viking. Only picks hair/beard items that actually exist in ObjectDB.</summary>
        public static NpcAppearance Random() => Random(UnityEngine.Random.value < 0.5f);

        /// <param name="female">Body type: true = female model, false = male model.</param>
        public static NpcAppearance Random(bool female)
        {
            int model = female ? 1 : 0;
            float skin = RollSkinTone();
            Color hair = Color.HSVToRGB(UnityEngine.Random.Range(0.02f, 0.12f),
                                        UnityEngine.Random.Range(0.3f, 0.9f),
                                        UnityEngine.Random.Range(0.1f, 1f));
            return new NpcAppearance
            {
                ModelIndex = model,
                Hair = PickExisting("Hair", 1, 20, "HairNone"),
                Beard = model == 1 ? "BeardNone" : PickExisting("Beard", 1, 12, "BeardNone"),
                SkinColor = new Vector3(skin, skin, skin),
                HairColor = new Vector3(hair.r, hair.g, hair.b)
            };
        }

        /// <summary>
        /// Skin tone (Valheim uses 1 = lightest, lower = darker). Weighted: mostly light,
        /// sometimes medium, occasionally dark.
        /// </summary>
        private static float RollSkinTone()
        {
            float r = UnityEngine.Random.value;
            if (r < 0.82f) return UnityEngine.Random.Range(0.78f, 1f);   // light (82%)
            if (r < 0.94f) return UnityEngine.Random.Range(0.55f, 0.78f); // medium (12%)
            return UnityEngine.Random.Range(0.25f, 0.55f);                // dark (6%)
        }

        private static string PickExisting(string prefix, int min, int max, string fallback)
        {
            for (int tries = 0; tries < 10; tries++)
            {
                string name = prefix + UnityEngine.Random.Range(min, max + 1);
                if (ObjectDB.instance != null && ObjectDB.instance.GetItemPrefab(name) != null) return name;
            }
            return fallback;
        }

        // Newer Valheim builds identify hair/beard items by hash (int) instead of by name.
        // We store either a prefab name ("Hair5") or a hash written as a number.
        private static int ToHash(string item)
        {
            if (string.IsNullOrEmpty(item)) return 0;
            return int.TryParse(item, NumberStyles.Integer, Inv, out int hash) ? hash : item.GetStableHashCode();
        }

        private static string AsString(object value) =>
            value is int i ? i.ToString(Inv) : value as string ?? "";

        private static string V(Vector3 v) =>
            $"{v.x.ToString("0.###", Inv)},{v.y.ToString("0.###", Inv)},{v.z.ToString("0.###", Inv)}";

        private static bool TryV(string s, out Vector3 v)
        {
            v = Vector3.zero;
            string[] p = s.Split(',');
            if (p.Length != 3) return false;
            bool ok = float.TryParse(p[0], NumberStyles.Float, Inv, out float x)
                    & float.TryParse(p[1], NumberStyles.Float, Inv, out float y)
                    & float.TryParse(p[2], NumberStyles.Float, Inv, out float z);
            v = new Vector3(x, y, z);
            return ok;
        }
    }
}
