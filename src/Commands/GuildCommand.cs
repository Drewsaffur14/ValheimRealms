using System.Linq;
using EngagedProductions.ValheimRealms.Guild;
using Jotunn.Entities;
using UnityEngine;
using GuildInfo = EngagedProductions.ValheimRealms.Guild.Guild;

namespace EngagedProductions.ValheimRealms.Commands
{
    /// <summary>
    /// ep_guild [create &lt;name&gt;|join &lt;name&gt;|leave|info]
    /// Console version of the guild window, kept for testing.
    /// </summary>
    internal class GuildCommand : ConsoleCommand
    {
        public override string Name => "ep_guild";
        public override string Help =>
            "ep_guild [create <name>|join <name>|leave|info] - guild commands (see also ep_banner)";

        public override void Run(string[] args)
        {
            Player player = Player.m_localPlayer;
            if (player == null) { Print("You need to be in a world."); return; }

            if (args.Length == 0 || args[0].ToLowerInvariant() == "info")
            {
                GuildInfo mine = GuildManager.MyGuild();
                if (mine == null) { Print("You are not in a guild."); return; }
                Print($"{mine.Name} - {mine.MemberCount} member(s) - leader {mine.LeaderDisplay} - " +
                      $"{GuildPalette.Name(mine.ColorIndex)} / {GuildBanners.Name(mine.BannerIndex)} banner");
                return;
            }

            switch (args[0].ToLowerInvariant())
            {
                case "create":
                    if (args.Length < 2) { Print("ep_guild create <name>"); return; }
                    GuildNetwork.Submit(new GuildAction { Op = "create", Name = string.Join(" ", args.Skip(1)) });
                    break;
                case "join":
                    if (args.Length < 2) { Print("ep_guild join <name>"); return; }
                    GuildNetwork.Submit(new GuildAction { Op = "join", Name = string.Join(" ", args.Skip(1)) });
                    break;
                case "leave":
                    GuildNetwork.Submit(new GuildAction { Op = "leave" });
                    break;
                default:
                    Print(Help);
                    break;
            }
        }

        private static void Print(string msg) => Console.instance?.Print(msg);
    }
}
