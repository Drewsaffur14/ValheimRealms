using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EngagedProductions.ValheimRealms.Npc;
using HarmonyLib;
using UnityEngine;
using Logger = Jotunn.Logger;
using Object = UnityEngine.Object;

namespace EngagedProductions.ValheimRealms.Shops
{
    /// <summary>
    /// A player-owned shop. The Trading Post is a private chest (the stock) with an NPC shopkeeper
    /// behind it. The owner fills the chest and sets prices; other players buy from the shopkeeper,
    /// even while the owner is offline. Coins from sales wait in the till until the owner collects them.
    ///
    /// Every sale is done by whichever machine owns the shop's network object, one at a time, so two
    /// buyers can't get the same item and nobody can buy what isn't in stock.
    /// </summary>
    internal class TradingPost : MonoBehaviour
    {
        public const string KeyPrices = "EPR_Prices";   // "Prefab=price;Prefab=price"
        public const string KeyTill = "EPR_Till";       // int coins waiting for the owner
        public const string KeyName = "EPR_ShopName";
        public const string KeyOwnerName = "EPR_OwnerName";
        public const string KeyKeeper = "EPR_Keeper";   // ZDOID of the shopkeeper

        private const string RpcBuy = "EPR_ShopBuy", RpcBuyDone = "EPR_ShopBuyDone";
        private const string RpcSetPrice = "EPR_ShopPrice", RpcCollect = "EPR_ShopCollect", RpcCollected = "EPR_ShopCollected";
        private const string RpcRename = "EPR_ShopRename";

        public static readonly List<TradingPost> Loaded = new List<TradingPost>();

        private ZNetView _nview;
        private Piece _piece;
        private Container _container;
        private float _nextTick;

        public bool IsValid => _nview != null && _nview.IsValid();
        public long OwnerId => _piece != null ? _piece.GetCreator() : 0L;
        public string OwnerName => IsValid ? _nview.GetZDO().GetString(KeyOwnerName, "") : "";
        public int Till => IsValid ? _nview.GetZDO().GetInt(KeyTill, 0) : 0;
        public Container Container => _container;

        public string ShopName
        {
            get
            {
                string n = IsValid ? _nview.GetZDO().GetString(KeyName, "") : "";
                if (!string.IsNullOrEmpty(n)) return n;
                return string.IsNullOrEmpty(OwnerName) ? "Trading Post" : $"{OwnerName}'s Trading Post";
            }
        }

        public Vector3 KeeperSpot => transform.position - transform.forward * 1.3f;
        public Quaternion KeeperFacing => Quaternion.LookRotation(transform.forward, Vector3.up);

        public bool IsOwnedBy(Player p) => p != null && p.GetPlayerID() == OwnerId;

        private void Awake()
        {
            _nview = GetComponent<ZNetView>();
            _piece = GetComponent<Piece>();
            _container = GetComponent<Container>();
            Loaded.Add(this);
            if (_nview == null || _nview.GetZDO() == null) return;
            _nview.Register<ZPackage>(RpcBuy, RPC_Buy);
            _nview.Register<ZPackage>(RpcBuyDone, RPC_BuyDone);
            _nview.Register<ZPackage>(RpcSetPrice, RPC_SetPrice);
            _nview.Register<long>(RpcCollect, RPC_Collect);
            _nview.Register<int>(RpcCollected, RPC_Collected);
            _nview.Register<ZPackage>(RpcRename, RPC_Rename);
        }

        private void OnDestroy() => Loaded.Remove(this);

        private void Update()
        {
            if (!IsValid || !_nview.IsOwner() || Time.time < _nextTick) return;
            _nextTick = Time.time + 3f;
            try
            {
                ZDO zdo = _nview.GetZDO();
                Player local = Player.m_localPlayer;
                if (string.IsNullOrEmpty(zdo.GetString(KeyOwnerName, "")) && IsOwnedBy(local))
                    zdo.Set(KeyOwnerName, local.GetPlayerName());
                EnsureKeeper(zdo);
            }
            catch (System.Exception e) { Logger.LogWarning($"Trading Post: {e.Message}"); }
        }

        private void EnsureKeeper(ZDO zdo)
        {
            ZDOID existing = zdo.GetZDOID(KeyKeeper);
            if (!existing.IsNone() && ZDOMan.instance.GetZDO(existing) != null) return;
            GameObject prefab = ZNetScene.instance.GetPrefab(NpcPrefabFactory.ShopkeeperPrefabName);
            if (prefab == null) return;
            GameObject go = Object.Instantiate(prefab, KeeperSpot + Vector3.up * 0.2f, KeeperFacing);
            ShopKeeper keeper = go.GetComponent<ShopKeeper>();
            keeper.Initialize(this);
            zdo.Set(KeyKeeper, keeper.NView.GetZDO().m_uid);
        }

        // ---------------------------------------------------------------- stock & prices

