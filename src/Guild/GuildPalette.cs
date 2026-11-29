using UnityEngine;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>The colours a guild can fly. Kept small and readable in the UI and on a banner.</summary>
    internal static class GuildPalette
    {
        public static readonly string[] Names =
        {
            "Toxic Green", "Blood Red", "Royal Blue", "Gold", "Violet", "Ice White",
            "Forest", "Bronze", "Crimson", "Teal", "Ash", "Sunset"
        };

        public static readonly Color[] Colors =
        {
            new Color32(57, 255, 20, 255),
            new Color32(200, 40, 40, 255),
            new Color32(60, 120, 255, 255),
            new Color32(240, 190, 60, 255),
            new Color32(170, 80, 230, 255),
            new Color32(235, 240, 255, 255),
            new Color32(60, 160, 80, 255),
            new Color32(180, 110, 50, 255),
            new Color32(255, 90, 90, 255),
            new Color32(40, 190, 180, 255),
            new Color32(140, 140, 150, 255),
            new Color32(255, 140, 60, 255)
        };

        public static int Count => Colors.Length;

        public static Color Color(int index) =>
            Colors[Mathf.Clamp(index, 0, Colors.Length - 1)];

        public static string Name(int index) =>
            Names[Mathf.Clamp(index, 0, Names.Length - 1)];
    }
}
