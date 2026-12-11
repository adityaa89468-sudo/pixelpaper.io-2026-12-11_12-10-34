using System;
using System.Collections;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using Unity.Netcode.Transports.UTP;

namespace PaperIO
{
    public class ArenaSessionManager : MonoBehaviour
    {
        public const int ArenaMaxPlayers = 8;

        public string SessionCode { get; private set; } = "";
        public string Status { get; private set; } = "";
        public bool IsConnected => NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient;

        public event Action<string> StatusChanged;
        public event Action Connected;

        private ISession _session;
        private AuthManager _auth;
        private bool _connecting;

        public void Initialize(AuthManager auth)
        {
            _auth = auth;
            EnsureNetworkManager();
        }

        private void EnsureNetworkManager()
        {
            if (NetworkManager.Singleton != null) return;

            var networkGo = new GameObject("NetworkManager");
            networkGo.transform.SetParent(transform, false);
            networkGo.AddComponent<UnityTransport>();
            networkGo.AddComponent<NetworkManager>();
        }

        public async Task QuickJoinAsync()
        {
            if (_connecting) return;
            _connecting = true;

            try
            {
                SetStatus("Connecting to Unity Multiplayer...");

                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();

                if (_auth != null && !_auth.IsSignedIn)
                    await _auth.SignInAsGuestAsync();

                var prefab = Resources.Load<GameObject>("ArenaNetworkPlayer");
                if (prefab == null)
                    throw new Exception("ArenaNetworkPlayer prefab is missing.");

                if (NetworkManager.Singleton != null)
                {
                    NetworkManager.Singleton.NetworkConfig.PlayerPrefab = prefab;
                    NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
                }

                var options = new SessionOptions
                {
                    Name = "PaperIO Arena",
                    MaxPlayers = ArenaMaxPlayers,
                    IsPrivate = false
                }.WithRelayNetwork();

                var quickJoin = new QuickJoinOptions
                {
                    CreateSession = true
                };

                _session = await MultiplayerService.Instance.MatchmakeSessionAsync(quickJoin, options);
                SessionCode = _session.Code ?? "";
                SetStatus(string.IsNullOrEmpty(SessionCode)
                    ? "Arena connected"
                    : $"Arena connected - CODE: {SessionCode}");
                Connected?.Invoke();
            }
            catch (Exception ex)
            {
                SetStatus($"Arena connection failed: {ex.Message}");
            }
            finally
            {
                _connecting = false;
            }
        }

        public async Task LeaveAsync()
        {
            try
            {
                if (_session != null)
                {
                    await _session.LeaveAsync();
                    _session = null;
                }
            }
            catch (Exception ex)
            {
                SetStatus($"Leave failed: {ex.Message}");
                return;
            }

            SessionCode = "";
            SetStatus("");
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsConnectedClient)
                SetStatus("Disconnected from arena");
        }

        private void SetStatus(string status)
        {
            Status = status;
            StatusChanged?.Invoke(status);
        }
    }
}
