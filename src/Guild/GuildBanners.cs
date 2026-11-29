using Jotunn.Managers;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>
    /// The eleven vanilla banner designs (piece_banner01..piece_banner11). A guild picks one,
    /// and the held banner and the guild UI use its material, tinted to the guild colour.
    /// </summary>
    internal static class GuildBanners
    {
        public const int Count = 11;

        private static readonly string[] Names =
        {
            "Black", "Blue", "Red Striped", "Red", "Green", "Blue-Red-White",
            "Blue Striped", "Yellow", "Purple", "Orange", "White"
        };

        private static Material[] _materials;

        public static string Name(int index) =>
            Names[Mathf.Clamp(index, 0, Names.Length - 1)];

        public static string PrefabName(int index) => $"piece_banner{index + 1:00}";

        /// <summary>Call once the vanilla prefabs exist: remembers each design's cloth material.</summary>
        public static void Capture()
        {
            _materials = new Material[Count];
            int found = 0;
            for (int i = 0; i < Count; i++)
            {
                GameObject prefab = PrefabManager.Instance.GetPrefab(PrefabName(i));
                if (prefab == null) continue;
                Renderer renderer = prefab.GetComponentInChildren<Renderer>(true);
                if (renderer == null) continue;
                _materials[i] = renderer.sharedMaterial;
                if (_materials[i] != null) found++;
            }
            Logger.LogInfo($"Guild banners: captured {found}/{Count} designs.");
        }

        public static Material Material(int index)
        {
            if (_materials == null || _materials.Length == 0) return null;
            return _materials[Mathf.Clamp(index, 0, _materials.Length - 1)];
        }

        /// <summary>First banner prefab that actually exists in this game version.</summary>
        public static string DefaultPrefab()
        {
            for (int i = 0; i < Count; i++)
                if (PrefabManager.Instance.GetPrefab(PrefabName(i)) != null)
                    return PrefabName(i);
            return null;
        }
    }
}
