using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PaperIO
{
    /// <summary>
    /// Authentication and Player Account modal supporting Play Services sign-in,
    /// Guest (anonymous) sign-in, Guest-to-Play link, display name editing, and Sign Out.
    /// </summary>
    public class AuthPanelView : MonoBehaviour
    {
        public RectTransform RootPanel { get; private set; }

        private GameObject _signedOutGroup;
        private GameObject _signedInGroup;

        private TextMeshProUGUI _headerText;
        private TextMeshProUGUI _subHeaderText;
        private TextMeshProUGUI _statusText;

        private TextMeshProUGUI _providerBadgeText;
        private TextMeshProUGUI _playerIdText;
        private TextMeshProUGUI _linkedInfoText;
        private TMP_InputField _nameInput;

        private UnityEngine.UI.Button _googleBtn;
        private UnityEngine.UI.Button _playServicesBtn;
        private UnityEngine.UI.Button _guestBtn;
        private UnityEngine.UI.Button _linkGoogleBtn;
        private UnityEngine.UI.Button _linkPlayBtn;
        private UnityEngine.UI.Button _signOutBtn;
        private UnityEngine.UI.Button _closeBtn;

        private AuthManager _auth;
        private AudioSynth _audio;
        private Action _onClose;

        public void Build(Transform canvasParent, AuthManager auth, AudioSynth audio, Action onClose)
        {
            _auth = auth;
            _audio = audio;
            _onClose = onClose;

            BuildPanel(canvasParent);

            if (_auth != null)
            {
                _auth.AuthStateChanged += RefreshView;
                _auth.AuthStatusChanged += HandleStatusChanged;
            }
        }

        private void OnDestroy()
        {
            if (_auth != null)
            {
                _auth.AuthStateChanged -= RefreshView;
                _auth.AuthStatusChanged -= HandleStatusChanged;
            }
        }

        private void BuildPanel(Transform parent)
        {
            RootPanel = CreateFullRect("AuthPanel", parent);
            var dim = CreateImage("Dim", RootPanel, ProceduralSprites.SolidWhite, Palette.WithAlpha(Palette.PanelDark, 0.86f), true);
            Stretch(dim.rectTransform, 0f);

            var cardBorder = CreateImage("CardBorder", RootPanel, ProceduralSprites.UIRoundedPanel, Palette.PanelBorder, true);
            SetRect(cardBorder.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 590f));

            var card = CreateImage("Card", cardBorder.rectTransform, ProceduralSprites.UIRoundedPanel, Palette.PanelBg, false);
            Stretch(card.rectTransform, 3f);

            _headerText = CreateText("AuthTitle", card.rectTransform, "PLAYER SIGN IN", 38, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Center);
            SetRect(_headerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(560f, 48f));

            _subHeaderText = CreateText("AuthSub", card.rectTransform, "Sign up or log in with Google, Play Services, or Guest", 18, FontStyles.Normal, Palette.MutedText, TextAlignmentOptions.Center);
            SetRect(_subHeaderText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(580f, 30f));

            // Signed-out container
            _signedOutGroup = CreateFullRect("SignedOutGroup", card.rectTransform).gameObject;

            _googleBtn = CreateButton("GoogleSignInBtn", _signedOutGroup.transform, "SIGN IN WITH GOOGLE",
                Palette.NeutralLight, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 21, OnGoogleClicked);
            SetRect(_googleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 56f), new Vector2(460f, 64f));
            AddProviderLogo("GoogleLogo", _googleBtn.GetComponent<RectTransform>(), "G", Palette.AccentGold);

            _playServicesBtn = CreateButton("PlayServicesBtn", _signedOutGroup.transform, "SIGN IN WITH PLAY SERVICES",
                Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 21, OnPlayServicesClicked);
            SetRect(_playServicesBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(460f, 64f));
            AddProviderLogo("PlayLogo", _playServicesBtn.GetComponent<RectTransform>(), "P", Palette.AccentCyan);

            _guestBtn = CreateButton("GuestSignInBtn", _signedOutGroup.transform, "CONTINUE AS GUEST",
                Palette.SecondaryBtn, Palette.SecondaryHover, Palette.PanelCard, Palette.NeutralLight, 20, OnGuestClicked);
            SetRect(_guestBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -104f), new Vector2(460f, 60f));
            AddProviderLogo("GuestLogo", _guestBtn.GetComponent<RectTransform>(), "GUEST", Palette.AccentGold);

            // Signed-in container
            _signedInGroup = CreateFullRect("SignedInGroup", card.rectTransform).gameObject;

            var badgeBg = CreateImage("ProviderBadge", _signedInGroup.transform, ProceduralSprites.UIRoundedPanel, Palette.PanelCard, false);
            SetRect(badgeBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(380f, 38f));
            _providerBadgeText = CreateText("ProviderText", badgeBg.rectTransform, "GUEST ACCOUNT", 17, FontStyles.Bold, Palette.AccentGold, TextAlignmentOptions.Center);
            Stretch(_providerBadgeText.rectTransform, 4f);

            var idCard = CreateImage("IdCard", _signedInGroup.transform, ProceduralSprites.UIRoundedPanel, Palette.PanelDark, false);
            SetRect(idCard.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(520f, 42f));
            _playerIdText = CreateText("PlayerIdText", idCard.rectTransform, "ID: ---", 15, FontStyles.Normal, Palette.MutedText, TextAlignmentOptions.Center);
            Stretch(_playerIdText.rectTransform, 6f);

            _linkedInfoText = CreateText("LinkedInfoText", _signedInGroup.transform, "", 15, FontStyles.Bold, Palette.AccentCyan, TextAlignmentOptions.Center);
            SetRect(_linkedInfoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -222f), new Vector2(520f, 26f));

            // Display Name row
            var nameLabel = CreateText("NameCap", _signedInGroup.transform, "DISPLAY NAME", 15, FontStyles.Bold, Palette.MutedText, TextAlignmentOptions.Left);
            SetRect(nameLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -256f), new Vector2(520f, 24f));

            _nameInput = CreateInputField(_signedInGroup.transform, new Vector2(-82f, -284f), new Vector2(356f, 52f));
            var saveNameBtn = CreateButton("SaveNameBtn", _signedInGroup.transform, "SAVE NAME",
                Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 17, OnSaveNameClicked);
            SetRect(saveNameBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(184f, -284f), new Vector2(152f, 52f));

            _linkGoogleBtn = CreateButton("LinkGoogleBtn", _signedInGroup.transform, "LINK GOOGLE",
                Palette.NeutralLight, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 17, OnLinkGoogleClicked);
            SetRect(_linkGoogleBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-132f, 108f), new Vector2(250f, 52f));

            _linkPlayBtn = CreateButton("LinkPlayBtn", _signedInGroup.transform, "LINK PLAY SERVICES",
                Palette.AccentGold, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 17, OnLinkPlayClicked);
            SetRect(_linkPlayBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(132f, 108f), new Vector2(250f, 52f));

            _signOutBtn = CreateButton("SignOutBtn", _signedInGroup.transform, "SIGN OUT",
                Palette.DangerRed, Palette.ButtonHover, Palette.ButtonPress, Palette.NeutralLight, 18, OnSignOutClicked);
            SetRect(_signOutBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-132f, 32f), new Vector2(250f, 54f));

            _closeBtn = CreateButton("CloseAuthBtn", _signedInGroup.transform, "CONTINUE",
                Palette.ButtonNormal, Palette.ButtonHover, Palette.ButtonPress, Palette.PanelDark, 20, () => _onClose?.Invoke());
            SetRect(_closeBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(132f, 32f), new Vector2(250f, 54f));

            _statusText = CreateText("AuthStatus", card.rectTransform, "", 16, FontStyles.Bold, Palette.AccentCyan, TextAlignmentOptions.Center);
            _statusText.textWrappingMode = TextWrappingModes.Normal;
            SetRect(_statusText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(540f, 44f));

            RootPanel.gameObject.SetActive(false);
        }

        public void Open()
        {
            if (RootPanel != null) RootPanel.gameObject.SetActive(true);
            RefreshView();
        }

        public void RefreshView()
        {
            if (_auth == null || RootPanel == null) return;

            bool signedIn = _auth.IsSignedIn;
            bool busy = _auth.IsBusy;

            if (_signedOutGroup != null) _signedOutGroup.SetActive(!signedIn);
            if (_signedInGroup != null) _signedInGroup.SetActive(signedIn);

            if (_headerText != null)
                _headerText.text = signedIn ? "PLAYER ACCOUNT" : "PLAYER SIGN IN";
            if (_subHeaderText != null)
                _subHeaderText.text = signedIn
                    ? "Manage your identity and display name"
                    : "Sign up or log in with Google, Play Services, or Guest";

            if (_statusText != null)
                _statusText.rectTransform.anchoredPosition = new Vector2(0f, signedIn ? 180f : 36f);

            if (_googleBtn != null) _googleBtn.interactable = !busy;
            if (_playServicesBtn != null) _playServicesBtn.interactable = !busy;
            if (_guestBtn != null) _guestBtn.interactable = !busy;

            if (signedIn)
            {
                if (_providerBadgeText != null)
                {
                    string modeLabel = _auth.Mode switch
                    {
                        AuthProviderMode.Google => "GOOGLE ACCOUNT",
                        AuthProviderMode.PlayGames => "PLAY SERVICES ACCOUNT",
                        _ => "GUEST ACCOUNT"
                    };
                    if (_auth.IsOfflineSession) modeLabel += " (OFFLINE)";
                    _providerBadgeText.text = modeLabel;
                    _providerBadgeText.color = _auth.Mode == AuthProviderMode.Guest ? Palette.AccentGold : Palette.AccentCyan;
                }

                if (_playerIdText != null)
                    _playerIdText.text = $"PLAYER ID: {_auth.PlayerId}";

                if (_linkedInfoText != null)
                {
                    if (_auth.IsGoogleLinked && _auth.IsPlayGamesLinked)
                        _linkedInfoText.text = "LINKED: GOOGLE + PLAY SERVICES";
                    else if (_auth.IsGoogleLinked)
                        _linkedInfoText.text = "LINKED PROVIDER: GOOGLE AUTH";
                    else if (_auth.IsPlayGamesLinked)
                        _linkedInfoText.text = "LINKED PROVIDER: PLAY SERVICES";
                    else
                        _linkedInfoText.text = "GUEST SESSION — LINK AN ACCOUNT TO SAVE";
                    _linkedInfoText.color = (_auth.IsGoogleLinked || _auth.IsPlayGamesLinked) ? Palette.AccentCyan : Palette.MutedText;
                }

                if (_nameInput != null && !_nameInput.isFocused)
                    _nameInput.SetTextWithoutNotify(_auth.DisplayName);

                bool showLinkGoogle = !_auth.IsGoogleLinked;
                bool showLinkPlay = !_auth.IsPlayGamesLinked;
                if (_linkGoogleBtn != null)
                {
                    _linkGoogleBtn.gameObject.SetActive(showLinkGoogle);
                    _linkGoogleBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(showLinkPlay ? -132f : 0f, 108f);
                }
                if (_linkPlayBtn != null)
                {
                    _linkPlayBtn.gameObject.SetActive(showLinkPlay);
                    _linkPlayBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(showLinkGoogle ? 132f : 0f, 108f);
                }
            }

            HandleStatusChanged(_auth.StatusMessage);
        }

        private void HandleStatusChanged(string msg)
        {
            if (_statusText == null) return;
            _statusText.text = msg ?? "";
        }

        private async void OnGoogleClicked()
        {
            if (_auth == null) return;
            bool ok = await _auth.SignInWithGoogleAsync();
            if (ok) _onClose?.Invoke();
        }

        private async void OnPlayServicesClicked()
        {
            if (_auth == null) return;
            bool ok = await _auth.SignInWithPlayServiceAsync();
            if (ok) _onClose?.Invoke();
        }

        private async void OnGuestClicked()
        {
            if (_auth == null) return;
            bool ok = await _auth.SignInAsGuestAsync();
            if (ok) _onClose?.Invoke();
        }

        private async void OnLinkGoogleClicked()
        {
            if (_auth == null) return;
            await _auth.LinkGuestToGoogleAsync();
        }

        private async void OnLinkPlayClicked()
        {
            if (_auth == null) return;
            await _auth.LinkGuestToPlayServiceAsync();
        }

        private async void OnSaveNameClicked()
        {
            if (_auth == null || _nameInput == null) return;
            await _auth.UpdateDisplayNameAsync(_nameInput.text);
        }

        private void OnSignOutClicked()
        {
            _auth?.SignOut();
        }

        private void AddProviderLogo(string name, RectTransform parent, string text, Color color)
        {
            var logoBg = CreateImage(name + "Bg", parent, ProceduralSprites.Circle, Palette.PanelDark, false);
            SetRect(logoBg.rectTransform,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(12f, 0f),
                new Vector2(text == "GUEST" ? 70f : 44f, 44f));
            var logo = CreateText(name, logoBg.rectTransform, text, text == "GUEST" ? 13 : 22, FontStyles.Bold, color, TextAlignmentOptions.Center);
            Stretch(logo.rectTransform, 2f);
        }

        private TMP_InputField CreateInputField(Transform parent, Vector2 topCenterOffset, Vector2 size)
        {
            var bg = CreateImage("NameInputBg", parent, ProceduralSprites.UIRoundedPanel, Palette.PanelDark, true);
            SetRect(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), topCenterOffset, size);

            var viewport = CreateFullRect("TextArea", bg.rectTransform);
            viewport.offsetMin = new Vector2(14f, 6f);
            viewport.offsetMax = new Vector2(-14f, -6f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var ph = CreateText("Placeholder", viewport, "Enter display name...", 19, FontStyles.Normal, Palette.MutedText, TextAlignmentOptions.Left);
            Stretch(ph.rectTransform, 0f);

            var txt = CreateText("Text", viewport, "", 20, FontStyles.Bold, Palette.NeutralLight, TextAlignmentOptions.Left);
            Stretch(txt.rectTransform, 0f);

            var input = bg.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = viewport;
            input.textComponent = txt;
            input.placeholder = ph;
            input.characterLimit = 16;
            input.targetGraphic = bg;
            return input;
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
            btn.onClick.AddListener(() =>
            {
                _audio?.PlayUiClick();
                onClick?.Invoke();
            });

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
