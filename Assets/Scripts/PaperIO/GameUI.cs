using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PaperIO
{
    public struct LeaderboardEntry
    {
        public string Name;
        public float Percent;
        public Color Swatch;
        public bool IsHuman;
        public bool HasCrown;
        public BotDifficulty Difficulty;
        public BotArchetype Archetype;
    }

    public enum LegalTab
    {
        Privacy,
        Terms
    }

    /// <summary>
    /// Builds and drives the ScreenSpaceCamera uGUI shell and HUD:
    /// Title, Live HUD (animated territory bar, kills, timer, top-5 leaderboard, milestone banners),
    /// Pause, Settings (MusicVol / SFXVol), Legal (Privacy Policy & Terms), Ended (Win/Lose), and 0.3s fade transitions.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public Canvas MainCanvas { get; private set; }
        public RectTransform TitlePanel { get; private set; }
        public RectTransform HudPanel { get; private set; }
        public RectTransform PausePanel { get; private set; }
        public RectTransform SettingsPanel { get; private set; }
        public RectTransform LegalPanel { get; private set; }
        public RectTransform LegalContentRect { get; private set; }
        public RectTransform EndedPanel { get; private set; }
        public RectTransform HudProgressCard { get; private set; }
        public RectTransform HudLeaderboardCard { get; private set; }
        public ShopPanelView ShopView { get; private set; }
        public AuthPanelView AuthView { get; private set; }

        private Image _fadeOverlay;
        private Image _milestoneFlash;
        private RectTransform _milestoneBanner;
        private TextMeshProUGUI _milestoneText;

        private TextMeshProUGUI _titlePrompt;
        private TextMeshProUGUI _hudPercentText;
        private Image _hudProgressBar;
        private TextMeshProUGUI _hudKillsText;
        private TextMeshProUGUI _hudTimerText;
        private TextMeshProUGUI _hudCoinsText;

        private readonly List<Image> _lbSwatches = new List<Image>();
        private readonly List<Image> _lbRowBgs = new List<Image>();
        private readonly List<Image> _lbCrowns = new List<Image>();
        private readonly List<TextMeshProUGUI> _lbNames = new List<TextMeshProUGUI>();
        private readonly List<TextMeshProUGUI> _lbPcts = new List<TextMeshProUGUI>();
        private readonly List<TextMeshProUGUI> _lbDifficultyLabels = new List<TextMeshProUGUI>();

        private TextMeshProUGUI _endedTitleText;
        private TextMeshProUGUI _endedSubText;
        private TextMeshProUGUI _endedTerrVal;
        private TextMeshProUGUI _endedPeakVal;
        private TextMeshProUGUI _endedKillsVal;
        private TextMeshProUGUI _endedTimeVal;
        private TextMeshProUGUI _endedCoinsEarnedText;
        private TextMeshProUGUI _titleWalletText;
        private TextMeshProUGUI _titleAccountText;
        private TextMeshProUGUI _leaderboardTitleText;

        private Slider _musicSlider;
        private Slider _sfxSlider;
        private TextMeshProUGUI _musicValText;
        private TextMeshProUGUI _sfxValText;

        private ScrollRect _legalScrollRect;
        private TextMeshProUGUI _legalBodyText;
        private UnityEngine.UI.Button _privacyTabBtn;
        private UnityEngine.UI.Button _termsTabBtn;

        private AudioSynth _audio;
        private Action _onPlay;
        private Action<GameMode> _onPlayMode;
        private Action _onResume;
        private Action _onPause;
        private Action _onRestart;
        private Action _onReturnTitle;
        private Action _onOpenSettings;
        private Action _onCloseSettings;
        private Action<LegalTab> _onOpenLegal;
        private Action _onCloseLegal;
        private Action<ShopTab> _onOpenShop;
        private Action _onCloseShop;
        private Action _onSkinChanged;
        private Action _onOpenAuth;
        private Action _onCloseAuth;

        private IAPManager _iap;
        private RewardedAdService _ads;
        private AuthManager _auth;

        private float _displayedPercent;
        private Coroutine _barTween;
        private Coroutine _milestoneRoutine;
        private Coroutine _fadeRoutine;
        private bool _built;

        public void Initialize(
            Camera uiCamera,
            AudioSynth audio,
            IAPManager iap,
            RewardedAdService ads,
            AuthManager auth,
            Action onPlay,
            Action<GameMode> onPlayMode,
            Action onResume,
            Action onPause,
            Action onRestart,
            Action onReturnTitle,
            Action onOpenSettings,
            Action onCloseSettings,
            Action<LegalTab> onOpenLegal,
            Action onCloseLegal,
            Action<ShopTab> onOpenShop,
            Action onCloseShop,
            Action onSkinChanged,
            Action onOpenAuth,
            Action onCloseAuth)
        {
            _audio = audio;
            _iap = iap;
            _ads = ads;
            _auth = auth;
            _onPlay = onPlay;
            _onPlayMode = onPlayMode;
            _onResume = onResume;
            _onPause = onPause;
            _onRestart = onRestart;
            _onReturnTitle = onReturnTitle;
            _onOpenSettings = onOpenSettings;
            _onCloseSettings = onCloseSettings;
            _onOpenLegal = onOpenLegal;
            _onCloseLegal = onCloseLegal;
            _onOpenShop = onOpenShop;
            _onCloseShop = onCloseShop;
            _onSkinChanged = onSkinChanged;
            _onOpenAuth = onOpenAuth;
            _onCloseAuth = onCloseAuth;

            if (!_built)
            {
                EnsureEventSystem();
                BuildCanvas(uiCamera);
                PlayerEconomy.Changed += RefreshTitleWallet;
                if (_auth != null) _auth.AuthStateChanged += RefreshTitleAccount;
                RefreshTitleWallet();
                RefreshTitleAccount();
                _built = true;
            }
        }

        private void OnDestroy()
        {
            PlayerEconomy.Changed -= RefreshTitleWallet;
            if (_auth != null) _auth.AuthStateChanged -= RefreshTitleAccount;
        }

        private void EnsureEventSystem()
        {
            var existing = FindAnyObjectByType<EventSystem>();
            if (existing != null)
            {
                if (existing.GetComponent<InputSystemUIInputModule>() == null)
                    existing.gameObject.AddComponent<InputSystemUIInputModule>();
                return;
            }

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildCanvas(Camera uiCamera)
        {
            var canvasGo = new GameObject("GameCanvas");
            canvasGo.transform.SetParent(transform, false);
            MainCanvas = canvasGo.AddComponent<Canvas>();
            MainCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            MainCanvas.worldCamera = uiCamera;
            MainCanvas.planeDistance = 5f;
            MainCanvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildTitlePanel(canvasGo.transform);
            BuildHudPanel(canvasGo.transform);
            BuildPausePanel(canvasGo.transform);
            BuildSettingsPanel(canvasGo.transform);
            BuildLegalPanel(canvasGo.transform);
            BuildEndedPanel(canvasGo.transform);

            ShopView = gameObject.AddComponent<ShopPanelView>();
            ShopView.Build(canvasGo.transform, _audio, _iap, _ads, () => _onCloseShop?.Invoke(), () => _onSkinChanged?.Invoke());

            AuthView = gameObject.AddComponent<AuthPanelView>();
            AuthView.Build(canvasGo.transform, _auth, _audio, () => _onCloseAuth?.Invoke());

            BuildOverlays(canvasGo.transform);
        }

        private void BuildTitlePanel(Transform parent)
        {
            TitlePanel = CreateFullRect("TitlePanel", parent);

            // Top-left Account Pill (Guest / Play Services sign-in & profile)
            var acctBorder = CreatePanelImage("TitleAccountBorder", TitlePanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: false);
            SetAnchorPosSize(acctBorder.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(460f, 54f));
            var acctBg = CreatePanelImage("TitleAccountBg", acctBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(acctBg.rectTransform, 2f);
            _titleAccountText = CreateText("TitleAccountText", acctBg.rectTransform, "NOT SIGNED IN", 18, FontStyles.Bold, Palette.AccentCyan, TextAlignmentOptions.Left);
            _titleAccountText.enableAutoSizing = true;
            _titleAccountText.fontSizeMin = 12f;
            _titleAccountText.fontSizeMax = 18f;
            _titleAccountText.overflowMode = TextOverflowModes.Truncate;
            SetAnchorPosSize(_titleAccountText.rectTransform, new Vector2(0f, 0f), new Vector2(0.68f, 1f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(-24f, 0f));
            var acctBtn = CreateButton("TitleAccountBtn", acctBg.rectTransform, "ACCOUNT", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 16, () => _onOpenAuth?.Invoke());
            SetAnchorPosSize(acctBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(120f, 38f));

            // Top-right Wallet Pill (Coins, Gems, VIP, quick Shop access)
            var walletBorder = CreatePanelImage("TitleWalletBorder", TitlePanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: false);
            SetAnchorPosSize(walletBorder.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -32f), new Vector2(460f, 54f));
            var walletBg = CreatePanelImage("TitleWalletBg", walletBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(walletBg.rectTransform, 2f);
            _titleWalletText = CreateText("TitleWalletText", walletBg.rectTransform, "100 COINS   •   0 GEMS", 19, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Left);
            SetAnchorPosSize(_titleWalletText.rectTransform, new Vector2(0f, 0f), new Vector2(0.74f, 1f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(-18f, 0f));
            var plusBtn = CreateButton("WalletShopBtn", walletBg.rectTransform, "+ SHOP", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 16, () => _onOpenShop?.Invoke(ShopTab.Gems));
            SetAnchorPosSize(plusBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(106f, 38f));

            // Subtle dark scrim card behind title so text & buttons read crisply inside the frame
            var scrimBorder = CreatePanelImage("TitleScrimBorder", TitlePanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: false);
            SetAnchorPosSize(scrimBorder.rectTransform, new Vector2(0.5f, 0.49f), new Vector2(0.5f, 0.49f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 520f));

            var scrim = CreatePanelImage("TitleScrim", scrimBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.WithAlpha(Palette.PanelDark, 0.84f), raycast: false);
            StretchWithPadding(scrim.rectTransform, 3f);

            var shadowTitle = CreateText("TitleShadow", TitlePanel, "PAPER.IO 2", 96, FontStyles.Bold, Palette.PanelDark, TextAlignmentOptions.Center);
            SetAnchorPosSize(shadowTitle.rectTransform, new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.5f), new Vector2(5f, -6f), new Vector2(800f, 120f));

            var title = CreateText("TitleText", TitlePanel, "PAPER.IO 2", 96, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Center);
            SetAnchorPosSize(title.rectTransform, new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 120f));

            var sub = CreateText("Subtitle", TitlePanel, "TERRITORY ARENA", 26, FontStyles.Bold, Palette.AccentCyan, TextAlignmentOptions.Center);
            sub.characterSpacing = 10f;
            SetAnchorPosSize(sub.rectTransform, new Vector2(0.5f, 0.555f), new Vector2(0.5f, 0.555f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 42f));

            _titlePrompt = CreateText("TitlePrompt", TitlePanel, "CHOOSE YOUR GAME MODE", 20, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Center);
            _titlePrompt.characterSpacing = 4f;
            SetAnchorPosSize(_titlePrompt.rectTransform, new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 36f));

            var offlineBtn = CreateButton("OfflineModeButton", TitlePanel, "OFFLINE AI", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 24, () => _onPlayMode?.Invoke(GameMode.OfflineAI));
            SetAnchorPosSize(offlineBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.5f), new Vector2(-240f, 0f), new Vector2(220f, 66f));

            var arenaBtn = CreateButton("ArenaModeButton", TitlePanel, "ARENA MULTIPLAYER", Palette.AccentCyan, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 20, () => _onPlayMode?.Invoke(GameMode.ArenaMultiplayer));
            SetAnchorPosSize(arenaBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.43f), new Vector2(0.5f, 0.5f), new Vector2(240f, 0f), new Vector2(220f, 66f));

            var shopBtn = CreateButton("TitleShopButton", TitlePanel, "SKINS & VIP", Palette.AccentGold, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 22, () => _onOpenShop?.Invoke(ShopTab.Skins));
            SetAnchorPosSize(shopBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.37f), new Vector2(0.5f, 0.37f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(220f, 66f));

            var settingsBtn = CreateButton("TitleSettingsButton", TitlePanel, "SETTINGS", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 22, () => _onOpenSettings?.Invoke());
            SetAnchorPosSize(settingsBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.37f), new Vector2(0.5f, 0.37f), new Vector2(0.5f, 0.5f), new Vector2(240f, 0f), new Vector2(220f, 66f));

            var privacyBtn = CreateButton("TitlePrivacyButton", TitlePanel, "PRIVACY POLICY", Palette.PanelCard, Palette.SecondaryHover, Palette.PanelDark, Palette.MutedText, 17, () => _onOpenLegal?.Invoke(LegalTab.Privacy));
            SetAnchorPosSize(privacyBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.285f), new Vector2(0.5f, 0.285f), new Vector2(0.5f, 0.5f), new Vector2(-125f, 0f), new Vector2(220f, 42f));

            var termsBtn = CreateButton("TitleTermsButton", TitlePanel, "TERMS OF SERVICE", Palette.PanelCard, Palette.SecondaryHover, Palette.PanelDark, Palette.MutedText, 17, () => _onOpenLegal?.Invoke(LegalTab.Terms));
            SetAnchorPosSize(termsBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.285f), new Vector2(0.5f, 0.285f), new Vector2(0.5f, 0.5f), new Vector2(125f, 0f), new Vector2(230f, 42f));
        }

        private void BuildHudPanel(Transform parent)
        {
            HudPanel = CreateFullRect("HudPanel", parent);

            // Top-Left Territory Progress Card
            var progBorder = CreatePanelImage("ProgressCardBorder", HudPanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: false);
            HudProgressCard = progBorder.rectTransform;
            SetAnchorPosSize(HudProgressCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(390f, 168f));

            var progBg = CreatePanelImage("ProgressCardBg", HudProgressCard, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(progBg.rectTransform, 3f);

            var goalCap = CreateText("GoalCaption", progBg.rectTransform, "TERRITORY  -  GOAL 100%", 19, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Left);
            goalCap.characterSpacing = 1.5f;
            SetAnchorPosSize(goalCap.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(-36f, 28f));

            _hudPercentText = CreateText("PercentValue", progBg.rectTransform, "0.0%", 44, FontStyles.Bold, Palette.AccentCyan, TextAlignmentOptions.Left);
            SetAnchorPosSize(_hudPercentText.rectTransform, new Vector2(0f, 1f), new Vector2(0.6f, 1f), new Vector2(0f, 1f), new Vector2(18f, -44f), new Vector2(0f, 54f));

            _hudKillsText = CreateText("KillsValue", progBg.rectTransform, "0 KILLS", 22, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Right);
            SetAnchorPosSize(_hudKillsText.rectTransform, new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -52f), new Vector2(0f, 38f));

            // Bar track + filled bar (with non-null sprite so Type.Filled renders!)
            var track = CreatePanelImage("BarTrack", progBg.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelDark, raycast: false);
            SetAnchorPosSize(track.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(-36f, 18f));

            _hudProgressBar = CreatePanelImage("BarFill", track.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.AccentCyan, raycast: false);
            _hudProgressBar.type = Image.Type.Filled;
            _hudProgressBar.fillMethod = Image.FillMethod.Horizontal;
            _hudProgressBar.fillOrigin = 0;
            _hudProgressBar.fillAmount = 0f;
            StretchWithPadding(_hudProgressBar.rectTransform, 2f);

            _hudTimerText = CreateText("TimerValue", progBg.rectTransform, "TIME  00:00", 19, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Left);
            SetAnchorPosSize(_hudTimerText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(-36f, 26f));

            // Top-Left Pause button next to Progress Card
            var pauseBtn = CreateButton("PauseButton", HudPanel, "PAUSE", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 20, () => _onPause?.Invoke());
            SetAnchorPosSize(pauseBtn.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(438f, -32f), new Vector2(124f, 48f));

            // Arena Coin counter pill (strictly 4 coins per game)
            var coinPillBorder = CreatePanelImage("HudCoinsBorder", HudPanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: false);
            SetAnchorPosSize(coinPillBorder.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(576f, -32f), new Vector2(180f, 48f));
            var coinPillBg = CreatePanelImage("HudCoinsBg", coinPillBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(coinPillBg.rectTransform, 2f);
            var coinIcon = CreatePanelImage("HudCoinIcon", coinPillBg.rectTransform, ProceduralSprites.Coin, Palette.AccentGold, raycast: false);
            SetAnchorPosSize(coinIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(24f, 24f));
            _hudCoinsText = CreateText("HudCoinsValue", coinPillBg.rectTransform, "COINS  0/4", 18, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Left);
            SetAnchorPosSize(_hudCoinsText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(-50f, 0f));

            // Top-Right Leaderboard Card
            var lbBorder = CreatePanelImage("LeaderboardBorder", HudPanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: false);
            HudLeaderboardCard = lbBorder.rectTransform;
            SetAnchorPosSize(HudLeaderboardCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -32f), new Vector2(336f, 356f));

            var lbBg = CreatePanelImage("LeaderboardBg", HudLeaderboardCard, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(lbBg.rectTransform, 3f);

            _leaderboardTitleText = CreateText("LeaderboardTitle", lbBg.rectTransform, "LEADERBOARD - 8 PLAYERS", 19, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Left);
            _leaderboardTitleText.characterSpacing = 2.5f;
            SetAnchorPosSize(_leaderboardTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(-32f, 28f));

            for (int i = 0; i < 8; i++)
            {
                float yTop = -46f - i * 40f;
                var rowBg = CreatePanelImage($"LbRow_{i}", lbBg.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelCard, raycast: false);
                SetAnchorPosSize(rowBg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, yTop), new Vector2(-24f, 34f));
                _lbRowBgs.Add(rowBg);

                var swatch = CreatePanelImage("Swatch", rowBg.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.AccentCyan, raycast: false);
                SetAnchorPosSize(swatch.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(16f, 16f));
                _lbSwatches.Add(swatch);

                var crown = CreatePanelImage("Crown", rowBg.rectTransform, ProceduralSprites.Crown, Palette.AccentGold, raycast: false);
                SetAnchorPosSize(crown.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(18f, 18f));
                crown.gameObject.SetActive(false);
                _lbCrowns.Add(crown);

                var nameTxt = CreateText("Name", rowBg.rectTransform, "---", 20, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Left);
                SetAnchorPosSize(nameTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(-54f, 0f));
                _lbNames.Add(nameTxt);

                var pctTxt = CreateText("Pct", rowBg.rectTransform, "0.0%", 20, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Right);
                SetAnchorPosSize(pctTxt.rectTransform, new Vector2(0.65f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(0f, 0f));
                _lbPcts.Add(pctTxt);

                // Difficulty label for bots
                var diffTxt = CreateText("Difficulty", rowBg.rectTransform, "", 14, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Left);
                diffTxt.enableAutoSizing = true;
                diffTxt.fontSizeMin = 10;
                diffTxt.fontSizeMax = 14;
                SetAnchorPosSize(diffTxt.rectTransform, new Vector2(0.55f, 0f), new Vector2(0.65f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(-10f, 0f));
                diffTxt.gameObject.SetActive(false);
                _lbDifficultyLabels.Add(diffTxt);
            }

            // Bottom-Left subtle controls hint
            var hintBg = CreatePanelImage("ControlsHintBg", HudPanel, ProceduralSprites.UIRoundedPanel, Palette.WithAlpha(Palette.PanelDark, 0.78f), raycast: false);
            SetAnchorPosSize(hintBg.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 28f), new Vector2(430f, 44f));
            var hintTxt = CreateText("ControlsHint", hintBg.rectTransform, "STEER: MOUSE OR WASD / ARROWS", 17, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Center);
            hintTxt.textWrappingMode = TextWrappingModes.NoWrap;
            StretchWithPadding(hintTxt.rectTransform, 6f);
        }

        private void BuildPausePanel(Transform parent)
        {
            PausePanel = CreateFullRect("PausePanel", parent);
            var dim = CreatePanelImage("Dim", PausePanel, ProceduralSprites.SolidWhite, Palette.WithAlpha(Palette.PanelDark, 0.72f), raycast: true);
            StretchWithPadding(dim.rectTransform, 0f);

            var cardBorder = CreatePanelImage("CardBorder", PausePanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: true);
            SetAnchorPosSize(cardBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 470f));

            var card = CreatePanelImage("Card", cardBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(card.rectTransform, 3f);

            var head = CreateText("PausedTitle", card.rectTransform, "PAUSED", 44, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Center);
            SetAnchorPosSize(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(360f, 56f));

            var resumeBtn = CreateButton("ResumeBtn", card.rectTransform, "RESUME", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 24, () => _onResume?.Invoke());
            SetAnchorPosSize(resumeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(320f, 62f));

            var settingsBtn = CreateButton("SettingsBtn", card.rectTransform, "SETTINGS", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 22, () => _onOpenSettings?.Invoke());
            SetAnchorPosSize(settingsBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -204f), new Vector2(320f, 58f));

            var restartBtn = CreateButton("RestartBtn", card.rectTransform, "RESTART", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 22, () => _onRestart?.Invoke());
            SetAnchorPosSize(restartBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(320f, 58f));

            var titleBtn = CreateButton("TitleBtn", card.rectTransform, "MAIN TITLE", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.MutedText, 20, () => _onReturnTitle?.Invoke());
            SetAnchorPosSize(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -356f), new Vector2(320f, 54f));
        }

        private void BuildSettingsPanel(Transform parent)
        {
            SettingsPanel = CreateFullRect("SettingsPanel", parent);
            var dim = CreatePanelImage("Dim", SettingsPanel, ProceduralSprites.SolidWhite, Palette.WithAlpha(Palette.PanelDark, 0.78f), raycast: true);
            StretchWithPadding(dim.rectTransform, 0f);

            var cardBorder = CreatePanelImage("CardBorder", SettingsPanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: true);
            SetAnchorPosSize(cardBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 470f));

            var card = CreatePanelImage("Card", cardBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(card.rectTransform, 3f);

            var head = CreateText("SettingsTitle", card.rectTransform, "SETTINGS", 40, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Center);
            SetAnchorPosSize(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(400f, 52f));

            (_musicSlider, _musicValText) = CreateSliderRow("MusicRow", card.rectTransform, "MUSIC VOLUME", -110f, AudioSynth.MusicVol, val =>
            {
                _audio?.SetMusicVolume(val);
                if (_musicValText != null) _musicValText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            (_sfxSlider, _sfxValText) = CreateSliderRow("SfxRow", card.rectTransform, "SFX VOLUME", -196f, AudioSynth.SFXVol, val =>
            {
                _audio?.SetSFXVolume(val);
                if (_sfxValText != null) _sfxValText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            var privBtn = CreateButton("SettingsPrivacyBtn", card.rectTransform, "PRIVACY POLICY", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 18, () => _onOpenLegal?.Invoke(LegalTab.Privacy));
            SetAnchorPosSize(privBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-115f, 114f), new Vector2(215f, 48f));

            var termsBtn = CreateButton("SettingsTermsBtn", card.rectTransform, "TERMS", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 18, () => _onOpenLegal?.Invoke(LegalTab.Terms));
            SetAnchorPosSize(termsBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(115f, 114f), new Vector2(215f, 48f));

            var backBtn = CreateButton("BackBtn", card.rectTransform, "BACK", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 24, () => _onCloseSettings?.Invoke());
            SetAnchorPosSize(backBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(240f, 58f));
        }

        private void BuildLegalPanel(Transform parent)
        {
            LegalPanel = CreateFullRect("LegalPanel", parent);
            var dim = CreatePanelImage("Dim", LegalPanel, ProceduralSprites.SolidWhite, Palette.WithAlpha(Palette.PanelDark, 0.84f), raycast: true);
            StretchWithPadding(dim.rectTransform, 0f);

            var cardBorder = CreatePanelImage("CardBorder", LegalPanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: true);
            SetAnchorPosSize(cardBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 760f));

            var card = CreatePanelImage("Card", cardBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(card.rectTransform, 3f);

            var head = CreateText("LegalTitle", card.rectTransform, "PRIVACY POLICY & TERMS", 36, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Center);
            SetAnchorPosSize(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(720f, 48f));

            _privacyTabBtn = CreateButton("PrivacyTabBtn", card.rectTransform, "PRIVACY POLICY", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 20, () => ShowLegalTab(LegalTab.Privacy));
            SetAnchorPosSize(_privacyTabBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-150f, -84f), new Vector2(280f, 48f));

            _termsTabBtn = CreateButton("TermsTabBtn", card.rectTransform, "TERMS OF SERVICE", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 20, () => ShowLegalTab(LegalTab.Terms));
            SetAnchorPosSize(_termsTabBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(150f, -84f), new Vector2(280f, 48f));

            // ScrollView (ScrollRect -> Viewport + RectMask2D -> Content + VerticalLayoutGroup + ContentSizeFitter)
            var scrollGo = new GameObject("LegalScrollView", typeof(RectTransform));
            scrollGo.transform.SetParent(card.rectTransform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            SetAnchorPosSize(scrollRt, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(-64f, -252f));

            var scrollBg = scrollGo.AddComponent<Image>();
            scrollBg.sprite = ProceduralSprites.UIRoundedPanel;
            scrollBg.type = Image.Type.Sliced;
            scrollBg.color = Palette.PanelDark;
            scrollBg.raycastTarget = true;

            _legalScrollRect = scrollGo.AddComponent<ScrollRect>();
            _legalScrollRect.horizontal = false;
            _legalScrollRect.vertical = true;
            _legalScrollRect.movementType = ScrollRect.MovementType.Elastic;
            _legalScrollRect.elasticity = 0.1f;
            _legalScrollRect.scrollSensitivity = 32f;

            // Viewport
            var viewportGo = new GameObject("Viewport", typeof(RectTransform));
            viewportGo.transform.SetParent(scrollRt, false);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            SetAnchorPosSize(viewportRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            viewportRt.offsetMin = new Vector2(4f, 4f);
            viewportRt.offsetMax = new Vector2(-20f, -4f);

            var viewportImg = viewportGo.AddComponent<Image>();
            viewportImg.sprite = ProceduralSprites.SolidWhite;
            viewportImg.color = Palette.Clear;
            viewportImg.raycastTarget = true;
            viewportGo.AddComponent<RectMask2D>();

            // Content
            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportRt, false);
            LegalContentRect = contentGo.GetComponent<RectTransform>();
            LegalContentRect.anchorMin = new Vector2(0f, 1f);
            LegalContentRect.anchorMax = new Vector2(1f, 1f);
            LegalContentRect.pivot = new Vector2(0.5f, 1f);
            LegalContentRect.anchoredPosition = Vector2.zero;
            LegalContentRect.sizeDelta = new Vector2(0f, 0f);

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 20, 24);
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _legalBodyText = CreateText("LegalBodyText", LegalContentRect, "", 20, FontStyles.Normal, Palette.NeutralLight, TextAlignmentOptions.TopLeft);
            _legalBodyText.textWrappingMode = TextWrappingModes.Normal;

            // Vertical Scrollbar
            var sbGo = new GameObject("Scrollbar", typeof(RectTransform));
            sbGo.transform.SetParent(scrollRt, false);
            var sbRt = sbGo.GetComponent<RectTransform>();
            SetAnchorPosSize(sbRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(10f, -16f));
            var sbTrack = sbGo.AddComponent<Image>();
            sbTrack.sprite = ProceduralSprites.UIRoundedPanel;
            sbTrack.type = Image.Type.Sliced;
            sbTrack.color = Palette.PanelCard;

            var sbSliding = CreateFullRect("SlidingArea", sbRt);
            var sbHandleImg = CreatePanelImage("Handle", sbSliding, ProceduralSprites.UIRoundedPanel, Palette.AccentCyan, raycast: true);
            StretchWithPadding(sbHandleImg.rectTransform, 0f);

            var scrollbar = sbGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.targetGraphic = sbHandleImg;
            scrollbar.handleRect = sbHandleImg.rectTransform;

            _legalScrollRect.viewport = viewportRt;
            _legalScrollRect.content = LegalContentRect;
            _legalScrollRect.verticalScrollbar = scrollbar;
            _legalScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            _legalScrollRect.verticalScrollbarSpacing = 6f;

            var closeBtn = CreateButton("LegalCloseBtn", card.rectTransform, "CLOSE", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 22, () => _onCloseLegal?.Invoke());
            SetAnchorPosSize(closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(240f, 54f));

            ShowLegalTab(LegalTab.Privacy);
        }

        private void BuildEndedPanel(Transform parent)
        {
            EndedPanel = CreateFullRect("EndedPanel", parent);
            var dim = CreatePanelImage("Dim", EndedPanel, ProceduralSprites.SolidWhite, Palette.WithAlpha(Palette.PanelDark, 0.76f), raycast: true);
            StretchWithPadding(dim.rectTransform, 0f);

            var cardBorder = CreatePanelImage("CardBorder", EndedPanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, raycast: true);
            SetAnchorPosSize(cardBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(650f, 560f));

            var card = CreatePanelImage("Card", cardBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, raycast: false);
            StretchWithPadding(card.rectTransform, 3f);

            _endedTitleText = CreateText("EndedTitle", card.rectTransform, "GAME OVER", 48, FontStyles.Bold, Palette.DangerRed, TextAlignmentOptions.Center);
            SetAnchorPosSize(_endedTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(560f, 62f));

            _endedSubText = CreateText("EndedSub", card.rectTransform, "RUN SUMMARY", 18, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Center);
            _endedSubText.characterSpacing = 3f;
            SetAnchorPosSize(_endedSubText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(540f, 30f));

            _endedCoinsEarnedText = CreateText("EndedCoinsEarned", card.rectTransform, "+0 COINS EARNED", 22, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Center);
            SetAnchorPosSize(_endedCoinsEarnedText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -126f), new Vector2(540f, 34f));

            _endedTerrVal = CreateStatTile(card.rectTransform, "TERRITORY", "0.0%", new Vector2(-135f, 24f));
            _endedPeakVal = CreateStatTile(card.rectTransform, "PEAK AREA", "0.0%", new Vector2(135f, 24f));
            _endedKillsVal = CreateStatTile(card.rectTransform, "ELIMINATIONS", "0", new Vector2(-135f, -82f));
            _endedTimeVal = CreateStatTile(card.rectTransform, "TIME", "00:00", new Vector2(135f, -82f));

            var playAgainBtn = CreateButton("PlayAgainBtn", card.rectTransform, "PLAY AGAIN", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 22, () => _onRestart?.Invoke());
            SetAnchorPosSize(playAgainBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 34f), new Vector2(195f, 58f));

            var shopBtn = CreateButton("EndedShopBtn", card.rectTransform, "SKINS", Palette.AccentGold, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 22, () => _onOpenShop?.Invoke(ShopTab.Skins));
            SetAnchorPosSize(shopBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(15f, 34f), new Vector2(175f, 58f));

            var titleBtn = CreateButton("EndedTitleBtn", card.rectTransform, "TITLE", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 22, () => _onReturnTitle?.Invoke());
            SetAnchorPosSize(titleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(205f, 34f), new Vector2(165f, 58f));
        }

        private void BuildOverlays(Transform parent)
        {
            _milestoneFlash = CreatePanelImage("MilestoneFlash", parent, ProceduralSprites.SolidWhite, Palette.WithAlpha(Palette.AccentGold, 0f), raycast: false);
            StretchWithPadding(_milestoneFlash.rectTransform, 0f);

            var bannerBg = CreatePanelImage("MilestoneBanner", parent, ProceduralSprites.UIRoundedPanel, Palette.WithAlpha(Palette.PanelCard, 0.94f), raycast: false);
            _milestoneBanner = bannerBg.rectTransform;
            SetAnchorPosSize(_milestoneBanner, new Vector2(0.5f, 0.80f), new Vector2(0.5f, 0.80f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 70f));

            _milestoneText = CreateText("MilestoneText", _milestoneBanner, "MEGA CAPTURE!", 30, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Center);
            StretchWithPadding(_milestoneText.rectTransform, 8f);
            _milestoneBanner.localScale = Vector3.zero;
            _milestoneBanner.gameObject.SetActive(false);

            _fadeOverlay = CreatePanelImage("FadeOverlay", parent, ProceduralSprites.SolidWhite, Palette.WithAlpha(Palette.PanelDark, 0f), raycast: false);
            StretchWithPadding(_fadeOverlay.rectTransform, 0f);
        }

        public void ShowLegalTab(LegalTab tab)
        {
            ApplyTabVisual(_privacyTabBtn, tab == LegalTab.Privacy);
            ApplyTabVisual(_termsTabBtn, tab == LegalTab.Terms);

            if (_legalBodyText != null)
            {
                _legalBodyText.text = tab == LegalTab.Privacy ? GetPrivacyPolicyText() : GetTermsOfServiceText();
            }

            if (LegalContentRect != null)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(LegalContentRect);
            }
            if (_legalScrollRect != null)
                _legalScrollRect.verticalNormalizedPosition = 1f;
        }

        private static void ApplyTabVisual(UnityEngine.UI.Button btn, bool active)
        {
            if (btn == null) return;
            btn.colors = new ColorBlock
            {
                normalColor = active ? Palette.ButtonNormal : Palette.SecondaryBtn,
                highlightedColor = active ? Palette.ButtonHover : Palette.SecondaryHover,
                pressedColor = active ? Palette.ButtonPress : Palette.PanelCard,
                selectedColor = active ? Palette.ButtonHover : Palette.SecondaryHover,
                disabledColor = Palette.WithAlpha(Palette.SecondaryBtn, 0.4f),
                colorMultiplier = 1f,
                fadeDuration = 0.1f
            };
            var lbl = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (lbl != null)
                lbl.color = active ? Palette.PanelDark : Palette.NeutralLight;
        }

        private static string GetPrivacyPolicyText()
        {
            string cyanHex = ColorUtility.ToHtmlStringRGB(Palette.AccentCyan);
            string mutedHex = ColorUtility.ToHtmlStringRGB(Palette.MutedText);
            return
                $"<b><color=#{cyanHex}>PRIVACY POLICY</color></b>\n" +
                $"<color=#{mutedHex}>Effective Date: December 2026</color>\n\n" +
                $"<b>1. Overview</b>\n" +
                $"Paper.io 2 Territory Arena is an offline single-player arcade game. We respect your privacy and keep data handling minimal and transparent.\n\n" +
                $"<b>2. Information We Do Not Collect</b>\n" +
                $"• No account registration, names, email addresses, or contact details are requested.\n" +
                $"• No analytics SDKs, advertising trackers, location tracking, or third-party telemetry are included.\n" +
                $"• All rival players in the arena are local AI bots simulated on your device.\n\n" +
                $"<b>3. Local Device State</b>\n" +
                $"Audio volume preferences (Music and SFX levels) and active match state are stored solely in memory on your device during gameplay and are never transmitted over any network.\n\n" +
                $"<b>4. Children's Privacy</b>\n" +
                $"Because this application collects no personal information from any user, it does not knowingly collect data from children under 13 (or the applicable age in your region).\n\n" +
                $"<b>5. Policy Updates</b>\n" +
                $"If future versions introduce online multiplayer, cloud saves, or leaderboards, this Privacy Policy will be updated before those features are enabled.";
        }

        private static string GetTermsOfServiceText()
        {
            string goldHex = ColorUtility.ToHtmlStringRGB(Palette.AccentGold);
            string mutedHex = ColorUtility.ToHtmlStringRGB(Palette.MutedText);
            return
                $"<b><color=#{goldHex}>TERMS OF SERVICE</color></b>\n" +
                $"<color=#{mutedHex}>Effective Date: December 2026</color>\n\n" +
                $"<b>1. Acceptance of Terms</b>\n" +
                $"By launching or playing Paper.io 2 Territory Arena, you agree to these Terms of Service. If you do not agree, please exit the application.\n\n" +
                $"<b>2. License & Permitted Use</b>\n" +
                $"You are granted a personal, non-exclusive, non-transferable, revocable license to play this game for personal, non-commercial entertainment.\n\n" +
                $"<b>3. Restrictions</b>\n" +
                $"You agree not to reverse-engineer, redistribute, or commercially exploit the game binaries or assets except as expressly permitted by applicable law.\n\n" +
                $"<b>4. Gameplay & Availability</b>\n" +
                $"Game rules, arena balance, AI behavior, and scoring mechanics may be adjusted or updated between builds without prior notice.\n\n" +
                $"<b>5. Disclaimer of Warranties</b>\n" +
                $"This software is provided \"AS IS\" without warranties of any kind, express or implied, including merchantability, fitness for a particular purpose, or uninterrupted operation.\n\n" +
                $"<b>6. Limitation of Liability</b>\n" +
                $"To the maximum extent permitted by law, the developers are not liable for any indirect, incidental, or consequential damages arising from your use of the game.";
        }

        public void RefreshTitleWallet()
        {
            if (_titleWalletText == null) return;
            string vipTag = PlayerEconomy.HasActiveMembership ? "  •  VIP" : "";
            _titleWalletText.text = $"{PlayerEconomy.Coins:N0} COINS   •   {PlayerEconomy.Gems:N0} GEMS{vipTag}";
        }

        public void RefreshTitleAccount()
        {
            if (_titleAccountText == null) return;
            if (_auth == null || !_auth.IsSignedIn)
            {
                _titleAccountText.text = "NOT SIGNED IN";
                _titleAccountText.color = Palette.MutedText;
                return;
            }

            string prefix = _auth.Mode switch
            {
                AuthProviderMode.Google => "GOOGLE",
                AuthProviderMode.PlayGames => "PLAY",
                _ => "GUEST"
            };
            _titleAccountText.text = $"{prefix}: {_auth.DisplayName}";
            _titleAccountText.color = _auth.Mode == AuthProviderMode.Guest ? Palette.AccentGold : Palette.AccentCyan;
        }

        public void SetScreen(RunState state, bool settingsOpen, bool legalOpen = false, bool shopOpen = false, bool authOpen = false)
        {
            if (TitlePanel != null) TitlePanel.gameObject.SetActive(state == RunState.Ready && !settingsOpen && !legalOpen && !shopOpen && !authOpen);
            if (HudPanel != null) HudPanel.gameObject.SetActive(state == RunState.Running || state == RunState.Paused);
            if (PausePanel != null) PausePanel.gameObject.SetActive(state == RunState.Paused && !settingsOpen && !legalOpen && !shopOpen && !authOpen);
            if (SettingsPanel != null) SettingsPanel.gameObject.SetActive(settingsOpen && !legalOpen && !shopOpen && !authOpen);
            if (LegalPanel != null) LegalPanel.gameObject.SetActive(legalOpen && !shopOpen && !authOpen);
            if (ShopView != null && ShopView.RootPanel != null) ShopView.RootPanel.gameObject.SetActive(shopOpen && !authOpen);
            if (AuthView != null && AuthView.RootPanel != null) AuthView.RootPanel.gameObject.SetActive(authOpen);
            if (EndedPanel != null) EndedPanel.gameObject.SetActive((state == RunState.Won || state == RunState.Lost) && !legalOpen && !shopOpen && !authOpen);

            if (state == RunState.Ready)
            {
                RefreshTitleWallet();
                RefreshTitleAccount();
            }

            if (settingsOpen && !legalOpen && !shopOpen && !authOpen && _musicSlider != null && _sfxSlider != null)
            {
                _musicSlider.SetValueWithoutNotify(AudioSynth.MusicVol);
                _sfxSlider.SetValueWithoutNotify(AudioSynth.SFXVol);
                if (_musicValText != null) _musicValText.text = $"{Mathf.RoundToInt(AudioSynth.MusicVol * 100f)}%";
                if (_sfxValText != null) _sfxValText.text = $"{Mathf.RoundToInt(AudioSynth.SFXVol * 100f)}%";
            }
        }

        public void SetLeaderboardModeLabel(GameMode mode)
        {
            if (_leaderboardTitleText == null) return;
            _leaderboardTitleText.text = mode == GameMode.ArenaMultiplayer
                ? "LIVE ARENA - 8 PLAYERS"
                : "OFFLINE AI - 7 BOTS";
        }

        public void SetArenaStatus(string status)
        {
            if (_titlePrompt == null) return;
            _titlePrompt.text = string.IsNullOrEmpty(status) ? "CHOOSE YOUR GAME MODE" : status.ToUpperInvariant();
        }

        public void UpdateTitlePulse(float unscaledTime)
        {
            if (_titlePrompt == null || !TitlePanel.gameObject.activeInHierarchy) return;
            float alpha = 0.52f + 0.48f * (0.5f + 0.5f * Mathf.Sin(unscaledTime * Mathf.PI * 2f / 1.6f));
            _titlePrompt.color = Palette.WithAlpha(Palette.NeutralLight, alpha);
        }

        public void UpdateHud(float percent, int kills, float elapsedSeconds, IReadOnlyList<LeaderboardEntry> leaderboard, bool instant = false, int coinsCaptured = 0)
        {
            if (!instant && Mathf.Abs(percent - _displayedPercent) > 0.05f && gameObject.activeInHierarchy)
            {
                if (_barTween != null) StopCoroutine(_barTween);
                _barTween = StartCoroutine(TweenPercentBar(_displayedPercent, percent));
            }
            else
            {
                if (_barTween != null) { StopCoroutine(_barTween); _barTween = null; }
                _displayedPercent = percent;
                if (_hudPercentText != null) _hudPercentText.text = $"{percent:0.0}%";
                if (_hudProgressBar != null) _hudProgressBar.fillAmount = Mathf.Clamp01(percent / 100f);
            }

            if (_hudKillsText != null)
                _hudKillsText.text = kills == 1 ? "1 KILL" : $"{kills} KILLS";

            if (_hudCoinsText != null)
                _hudCoinsText.text = $"COINS  {coinsCaptured}/{ArenaCoinManager.CoinsPerMatch}";

            if (_hudTimerText != null)
            {
                int secs = Mathf.FloorToInt(elapsedSeconds);
                _hudTimerText.text = $"TIME  {secs / 60:00}:{secs % 60:00}";
            }

            if (leaderboard != null && _lbRowBgs.Count >= 8)
            {
                for (int i = 0; i < 8; i++)
                {
                    bool valid = i < leaderboard.Count;
                    _lbRowBgs[i].gameObject.SetActive(valid);
                    if (!valid) continue;

                    var entry = leaderboard[i];
                    _lbSwatches[i].color = entry.Swatch;
                    _lbCrowns[i].gameObject.SetActive(entry.HasCrown);
                    _lbNames[i].text = entry.Name;
                    _lbPcts[i].text = $"{entry.Percent:0.0}%";

                    // Add difficulty indicator for bots
                    if (_lbDifficultyLabels != null && _lbDifficultyLabels.Count > i && _lbDifficultyLabels[i] != null)
                    {
                        if (!entry.IsHuman)
                        {
                            string diffLabel = GetDifficultyLabel(entry.Difficulty, entry.Archetype);
                            _lbDifficultyLabels[i].text = diffLabel;
                            _lbDifficultyLabels[i].color = GetDifficultyColor(entry.Difficulty);
                            _lbDifficultyLabels[i].gameObject.SetActive(true);
                        }
                        else
                        {
                            _lbDifficultyLabels[i].gameObject.SetActive(false);
                        }
                    }

                    _lbRowBgs[i].color = entry.IsHuman
                        ? Palette.WithAlpha(Palette.AccentCyan, 0.24f)
                        : Palette.PanelCard;
                    _lbNames[i].color = entry.IsHuman ? Palette.AccentCyan : Palette.NeutralLight;
                    _lbPcts[i].color = entry.IsHuman ? Palette.AccentCyan : Palette.NeutralLight;
                }
            }
        }

        private IEnumerator TweenPercentBar(float fromPct, float toPct)
        {
            yield return Ease.Tween(0.30f, p =>
            {
                float val = Mathf.Lerp(fromPct, toPct, Ease.OutCubic(p));
                _displayedPercent = val;
                if (_hudPercentText != null) _hudPercentText.text = $"{val:0.0}%";
                if (_hudProgressBar != null) _hudProgressBar.fillAmount = Mathf.Clamp01(val / 100f);
            }, Ease.Linear, unscaled: false);
            _barTween = null;
        }

        public void ShowEnded(bool won, string reason, float finalPct, float peakPct, int kills, float elapsedSeconds, int coinsCaptured, int coinsEarned)
        {
            if (_endedTitleText != null)
            {
                _endedTitleText.text = won ? "100% CONQUERED!" : "ELIMINATED";
                _endedTitleText.color = won ? Palette.AccentGold : Palette.DangerRed;
            }
            if (_endedSubText != null)
                _endedSubText.text = won ? "ARENA DOMINATION" : (string.IsNullOrEmpty(reason) ? "YOUR TRAIL WAS CUT" : reason);

            if (_endedCoinsEarnedText != null)
            {
                string vipBonus = PlayerEconomy.HasActiveMembership ? " • 2X VIP" : "";
                _endedCoinsEarnedText.text = $"COINS CAPTURED: {coinsCaptured}/{ArenaCoinManager.CoinsPerMatch}  (+{coinsEarned:N0} COINS{vipBonus})";
            }

            if (_endedTerrVal != null) _endedTerrVal.text = $"{finalPct:0.0}%";
            if (_endedPeakVal != null) _endedPeakVal.text = $"{peakPct:0.0}%";
            if (_endedKillsVal != null) _endedKillsVal.text = kills.ToString();
            if (_endedTimeVal != null)
            {
                int s = Mathf.FloorToInt(elapsedSeconds);
                _endedTimeVal.text = $"{s / 60:00}:{s % 60:00}";
            }
        }

        public void TriggerMilestone(string label, Color flashColor)
        {
            if (!gameObject.activeInHierarchy) return;
            if (_milestoneRoutine != null) StopCoroutine(_milestoneRoutine);
            _milestoneRoutine = StartCoroutine(MilestoneRoutine(label, flashColor));
        }

        private IEnumerator MilestoneRoutine(string label, Color flashColor)
        {
            if (_milestoneText != null)
            {
                _milestoneText.text = label;
                _milestoneText.color = flashColor;
            }

            // 0ms Flash
            StartCoroutine(Ease.Tween(0.14f, p =>
            {
                if (_milestoneFlash != null)
                    _milestoneFlash.color = Palette.WithAlpha(flashColor, Mathf.Lerp(0.45f, 0f, Ease.OutCubic(p)));
            }, Ease.Linear, unscaled: true));

            // 50ms Banner In
            yield return new WaitForSecondsRealtime(0.05f);
            if (_milestoneBanner != null)
            {
                _milestoneBanner.gameObject.SetActive(true);
                yield return Ease.Tween(0.32f, p =>
                {
                    if (_milestoneBanner != null)
                        _milestoneBanner.localScale = Vector3.one * Ease.OutBack(p);
                }, Ease.Linear, unscaled: true);
            }

            yield return new WaitForSecondsRealtime(1.1f);

            // Banner Out
            if (_milestoneBanner != null)
            {
                yield return Ease.Tween(0.20f, p =>
                {
                    if (_milestoneBanner != null)
                        _milestoneBanner.localScale = Vector3.one * (1f - Ease.OutCubic(p));
                }, Ease.Linear, unscaled: true);
                _milestoneBanner.gameObject.SetActive(false);
            }
            _milestoneRoutine = null;
        }

        public void CrossFade(Action onMidpoint)
        {
            if (!gameObject.activeInHierarchy)
            {
                onMidpoint?.Invoke();
                return;
            }
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeRoutine(onMidpoint));
        }

        private IEnumerator FadeRoutine(Action onMidpoint)
        {
            yield return Ease.Tween(0.15f, p =>
            {
                if (_fadeOverlay != null)
                    _fadeOverlay.color = Palette.WithAlpha(Palette.PanelDark, Ease.OutCubic(p));
            }, Ease.Linear, unscaled: true);

            onMidpoint?.Invoke();

            yield return Ease.Tween(0.15f, p =>
            {
                if (_fadeOverlay != null)
                    _fadeOverlay.color = Palette.WithAlpha(Palette.PanelDark, 1f - Ease.OutCubic(p));
            }, Ease.Linear, unscaled: true);

            _fadeRoutine = null;
        }

        private string GetDifficultyLabel(BotDifficulty difficulty, BotArchetype archetype)
        {
            string diffPrefix = difficulty switch
            {
                BotDifficulty.Easy => "★",
                BotDifficulty.Medium => "★★",
                BotDifficulty.Hard => "★★★",
                _ => "?"
            };

            string archetypeSuffix = archetype switch
            {
                BotArchetype.Aggressive => " AGGRO",
                BotArchetype.Defensive => " DEF",
                BotArchetype.Expansive => " EXP",
                BotArchetype.Hunter => " HUNT",
                _ => ""
            };

            return diffPrefix + archetypeSuffix;
        }

        private Color GetDifficultyColor(BotDifficulty difficulty)
        {
            return difficulty switch
            {
                BotDifficulty.Easy => Palette.SuccessGreen,
                BotDifficulty.Medium => Palette.AccentGold,
                BotDifficulty.Hard => Palette.DangerRed,
                _ => Palette.MutedText
            };
        }

        private (Slider, TextMeshProUGUI) CreateSliderRow(string name, Transform parent, string label, float yOffset, float initial, Action<float> onChanged)
        {
            var row = CreateFullRect(name, parent);
            SetAnchorPosSize(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, yOffset), new Vector2(460f, 70f));

            var titleTxt = CreateText("Label", row, label, 18, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Left);
            titleTxt.characterSpacing = 2f;
            SetAnchorPosSize(titleTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.75f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 26f));

            var valTxt = CreateText("Value", row, $"{Mathf.RoundToInt(initial * 100f)}%", 18, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Right);
            SetAnchorPosSize(valTxt.rectTransform, new Vector2(0.75f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 26f));

            var sliderGo = new GameObject("Slider", typeof(RectTransform));
            sliderGo.transform.SetParent(row, false);
            var sliderRect = sliderGo.GetComponent<RectTransform>();
            SetAnchorPosSize(sliderRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(0f, 28f));

            var bg = CreatePanelImage("Background", sliderRect, ProceduralSprites.UIRoundedPanel, Palette.PanelDark, raycast: true);
            SetAnchorPosSize(bg.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 14f));

            var fillArea = CreateFullRect("FillArea", sliderRect);
            var fillImg = CreatePanelImage("Fill", fillArea, ProceduralSprites.UIRoundedPanel, Palette.AccentCyan, raycast: false);
            StretchWithPadding(fillImg.rectTransform, 0f);

            var handleArea = CreateFullRect("HandleArea", sliderRect);
            var handleImg = CreatePanelImage("Handle", handleArea, ProceduralSprites.Circle, Palette.NeutralLight, raycast: true);
            SetAnchorPosSize(handleImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));

            var slider = sliderGo.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initial;
            slider.fillRect = fillImg.rectTransform;
            slider.handleRect = handleImg.rectTransform;
            slider.targetGraphic = handleImg;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));

            return (slider, valTxt);
        }

        private TextMeshProUGUI CreateStatTile(Transform parent, string caption, string initialVal, Vector2 centerOffset)
        {
            var tile = CreatePanelImage($"Stat_{caption}", parent, ProceduralSprites.UIRoundedPanel, Palette.PanelCard, raycast: false);
            SetAnchorPosSize(tile.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerOffset, new Vector2(246f, 88f));

            var cap = CreateText("Cap", tile.rectTransform, caption, 15, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Center);
            cap.characterSpacing = 2.5f;
            SetAnchorPosSize(cap.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(-16f, 24f));

            var val = CreateText("Val", tile.rectTransform, initialVal, 34, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Center);
            SetAnchorPosSize(val.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.65f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(-16f, 0f));
            return val;
        }

        private UnityEngine.UI.Button CreateButton(
            string name, Transform parent, string label,
            Color normal, Color hover, Color press, Color textColor, int fontSize, Action onClick)
        {
            var img = CreatePanelImage(name, parent, ProceduralSprites.UIRoundedPanel, Palette.White, raycast: true);
            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.colors = new ColorBlock
            {
                normalColor = normal,
                highlightedColor = hover,
                pressedColor = press,
                selectedColor = hover,
                disabledColor = Palette.WithAlpha(normal, 0.4f),
                colorMultiplier = 1f,
                fadeDuration = 0.12f
            };
            btn.onClick.AddListener(() =>
            {
                _audio?.PlayUiClick();
                onClick?.Invoke();
            });

            var tmp = CreateText("Label", img.rectTransform, label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            tmp.characterSpacing = 2f;
            StretchWithPadding(tmp.rectTransform, 6f);
            return btn;
        }

        private static RectTransform CreateFullRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image CreatePanelImage(string name, Transform parent, Sprite sprite, Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite == ProceduralSprites.UIRoundedPanel ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text, int size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetAnchorPosSize(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        private static void StretchWithPadding(RectTransform rt, float padding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }
    }
}
