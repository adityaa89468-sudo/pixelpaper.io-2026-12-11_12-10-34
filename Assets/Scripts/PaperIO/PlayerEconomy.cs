using System;
using System.Collections.Generic;
using UnityEngine;

namespace PaperIO
{
    public enum MembershipTier
    {
        None,
        VipWeekly,
        VipMonthly,
        ProPass
    }

    /// <summary>
    /// Persists Coins, Gems, unlocked skins, rewarded-ad progress, active membership,
    /// and processed IAP order IDs in PlayerPrefs.
    /// </summary>
    public static class PlayerEconomy
    {
        private const string KeyCoins = "PaperIO_Coins";
        private const string KeyGems = "PaperIO_Gems";
        private const string KeySelectedSkin = "PaperIO_SelectedSkin";
        private const string KeyUnlockedSkins = "PaperIO_UnlockedSkins";
        private const string KeyMembership = "PaperIO_MembershipTier";
        private const string KeyOrders = "PaperIO_ProcessedOrders";
        private const string KeyAdPrefix = "PaperIO_SkinAds_";

        private static bool _loaded;
        private static int _coins;
        private static int _gems;
        private static string _selectedSkinId;
        private static MembershipTier _membership;
        private static readonly HashSet<string> _unlockedSkins = new HashSet<string>();
        private static readonly HashSet<string> _processedOrders = new HashSet<string>();

        public static event Action Changed;

        public static int Coins { get { EnsureLoaded(); return _coins; } }
        public static int Gems { get { EnsureLoaded(); return _gems; } }
        public static MembershipTier ActiveMembership { get { EnsureLoaded(); return _membership; } }
        public static bool HasActiveMembership => ActiveMembership != MembershipTier.None;
        public static int CoinMultiplier => HasActiveMembership ? 2 : 1;

        public static string SelectedSkinId
        {
            get
            {
                EnsureLoaded();
                if (!IsSkinUnlocked(_selectedSkinId))
                    _selectedSkinId = SkinCatalog.DefaultSkinId;
                return _selectedSkinId;
            }
        }

        public static SkinDefinition SelectedSkin => SkinCatalog.GetById(SelectedSkinId);

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            _coins = PlayerPrefs.GetInt(KeyCoins, 0);
            _gems = PlayerPrefs.GetInt(KeyGems, 0);
            _selectedSkinId = PlayerPrefs.GetString(KeySelectedSkin, SkinCatalog.DefaultSkinId);
            _membership = (MembershipTier)Mathf.Clamp(PlayerPrefs.GetInt(KeyMembership, 0), 0, 3);

            _unlockedSkins.Clear();
            _unlockedSkins.Add(SkinCatalog.DefaultSkinId);
            string rawSkins = PlayerPrefs.GetString(KeyUnlockedSkins, SkinCatalog.DefaultSkinId);
            if (!string.IsNullOrEmpty(rawSkins))
            {
                string[] parts = rawSkins.Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    string s = parts[i].Trim();
                    if (!string.IsNullOrEmpty(s)) _unlockedSkins.Add(s);
                }
            }

