using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PaperIO
{
    public enum ShopTab
    {
        Skins,
        Gems,
        Membership
    }

    /// <summary>
    /// Tabbed Shop modal for Skins (Ad-unlock, Legendary Coins/Gems, VIP Exclusive),
    /// Gem Packs, and Membership options, plus Rewarded Ad simulation overlay.
    /// </summary>
    public class ShopPanelView : MonoBehaviour
    {
        public RectTransform RootPanel { get; private set; }
        public RectTransform ContentRect { get; private set; }

        private ScrollRect _scrollRect;
        private TextMeshProUGUI _coinsText;
        private TextMeshProUGUI _gemsText;
        private TextMeshProUGUI _vipText;
        private TextMeshProUGUI _statusText;

        private UnityEngine.UI.Button _skinsTabBtn;
        private UnityEngine.UI.Button _gemsTabBtn;
        private UnityEngine.UI.Button _memberTabBtn;
        private UnityEngine.UI.Button _restoreBtn;

        private GameObject _adOverlay;
        private Image _adProgressBar;

        private ShopTab _currentTab = ShopTab.Skins;
        private AudioSynth _audio;
        private IAPManager _iap;
        private RewardedAdService _ads;
        private Action _onClose;
        private Action _onSkinChanged;

        public void Build(
            Transform canvasParent,
            AudioSynth audio,
            IAPManager iap,
            RewardedAdService ads,
            Action onClose,
            Action onSkinChanged)
        {
            _audio = audio;
            _iap = iap;
            _ads = ads;
            _onClose = onClose;
            _onSkinChanged = onSkinChanged;

            BuildPanel(canvasParent);
            BuildAdOverlay(canvasParent);

            PlayerEconomy.Changed += HandleEconomyChanged;
            if (_iap != null)
            {
                _iap.OnProductsUpdated += RefreshIfOpen;
                _iap.OnPurchaseSucceeded += msg => ShowStatus($"UNLOCKED: {msg}", Palette.SuccessGreen);
                _iap.OnPurchaseFailedMessage += msg => ShowStatus(msg, Palette.DangerRed);
                _iap.OnPurchaseDeferredMessage += msg => ShowStatus(msg, Palette.AccentGold);
            }
            if (_ads != null)
            {
                _ads.OnAdOverlayUpdated += UpdateAdOverlay;
            }
        }

        private void OnDestroy()
        {
            PlayerEconomy.Changed -= HandleEconomyChanged;
            if (_ads != null)
                _ads.OnAdOverlayUpdated -= UpdateAdOverlay;
        }

        private void BuildPanel(Transform parent)
        {
            RootPanel = CreateFullRect("ShopPanel", parent);
            var dim = CreateImage("Dim", RootPanel, ProceduralSprites.SolidWhite, Palette.WithAlpha(Palette.PanelDark, 0.86f), true);
            Stretch(dim.rectTransform, 0f);

            var cardBorder = CreateImage("CardBorder", RootPanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, true);
            SetRect(cardBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060f, 820f));

            var card = CreateImage("Card", cardBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, false);
            Stretch(card.rectTransform, 3f);

            // Header row: Title + Currency Chips
            var title = CreateText("ShopTitle", card.rectTransform, "SHOP & SKINS", 36, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Left);
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -22f), new Vector2(340f, 46f));

            // VIP status chip
            var vipBg = CreateImage("VipChip", card.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelCard, false);
            SetRect(vipBg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-420f, -24f), new Vector2(160f, 42f));
            _vipText = CreateText("VipText", vipBg.rectTransform, "FREE TIER", 16, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Center);
            Stretch(_vipText.rectTransform, 4f);

            // Coins chip
            var coinsBg = CreateImage("CoinsChip", card.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelCard, false);
            SetRect(coinsBg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-228f, -24f), new Vector2(180f, 42f));
            _coinsText = CreateText("CoinsText", coinsBg.rectTransform, "100 COINS", 18, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Center);
            Stretch(_coinsText.rectTransform, 4f);

            // Gems chip
            var gemsBg = CreateImage("GemsChip", card.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelCard, false);
            SetRect(gemsBg.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -24f), new Vector2(180f, 42f));
            _gemsText = CreateText("GemsText", gemsBg.rectTransform, "0 GEMS", 18, FontStyles.Bold, Palette.AccentCyan, TextAlignmentOptions.Center);
            Stretch(_gemsText.rectTransform, 4f);

            // Tabs
            _skinsTabBtn = CreateButton("SkinsTabBtn", card.rectTransform, "SKINS", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 20, () => ShowTab(ShopTab.Skins));
            SetRect(_skinsTabBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-270f, -96f), new Vector2(250f, 48f));

            _gemsTabBtn = CreateButton("GemsTabBtn", card.rectTransform, "GEMS", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 20, () => ShowTab(ShopTab.Gems));
            SetRect(_gemsTabBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(250f, 48f));

            _memberTabBtn = CreateButton("MembershipTabBtn", card.rectTransform, "MEMBERSHIP", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 20, () => ShowTab(ShopTab.Membership));
            SetRect(_memberTabBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(270f, -96f), new Vector2(250f, 48f));

            // ScrollView (ScrollRect -> Viewport + RectMask2D -> Content + VLG + ContentSizeFitter)
            var scrollGo = new GameObject("ShopScrollView", typeof(RectTransform));
            scrollGo.transform.SetParent(card.rectTransform, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            SetRect(scrollRt, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(-64f, -264f));

            var scrollBg = scrollGo.AddComponent<Image>();
            scrollBg.sprite = ProceduralSprites.UIRoundedPanel;
            scrollBg.type = Image.Type.Sliced;
            scrollBg.color = Palette.PanelDark;
            scrollBg.raycastTarget = true;

            _scrollRect = scrollGo.AddComponent<ScrollRect>();
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Elastic;
            _scrollRect.elasticity = 0.1f;
            _scrollRect.scrollSensitivity = 34f;

            var viewportGo = new GameObject("Viewport", typeof(RectTransform));
            viewportGo.transform.SetParent(scrollRt, false);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            Stretch(viewportRt, 0f);
            viewportRt.offsetMin = new Vector2(4f, 4f);
            viewportRt.offsetMax = new Vector2(-20f, -4f);
            var viewportImg = viewportGo.AddComponent<Image>();
            viewportImg.sprite = ProceduralSprites.SolidWhite;
            viewportImg.color = Palette.Clear;
            viewportImg.raycastTarget = true;
            viewportGo.AddComponent<RectMask2D>();

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportRt, false);
            ContentRect = contentGo.GetComponent<RectTransform>();
            ContentRect.anchorMin = new Vector2(0f, 1f);
            ContentRect.anchorMax = new Vector2(1f, 1f);
            ContentRect.pivot = new Vector2(0.5f, 1f);
            ContentRect.anchoredPosition = Vector2.zero;
            ContentRect.sizeDelta = Vector2.zero;

            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 16, 16);
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Scrollbar
            var sbGo = new GameObject("Scrollbar", typeof(RectTransform));
            sbGo.transform.SetParent(scrollRt, false);
            var sbRt = sbGo.GetComponent<RectTransform>();
            SetRect(sbRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(10f, -16f));
            var sbTrack = sbGo.AddComponent<Image>();
            sbTrack.sprite = ProceduralSprites.UIRoundedPanel;
            sbTrack.type = Image.Type.Sliced;
            sbTrack.color = Palette.PanelCard;

            var sbSliding = CreateFullRect("SlidingArea", sbRt);
            var sbHandle = CreateImage("Handle", sbSliding, ProceduralSprites.UIRoundedPanel, Palette.AccentCyan, true);
            Stretch(sbHandle.rectTransform, 0f);

            var scrollbar = sbGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.targetGraphic = sbHandle;
            scrollbar.handleRect = sbHandle.rectTransform;

            _scrollRect.viewport = viewportRt;
            _scrollRect.content = ContentRect;
            _scrollRect.verticalScrollbar = scrollbar;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            _scrollRect.verticalScrollbarSpacing = 6f;

            // Status line + Footer buttons
            _statusText = CreateText("ShopStatus", card.rectTransform, "", 18, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Left);
            SetRect(_statusText.rectTransform, new Vector2(0f, 0f), new Vector2(0.55f, 0f), new Vector2(0f, 0f), new Vector2(32f, 28f), new Vector2(0f, 40f));

            _restoreBtn = CreateButton("RestorePurchasesBtn", card.rectTransform, "RESTORE PURCHASES", Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 17, () => _iap?.RestorePurchases());
            SetRect(_restoreBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-248f, 22f), new Vector2(230f, 52f));

            var closeBtn = CreateButton("ShopCloseBtn", card.rectTransform, "CLOSE", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 22, () => _onClose?.Invoke());
            SetRect(closeBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-32f, 22f), new Vector2(200f, 52f));

            RootPanel.gameObject.SetActive(false);
        }

        private void BuildAdOverlay(Transform parent)
        {
            _adOverlay = new GameObject("RewardedAdOverlay", typeof(RectTransform));
            _adOverlay.transform.SetParent(parent, false);
            var rt = _adOverlay.GetComponent<RectTransform>();
            Stretch(rt, 0f);

            var dim = _adOverlay.AddComponent<Image>();
            dim.sprite = ProceduralSprites.SolidWhite;
            dim.color = Palette.WithAlpha(Palette.PanelDark, 0.92f);
            dim.raycastTarget = true;

            var boxBorder = CreateImage("AdBoxBorder", rt, ProceduralSprites.UIRoundedPanel, Palette.AccentGold, true);
            SetRect(boxBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 240f));

            var box = CreateImage("AdBox", boxBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, false);
            Stretch(box.rectTransform, 3f);

            var head = CreateText("AdTitle", box.rectTransform, "SPONSORED REWARD AD", 28, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Center);
            SetRect(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(460f, 44f));

            var sub = CreateText("AdSub", box.rectTransform, "Unlocking your skin reward...", 20, FontStyles.Normal, Palette.MutedText, TextAlignmentOptions.Center);
            SetRect(sub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(460f, 34f));

            var track = CreateImage("AdBarTrack", box.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelDark, false);
            SetRect(track.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(440f, 22f));

            _adProgressBar = CreateImage("AdBarFill", track.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.AccentCyan, false);
            _adProgressBar.type = Image.Type.Filled;
            _adProgressBar.fillMethod = Image.FillMethod.Horizontal;
            _adProgressBar.fillOrigin = 0;
            _adProgressBar.fillAmount = 0f;
            Stretch(_adProgressBar.rectTransform, 2f);

            _adOverlay.SetActive(false);
        }

        private void UpdateAdOverlay(bool visible, float progress)
        {
            if (_adOverlay != null) _adOverlay.SetActive(visible);
            if (_adProgressBar != null) _adProgressBar.fillAmount = progress;
        }

        public void Open(ShopTab tab)
        {
            if (RootPanel != null) RootPanel.gameObject.SetActive(true);
            ShowStatus("", Palette.AccentGold);
            ShowTab(tab);
        }

        public void ShowTab(ShopTab tab)
        {
            _currentTab = tab;
            ApplyTabVisual(_skinsTabBtn, tab == ShopTab.Skins);
            ApplyTabVisual(_gemsTabBtn, tab == ShopTab.Gems);
            ApplyTabVisual(_memberTabBtn, tab == ShopTab.Membership);

            if (_restoreBtn != null)
                _restoreBtn.gameObject.SetActive(tab != ShopTab.Skins);

            RefreshHeader();
            RebuildContent();
        }

        private void HandleEconomyChanged()
        {
            RefreshIfOpen();
            _onSkinChanged?.Invoke();
        }

        private void RefreshIfOpen()
        {
            if (RootPanel == null || !RootPanel.gameObject.activeInHierarchy) return;
            RefreshHeader();
            RebuildContent();
        }

        private void RefreshHeader()
        {
            if (_coinsText != null) _coinsText.text = $"{PlayerEconomy.Coins:N0} COINS";
            if (_gemsText != null) _gemsText.text = $"{PlayerEconomy.Gems:N0} GEMS";
            if (_vipText != null)
            {
                switch (PlayerEconomy.ActiveMembership)
                {
                    case MembershipTier.VipWeekly:
                        _vipText.text = "VIP WEEKLY";
                        _vipText.color = Palette.AccentGold;
                        break;
                    case MembershipTier.VipMonthly:
                        _vipText.text = "VIP MONTHLY";
                        _vipText.color = Palette.AccentGold;
                        break;
                    case MembershipTier.ProPass:
                        _vipText.text = "PRO PASS";
                        _vipText.color = Palette.AccentCyan;
                        break;
                    default:
                        _vipText.text = "FREE TIER";
                        _vipText.color = Palette.MutedText;
                        break;
                }
            }
        }

        private void RebuildContent()
        {
            if (ContentRect == null) return;

            // Destroy existing children before repopulating (ugui-scrollview-setup.md)
            for (int i = ContentRect.childCount - 1; i >= 0; i--)
                Destroy(ContentRect.GetChild(i).gameObject);

            if (_currentTab == ShopTab.Skins) BuildSkinsRows();
            else if (_currentTab == ShopTab.Gems) BuildGemsRows();
            else BuildMembershipRows();

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(ContentRect);
            if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
        }

        private void BuildSkinsRows()
        {
            string equipped = PlayerEconomy.SelectedSkinId;
            for (int i = 0; i < SkinCatalog.AllSkins.Length; i++)
            {
                var skin = SkinCatalog.AllSkins[i];
                bool unlocked = PlayerEconomy.IsSkinUnlocked(skin.Id);
                bool isEquipped = unlocked && equipped == skin.Id;

                var row = CreateRowContainer($"SkinRow_{skin.Id}", 104f, isEquipped);

                // Skin preview icon
                var rimIcon = CreateImage("PreviewRim", row, ProceduralSprites.UIRoundedPanel, skin.Colors.Rim, false);
                SetRect(rimIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(68f, 68f));
                var bodyIcon = CreateImage("PreviewBody", rimIcon.rectTransform, ProceduralSprites.UIRoundedPanel, skin.Colors.Body, false);
                Stretch(bodyIcon.rectTransform, 5f);
                var embSprite = SkinCatalog.GetEmblemSprite(skin.Emblem);
                if (embSprite != null)
                {
                    var embImg = CreateImage("Emblem", bodyIcon.rectTransform, embSprite, Palette.WithAlpha(skin.Colors.Rim, 0.95f), false);
                    SetRect(embImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(32f, 32f));
                }

                // Name + Rarity + Subtitle
                Color badgeCol = skin.UnlockType == SkinUnlockType.LegendaryCoinsOrGems
                    ? Palette.AccentGold
                    : (skin.UnlockType == SkinUnlockType.Membership ? Palette.AccentCyan : Palette.MutedText);

                var nameTxt = CreateText("Name", row, $"{skin.DisplayName}   <size=15><color=#{ColorUtility.ToHtmlStringRGB(badgeCol)}>[{skin.RarityTag}]</color></size>", 22, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Left);
                SetRect(nameTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.58f, 1f), new Vector2(0f, 1f), new Vector2(102f, -16f), new Vector2(-102f, 34f));

                string desc = GetSkinDescription(skin, unlocked);
                var descTxt = CreateText("Desc", row, desc, 17, FontStyles.Normal, Palette.MutedText, TextAlignmentOptions.Left);
                SetRect(descTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.58f, 1f), new Vector2(0f, 1f), new Vector2(102f, -54f), new Vector2(-102f, 32f));

                // Right-side action button(s)
                if (unlocked)
                {
                    if (isEquipped)
                    {
                        var eqBtn = CreateButton("EquippedBtn", row, "EQUIPPED", Palette.PanelDark, Palette.PanelDark, Palette.PanelDark, Palette.AccentCyan, 18, null);
                        eqBtn.interactable = false;
                        SetRect(eqBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(170f, 52f));
                    }
                    else
                    {
                        string idCopy = skin.Id;
                        var eqBtn = CreateButton("EquipBtn", row, "EQUIP", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 18, () =>
                        {
                            PlayerEconomy.SelectSkin(idCopy);
                            ShowStatus($"Equipped {skin.DisplayName}", Palette.AccentCyan);
                        });
                        SetRect(eqBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(170f, 52f));
                    }
                }
                else if (skin.UnlockType == SkinUnlockType.RewardedAd)
                {
                    int watched = PlayerEconomy.GetAdWatchCount(skin.Id);
                    string idCopy = skin.Id;
                    string label = PlayerEconomy.HasActiveMembership
                        ? "UNLOCK (VIP)"
                        : $"WATCH AD ({watched}/{skin.AdsRequired})";
                    var adBtn = CreateButton("WatchAdBtn", row, label, Palette.AccentGold, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 17, () =>
                    {
                        _ads?.ShowRewardedAdForSkin(idCopy, () =>
                        {
                            if (PlayerEconomy.RecordAdWatch(idCopy, out bool unlockedNow))
                            {
                                ShowStatus(unlockedNow ? $"Unlocked {skin.DisplayName}!" : $"Ad watched for {skin.DisplayName}", Palette.SuccessGreen);
                            }
                        });
                    });
                    SetRect(adBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(210f, 52f));
                }
                else if (skin.UnlockType == SkinUnlockType.LegendaryCoinsOrGems)
                {
                    string idCopy = skin.Id;
                    bool canCoins = PlayerEconomy.Coins >= skin.CoinCost;
                    bool canGems = PlayerEconomy.Gems >= skin.GemCost;

                    var coinBtn = CreateButton("BuyCoinsBtn", row, $"{skin.CoinCost:N0} COINS",
                        canCoins ? Palette.AccentGold : Palette.SecondaryBtn,
                        canCoins ? Palette.ButtonHover : Palette.SecondaryHover,
                        Palette.ButtonPress,
                        canCoins ? Palette.PanelDark : Palette.MutedText,
                        16, () =>
                        {
                            if (PlayerEconomy.TryUnlockWithCoins(idCopy))
                                ShowStatus($"Unlocked {skin.DisplayName}!", Palette.SuccessGreen);
                            else
                                ShowStatus($"Need {skin.CoinCost:N0} Coins — capture arena coins (4 per game)!", Palette.DangerRed);
                        });
                    SetRect(coinBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-176f, 0f), new Vector2(150f, 52f));

                    var gemBtn = CreateButton("BuyGemsBtn", row, $"{skin.GemCost} GEMS",
                        canGems ? Palette.ButtonNormal : Palette.SecondaryBtn,
                        canGems ? Palette.ButtonHover : Palette.SecondaryHover,
                        Palette.ButtonPress,
                        canGems ? Palette.PanelDark : Palette.MutedText,
                        16, () =>
                        {
                            if (PlayerEconomy.TryUnlockWithGems(idCopy))
                                ShowStatus($"Unlocked {skin.DisplayName}!", Palette.SuccessGreen);
                            else
                            {
                                ShowStatus("Not enough Gems — check Gems shop!", Palette.AccentGold);
                                ShowTab(ShopTab.Gems);
                            }
                        });
                    SetRect(gemBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(146f, 52f));
                }
                else if (skin.UnlockType == SkinUnlockType.Membership)
                {
                    var vipBtn = CreateButton("GetVipBtn", row, "GET VIP", Palette.AccentCyan, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 18, () => ShowTab(ShopTab.Membership));
                    SetRect(vipBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(170f, 52f));
                }
            }
        }

        private void BuildGemsRows()
        {
            var infoRow = CreateRowContainer("GemSourceNotice", 56f, false);
            var infoTxt = CreateText("GemNoticeTxt", infoRow, "GEMS ARE EARNED ONLY VIA TOP-UP PACKS OR VIP MEMBERSHIP", 17, FontStyles.Bold, Palette.AccentCyan, TextAlignmentOptions.Center);
            Stretch(infoTxt.rectTransform, 8f);

            for (int i = 0; i < StoreCatalog.Products.Length; i++)
            {
                var p = StoreCatalog.Products[i];
                if (p.IsMembership) continue;

                var row = CreateRowContainer($"GemRow_{p.Id}", 104f, false);

                var badge = CreateImage("GemIcon", row, ProceduralSprites.EmblemDiamond, Palette.AccentCyan, false);
                SetRect(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(48f, 48f));

                var nameTxt = CreateText("Title", row, $"{p.Title}   <size=15><color=#{ColorUtility.ToHtmlStringRGB(Palette.AccentGold)}>[{p.Badge}]</color></size>", 22, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Left);
                SetRect(nameTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, 1f), new Vector2(92f, -16f), new Vector2(-92f, 34f));

                var descTxt = CreateText("Desc", row, p.Description, 18, FontStyles.Normal, Palette.MutedText, TextAlignmentOptions.Left);
                SetRect(descTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, 1f), new Vector2(92f, -54f), new Vector2(-92f, 32f));

                string pid = p.Id;
                string price = _iap != null ? _iap.GetDisplayPrice(pid) : p.FallbackPrice;
                var buyBtn = CreateButton("BuyGemBtn", row, $"BUY  {price}", Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 19, () => _iap?.Buy(pid));
                SetRect(buyBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(210f, 54f));
            }
        }

        private void BuildMembershipRows()
        {
            for (int i = 0; i < StoreCatalog.Products.Length; i++)
            {
                var p = StoreCatalog.Products[i];
                if (!p.IsMembership) continue;

                bool isActive = PlayerEconomy.ActiveMembership == p.MembershipGranted;
                var row = CreateRowContainer($"MemberRow_{p.Id}", 118f, isActive);

                var crown = CreateImage("VipCrown", row, ProceduralSprites.Crown, Palette.AccentGold, false);
                SetRect(crown.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(48f, 48f));

                var nameTxt = CreateText("Title", row, $"{p.Title}   <size=15><color=#{ColorUtility.ToHtmlStringRGB(Palette.AccentGold)}>[{p.Badge}]</color></size>", 23, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Left);
                SetRect(nameTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, 1f), new Vector2(88f, -16f), new Vector2(-88f, 36f));

                var descTxt = CreateText("Desc", row, p.Description, 17, FontStyles.Normal, Palette.MutedText, TextAlignmentOptions.Left);
                descTxt.textWrappingMode = TextWrappingModes.Normal;
                SetRect(descTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, 1f), new Vector2(88f, -56f), new Vector2(-88f, 44f));

                string pid = p.Id;
                string price = _iap != null ? _iap.GetDisplayPrice(pid) : p.FallbackPrice;
                if (isActive)
                {
                    var activeBtn = CreateButton("ActiveBtn", row, "ACTIVE", Palette.PanelDark, Palette.PanelDark, Palette.PanelDark, Palette.SuccessGreen, 19, null);
                    activeBtn.interactable = false;
                    SetRect(activeBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(220f, 54f));
                }
                else
                {
                    string verb = p.Type == UnityEngine.Purchasing.ProductType.Subscription ? "JOIN" : "BUY";
                    var joinBtn = CreateButton("JoinMemberBtn", row, $"{verb}  {price}", Palette.AccentGold, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 18, () => _iap?.Buy(pid));
                    SetRect(joinBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(220f, 54f));
                }
            }
        }

        private RectTransform CreateRowContainer(string name, float height, bool highlight)
        {
            var border = CreateImage(name, ContentRect, ProceduralSprites.UIRoundedPanel, highlight ? Palette.AccentCyan : Palette.PanelBorder, false);
            var le = border.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var inner = CreateImage("Inner", border.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelCard, false);
            Stretch(inner.rectTransform, 2f);
            return inner.rectTransform;
        }

        private static string GetSkinDescription(SkinDefinition skin, bool unlocked)
        {
            if (unlocked) return "Unlocked — tap Equip to wear in arena";
            switch (skin.UnlockType)
            {
                case SkinUnlockType.RewardedAd:
                    return $"Watch {skin.AdsRequired} rewarded ad(s) to unlock";
                case SkinUnlockType.LegendaryCoinsOrGems:
                    return $"Unlock with {skin.CoinCost:N0} Coins or {skin.GemCost} Gems";
                case SkinUnlockType.Membership:
                    return "Included with any VIP Membership or Pro Pass";
                default:
                    return "Starter skin";
            }
        }

        private void ShowStatus(string message, Color color)
        {
            if (_statusText == null) return;
            _statusText.text = message;
            _statusText.color = color;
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

        private UnityEngine.UI.Button CreateButton(string name, Transform parent, string label, Color normal, Color hover, Color press, Color textColor, int fontSize, Action onClick)
        {
            var img = CreateImage(name, parent, ProceduralSprites.UIRoundedPanel, Palette.White, true);
            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.colors = new ColorBlock
            {
                normalColor = normal,
                highlightedColor = hover,
                pressedColor = press,
                selectedColor = hover,
                disabledColor = Palette.WithAlpha(normal, 0.5f),
                colorMultiplier = 1f,
                fadeDuration = 0.1f
            };
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    _audio?.PlayUiClick();
                    onClick.Invoke();
                });
            }

            var tmp = CreateText("Label", img.rectTransform, label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            Stretch(tmp.rectTransform, 6f);
            return btn;
        }

        private static RectTransform CreateFullRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            Stretch(rt, 0f);
            return rt;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color, bool raycast)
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

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, float padding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }
    }
}
