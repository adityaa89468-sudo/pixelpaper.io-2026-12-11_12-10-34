using UnityEngine;

namespace PaperIO
{
    public struct AgentColorSet
    {
        public string DefaultName;
        public Color Body;
        public Color Territory;
        public Color Trail;
        public Color Rim;
    }

    /// <summary>
    /// Single source of truth for the Paper.io 2 Vibrant Arcade Territory art bible.
    /// Style: Crisp flat-vector arcade arena with luminous paper territories,
    /// soft bevelled drop shadows, and glowing trails over a deep slate grid.
    /// </summary>
    public static class Palette
    {
        // Arena & Environment
        public static readonly Color VoidBg        = Hex("#0E1220");
        public static readonly Color ArenaFloor    = Hex("#161B2E");
        public static readonly Color ArenaGrid     = Hex("#212946");
        public static readonly Color ArenaRim      = Hex("#2F3B66");
        public static readonly Color DangerBorder  = Hex("#FF3B5C");
        public static readonly Color Shadow        = new Color(0.03f, 0.04f, 0.08f, 0.52f);
        public static readonly Color TerritoryShadow = new Color(0.03f, 0.04f, 0.09f, 0.60f);

        // UI & Typography
        public static readonly Color PanelBg       = new Color(0.06f, 0.08f, 0.15f, 0.90f);
        public static readonly Color PanelCard     = Hex("#1A223D");
        public static readonly Color PanelDark     = Hex("#090C17");
        public static readonly Color PanelBorder   = Hex("#2E3B68");
        public static readonly Color NeutralLight  = Hex("#F4F7FF");
        public static readonly Color MutedText     = Hex("#96A4CC");
        public static readonly Color AccentGold    = Hex("#FFD166");
        public static readonly Color AccentCyan    = Hex("#1CE8B5");
        public static readonly Color DangerRed     = Hex("#FF4D6D");
        public static readonly Color SuccessGreen  = Hex("#2EE59D");

        // Button / Interactive states
        public static readonly Color ButtonNormal  = Hex("#1CE8B5");
        public static readonly Color ButtonHover   = Hex("#4CF5CA");
        public static readonly Color ButtonPress   = Hex("#11B58C");
        public static readonly Color SecondaryBtn  = Hex("#263156");
        public static readonly Color SecondaryHover = Hex("#354476");

        // Utility transparent / white (kept in Palette so no other script uses Color.*)
        public static readonly Color White         = new Color(1f, 1f, 1f, 1f);
        public static readonly Color Clear         = new Color(0f, 0f, 0f, 0f);
        public static readonly Color EyeWhite      = Hex("#F8FAFF");
        public static readonly Color EyePupil      = Hex("#111526");

        public static readonly AgentColorSet PlayerColors = new AgentColorSet
        {
            DefaultName = "YOU",
            Body        = Hex("#26F7C3"),
            Territory   = Hex("#14B88F"),
            Trail       = new Color(0.28f, 0.96f, 0.79f, 0.78f),
            Rim         = Hex("#9BFFEA")
        };

        public static readonly AgentColorSet[] BotPalettes =
        {
            new AgentColorSet
            {
                DefaultName = "CORAL",
                Body        = Hex("#FF5470"),
                Territory   = Hex("#CC3550"),
                Trail       = new Color(1.00f, 0.42f, 0.52f, 0.78f),
                Rim         = Hex("#FFA6B5")
            },
            new AgentColorSet
            {
                DefaultName = "AMBER",
                Body        = Hex("#FFB703"),
                Territory   = Hex("#D49100"),
                Trail       = new Color(1.00f, 0.78f, 0.20f, 0.78f),
                Rim         = Hex("#FFE28A")
            },
            new AgentColorSet
            {
                DefaultName = "VIOLET",
                Body        = Hex("#A663FF"),
                Territory   = Hex("#7D3CD9"),
                Trail       = new Color(0.72f, 0.49f, 1.00f, 0.78f),
                Rim         = Hex("#D4B8FF")
            },
            new AgentColorSet
            {
                DefaultName = "AZURE",
                Body        = Hex("#3A86FF"),
                Territory   = Hex("#2562CC"),
                Trail       = new Color(0.36f, 0.62f, 1.00f, 0.78f),
                Rim         = Hex("#9EC4FF")
            },
            new AgentColorSet
            {
                DefaultName = "LIME",
                Body        = Hex("#8CE031"),
                Territory   = Hex("#68B01E"),
                Trail       = new Color(0.62f, 0.92f, 0.29f, 0.78f),
                Rim         = Hex("#C9F792")
            },
            new AgentColorSet
            {
                DefaultName = "TANGERINE",
                Body        = Hex("#FB6F24"),
                Territory   = Hex("#C94D0D"),
                Trail       = new Color(0.99f, 0.52f, 0.25f, 0.78f),
                Rim         = Hex("#FFB68F")
            },
            new AgentColorSet
            {
                DefaultName = "ROSE",
                Body        = Hex("#FF47C2"),
                Territory   = Hex("#C92894"),
                Trail       = new Color(1.00f, 0.42f, 0.81f, 0.78f),
                Rim         = Hex("#FFA6E2")
            }
        };

        public static Color WithAlpha(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, alpha);
        }

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return new Color(1f, 0f, 1f, 1f);
        }
    }
}
