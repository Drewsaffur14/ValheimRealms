using System.Linq;
using EngagedProductions.ValheimRealms.Npc;
using Jotunn.Entities;
using UnityEngine;

namespace EngagedProductions.ValheimRealms.Commands
{
    /// <summary>
    /// ep_recruit [name] [copy|random]
    /// Console version of the F7 menu, kept for testing.
    /// </summary>
    internal class RecruitCommand : ConsoleCommand
    {
        public override string Name => "ep_recruit";
        public override string Help => "ep_recruit [name] [copy|random] - recruit a squad member next to you (copy = your look, not your gear)";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null) { Print("You need to be in a world."); return; }

            string npcName = args.Length > 0 ? args[0] : "Recruit";
            bool copy = args.Length > 1 && args[1].ToLowerInvariant() == "copy";
            SquadService.RequestRecruit(player, npcName, copy, Print);
        }

        private static void Print(string msg) => Console.instance?.Print(msg);
    }

    /// <summary>ep_squad - list your squad members that are currently loaded.</summary>
    internal class SquadListCommand : ConsoleCommand
    {
        public override string Name => "ep_squad";
        public override string Help => "ep_squad - list your loaded squad members";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            var mine = SquadMember.Loaded.Where(m => m != null && m.OwnerId == player.GetPlayerID()).ToList();
            Console.instance.Print($"Squad ({mine.Count}/{Plugin.MaxSquadPerPlayer.Value}):");
            foreach (SquadMember m in mine)
            {
                float d = Vector3.Distance(player.transform.position, m.transform.position);
                Console.instance.Print($"  {m.DisplayName} - {d:0}m away");
            }
        }
    }

    /// <summary>ep_dismiss name - remove one of your squad members.</summary>
    internal class DismissCommand : ConsoleCommand
    {
        public override string Name => "ep_dismiss";
        public override string Help => "ep_dismiss <name> - dismiss a squad member near you";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null || args.Length == 0) { Console.instance.Print(Help); return; }

            SquadMember target = SquadMember.Loaded.FirstOrDefault(m =>
                m != null && m.OwnerId == player.GetPlayerID() &&
                string.Equals(m.DisplayName, args[0], System.StringComparison.OrdinalIgnoreCase));

            if (target == null) { Console.instance.Print($"No squad member named '{args[0]}' nearby."); return; }

            Console.instance.Print(SquadService.Dismiss(target));
        }
    }

    /// <summary>ep_sell name - sell a squad member back for a discounted refund.</summary>
    internal class SellCommand : ConsoleCommand
    {
        public override string Name => "ep_sell";
        public override string Help => "ep_sell <name> - sell a squad member near you for a discounted refund (normally done at a recruiter)";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null || args.Length == 0) { Console.instance.Print(Help); return; }

            SquadMember target = SquadMember.Loaded.FirstOrDefault(m =>
                m != null && m.OwnerId == player.GetPlayerID() &&
                string.Equals(m.DisplayName, args[0], System.StringComparison.OrdinalIgnoreCase));

            if (target == null) { Console.instance.Print($"No squad member named '{args[0]}' nearby."); return; }

            Console.instance.Print(SquadService.SellBack(target, player));
        }
    }
}
