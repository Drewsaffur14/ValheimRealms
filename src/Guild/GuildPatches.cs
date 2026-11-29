using HarmonyLib;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>
    /// Stops non-members opening a guild door. Only doors carrying GuildDoor are affected, so
    /// every vanilla door still behaves exactly as before.
    /// </summary>
    [HarmonyPatch(typeof(Door), nameof(Door.Interact))]
    internal static class GuildDoorInteractPatch
    {
        private static bool Prefix(Door __instance, Humanoid character, ref bool __result)
        {
            GuildDoor door = __instance.GetComponent<GuildDoor>();
            if (door == null) return true;

            Player player = character as Player;
            if (player == null) return true; // NPCs and other humanoids are unaffected

            if (door.CanOpen(player)) return true;

            door.NotifyLocked(player);
            __result = false;
            return false;
        }
    }

    /// <summary>Shows which guild a door is locked to in the hover text.</summary>
    [HarmonyPatch(typeof(Door), nameof(Door.GetHoverText))]
    internal static class GuildDoorHoverPatch
    {
        private static void Postfix(Door __instance, ref string __result)
        {
            GuildDoor door = __instance.GetComponent<GuildDoor>();
            if (door != null) __result = door.BuildHoverText(__result);
        }
    }
}
