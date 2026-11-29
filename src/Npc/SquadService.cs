using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EngagedProductions.ValheimRealms.Npc
{
    /// <summary>
    /// Squad actions shared by the F7 menu and the console commands.
    /// Later, the barracks / recruiter NPC will call these same methods.
    /// </summary>
    internal static class SquadService
    {
        public static int MaxSquad => Plugin.MaxSquadPerPlayer.Value;

        public static List<SquadMember> OwnedBy(Player player) =>
            SquadMember.Loaded.Where(m => m != null && m.OwnerId == player.GetPlayerID()).ToList();

        /// <summary>
        /// Recruit flow: check locally -> server counts your squad in the whole world ->
        /// pay the cost -> spawn. <paramref name="done"/> receives the message to show.
        /// </summary>
        public static void RequestRecruit(Player player, string npcName, bool copyLook, Action<string> done,
            bool? female = null)
        {
            if (player == null) { done("You need to be in a world."); return; }

            if (OwnedBy(player).Count >= MaxSquad) { done(FullMessage(MaxSquad)); return; }

            if (!RecruitCost.CanAfford(player, out string missing))
            {
                done($"Recruiting costs {RecruitCost.Describe()}. You still need {missing}.");
                return;
            }

            npcName = string.IsNullOrWhiteSpace(npcName) ? "Recruit" : npcName.Trim();
            if (npcName.Length > 20) npcName = npcName.Substring(0, 20);

            long playerId = player.GetPlayerID();
            SquadNetwork.AskServer(playerId, (allowed, owned) =>
            {
                Player p = Player.m_localPlayer;
                if (p == null || p.GetPlayerID() != playerId) return;

                if (owned < 0) { done("The server didn't answer. Try again."); return; }
                if (!allowed) { done(FullMessage(owned)); return; }

                // Check again: the inventory may have changed while we waited.
                if (!RecruitCost.CanAfford(p, out string stillMissing))
                {
                    done($"Recruiting costs {RecruitCost.Describe()}. You still need {stillMissing}.");
                    return;
                }

                string error = Spawn(p, npcName, copyLook, female);
                if (error != null) { done(error); return; }

                RecruitCost.Take(p);
                done(RecruitCost.Entries.Count == 0
                    ? $"{npcName} has joined your squad."
                    : $"{npcName} has joined your squad. Paid {RecruitCost.Describe()}.");
            });
        }

        private static string FullMessage(int owned) =>
            $"Your squad is full ({Mathf.Min(owned, MaxSquad)}/{MaxSquad}). Dismiss someone first. " +
            "Squad members you left elsewhere in the world count too.";

        /// <summary>Spawns the NPC next to the player. Returns an error message, or null on success.</summary>
        private static string Spawn(Player player, string npcName, bool copyLook, bool? female)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(NpcPrefabFactory.SquadPrefabName);
            if (prefab == null) return "NPC prefab is not registered. Check the BepInEx log.";

            NpcAppearance look = copyLook ? NpcAppearance.FromPlayer(player)
                : female.HasValue ? NpcAppearance.Random(female.Value) : NpcAppearance.Random();

            // Mercenaries always roll their own random kit, so no two look alike.
            string gear = MercenaryLoadout.Roll();
            if (string.IsNullOrEmpty(gear)) gear = Plugin.StarterGear.Value;

            Vector3 pos = player.transform.position + player.transform.forward * 2f + Vector3.up * 0.5f;
            Quaternion rot = Quaternion.LookRotation(-player.transform.forward);

            GameObject go = Object.Instantiate(prefab, pos, rot);
            go.GetComponent<SquadMember>().Initialize(player, npcName, look, gear);
            return null;
        }

        public static string Dismiss(SquadMember member)
        {
            if (member == null || member.NView == null || !member.NView.IsValid()) return "";
            string n = member.DisplayName;
            // Only the ZDO owner may destroy a networked object.
            member.NView.ClaimOwnership();
            member.NView.Destroy();
            return $"{n} has left your squad. (Recruiting costs are not refunded.)";
        }

        /// <summary>
        /// Sells a squad member back to a recruiter: the warrior leaves your warband and you are
        /// paid a discounted part of the recruit price (see SellRefundPercent).
        /// Returns the message to show.
        /// </summary>
        public static string SellBack(SquadMember member, Player player)
        {
            if (member == null || player == null) return "";
            if (member.NView == null || !member.NView.IsValid()) return "";
            if (member.OwnerId != player.GetPlayerID())
                return $"{member.DisplayName} is not yours to sell.";

            string name = member.DisplayName;

            // Take the warrior first, then pay: never pay for someone who is still standing there.
            string removed = Dismiss(member);
            if (string.IsNullOrEmpty(removed)) return "";

            string paid = RecruitCost.Refund(player);
            return string.IsNullOrEmpty(paid)
                ? $"{name} has left your warband."
                : $"{name} has left your warband. The recruiter pays you {paid}.";
        }
    }
}
