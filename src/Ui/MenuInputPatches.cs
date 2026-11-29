using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Logger = Jotunn.Logger;

namespace EngagedProductions.ValheimRealms.Ui
{
    /// <summary>
    /// While the squad menu is open: the player and camera ignore input, and the mouse is free.
    /// Patched by name with null checks, so a renamed method after a game update only logs a
    /// warning instead of breaking the whole mod.
    /// </summary>
    internal static class MenuInputPatches
    {
        public static void Apply(Harmony harmony)
        {
            TryPatch(harmony, AccessTools.Method(typeof(PlayerController), "TakeInput"),
                postfix: nameof(BlockInputPostfix));
            TryPatch(harmony, AccessTools.Method(typeof(GameCamera), "UpdateMouseCapture"),
                prefix: nameof(MouseCapturePrefix));
        }

        private static void TryPatch(Harmony harmony, MethodInfo target, string prefix = null, string postfix = null)
        {
            if (target == null)
            {
                Logger.LogWarning($"Menu input patch target not found ({prefix ?? postfix}); the menu still works but may not block movement.");
                return;
            }
            var pre = prefix != null ? new HarmonyMethod(typeof(MenuInputPatches), prefix) : null;
            var post = postfix != null ? new HarmonyMethod(typeof(MenuInputPatches), postfix) : null;
            harmony.Patch(target, pre, post);
        }

        private static void BlockInputPostfix(ref bool __result)
        {
            if (SquadMenu.IsOpen || GuildWindow.IsOpen) __result = false;
        }

        private static bool MouseCapturePrefix()
        {
            if (!SquadMenu.IsOpen && !GuildWindow.IsOpen) return true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return false; // skip vanilla, which would re-lock the cursor
        }
    }
}
