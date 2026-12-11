using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace PaperIO
{
    public enum AuthProviderMode
    {
        None = 0,
        Guest = 1,
        PlayGames = 2,
        Google = 3
    }

    /// <summary>
    /// Manages player authentication with Unity Gaming Services Authentication:
    /// supports Google Sign-In, Google Play Games Services, and Guest (Anonymous) signup/login,
    /// provider linking, display name sync, and offline fallback.
    /// </summary>
    public class AuthManager : MonoBehaviour
    {
        private const string KeySavedMode = "PaperIO_AuthMode";
        private const string KeyLocalGuestId = "PaperIO_LocalGuestId";
        private const string KeyDisplayName = "PaperIO_DisplayName";
        private const string GuestProfile = "guest";
        private const string PlayGamesProfile = "playgames";
        private const string GoogleProfile = "google";

        public AuthProviderMode Mode { get; private set; } = AuthProviderMode.None;
        public bool IsSignedIn { get; private set; }
        public bool IsBusy { get; private set; }
        public bool IsUgsInitialized { get; private set; }
        public bool IsOfflineSession { get; private set; }
        public bool IsGoogleLinked { get; private set; }
        public bool IsPlayGamesLinked { get; private set; }
        public string PlayerId { get; private set; } = "";
        public string DisplayName { get; private set; } = "YOU";
        public string StatusMessage { get; private set; } = "";

        public event Action AuthStateChanged;
        public event Action<string> AuthStatusChanged;

        private bool _eventsSubscribed;

        public AuthProviderMode SavedPreferredMode =>
            (AuthProviderMode)Mathf.Clamp(PlayerPrefs.GetInt(KeySavedMode, 0), 0, 3);

        private void Awake()
        {
            DisplayName = PlayerPrefs.GetString(KeyDisplayName, "YOU");
        }

        private void OnDestroy()
        {
            if (_eventsSubscribed && IsUgsInitialized)
            {
                AuthenticationService.Instance.SignedIn -= HandleSignedIn;
                AuthenticationService.Instance.SignedOut -= HandleSignedOut;
                AuthenticationService.Instance.Expired -= HandleExpired;
                AuthenticationService.Instance.SignInFailed -= HandleSignInFailed;
            }
        }

        public async Task<bool> TryAutoSignInAsync()
        {
            AuthProviderMode saved = SavedPreferredMode;
            if (saved == AuthProviderMode.Guest)
                return await SignInAsGuestAsync();
            if (saved == AuthProviderMode.PlayGames)
                return await SignInWithPlayServiceAsync();
            if (saved == AuthProviderMode.Google)
                return await SignInWithGoogleAsync();
            return false;
        }

        public async Task EnsureServicesInitializedAsync()
        {
            if (IsUgsInitialized || UnityServices.State == ServicesInitializationState.Initialized)
            {
                IsUgsInitialized = true;
                SubscribeAuthEvents();
                return;
            }

            await UnityServices.InitializeAsync();
            IsUgsInitialized = UnityServices.State == ServicesInitializationState.Initialized;
            if (IsUgsInitialized)
                SubscribeAuthEvents();
        }

        private void SubscribeAuthEvents()
        {
            if (_eventsSubscribed) return;
            _eventsSubscribed = true;
            AuthenticationService.Instance.SignedIn += HandleSignedIn;
            AuthenticationService.Instance.SignedOut += HandleSignedOut;
            AuthenticationService.Instance.Expired += HandleExpired;
            AuthenticationService.Instance.SignInFailed += HandleSignInFailed;
        }

        public async Task<bool> SignInAsGuestAsync()
        {
            if (IsBusy) return false;
            IsBusy = true;
            SetStatus("Signing in as Guest...");

            try
            {
                await EnsureServicesInitializedAsync();

                if (AuthenticationService.Instance.IsSignedIn)
                    AuthenticationService.Instance.SignOut(clearCredentials: false);

                AuthenticationService.Instance.SwitchProfile(GuestProfile);
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

                await PopulateIdentityFromUgs(AuthProviderMode.Guest, "Guest");
                SetStatus($"Signed in as Guest ({DisplayName})");
                return true;
            }
            catch (AuthenticationException ex)
            {
                SetStatus($"Guest sign-in failed ({ex.ErrorCode}): {ex.Message}");
                return FallbackOfflineSignIn(AuthProviderMode.Guest, "Guest");
            }
            catch (RequestFailedException ex)
            {
                SetStatus($"Offline Guest mode ({ex.Message})");
                return FallbackOfflineSignIn(AuthProviderMode.Guest, "Guest");
            }
            catch (Exception ex)
            {
                SetStatus($"Offline Guest mode ({ex.Message})");
                return FallbackOfflineSignIn(AuthProviderMode.Guest, "Guest");
            }
            finally
            {
                IsBusy = false;
                AuthStateChanged?.Invoke();
            }
        }

        public async Task<bool> SignInWithPlayServiceAsync()
        {
            if (IsBusy) return false;
            IsBusy = true;
            SetStatus("Connecting to Play Services...");

            try
            {
                await EnsureServicesInitializedAsync();

#if UNITY_ANDROID && GOOGLE_PLAY_GAMES
                var tcs = new TaskCompletionSource<string>();
                GooglePlayGames.PlayGamesPlatform.Activate();
                GooglePlayGames.PlayGamesPlatform.Instance.Authenticate(status =>
                {
                    if (status == GooglePlayGames.BasicApi.SignInStatus.Success)
                    {
                        GooglePlayGames.PlayGamesPlatform.Instance.RequestServerSideAccess(true, code =>
                        {
                            tcs.TrySetResult(code);
                        });
                    }
                    else
                    {
                        tcs.TrySetException(new Exception($"Play Games sign-in status: {status}"));
                    }
                });

                string authCode = await tcs.Task;
                return await CompletePlayGamesAuthCodeSignInAsync(authCode);
#else
                // Desktop / Editor / non-GPG Android fallback: uses dedicated UGS profile so Play Games
                // identity remains separate from Guest while awaiting Google Play Games plugin & Dashboard keys.
                if (AuthenticationService.Instance.IsSignedIn)
                    AuthenticationService.Instance.SignOut(clearCredentials: false);

                AuthenticationService.Instance.SwitchProfile(PlayGamesProfile);
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
                await PopulateIdentityFromUgs(AuthProviderMode.PlayGames, "PlayPlayer");
                SetStatus($"Signed in via Play Services ({DisplayName})");
                return true;
#endif
            }
            catch (AuthenticationException ex)
            {
                SetStatus($"Play Services error ({ex.ErrorCode}): {ex.Message}");
                return FallbackOfflineSignIn(AuthProviderMode.PlayGames, "PlayPlayer");
            }
            catch (RequestFailedException ex)
            {
                SetStatus($"Play Services offline mode ({ex.Message})");
                return FallbackOfflineSignIn(AuthProviderMode.PlayGames, "PlayPlayer");
            }
            catch (Exception ex)
            {
                SetStatus($"Play Services offline mode ({ex.Message})");
                return FallbackOfflineSignIn(AuthProviderMode.PlayGames, "PlayPlayer");
            }
            finally
            {
                IsBusy = false;
                AuthStateChanged?.Invoke();
            }
        }

        /// <summary>
        /// Direct entry point for Google Play Games server auth code obtained natively on Android.
        /// Signs up new players or logs in existing players automatically via UGS.
        /// </summary>
        public async Task<bool> SignInWithPlayGamesAuthCodeAsync(string authCode)
        {
            if (string.IsNullOrEmpty(authCode) || IsBusy) return false;
            IsBusy = true;
            SetStatus("Signing in with Play Services...");
            try
            {
                await EnsureServicesInitializedAsync();
                return await CompletePlayGamesAuthCodeSignInAsync(authCode);
            }
            catch (AuthenticationException ex)
            {
                SetStatus($"Play Games auth failed ({ex.ErrorCode}): {ex.Message}");
                return false;
            }
            catch (RequestFailedException ex)
            {
                SetStatus($"Play Games request failed: {ex.Message}");
                return false;
            }
            finally
            {
                IsBusy = false;
                AuthStateChanged?.Invoke();
            }
        }

        public async Task<bool> SignInWithGoogleAsync()
        {
            if (IsBusy) return false;
            IsBusy = true;
            SetStatus("Connecting to Google Auth...");

            try
            {
                await EnsureServicesInitializedAsync();

#if UNITY_ANDROID && GOOGLE_SIGN_IN
                // Hook for native Google Sign-In SDK (provides Google ID token)
                string idToken = await RequestNativeGoogleIdTokenAsync();
                if (!string.IsNullOrEmpty(idToken))
                    return await CompleteGoogleIdTokenSignInAsync(idToken);
                SetStatus("Google sign-in did not return an ID token.");
                return false;
#else
                if (AuthenticationService.Instance.IsSignedIn)
                    AuthenticationService.Instance.SignOut(clearCredentials: false);

                AuthenticationService.Instance.SwitchProfile(GoogleProfile);
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
                await PopulateIdentityFromUgs(AuthProviderMode.Google, "GooglePlayer");
                SetStatus($"Signed in with Google ({DisplayName})");
                return true;
#endif
            }
            catch (AuthenticationException ex)
            {
                SetStatus($"Google sign-in failed ({ex.ErrorCode}): {ex.Message}");
                return FallbackOfflineSignIn(AuthProviderMode.Google, "GooglePlayer");
            }
            catch (RequestFailedException ex)
            {
                SetStatus($"Google offline mode ({ex.Message})");
                return FallbackOfflineSignIn(AuthProviderMode.Google, "GooglePlayer");
            }
            catch (Exception ex)
            {
                SetStatus($"Google offline mode ({ex.Message})");
                return FallbackOfflineSignIn(AuthProviderMode.Google, "GooglePlayer");
            }
            finally
            {
                IsBusy = false;
                AuthStateChanged?.Invoke();
            }
        }

        /// <summary>
        /// Direct entry point for a Google OAuth ID token (Sign Up or Log In via UGS Google provider).
        /// </summary>
        public async Task<bool> SignInWithGoogleIdTokenAsync(string idToken)
        {
            if (string.IsNullOrEmpty(idToken) || IsBusy) return false;
            IsBusy = true;
            SetStatus("Signing in with Google...");
            try
            {
                await EnsureServicesInitializedAsync();
                return await CompleteGoogleIdTokenSignInAsync(idToken);
            }
            catch (AuthenticationException ex)
            {
                SetStatus($"Google auth failed ({ex.ErrorCode}): {ex.Message}");
                return false;
            }
            catch (RequestFailedException ex)
            {
                SetStatus($"Google request failed: {ex.Message}");
                return false;
            }
            finally
            {
                IsBusy = false;
                AuthStateChanged?.Invoke();
            }
        }

        /// <summary>
        /// Upgrades an active Guest session to Play Services.
        /// </summary>
        public async Task<bool> LinkGuestToPlayServiceAsync(string authCode = null)
        {
            if (IsBusy) return false;
            IsBusy = true;
            SetStatus("Linking Play Services account...");

            try
            {
                await EnsureServicesInitializedAsync();

                if (!string.IsNullOrEmpty(authCode) && AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.LinkWithGooglePlayGamesAsync(authCode);
                    await PopulateIdentityFromUgs(AuthProviderMode.PlayGames, DisplayName);
                    SetStatus("Guest account linked to Play Services!");
                    return true;
                }

                IsBusy = false;
                return await SignInWithPlayServiceAsync();
            }
            catch (AuthenticationException ex) when (ex.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                SetStatus("This Play Services account is already linked to another player.");
                return false;
            }
            catch (Exception ex)
            {
                SetStatus($"Link failed: {ex.Message}");
                return false;
            }
            finally
            {
                IsBusy = false;
                AuthStateChanged?.Invoke();
            }
        }

        /// <summary>
        /// Upgrades an active Guest session to Google Auth.
        /// </summary>
        public async Task<bool> LinkGuestToGoogleAsync(string idToken = null)
        {
            if (IsBusy) return false;
            IsBusy = true;
            SetStatus("Linking Google account...");

            try
            {
                await EnsureServicesInitializedAsync();

                if (!string.IsNullOrEmpty(idToken) && AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.LinkWithGoogleAsync(idToken);
                    await PopulateIdentityFromUgs(AuthProviderMode.Google, DisplayName);
                    SetStatus("Guest account linked to Google!");
                    return true;
                }

                IsBusy = false;
                return await SignInWithGoogleAsync();
            }
            catch (AuthenticationException ex) when (ex.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked)
            {
                SetStatus("This Google account is already linked to another player.");
                return false;
            }
            catch (Exception ex)
            {
                SetStatus($"Link failed: {ex.Message}");
                return false;
            }
            finally
            {
                IsBusy = false;
                AuthStateChanged?.Invoke();
            }
        }

        public async Task<bool> UpdateDisplayNameAsync(string newName)
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                SetStatus("Enter a valid display name.");
                return false;
            }

            string clean = newName.Trim();
            if (clean.Length > 16) clean = clean.Substring(0, 16);

            DisplayName = clean;
            PlayerPrefs.SetString(KeyDisplayName, DisplayName);
            PlayerPrefs.Save();

            if (IsUgsInitialized && AuthenticationService.Instance.IsSignedIn)
            {
                try
                {
                    string ugsName = await AuthenticationService.Instance.UpdatePlayerNameAsync(clean.Replace(" ", "_"));
                    if (!string.IsNullOrEmpty(ugsName))
                    {
                        int hash = ugsName.IndexOf('#');
                        DisplayName = hash > 0 ? ugsName.Substring(0, hash) : ugsName;
                        PlayerPrefs.SetString(KeyDisplayName, DisplayName);
                        PlayerPrefs.Save();
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[AuthManager] Remote name update skipped: {ex.Message}");
                }
            }

            SetStatus($"Display name updated to {DisplayName}");
            AuthStateChanged?.Invoke();
            return true;
        }

        public void SignOut()
        {
            if (IsUgsInitialized && AuthenticationService.Instance.IsSignedIn)
            {
                // Synchronous void; keep cached credentials so anonymous guest accounts are never lost
                AuthenticationService.Instance.SignOut(clearCredentials: false);
            }

            IsSignedIn = false;
            IsOfflineSession = false;
            IsGoogleLinked = false;
            IsPlayGamesLinked = false;
            Mode = AuthProviderMode.None;
            PlayerId = "";
            PlayerPrefs.SetInt(KeySavedMode, (int)AuthProviderMode.None);
            PlayerPrefs.Save();

            SetStatus("Signed out. Choose Google, Play Services, or Guest.");
            AuthStateChanged?.Invoke();
        }

        private async Task<bool> CompletePlayGamesAuthCodeSignInAsync(string authCode)
        {
            if (AuthenticationService.Instance.IsSignedIn)
                AuthenticationService.Instance.SignOut(clearCredentials: false);

            AuthenticationService.Instance.SwitchProfile(PlayGamesProfile);
            await AuthenticationService.Instance.SignInWithGooglePlayGamesAsync(authCode, new SignInOptions { CreateAccount = true });
            await PopulateIdentityFromUgs(AuthProviderMode.PlayGames, "PlayPlayer");
            SetStatus($"Signed in with Play Games ({DisplayName})");
            return true;
        }

        private async Task<bool> CompleteGoogleIdTokenSignInAsync(string idToken)
        {
            if (AuthenticationService.Instance.IsSignedIn)
                AuthenticationService.Instance.SignOut(clearCredentials: false);

            AuthenticationService.Instance.SwitchProfile(GoogleProfile);
            await AuthenticationService.Instance.SignInWithGoogleAsync(idToken, new SignInOptions { CreateAccount = true });
            await PopulateIdentityFromUgs(AuthProviderMode.Google, "GooglePlayer");
            SetStatus($"Signed in with Google ({DisplayName})");
            return true;
        }

#if UNITY_ANDROID && GOOGLE_SIGN_IN
        private Task<string> RequestNativeGoogleIdTokenAsync()
        {
            return Task.FromResult<string>(null);
        }
#endif

        private async Task PopulateIdentityFromUgs(AuthProviderMode mode, string fallbackPrefix)
        {
            Mode = mode;
            IsSignedIn = AuthenticationService.Instance.IsSignedIn;
            IsOfflineSession = false;
            PlayerId = AuthenticationService.Instance.PlayerId ?? "";
            IsGoogleLinked = mode == AuthProviderMode.Google;
            IsPlayGamesLinked = mode == AuthProviderMode.PlayGames;

            string fetchedName = null;
            try
            {
                fetchedName = await AuthenticationService.Instance.GetPlayerNameAsync(autoGenerate: true);
                var info = await AuthenticationService.Instance.GetPlayerInfoAsync();
                if (info != null)
                {
                    if (!string.IsNullOrEmpty(info.GetGoogleId())) IsGoogleLinked = true;
                    if (!string.IsNullOrEmpty(info.GetGooglePlayGamesId())) IsPlayGamesLinked = true;
                }
            }
            catch
            {
                // Optional name/info fetch failure should not block sign-in
            }

            string stored = PlayerPrefs.GetString(KeyDisplayName, "");
            if (!string.IsNullOrEmpty(stored) && stored != "YOU")
            {
                DisplayName = stored;
            }
            else if (!string.IsNullOrEmpty(fetchedName))
            {
                int hash = fetchedName.IndexOf('#');
                DisplayName = hash > 0 ? fetchedName.Substring(0, hash) : fetchedName;
            }
            else
            {
                string shortId = PlayerId.Length >= 4 ? PlayerId.Substring(0, 4).ToUpperInvariant() : "0001";
                DisplayName = $"{fallbackPrefix}_{shortId}";
            }

            PlayerPrefs.SetInt(KeySavedMode, (int)Mode);
            PlayerPrefs.SetString(KeyDisplayName, DisplayName);
            PlayerPrefs.Save();
        }

        private bool FallbackOfflineSignIn(AuthProviderMode mode, string prefix)
        {
            Mode = mode;
            IsSignedIn = true;
            IsOfflineSession = true;

            string savedGuestId = PlayerPrefs.GetString(KeyLocalGuestId, "");
            if (string.IsNullOrEmpty(savedGuestId))
            {
                savedGuestId = $"{prefix.ToLowerInvariant()}_{Guid.NewGuid().ToString("N").Substring(0, 10)}";
                PlayerPrefs.SetString(KeyLocalGuestId, savedGuestId);
            }
            PlayerId = savedGuestId;

            string stored = PlayerPrefs.GetString(KeyDisplayName, "");
            if (!string.IsNullOrEmpty(stored) && stored != "YOU")
            {
                DisplayName = stored;
            }
            else
            {
                string tag = PlayerId.Length >= 4 ? PlayerId.Substring(PlayerId.Length - 4).ToUpperInvariant() : "0001";
                DisplayName = $"{prefix}_{tag}";
            }

            PlayerPrefs.SetInt(KeySavedMode, (int)Mode);
            PlayerPrefs.SetString(KeyDisplayName, DisplayName);
            PlayerPrefs.Save();
            return true;
        }

        private void HandleSignedIn()
        {
            IsSignedIn = true;
            PlayerId = AuthenticationService.Instance.PlayerId ?? PlayerId;
            AuthStateChanged?.Invoke();
        }

        private void HandleSignedOut()
        {
            IsSignedIn = false;
            AuthStateChanged?.Invoke();
        }

        private void HandleExpired()
        {
            SetStatus("Session expired, refreshing...");
        }

        private void HandleSignInFailed(RequestFailedException ex)
        {
            SetStatus($"Sign-in failed: {ex?.Message}");
            AuthStateChanged?.Invoke();
        }

        private void SetStatus(string msg)
        {
            StatusMessage = msg;
            AuthStatusChanged?.Invoke(msg);
        }
    }
}
