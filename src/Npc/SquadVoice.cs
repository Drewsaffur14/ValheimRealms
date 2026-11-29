using UnityEngine;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// What squad members say. Shown as text over their head (like Haldor) for every player nearby.
    /// Audio voice packs can hook into Say() later without changing any callers.
    /// </summary>
    internal static class SquadVoice
    {
        public static readonly string[] Recruited =
        {
            "Aye, I'm with you.", "My axe is yours.", "Lead the way, chief.", "Ready when you are."
        };

        public static readonly string[] Follow =
        {
            "Right behind you.", "On your heels.", "Lead on.", "Coming!"
        };

        public static readonly string[] Stay =
        {
            "I'll hold here.", "Holding this ground.", "Nothing gets past me.", "I'll wait here."
        };

        public static readonly string[] Combat =
        {
            "For Odin!", "To arms!", "Enemies ahead!", "Shields up!", "Valhalla awaits!"
        };

        public static readonly string[] Idle =
        {
            "Quiet day.", "I could use a mead.", "These woods give me a bad feeling.",
            "Smells like rain.", "Wonder what's for supper.", "Keep your eyes open."
        };

        public static string Pick(string[] lines) => lines[Random.Range(0, lines.Length)];
    }
}