        public class Listing
        {
            public string Prefab;
            public int Quality;
            public int Count;
            public int Price;
            public ItemDrop.ItemData Sample;
        }

        /// <summary>What's in the chest, grouped by item and quality.</summary>
        public List<Listing> Stock()
        {
            var result = new List<Listing>();
            Inventory inv = _container != null ? _container.GetInventory() : null;
            if (inv == null) return result;
            Dictionary<string, int> prices = Prices();
            foreach (ItemDrop.ItemData item in inv.GetAllItems())
            {
                string prefab = Items.PrefabOf(item);
                if (prefab == null) continue;
                Listing l = result.FirstOrDefault(x => x.Prefab == prefab && x.Quality == item.m_quality);
                if (l == null)
                {
                    l = new Listing { Prefab = prefab, Quality = item.m_quality, Sample = item, Price = PriceOf(prices, prefab, item) };
                    result.Add(l);
                }
                l.Count += item.m_stack;
            }
            return result.OrderBy(l => Items.DisplayName(l.Prefab)).ThenBy(l => l.Quality).ToList();
        }

        public Dictionary<string, int> Prices()
        {
            var d = new Dictionary<string, int>();
            string raw = IsValid ? _nview.GetZDO().GetString(KeyPrices, "") : "";
            foreach (string pair in raw.Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                if (int.TryParse(pair.Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                    d[pair.Substring(0, eq)] = v;
            }
            return d;
        }

        /// <summary>The owner's price, or a sensible default (the item's trader value, else 5 Coins).</summary>
        public static int PriceOf(Dictionary<string, int> prices, string prefab, ItemDrop.ItemData sample)
        {
            if (prices.TryGetValue(prefab, out int p)) return p;
            int value = sample != null ? sample.m_shared.m_value : 0;
            return value > 0 ? value : 5;
        }

        // ---------------------------------------------------------------- buying (client side)

        private class Order { public int Paid; public Player Buyer; }
        private static readonly Dictionary<int, Order> Pending = new Dictionary<int, Order>();
        private static int _nextOrder = 1;

        /// <summary>Takes the buyer's coins now (held while the shop confirms) and asks the shop to sell.</summary>
        public string Buy(Player buyer, Listing listing, int qty)
        {
            if (!IsValid) return "The shop is closed.";
            if (IsOwnedBy(buyer)) return "This is your own shop. Take items from the chest instead.";
            if (listing.Price <= 0) return "That item isn't for sale.";
            qty = Mathf.Clamp(qty, 1, listing.Count);
            int total = listing.Price * qty;
            if (!Coins.Take(buyer, total)) return $"You need {total} Coins.";

            int order = _nextOrder++;
            Pending[order] = new Order { Paid = total, Buyer = buyer };
            var pkg = new ZPackage();
            pkg.Write(order);
            pkg.Write(listing.Prefab);
            pkg.Write(listing.Quality);
            pkg.Write(qty);
            pkg.Write(total);
            _nview.InvokeRPC(RpcBuy, pkg);
            return "Buying...";
        }

        /// <summary>Runs on the shop's network owner: checks stock and price, moves the goods, fills the till.</summary>
        private void RPC_Buy(long sender, ZPackage pkg)
        {
            if (!_nview.IsOwner()) return;
            int order = pkg.ReadInt();
            string prefab = pkg.ReadString();
            int quality = pkg.ReadInt();
            int qty = pkg.ReadInt();
            int paid = pkg.ReadInt();

            bool ok = false;
            string reason = "";
            Inventory inv = _container != null ? _container.GetInventory() : null;
            if (inv == null) reason = "The shop is closed.";
            else
            {
                List<ItemDrop.ItemData> matching = inv.GetAllItems()
                    .Where(i => Items.PrefabOf(i) == prefab && i.m_quality == quality).ToList();
                int have = matching.Sum(i => i.m_stack);
                int price = PriceOf(Prices(), prefab, matching.FirstOrDefault());
                if (qty <= 0 || have < qty) reason = "Someone bought those first.";
                else if (price <= 0) reason = "That item isn't for sale.";
                else if (price * qty != paid) reason = "The price just changed. Have another look.";
                else
                {
                    int left = qty;
                    foreach (ItemDrop.ItemData i in matching)
                    {
                        if (left <= 0) break;
                        int take = Mathf.Min(left, i.m_stack);
                        inv.RemoveItem(i, take);
                        left -= take;
                    }
                    ZDO zdo = _nview.GetZDO();
                    zdo.Set(KeyTill, zdo.GetInt(KeyTill, 0) + paid);
                    ok = true;
                }
            }

            var reply = new ZPackage();
            reply.Write(order);
            reply.Write(ok);
            reply.Write(reason);
            reply.Write(prefab);
            reply.Write(quality);
            reply.Write(qty);
            _nview.InvokeRPC(sender, RpcBuyDone, reply);
        }

        private void RPC_BuyDone(long sender, ZPackage pkg)
        {
            int order = pkg.ReadInt();
            bool ok = pkg.ReadBool();
            string reason = pkg.ReadString();
            string prefab = pkg.ReadString();
            int quality = pkg.ReadInt();
            int qty = pkg.ReadInt();
            if (!Pending.TryGetValue(order, out Order pending)) return;
            Pending.Remove(order);
            Player p = pending.Buyer;
            if (p == null) return;

            if (ok)
            {
                Items.Give(p, prefab, qty, quality);
                Ui.ShopMenu.SetStatus($"Bought {qty} x {Items.DisplayName(prefab)} for {pending.Paid} Coins.");
            }
            else
            {
                Coins.Give(p, pending.Paid);
                Ui.ShopMenu.SetStatus($"{reason} Your Coins were returned.");
            }
        }

        // ---------------------------------------------------------------- owner tools

        public void SetPrice(Player owner, string prefab, int price)
        {
            if (!IsOwnedBy(owner)) return;
            var pkg = new ZPackage();
            pkg.Write(owner.GetPlayerID());
            pkg.Write(prefab);
            pkg.Write(Mathf.Clamp(price, 0, 99999));
            _nview.InvokeRPC(RpcSetPrice, pkg);
        }

        private void RPC_SetPrice(long sender, ZPackage pkg)
        {
            if (!_nview.IsOwner()) return;
            long pid = pkg.ReadLong();
            string prefab = pkg.ReadString();
            int price = pkg.ReadInt();
            if (pid != OwnerId || string.IsNullOrEmpty(prefab) || prefab.Contains(";") || prefab.Contains("=")) return;
            Dictionary<string, int> prices = Prices();
            prices[prefab] = price;
            _nview.GetZDO().Set(KeyPrices, string.Join(";", prices.Select(kv =>
                kv.Key + "=" + kv.Value.ToString(CultureInfo.InvariantCulture))));
        }

        public void Collect(Player owner)
        {
            if (IsOwnedBy(owner)) _nview.InvokeRPC(RpcCollect, owner.GetPlayerID());
        }

        private void RPC_Collect(long sender, long pid)
        {
            if (!_nview.IsOwner() || pid != OwnerId) return;
            ZDO zdo = _nview.GetZDO();
            int amount = zdo.GetInt(KeyTill, 0);
            if (amount <= 0) return;
            zdo.Set(KeyTill, 0);
            _nview.InvokeRPC(sender, RpcCollected, amount);
        }

        private void RPC_Collected(long sender, int amount)
        {
            Player p = Player.m_localPlayer;
            if (p == null || amount <= 0) return;
            Coins.Give(p, amount);
            Ui.ShopMenu.SetStatus($"Collected {amount} Coins from the till.");
        }

        public void Rename(Player owner, string name)
        {
            if (!IsOwnedBy(owner)) return;
            var pkg = new ZPackage();
            pkg.Write(owner.GetPlayerID());
            pkg.Write((name ?? "").Trim());
            _nview.InvokeRPC(RpcRename, pkg);
        }

        private void RPC_Rename(long sender, ZPackage pkg)
        {
            if (!_nview.IsOwner()) return;
            long pid = pkg.ReadLong();
            string name = pkg.ReadString();
            if (pid != OwnerId) return;
            if (name.Length > 32) name = name.Substring(0, 32);
            _nview.GetZDO().Set(KeyName, name);
        }

        // ---------------------------------------------------------------- hover

        public string GetHoverText(string vanilla)
        {
            Player p = Player.m_localPlayer;
            string text = $"<b>{ShopName}</b>";
            if (IsOwnedBy(p))
                text += $"\n[<color=yellow><b>$KEY_Use</b></color>] Stock the shop\nTalk to your shopkeeper to set prices and collect {Till} Coins";
            else
                text += "\n[<color=yellow><b>$KEY_Use</b></color>] Browse the shop";
            return Localization.instance.Localize(text);
        }
    }

    /// <summary>Non-owners pressing E on the Trading Post chest browse the shop instead of being told it's locked.</summary>
    [HarmonyPatch(typeof(Container))]
    internal static class TradingPostContainerPatches
    {
        [HarmonyPrefix, HarmonyPatch(nameof(Container.Interact))]
        private static bool Interact(Container __instance, Humanoid __0, bool __1, ref bool __result)
        {
            TradingPost post = __instance.GetComponent<TradingPost>();
            if (post == null) return true;
            if (__0 is Player p && post.IsOwnedBy(p)) return true; // owner: open the stock chest
            if (!__1 && __0 is Player buyer && buyer == Player.m_localPlayer) Ui.ShopMenu.Open(post);
            __result = true;
            return false;
        }

        [HarmonyPostfix, HarmonyPatch(nameof(Container.GetHoverText))]
        private static void Hover(Container __instance, ref string __result)
        {
            TradingPost post = __instance.GetComponent<TradingPost>();
            if (post != null) __result = post.GetHoverText(__result);
        }
    }
}
