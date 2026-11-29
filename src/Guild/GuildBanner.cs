using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Logger = Jotunn.Logger;
using Object = UnityEngine.Object;

namespace EngagedProductions.ValheimRealms.Guild
{
    /// <summary>
    /// The held Guild Banner. It is a normal equippable item (based on the Torch so it sits in the
    /// hand) whose model is a vanilla banner cloth, recoloured to the holder's guild colour.
    /// </summary>
    internal static class GuildBanner
    {
        public const string ItemPrefabName = "EPR_GuildBanner";
        public const string VisualPrefabName = "EPR_GuildBannerVisual";

        public static void Register()
        {
            GameObject torch = PrefabManager.Instance.GetPrefab("Torch");
            if (torch == null)
            {
                Logger.LogWarning("Guild Banner: vanilla 'Torch' item not found; held banner disabled.");
                return;
            }

            GameObject item = PrefabManager.Instance.CreateClonedPrefab(ItemPrefabName, torch);
            ItemDrop drop = item.GetComponent<ItemDrop>();
            Sprite[] icons = drop != null ? drop.m_itemData.m_shared.m_icons : null;

            // Replace the torch model, flame and light with the banner cloth.
            for (int i = item.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(item.transform.GetChild(i).gameObject);
            foreach (Component c in item.GetComponentsInChildren<Component>(true))
                if (c is Light || c is Fireplace)
                    Object.DestroyImmediate(c);

            string bannerName = GuildBanners.DefaultPrefab();
            GameObject bannerSource = bannerName != null ? PrefabManager.Instance.GetPrefab(bannerName) : null;
            if (bannerSource != null)
            {
                GameObject visual = PrefabManager.Instance.CreateClonedPrefab(VisualPrefabName, bannerSource);
                StripToVisual(visual);
                visual.transform.SetParent(item.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * 0.45f;
                visual.AddComponent<GuildBannerHeld>();
                Logger.LogInfo($"Guild Banner: held visual from {bannerName}.");
            }
            else
            {
                Logger.LogWarning("Guild Banner: no vanilla banner prefab found; the item will be invisible when held.");
            }

            var config = new ItemConfig
            {
                Name = "Guild Banner",
                Description = "A banner in your guild's colours. Equip it to carry your guild's mark.",
                Weight = 2f,
                StackSize = 1,
                Icons = icons,
                PieceTable = "Hammer",
                CraftingStation = "piece_workbench",
                Requirements = new[]
                {
                    new RequirementConfig("Wood", 10, 0, true),
                    new RequirementConfig("LeatherScraps", 4, 0, true)
                }
            };

            if (ItemManager.Instance.AddItem(new CustomItem(item, true, config)))
                Logger.LogInfo($"Registered item '{ItemPrefabName}'.");
        }

        /// <summary>Removes Piece/WearNTear/ZNetView/colliders so only the cloth mesh remains.</summary>
        private static void StripToVisual(GameObject go)
        {
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                if (c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer) continue;
                Object.DestroyImmediate(c);
            }
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                if (c != null) Object.DestroyImmediate(c);
        }
    }

    /// <summary>Tints the held banner to the holder's guild colour and swaps in the guild's design.</summary>
    internal class GuildBannerHeld : MonoBehaviour
    {
        private Material _material;
        private int _design = -1;
        private int _colour = -1;
        private float _nextCheck;

        private void Start() => Apply(true);

        private void Update()
        {
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + 2f;
            Apply(false);
        }

        private void Apply(bool force)
        {
            Player holder = GetComponentInParent<Player>();
            long playerId = holder != null ? holder.GetPlayerID() : 0L;
            Guild guild = playerId != 0L ? GuildManager.GuildOf(playerId) : GuildManager.MyGuild();

            int design = guild != null ? guild.BannerIndex : 0;
            int colour = guild != null ? guild.ColorIndex : 0;
            if (!force && design == _design && colour == _colour) return;

            if (_material == null || design != _design)
            {
                Material source = GuildBanners.Material(design);
                if (source == null)
                {
                    Renderer first = GetComponentInChildren<Renderer>(true);
                    source = first != null ? first.sharedMaterial : null;
                }
                if (source != null)
                {
                    if (_material != null) Object.Destroy(_material);
                    _material = new Material(source) { name = "EPR_GuildBannerCloth" };
                    foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
                        renderer.sharedMaterial = _material;
                    _design = design;
                }
            }

            if (_material != null)
            {
                Color tint = GuildPalette.Color(colour);
                if (_material.HasProperty("_Color")) _material.color = tint;
                else if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", tint);
                else if (_material.HasProperty("_TintColor")) _material.SetColor("_TintColor", tint);
            }
            _colour = colour;
        }
    }
}
