using UnityEngine;

namespace PaperIO
{
    public enum SkinUnlockType
    {
        Default,
        RewardedAd,
        LegendaryCoinsOrGems,
        Membership
    }

    public enum SkinEmblem
    {
        None,
        Visor,
        Bolt,
        Star,
        Ring,
        Crown,
        Diamond
    }

    public struct SkinDefinition
    {
        public string Id;
        public string DisplayName;
        public string RarityTag;
        public SkinUnlockType UnlockType;
        public int AdsRequired;
        public int CoinCost;
        public int GemCost;
        public SkinEmblem Emblem;
        public AgentColorSet Colors;
    }

    /// <summary>
    /// Authoritative catalog of player skins: starter, ad-unlocked skins,
    /// legendary skins (unlockable with in-game coins or purchased gems), and VIP membership skin.
    /// </summary>
    public static class SkinCatalog
    {
        public const string DefaultSkinId = "mint_classic";

        public static readonly SkinDefinition[] AllSkins =
        {
            new SkinDefinition
            {
                Id = "mint_classic",
                DisplayName = "MINT CLASSIC",
                RarityTag = "STARTER",
                UnlockType = SkinUnlockType.Default,
                Emblem = SkinEmblem.None,
                Colors = Palette.PlayerColors
            },
            new SkinDefinition
            {
                Id = "neon_cyber",
                DisplayName = "NEON CYBER",
                RarityTag = "AD UNLOCK",
                UnlockType = SkinUnlockType.RewardedAd,
                AdsRequired = 1,
                Emblem = SkinEmblem.Visor,
                Colors = new AgentColorSet
                {
                    DefaultName = "YOU",
                    Body = Palette.Hex("#00E5FF"),
                    Territory = Palette.Hex("#0097B2"),
                    Trail = Palette.WithAlpha(Palette.Hex("#5CF2FF"), 0.80f),
                    Rim = Palette.Hex("#B8FBFF")
                }
            },
            new SkinDefinition
            {
                Id = "volt_bolt",
                DisplayName = "VOLT BOLT",
                RarityTag = "AD UNLOCK",
                UnlockType = SkinUnlockType.RewardedAd,
                AdsRequired = 2,
                Emblem = SkinEmblem.Bolt,
                Colors = new AgentColorSet
                {
                    DefaultName = "YOU",
                    Body = Palette.Hex("#FFE600"),
                    Territory = Palette.Hex("#C9A800"),
                    Trail = Palette.WithAlpha(Palette.Hex("#FFF066"), 0.80f),
                    Rim = Palette.Hex("#FFF9B8")
                }
            },
            new SkinDefinition
            {
                Id = "sakura_pulse",
                DisplayName = "SAKURA PULSE",
                RarityTag = "AD UNLOCK",
                UnlockType = SkinUnlockType.RewardedAd,
                AdsRequired = 2,
                Emblem = SkinEmblem.Star,
                Colors = new AgentColorSet
                {
                    DefaultName = "YOU",
                    Body = Palette.Hex("#FF7EB6"),
                    Territory = Palette.Hex("#C94B82"),
                    Trail = Palette.WithAlpha(Palette.Hex("#FFB3D4"), 0.80f),
                    Rim = Palette.Hex("#FFE0EE")
                }
            },
            new SkinDefinition
            {
                Id = "toxic_slime",
                DisplayName = "TOXIC SLIME",
                RarityTag = "AD UNLOCK",
                UnlockType = SkinUnlockType.RewardedAd,
                AdsRequired = 3,
                Emblem = SkinEmblem.Ring,
                Colors = new AgentColorSet
                {
                    DefaultName = "YOU",
                    Body = Palette.Hex("#7CFF33"),
                    Territory = Palette.Hex("#4EB316"),
                    Trail = Palette.WithAlpha(Palette.Hex("#A8FF75"), 0.80f),
                    Rim = Palette.Hex("#DCFFC7")
                }
            },
            new SkinDefinition
            {
                Id = "solar_phoenix",
                DisplayName = "SOLAR PHOENIX",
                RarityTag = "LEGENDARY",
                UnlockType = SkinUnlockType.LegendaryCoinsOrGems,
                CoinCost = 20,
                GemCost = 75,
                Emblem = SkinEmblem.Crown,
                Colors = new AgentColorSet
                {
                    DefaultName = "YOU",
                    Body = Palette.Hex("#FF9E00"),
                    Territory = Palette.Hex("#C75000"),
                    Trail = Palette.WithAlpha(Palette.Hex("#FFC44D"), 0.82f),
                    Rim = Palette.Hex("#FFE4A3")
                }
            },
            new SkinDefinition
            {
                Id = "galaxy_nova",
                DisplayName = "GALAXY NOVA",
                RarityTag = "LEGENDARY",
                UnlockType = SkinUnlockType.LegendaryCoinsOrGems,
                CoinCost = 35,
                GemCost = 120,
                Emblem = SkinEmblem.Star,
                Colors = new AgentColorSet
                {
                    DefaultName = "YOU",
                    Body = Palette.Hex("#B56BFF"),
                    Territory = Palette.Hex("#6F32C4"),
                    Trail = Palette.WithAlpha(Palette.Hex("#D1A3FF"), 0.82f),
                    Rim = Palette.Hex("#F0DBFF")
                }
            },
            new SkinDefinition
            {
                Id = "shadow_dragon",
                DisplayName = "SHADOW DRAGON",
                RarityTag = "LEGENDARY",
                UnlockType = SkinUnlockType.LegendaryCoinsOrGems,
                CoinCost = 50,
                GemCost = 180,
                Emblem = SkinEmblem.Diamond,
                Colors = new AgentColorSet
                {
                    DefaultName = "YOU",
                    Body = Palette.Hex("#FF3355"),
                    Territory = Palette.Hex("#99112A"),
                    Trail = Palette.WithAlpha(Palette.Hex("#FF758C"), 0.82f),
                    Rim = Palette.Hex("#FFD1D9")
                }
            },
            new SkinDefinition
            {
                Id = "royal_diamond",
                DisplayName = "ROYAL DIAMOND",
                RarityTag = "VIP EXCLUSIVE",
                UnlockType = SkinUnlockType.Membership,
                Emblem = SkinEmblem.Diamond,
                Colors = new AgentColorSet
                {
                    DefaultName = "YOU",
                    Body = Palette.Hex("#6BF5FF"),
                    Territory = Palette.Hex("#1A78D6"),
                    Trail = Palette.WithAlpha(Palette.Hex("#A3FAFF"), 0.85f),
                    Rim = Palette.AccentGold
                }
            }
        };

        public static SkinDefinition GetById(string skinId)
        {
            for (int i = 0; i < AllSkins.Length; i++)
            {
                if (AllSkins[i].Id == skinId)
                    return AllSkins[i];
            }
            return AllSkins[0];
        }

        public static Sprite GetEmblemSprite(SkinEmblem emblem)
        {
            switch (emblem)
            {
                case SkinEmblem.Visor:   return ProceduralSprites.EmblemVisor;
                case SkinEmblem.Bolt:    return ProceduralSprites.EmblemBolt;
                case SkinEmblem.Star:    return ProceduralSprites.EmblemStar;
                case SkinEmblem.Ring:    return ProceduralSprites.Circle;
                case SkinEmblem.Crown:   return ProceduralSprites.Crown;
                case SkinEmblem.Diamond: return ProceduralSprites.EmblemDiamond;
                default:                 return null;
            }
        }
    }
}
