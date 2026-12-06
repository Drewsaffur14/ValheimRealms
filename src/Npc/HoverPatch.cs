using HarmonyLib;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// Valheim asks the Character for its hover text. For our NPCs, show SquadMember's text
    /// ("Bjorn  [E] Stay") instead of the vanilla creature text.
    /// </summary>
    [HarmonyPatch(typeof(Character), nameof(Character.GetHoverText))]
    internal static class CharacterHoverTextPatch
    {
        private static void Postfix(Character __instance, ref string __result)
        {
            SquadMember member = __instance.GetComponent<SquadMember>();
            if (member != null) { __result = member.GetHoverText(); return; }

            Warband.Recruiter recruiter = __instance.GetComponent<Warband.Recruiter>();
            if (recruiter != null) { __result = recruiter.GetHoverText(); return; }

            INpcHover other = __instance.GetComponent<INpcHover>();
            if (other != null) __result = other.GetHoverText();
        }
    }

    /// <summary>The Warband Table's hover text: hall name, status and checklist.</summary>
    [HarmonyPatch(typeof(HoverText), nameof(HoverText.GetHoverText))]
    internal static class WarbandTableHoverPatch
    {
        private static void Postfix(HoverText __instance, ref string __result)
        {
            Warband.WarbandTable table = __instance.GetComponent<Warband.WarbandTable>();
            if (table != null) { __result = table.GetHoverText(); return; }

            Towns.TownBanner banner = __instance.GetComponent<Towns.TownBanner>();
            if (banner != null) __result = banner.GetHoverText();
        }
    }
}
