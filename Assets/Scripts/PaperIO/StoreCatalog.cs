using System.Collections.Generic;
using UnityEngine.Purchasing;

namespace PaperIO
{
    public struct StoreProductInfo
    {
        public string Id;
        public ProductType Type;
        public string Title;
        public string Description;
        public string FallbackPrice;
        public int GemsGranted;
        public MembershipTier MembershipGranted;
        public bool IsMembership;
        public string Badge;
    }

    /// <summary>
    /// Single authoritative IAP product catalog for Gem packs and Membership options.
    /// </summary>
    public static class StoreCatalog
    {
        public const string Gems100Id    = "com.paperio2.gems.100";
        public const string Gems350Id    = "com.paperio2.gems.350";
        public const string Gems1000Id   = "com.paperio2.gems.1000";
        public const string VipWeeklyId  = "com.paperio2.vip.weekly";
        public const string VipMonthlyId = "com.paperio2.vip.monthly";
        public const string ProPassId    = "com.paperio2.pro.pass";

        public static readonly StoreProductInfo[] Products =
        {
            new StoreProductInfo
            {
                Id = Gems100Id,
                Type = ProductType.Consumable,
                Title = "HANDFUL OF GEMS",
                Description = "100 Gems for Legendary skins",
                FallbackPrice = "$0.99",
                GemsGranted = 100,
                IsMembership = false,
                Badge = "STARTER"
            },
            new StoreProductInfo
            {
                Id = Gems350Id,
                Type = ProductType.Consumable,
                Title = "CHEST OF GEMS",
                Description = "350 Gems (+50 Bonus)",
                FallbackPrice = "$2.99",
                GemsGranted = 350,
                IsMembership = false,
                Badge = "POPULAR"
            },
            new StoreProductInfo
            {
                Id = Gems1000Id,
                Type = ProductType.Consumable,
                Title = "VAULT OF GEMS",
                Description = "1,000 Gems (Best Gem Value)",
                FallbackPrice = "$6.99",
                GemsGranted = 1000,
                IsMembership = false,
                Badge = "BEST VALUE"
            },
            new StoreProductInfo
            {
                Id = VipWeeklyId,
                Type = ProductType.Subscription,
                Title = "VIP WEEKLY",
                Description = "2x Coins • Skip Skin Ads • Royal Diamond Skin • +50 Gems",
                FallbackPrice = "$2.99 / wk",
                GemsGranted = 50,
                MembershipGranted = MembershipTier.VipWeekly,
                IsMembership = true,
                Badge = "WEEKLY"
            },
            new StoreProductInfo
            {
                Id = VipMonthlyId,
                Type = ProductType.Subscription,
                Title = "VIP MONTHLY",
                Description = "2x Coins • Skip Skin Ads • Royal Diamond Skin • +200 Gems",
                FallbackPrice = "$7.99 / mo",
                GemsGranted = 200,
                MembershipGranted = MembershipTier.VipMonthly,
                IsMembership = true,
                Badge = "BEST VALUE"
            },
            new StoreProductInfo
            {
                Id = ProPassId,
                Type = ProductType.NonConsumable,
                Title = "PRO PASS (LIFETIME)",
                Description = "Permanent 2x Coins • Skip Skin Ads • Royal Diamond • +500 Gems",
                FallbackPrice = "$14.99",
                GemsGranted = 500,
                MembershipGranted = MembershipTier.ProPass,
                IsMembership = true,
                Badge = "LIFETIME"
            }
        };

        public static List<ProductDefinition> BuildDefinitions()
        {
            var list = new List<ProductDefinition>(Products.Length);
            for (int i = 0; i < Products.Length; i++)
            {
                list.Add(new ProductDefinition(Products[i].Id, Products[i].Type));
            }
            return list;
        }

        public static bool TryGetProduct(string id, out StoreProductInfo info)
        {
            for (int i = 0; i < Products.Length; i++)
            {
                if (Products[i].Id == id)
                {
                    info = Products[i];
                    return true;
                }
            }
            info = default;
            return false;
        }
    }
}