            _processedOrders.Clear();
            string rawOrders = PlayerPrefs.GetString(KeyOrders, "");
            if (!string.IsNullOrEmpty(rawOrders))
            {
                string[] parts = rawOrders.Split(',');
                for (int i = 0; i < parts.Length; i++)
                {
                    string o = parts[i].Trim();
                    if (!string.IsNullOrEmpty(o)) _processedOrders.Add(o);
                }
            }
        }

        public static bool IsSkinUnlocked(string skinId)
        {
            EnsureLoaded();
            var def = SkinCatalog.GetById(skinId);
            if (def.UnlockType == SkinUnlockType.Default) return true;
            if (def.UnlockType == SkinUnlockType.Membership && HasActiveMembership) return true;
            return _unlockedSkins.Contains(skinId);
        }

        public static int GetAdWatchCount(string skinId)
        {
            EnsureLoaded();
            return PlayerPrefs.GetInt(KeyAdPrefix + skinId, 0);
        }

        public static bool RecordAdWatch(string skinId, out bool unlockedNow)
        {
            EnsureLoaded();
            unlockedNow = false;
            var def = SkinCatalog.GetById(skinId);
            if (def.UnlockType != SkinUnlockType.RewardedAd) return false;
            if (IsSkinUnlocked(skinId)) return false;

            int count = GetAdWatchCount(skinId) + 1;
            PlayerPrefs.SetInt(KeyAdPrefix + skinId, count);

            if (count >= def.AdsRequired)
            {
                _unlockedSkins.Add(skinId);
                _selectedSkinId = skinId;
                unlockedNow = true;
            }

            Save();
            Changed?.Invoke();
            return true;
        }

        public static bool TryUnlockWithCoins(string skinId)
        {
            EnsureLoaded();
            var def = SkinCatalog.GetById(skinId);
            if (def.UnlockType != SkinUnlockType.LegendaryCoinsOrGems || def.CoinCost <= 0) return false;
            if (IsSkinUnlocked(skinId)) return false;
            if (_coins < def.CoinCost) return false;

            _coins -= def.CoinCost;
            _unlockedSkins.Add(skinId);
            _selectedSkinId = skinId;
            Save();
            Changed?.Invoke();
            return true;
        }

        public static bool TryUnlockWithGems(string skinId)
        {
            EnsureLoaded();
            var def = SkinCatalog.GetById(skinId);
            if (def.UnlockType != SkinUnlockType.LegendaryCoinsOrGems || def.GemCost <= 0) return false;
            if (IsSkinUnlocked(skinId)) return false;
            if (_gems < def.GemCost) return false;

            _gems -= def.GemCost;
            _unlockedSkins.Add(skinId);
            _selectedSkinId = skinId;
            Save();
            Changed?.Invoke();
            return true;
        }

        public static bool SelectSkin(string skinId)
        {
            EnsureLoaded();
            if (!IsSkinUnlocked(skinId)) return false;
            _selectedSkinId = skinId;
            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Grants 1 Coin (multiplied by VIP CoinMultiplier) for capturing an in-arena coin.
        /// Coins are only earned via in-game arena coin captures (max 4 coins per game).
        /// </summary>
        public static int AwardArenaCoin()
        {
            EnsureLoaded();
            int total = 1 * CoinMultiplier;
            _coins += total;
            Save();
            Changed?.Invoke();
            return total;
        }

        public static void AddCoins(int amount)
        {
            if (amount <= 0) return;
            EnsureLoaded();
            _coins += amount;
            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Grants Gems from IAP Top-Up packs or Membership bonuses only.
        /// </summary>
        public static void AddGems(int amount)
        {
            if (amount <= 0) return;
            EnsureLoaded();
            _gems += amount;
            Save();
            Changed?.Invoke();
        }

        public static void SetMembership(MembershipTier tier, int bonusGems = 0)
        {
            EnsureLoaded();
            if ((int)tier > (int)_membership || tier == MembershipTier.None)
                _membership = tier;
            if (bonusGems > 0)
                _gems += bonusGems;
            if (HasActiveMembership)
                _unlockedSkins.Add("royal_diamond");
            Save();
            Changed?.Invoke();
        }

        public static bool HasProcessedOrder(string orderId)
        {
            EnsureLoaded();
            return !string.IsNullOrEmpty(orderId) && _processedOrders.Contains(orderId);
        }

        public static bool MarkOrderProcessed(string orderId)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(orderId)) return true;
            bool added = _processedOrders.Add(orderId);
            if (added) Save();
            return true;
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(KeyCoins, _coins);
            PlayerPrefs.SetInt(KeyGems, _gems);
            PlayerPrefs.SetString(KeySelectedSkin, _selectedSkinId);
            PlayerPrefs.SetInt(KeyMembership, (int)_membership);
            PlayerPrefs.SetString(KeyUnlockedSkins, string.Join(",", _unlockedSkins));
            PlayerPrefs.SetString(KeyOrders, string.Join(",", _processedOrders));
            PlayerPrefs.Save();
        }

        public static void ResetAllForTest()
        {
            _loaded = true;
            _coins = 0;
            _gems = 0;
            _selectedSkinId = SkinCatalog.DefaultSkinId;
            _membership = MembershipTier.None;
            _unlockedSkins.Clear();
            _unlockedSkins.Add(SkinCatalog.DefaultSkinId);
            _processedOrders.Clear();
            for (int i = 0; i < SkinCatalog.AllSkins.Length; i++)
                PlayerPrefs.DeleteKey(KeyAdPrefix + SkinCatalog.AllSkins[i].Id);
            Save();
            Changed?.Invoke();
        }
    }
}
