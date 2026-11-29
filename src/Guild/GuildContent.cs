namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>Registers every guild prefab and item once the vanilla prefabs exist.</summary>
    internal static class GuildContent
    {
        public static void Register()
        {
            GuildBanners.Capture();
            GuildPieces.Register();
            GuildBanner.Register();
        }
    }
}
