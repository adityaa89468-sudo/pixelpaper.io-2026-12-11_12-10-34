using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Netcode;

namespace PaperIO
{
    public enum GameMode
    {
        OfflineAI,
        ArenaMultiplayer
    }

    public enum RunState
    {
        Ready,
        Running,
        Paused,
        Won,
        Lost
    }

    /// <summary>
    /// Single owner of Paper.io 2 match state, entity spawning, collision resolution,
    /// Cinemachine camera rig, hit-stop, and shell orchestration.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public const float WinThresholdPercent = 99.0f;
        public const int BotCount = 7;

        public static bool AutoStartOnReload;
        public static GameMode AutoStartMode = GameMode.OfflineAI;
        public GameMode CurrentMode { get; private set; } = GameMode.OfflineAI;

        public RunState State { get; private set; } = RunState.Ready;
        public event Action<RunState> StateChanged;

        public TerritoryGrid Grid => _grid;
        public PaperAgent Player => _player;
        public PlayerInputController InputController => _input;
        public GameUI UI => _ui;
        public AudioSynth Audio => _audio;
        public VfxManager Vfx => _vfx;
        public IAPManager IAP => _iap;
        public RewardedAdService Ads => _ads;
        public AuthManager Auth => _auth;
        public ArenaCoinManager CoinManager => _coins;
        public ArenaSessionManager ArenaSession => _arenaSession;
        public CinemachineCamera GameplayVCam => _vcam;

        public float PlayerPercent { get; private set; }
        public float PeakPercent { get; private set; }
        public float RunElapsed { get; private set; }
        public bool SettingsOpen { get; private set; }
        public bool LegalOpen { get; private set; }
        public bool ShopOpen { get; private set; }
        public bool AuthOpen { get; private set; }

        private TerritoryGrid _grid;
        private VfxManager _vfx;
        private AudioSynth _audio;
        private IAPManager _iap;
        private RewardedAdService _ads;
        private AuthManager _auth;
        private ArenaCoinManager _coins;
        private ArenaSessionManager _arenaSession;
        private PlayerInputController _input;
        private GameUI _ui;
        private Camera _mainCam;
        private CinemachineCamera _vcam;
        private CinemachineImpulseSource _impulseSource;
        private Transform _titlePanTarget;

        private PaperAgent _player;
        private readonly List<PaperAgent> _agents = new List<PaperAgent>();
        private readonly List<BotBrain> _bots = new List<BotBrain>();
        private readonly List<LeaderboardEntry> _leaderboardCache = new List<LeaderboardEntry>(8);
        private readonly List<Vector2> _avoidSpawnCache = new List<Vector2>(8);

        private float _botRespawnTimer;
        private float _uiRefreshTimer;
        private int _currentLeaderId;
        private int _nextMilestonePct = 25;
        private int _preCaptureOwnerAtPlayer;
        private Coroutine _hitStopRoutine;
        private bool _autoStartRequested;
        private float _arenaRespawnTimer;

        // Difficulty distribution for bots
        private BotDifficulty[] _botDifficulties;
        private BotArchetype[] _botArchetypes;

        private void Awake()
        {
            _autoStartRequested = AutoStartOnReload;
            AutoStartOnReload = false;
            if (_autoStartRequested)
                CurrentMode = AutoStartMode;

            BootstrapSystems();
        }

        private void Start()
        {
            if (_autoStartRequested)
            {
                if (_auth != null && _auth.SavedPreferredMode != AuthProviderMode.None)
                    _ = AutoResumeAuthAsync();
                BeginMatchImmediate();
            }
            else
            {
                EnterTitleBackdrop();
                if (_auth != null && _auth.SavedPreferredMode != AuthProviderMode.None)
                    _ = AutoResumeAuthAsync();
                else
                    OpenAuth();
            }
        }

        private void OnDestroy()
        {
            if (_auth != null)
                _auth.AuthStateChanged -= OnAuthStateChanged;
        }

        private void BootstrapSystems()
        {
            Time.timeScale = 1f;

            _mainCam = Camera.main;
            if (_mainCam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                _mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            _mainCam.orthographic = true;
            _mainCam.orthographicSize = 10.5f;
            _mainCam.backgroundColor = Palette.VoidBg;
            _mainCam.clearFlags = CameraClearFlags.SolidColor;
            _mainCam.transform.position = new Vector3(0f, 0f, -10f);

            if (_mainCam.GetComponent<CinemachineBrain>() == null)
                _mainCam.gameObject.AddComponent<CinemachineBrain>();

            // Cinemachine 3.x / 6.x 2D follow camera with Position Composer + Impulse Listener
            var vcamGo = new GameObject("GameplayVCam");
            vcamGo.transform.SetParent(transform, false);
            _vcam = vcamGo.AddComponent<CinemachineCamera>();
            _vcam.Lens.OrthographicSize = 10.5f;
            _vcam.Lens.NearClipPlane = 0.1f;
            _vcam.Lens.FarClipPlane = 100f;

            var composer = vcamGo.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 10f;
            composer.Damping = new Vector3(0.45f, 0.45f, 0f);
            composer.Composition.DeadZone.Enabled = true;
            composer.Composition.DeadZone.Size = new Vector2(0.1f, 0.1f);
            composer.Lookahead.Enabled = true;
            composer.Lookahead.Time = 0.55f;
            composer.Lookahead.Smoothing = 4f;
            composer.Lookahead.IgnoreY = false;

            var listener = vcamGo.AddComponent<CinemachineImpulseListener>();
            listener.Gain = 1.0f;

            _impulseSource = gameObject.AddComponent<CinemachineImpulseSource>();
            _impulseSource.DefaultVelocity = new Vector3(0.32f, 0.32f, 0f);

            _titlePanTarget = new GameObject("TitlePanTarget").transform;
            _titlePanTarget.SetParent(transform, false);

            var gridGo = new GameObject("TerritoryGrid");
            gridGo.transform.SetParent(transform, false);
            _grid = gridGo.AddComponent<TerritoryGrid>();
            _grid.Initialize();

            var vfxGo = new GameObject("VfxManager");
            vfxGo.transform.SetParent(transform, false);
            _vfx = vfxGo.AddComponent<VfxManager>();
            _vfx.Initialize();

            var audioGo = new GameObject("AudioSynth");
            audioGo.transform.SetParent(transform, false);
            _audio = audioGo.AddComponent<AudioSynth>();
            _audio.Initialize();

            var iapGo = new GameObject("IAPManager");
            iapGo.transform.SetParent(transform, false);
            _iap = iapGo.AddComponent<IAPManager>();

            var adsGo = new GameObject("RewardedAdService");
            adsGo.transform.SetParent(transform, false);
            _ads = adsGo.AddComponent<RewardedAdService>();

            var authGo = new GameObject("AuthManager");
            authGo.transform.SetParent(transform, false);
            _auth = authGo.AddComponent<AuthManager>();
            _auth.AuthStateChanged += OnAuthStateChanged;

            var coinGo = new GameObject("ArenaCoinManager");
            coinGo.transform.SetParent(transform, false);
            _coins = coinGo.AddComponent<ArenaCoinManager>();

            var arenaGo = new GameObject("ArenaSessionManager");
            arenaGo.transform.SetParent(transform, false);
            _arenaSession = arenaGo.AddComponent<ArenaSessionManager>();
            _arenaSession.Initialize(_auth);
            _arenaSession.StatusChanged += OnArenaStatusChanged;
            _arenaSession.Connected += OnArenaConnected;

            _input = gameObject.AddComponent<PlayerInputController>();

            var uiGo = new GameObject("GameUI");
            uiGo.transform.SetParent(transform, false);
            _ui = uiGo.AddComponent<GameUI>();
            _ui.Initialize(
                _mainCam,
                _audio,
                _iap,
                _ads,
                _auth,
                onPlay: StartRun,
                onPlayMode: StartMode,
                onResume: ResumeRun,
                onPause: PauseRun,
                onRestart: RestartRun,
                onReturnTitle: ReturnToTitle,
                onOpenSettings: OpenSettings,
                onCloseSettings: CloseSettings,
                onOpenLegal: OpenLegal,
                onCloseLegal: CloseLegal,
                onOpenShop: OpenShop,
                onCloseShop: CloseShop,
                onSkinChanged: ApplySelectedSkinToPlayer,
                onOpenAuth: OpenAuth,
                onCloseAuth: CloseAuth);

            CreateContenderPool();
        }

        private void CreateContenderPool()
        {
            _agents.Clear();
            _bots.Clear();

            // Initialize difficulty distribution for 7 bots
            // Mix: 2 Easy, 3 Medium, 2 Hard with varied archetypes
            _botDifficulties = new BotDifficulty[BotCount];
            _botArchetypes = new BotArchetype[BotCount];

            // Define a balanced mix for good gameplay variety
            var difficultyPool = new BotDifficulty[]
            {
                BotDifficulty.Easy,
                BotDifficulty.Easy,
                BotDifficulty.Medium,
                BotDifficulty.Medium,
                BotDifficulty.Medium,
                BotDifficulty.Hard,
                BotDifficulty.Hard
            };

            var archetypePool = new BotArchetype[]
            {
                BotArchetype.Defensive,
                BotArchetype.Balanced,
                BotArchetype.Expansive,
                BotArchetype.Balanced,
                BotArchetype.Aggressive,
                BotArchetype.Hunter,
                BotArchetype.Aggressive
            };

            // Shuffle for variety
            for (int i = 0; i < BotCount; i++)
            {
                int r1 = UnityEngine.Random.Range(i, BotCount);
                int r2 = UnityEngine.Random.Range(i, BotCount);
                (_botDifficulties[i], _botDifficulties[r1]) = (_botDifficulties[r1], _botDifficulties[i]);
                (_botArchetypes[i], _botArchetypes[r2]) = (_botArchetypes[r2], _botArchetypes[i]);
            }

            // Entity 1 = Human Player
            var playerGo = new GameObject("PlayerAgent");
            playerGo.transform.SetParent(transform, false);
            _player = playerGo.AddComponent<PaperAgent>();
            var skin = PlayerEconomy.SelectedSkin;
            string initialName = _auth != null && _auth.IsSignedIn ? _auth.DisplayName : "YOU";
            _player.Initialize(1, initialName, true, skin.Colors, _grid, _vfx, _audio, OnBeforeAgentCapture, OnAgentCaptured);
            _player.ApplySkin(skin);
            _player.gameObject.SetActive(false);
            _agents.Add(_player);

            // Entities 2..8 = AI Bots
            for (int i = 0; i < BotCount; i++)
            {
                var cset = Palette.BotPalettes[i % Palette.BotPalettes.Length];
                var botGo = new GameObject($"BotAgent_{cset.DefaultName}");
                botGo.transform.SetParent(transform, false);
                var agent = botGo.AddComponent<PaperAgent>();
                agent.Initialize(i + 2, cset.DefaultName, false, cset, _grid, _vfx, _audio, OnBeforeAgentCapture, OnAgentCaptured);
                var brain = botGo.AddComponent<BotBrain>();
                brain.Initialize(agent, _grid, _agents, _botDifficulties[i], _botArchetypes[i]);
                agent.gameObject.SetActive(false);
                _agents.Add(agent);
                _bots.Add(brain);
            }
        }

        private void EnterTitleBackdrop()
        {
            Time.timeScale = 1f;
            SettingsOpen = false;
            LegalOpen = false;
            ShopOpen = false;
            AuthOpen = false;
            _audio.SetDucked(false);
            _grid.ResetGrid();
            _coins?.ClearCoins();

            _player.gameObject.SetActive(false);
            for (int i = 0; i < _bots.Count; i++)
            {
                SpawnBot(_agents[i + 1], _bots[i]);
            }

            _titlePanTarget.position = Vector3.zero;
            _vcam.Follow = _titlePanTarget;
            _vcam.ForceCameraPosition(new Vector3(0f, 0f, -10f), Quaternion.identity);

            SetState(RunState.Ready);
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        public void StartRun()
        {
            StartMode(GameMode.OfflineAI);
        }

        public void StartMode(GameMode mode)
        {
            if (State == RunState.Running) return;
            CurrentMode = mode;
            SettingsOpen = false;
            LegalOpen = false;
            ShopOpen = false;
            AuthOpen = false;

            if (CurrentMode == GameMode.ArenaMultiplayer)
            {
                _ui.CrossFade(BeginArenaMatch);
                return;
            }

            _ui.CrossFade(BeginMatchImmediate);
        }

        private async void BeginArenaMatch()
        {
            if (_arenaSession == null) return;
            await _arenaSession.QuickJoinAsync();
        }

        private void OnArenaStatusChanged(string status)
        {
            _ui?.SetArenaStatus(status);
        }

        private void OnArenaConnected()
        {
            BeginMatchImmediate();
        }

        public void BeginMatchImmediate()
        {
            Time.timeScale = 1f;
            SettingsOpen = false;
            LegalOpen = false;
            ShopOpen = false;
            AuthOpen = false;
            _audio.SetDucked(false);
            _grid.ResetGrid();
            _coins?.ClearCoins();

            RunElapsed = 0f;
            PlayerPercent = 0f;
            PeakPercent = 0f;
            _currentLeaderId = 0;
            _nextMilestonePct = 25;
            _botRespawnTimer = 1.5f;
            _arenaRespawnTimer = 0f;

            // Spawn player near center with clean clearance
            Vector2 playerStart = new Vector2(UnityEngine.Random.Range(-4f, 4f), UnityEngine.Random.Range(-4f, 4f));
            ApplySelectedSkinToPlayer();
            _player.SpawnAt(playerStart, Vector2.up);
            _input.Initialize(_player, _mainCam);

            for (int i = 0; i < _bots.Count; i++)
            {
                SpawnBot(_agents[i + 1], _bots[i]);
            }

            _coins.SpawnMatchCoins(playerStart);

            _vcam.Follow = _player.transform;
            _vcam.Lens.OrthographicSize = CurrentMode == GameMode.ArenaMultiplayer ? 16.5f : 10.5f;
            _vcam.ForceCameraPosition(new Vector3(playerStart.x, playerStart.y, -10f), Quaternion.identity);

            SetState(RunState.Running);
            _ui.SetScreen(State, SettingsOpen);
            _ui.SetLeaderboardModeLabel(CurrentMode);
            RefreshHudAndLeader(force: true);
        }

        public void PauseRun()
        {
            if (State != RunState.Running) return;
            Time.timeScale = 0f;
            _audio.SetDucked(true);
            SetState(RunState.Paused);
            _ui.SetScreen(State, SettingsOpen);
        }

        public void ResumeRun()
        {
            if (State != RunState.Paused) return;
            SettingsOpen = false;
            LegalOpen = false;
            Time.timeScale = 1f;
            _audio.SetDucked(false);
            SetState(RunState.Running);
            _ui.SetScreen(State, SettingsOpen, LegalOpen);
        }

        public void OpenSettings()
        {
            SettingsOpen = true;
            LegalOpen = false;
            ShopOpen = false;
            AuthOpen = false;
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        public void CloseSettings()
        {
            SettingsOpen = false;
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        public void OpenLegal(LegalTab tab)
        {
            LegalOpen = true;
            ShopOpen = false;
            AuthOpen = false;
            _ui.ShowLegalTab(tab);
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        public void CloseLegal()
        {
            LegalOpen = false;
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        public void OpenShop(ShopTab tab)
        {
            ShopOpen = true;
            LegalOpen = false;
            SettingsOpen = false;
            AuthOpen = false;
            _ui.ShopView?.Open(tab);
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        public void CloseShop()
        {
            ShopOpen = false;
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        public void OpenAuth()
        {
            AuthOpen = true;
            SettingsOpen = false;
            LegalOpen = false;
            ShopOpen = false;
            _ui.AuthView?.Open();
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        public void CloseAuth()
        {
            if (_auth != null && !_auth.IsSignedIn) return;
            AuthOpen = false;
            _ui.SetScreen(State, SettingsOpen, LegalOpen, ShopOpen, AuthOpen);
        }

        private async Task AutoResumeAuthAsync()
        {
            if (_auth == null) return;
            await _auth.TryAutoSignInAsync();
            OnAuthStateChanged();
        }

        private void OnAuthStateChanged()
        {
            ApplySelectedSkinToPlayer();
            _ui?.RefreshTitleAccount();
        }

        public void ApplySelectedSkinToPlayer()
        {
            if (_player == null) return;
            _player.ApplySkin(PlayerEconomy.SelectedSkin);
            _player.SetDisplayName(_auth != null && _auth.IsSignedIn ? _auth.DisplayName : "YOU");
        }

        public void RestartRun()
        {
            Time.timeScale = 1f;
            _audio.SetDucked(false);
            AutoStartOnReload = true;
            AutoStartMode = CurrentMode;
            _ui.CrossFade(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));
        }

        public void ReturnToTitle()
        {
            Time.timeScale = 1f;
            _audio.SetDucked(false);
            AutoStartOnReload = false;
            if (CurrentMode == GameMode.ArenaMultiplayer)
                _ = _arenaSession?.LeaveAsync();
            _ui.CrossFade(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));
        }

        public void Win()
        {
            if (State != RunState.Running) return;
            SetState(RunState.Won);
            PlayerPercent = 100f;
            PeakPercent = 100f;
            int kills = _player != null ? _player.Kills : 0;
            int captured = _coins != null ? _coins.CoinsCapturedThisMatch : 0;
            int coinsEarned = _coins != null ? _coins.CoinsEarnedThisMatch : 0;
            _audio.PlayMilestone();
            _vfx.SpawnConfettiBurst(_player != null ? _player.Position : Vector2.zero);
            _ui.TriggerMilestone("100% CONQUERED!", Palette.AccentGold);
            _ui.ShowEnded(true, "ARENA DOMINATION", 100f, 100f, kills, RunElapsed, captured, coinsEarned);
            _ui.SetScreen(State, false, false, false);
        }

        public void Lose()
        {
            if (State != RunState.Running) return;
            SetState(RunState.Lost);
            TriggerHitStop(0.065f);
            _impulseSource?.GenerateImpulse(1.2f);
            string reason = _player != null ? _player.LastDeathReason : "ELIMINATED";
            int kills = _player != null ? _player.Kills : 0;
            int captured = _coins != null ? _coins.CoinsCapturedThisMatch : 0;
            int coinsEarned = _coins != null ? _coins.CoinsEarnedThisMatch : 0;
            _ui.ShowEnded(false, reason, PlayerPercent, PeakPercent, kills, RunElapsed, captured, coinsEarned);
            _ui.SetScreen(State, false, false, false);
        }

        /// <summary>
        /// Clean eval/verification helper to jump player territory percent directly without UI guesswork.
        /// </summary>
        public void SetPlayerTerritoryProgressForTest(float targetPct)
        {
            if (targetPct >= WinThresholdPercent)
            {
                Win();
            }
            else
            {
                PlayerPercent = targetPct;
                PeakPercent = Mathf.Max(PeakPercent, targetPct);
                RefreshHudAndLeader(force: true);
            }
        }

        private void Update()
        {
            HandleShellShortcuts();

            if (State == RunState.Ready)
            {
                _ui.UpdateTitlePulse(Time.unscaledTime);

                // Slow 2D backdrop pan (~0.55 units/s) over live AI battle
                float panAngle = Time.unscaledTime * 0.14f;
                _titlePanTarget.position = new Vector3(Mathf.Cos(panAngle) * 5.5f, Mathf.Sin(panAngle * 0.7f) * 3.8f, 0f);

                float titleDt = Mathf.Min(Time.deltaTime, 0.05f);
                TickAgents(titleDt, includeHuman: false);
                TickBotRespawns(titleDt, maxClaimCap: 85f);
                return;
            }

            if (State != RunState.Running) return;

            float dt = Mathf.Min(Time.deltaTime, 0.08f);
            RunElapsed += dt;

            _input.Tick();

            // Fixed substepping prevents frame hitches from tunneling across trails or home edges
            const float maxStep = 0.02f;
            float remaining = dt;
            while (remaining > 0.0001f)
            {
                float step = Mathf.Min(remaining, maxStep);
                remaining -= step;
                TickAgents(step, includeHuman: true);
                ResolveCollisions();
                if (_player != null && !_player.IsAlive) break;
            }

            PruneSwallowedAgents();
            TickBotRespawns(dt, maxClaimCap: 78f);

            if (_coins != null && _coins.Tick(dt, _player, _grid, _vfx, _audio))
                RefreshHudAndLeader(force: true);

            _uiRefreshTimer -= dt;
            if (_uiRefreshTimer <= 0f)
            {
                _uiRefreshTimer = 0.08f;
                RefreshHudAndLeader(force: false);
            }

            if (_player != null && !_player.IsAlive)
            {
                if (CurrentMode == GameMode.ArenaMultiplayer)
                {
                    _arenaRespawnTimer -= dt;
                    if (_arenaRespawnTimer <= 0f)
                    {
                        Vector2 respawn = new Vector2(UnityEngine.Random.Range(-4f, 4f), UnityEngine.Random.Range(-4f, 4f));
                        _player.SpawnAt(respawn, Vector2.up);
                        _vcam.ForceCameraPosition(new Vector3(respawn.x, respawn.y, -10f), Quaternion.identity);
                        _arenaRespawnTimer = 2.5f;
                    }
                }
                else
                {
                    Lose();
                }
            }
            else if (CurrentMode == GameMode.OfflineAI && PlayerPercent >= WinThresholdPercent)
            {
                Win();
            }
        }

        private void HandleShellShortcuts()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (AuthOpen)
            {
                if (kb.escapeKey.wasPressedThisFrame && _auth != null && _auth.IsSignedIn)
                    CloseAuth();
                return;
            }

            if (ShopOpen)
            {
                if (kb.escapeKey.wasPressedThisFrame && (_ads == null || !_ads.IsWatchingAd))
                    CloseShop();
                return;
            }

            if (LegalOpen)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                    CloseLegal();
                return;
            }

            if (State == RunState.Ready && !SettingsOpen)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                    StartRun();
            }
            else if (State == RunState.Running)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
                    PauseRun();
            }
            else if (State == RunState.Paused)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)
                {
                    if (SettingsOpen) CloseSettings();
                    else ResumeRun();
                }
            }
            else if (State == RunState.Won || State == RunState.Lost)
            {
                if (kb.rKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                    RestartRun();
            }
        }

        private void TickAgents(float dt, bool includeHuman)
        {
            if (includeHuman && _player.IsAlive)
                _player.TickMovement(dt);

            for (int i = 0; i < _bots.Count; i++)
            {
                var botAgent = _agents[i + 1];
                if (!botAgent.IsAlive) continue;
                _bots[i].Tick(dt);
                botAgent.TickMovement(dt);
            }
        }

        private void ResolveCollisions()
        {
            for (int a = 0; a < _agents.Count; a++)
            {
                var attacker = _agents[a];
                if (!attacker.IsAlive) continue;

                // 1. Trail cuts (crossing your own trail colour never eliminates you)
                for (int b = 0; b < _agents.Count; b++)
                {
                    var victim = _agents[b];
                    if (!victim.IsAlive || attacker == victim) continue;

                    if (victim.CheckTrailHit(attacker.Position, false))
                    {
                        if (victim.IsHuman)
                        {
                            // Human does not die when their trail is cut: break/reset trail cleanly
                            if (victim.TrailCutGraceTimer <= 0f)
                            {
                                victim.SeverTrail(attacker);
                                _impulseSource?.GenerateImpulse(0.45f);
                            }
                        }
                        else
                        {
                            victim.Die(attacker);
                            if (attacker.IsHuman)
                            {
                                _impulseSource?.GenerateImpulse(0.85f);
                                TriggerHitStop(0.055f);
                            }
                        }
                    }
                }
            }

            // 2. Direct head-to-head body bumps
            float bumpSq = (PaperAgent.BodyCollisionRadius * 1.7f) * (PaperAgent.BodyCollisionRadius * 1.7f);
            for (int i = 0; i < _agents.Count; i++)
            {
                var a = _agents[i];
                if (!a.IsAlive) continue;
                for (int j = i + 1; j < _agents.Count; j++)
                {
                    var b = _agents[j];
                    if (!b.IsAlive) continue;
                    if ((a.Position - b.Position).sqrMagnitude > bumpSq) continue;

                    if (a.IsHuman || b.IsHuman)
                    {
                        var human = a.IsHuman ? a : b;
                        var bot = a.IsHuman ? b : a;
                        int ownerAtHuman = _grid.GetCellOwner(human.Position);

                        if (ownerAtHuman == bot.EntityId)
                        {
                            human.Die(bot, $"CAPTURED IN {bot.DisplayName}'S TERRITORY");
                            _impulseSource?.GenerateImpulse(0.95f);
                        }
                        else if (!human.IsOutsideTerritory ||
                                 (bot.IsOutsideTerritory && _grid.GetCellCount(human.EntityId) >= _grid.GetCellCount(bot.EntityId)))
                        {
                            bot.Die(human);
                            _impulseSource?.GenerateImpulse(0.85f);
                            TriggerHitStop(0.055f);
                        }
                        else if (human.TrailCutGraceTimer <= 0f)
                        {
                            human.SeverTrail(bot);
                            _impulseSource?.GenerateImpulse(0.45f);
                        }
                    }
                    else
                    {
                        bool aHome = !a.IsOutsideTerritory;
                        bool bHome = !b.IsOutsideTerritory;

                        if (aHome && !bHome) b.Die(a);
                        else if (bHome && !aHome) a.Die(b);
                        else if (_grid.GetCellCount(a.EntityId) >= _grid.GetCellCount(b.EntityId)) b.Die(a);
                        else a.Die(b);
                    }
                }
            }
        }

        private void PruneSwallowedAgents()
        {
            for (int i = 0; i < _agents.Count; i++)
            {
                var ag = _agents[i];
                if (!ag.IsAlive || ag.SpawnGraceTimer > 0f) continue;
                if (_grid.GetCellCount(ag.EntityId) <= 0)
                {
                    ag.Die(null, "TERRITORY SWALLOWED");
                }
            }
        }

        private void TickBotRespawns(float dt, float maxClaimCap)
        {
            _botRespawnTimer -= dt;
            if (_botRespawnTimer > 0f) return;
            _botRespawnTimer = 2.0f;

            if (_grid.GetTotalClaimedPercentage() >= maxClaimCap) return;

            for (int i = 0; i < _bots.Count; i++)
            {
                var botAgent = _agents[i + 1];
                if (!botAgent.IsAlive)
                {
                    if (SpawnBot(botAgent, _bots[i]))
                        break; // stagger one bot per interval
                }
            }
        }

        private bool SpawnBot(PaperAgent agent, BotBrain brain)
        {
            _avoidSpawnCache.Clear();
            for (int i = 0; i < _agents.Count; i++)
            {
                if (_agents[i].IsAlive)
                    _avoidSpawnCache.Add(_agents[i].Position);
            }

            if (_grid.TryFindSafeSpawnPoint(_avoidSpawnCache, 6.5f, out Vector2 spawnPos))
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                agent.SpawnAt(spawnPos, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));

                // Find the bot's index to reapply its difficulty/archetype
                int botIndex = _bots.IndexOf(brain);
                if (botIndex >= 0 && botIndex < _botDifficulties.Length)
                {
                    brain.SetDifficulty(_botDifficulties[botIndex], _botArchetypes[botIndex]);
                }
                else
                {
                    brain.RollPersonality();
                }
                return true;
            }
            return false;
        }

        private void OnBeforeAgentCapture(PaperAgent agent)
        {
            if (State != RunState.Running || agent.IsHuman || _player == null || !_player.IsAlive)
            {
                _preCaptureOwnerAtPlayer = 0;
                return;
            }
            _preCaptureOwnerAtPlayer = _grid.GetCellOwner(_player.Position);
        }

        private void OnAgentCaptured(PaperAgent agent, int newlyCapturedCells, Vector2 fxPos)
        {
            if (State != RunState.Running) return;

            if (!agent.IsHuman && _player != null && _player.IsAlive)
            {
                // If a rival closed a loop around the player's position (coming between their colour), eliminate player
                int postOwnerAtPlayer = _grid.GetCellOwner(_player.Position);
                if (postOwnerAtPlayer == agent.EntityId && _preCaptureOwnerAtPlayer != agent.EntityId)
                {
                    _player.Die(agent, $"CAPTURED IN {agent.DisplayName}'S TERRITORY");
                    _impulseSource?.GenerateImpulse(0.95f);
                    return;
                }
            }

            if (agent.IsHuman)
            {
                float pctGained = 100f * newlyCapturedCells / _grid.TotalArenaCells;
                if (pctGained >= 3.2f)
                {
                    _impulseSource?.GenerateImpulse(0.45f);
                    _audio.PlayMilestone();
                    _vfx.SpawnConfettiBurst(agent.Position);
                    _ui.TriggerMilestone($"MEGA CAPTURE! +{pctGained:0.0}%", Palette.AccentCyan);
                }

                RefreshHudAndLeader(force: true);

                if (PlayerPercent >= _nextMilestonePct && _nextMilestonePct < 100)
                {
                    _audio.PlayMilestone();
                    _vfx.SpawnConfettiBurst(agent.Position);
                    _ui.TriggerMilestone($"{_nextMilestonePct}% TERRITORY!", Palette.AccentGold);
                    _nextMilestonePct += 25;
                }
            }
        }

        private void RefreshHudAndLeader(bool force)
        {
            _leaderboardCache.Clear();
            int leaderId = 0;
            float bestPct = -1f;

            if (CurrentMode == GameMode.ArenaMultiplayer)
            {
                float localPct = _player != null && _player.IsAlive
                    ? _grid.GetPercentage(_player.EntityId)
                    : 0f;
                _leaderboardCache.Add(new LeaderboardEntry
                {
                    Name = _auth != null && _auth.IsSignedIn ? _auth.DisplayName : "YOU",
                    Percent = localPct,
                    Swatch = Palette.AccentCyan,
                    IsHuman = true,
                    HasCrown = false
                });

                for (int i = 0; i < NetworkArenaPlayer.AllPlayers.Count; i++)
                {
                    var networkPlayer = NetworkArenaPlayer.AllPlayers[i];
                    if (networkPlayer == null || networkPlayer.IsOwner) continue;
                    _leaderboardCache.Add(new LeaderboardEntry
                    {
                        Name = networkPlayer.PlayerName.Value.ToString(),
                        Percent = networkPlayer.TerritoryPercent.Value,
                        Swatch = Palette.BotPalettes[i % Palette.BotPalettes.Length].Body,
                        IsHuman = false,
                        HasCrown = false
                    });
                }

                _leaderboardCache.Sort((a, b) => b.Percent.CompareTo(a.Percent));
                if (_leaderboardCache.Count > 0)
                {
                    var top = _leaderboardCache[0];
                    top.HasCrown = top.Percent > 0.1f;
                    _leaderboardCache[0] = top;
                }
            }
            else
            {

            for (int i = 0; i < _agents.Count; i++)
            {
                var ag = _agents[i];
                if (!ag.IsAlive) continue;
                float pct = _grid.GetPercentage(ag.EntityId);
                if (pct > bestPct)
                {
                    bestPct = pct;
                    leaderId = ag.EntityId;
                }

                // Get bot difficulty/archetype for leaderboard display
                BotDifficulty difficulty = BotDifficulty.Medium;
                BotArchetype archetype = BotArchetype.Balanced;
                if (!ag.IsHuman && i > 0)
                {
                    int botIdx = i - 1;
                    if (botIdx >= 0 && botIdx < _bots.Count)
                    {
                        difficulty = _bots[botIdx].Difficulty;
                        archetype = _bots[botIdx].Archetype;
                    }
                }

                _leaderboardCache.Add(new LeaderboardEntry
                {
                    Name = ag.DisplayName,
                    Percent = pct,
                    Swatch = ag.ColorSet.Body,
                    IsHuman = ag.IsHuman,
                    HasCrown = false,
                    Difficulty = difficulty,
                    Archetype = archetype
                });
            }

            _leaderboardCache.Sort((a, b) => b.Percent.CompareTo(a.Percent));
            for (int i = 0; i < _agents.Count; i++)
            {
                _agents[i].SetCrown(_agents[i].EntityId == leaderId && bestPct > 0.1f);
            }

            if (_leaderboardCache.Count > 0)
            {
                var top = _leaderboardCache[0];
                top.HasCrown = bestPct > 0.1f;
                _leaderboardCache[0] = top;
            }
            }

            if (leaderId == _player.EntityId && _currentLeaderId != _player.EntityId && RunElapsed > 2f && State == RunState.Running)
            {
                _audio.PlayMilestone();
                _ui.TriggerMilestone("CROWN LEADER!", Palette.AccentGold);
            }
            _currentLeaderId = leaderId;

            if (_player.IsAlive)
            {
                PlayerPercent = _grid.GetPercentage(_player.EntityId);
                PeakPercent = Mathf.Max(PeakPercent, PlayerPercent);
            }

            if (State == RunState.Running || force)
            {
                int coinsCap = _coins != null ? _coins.CoinsCapturedThisMatch : 0;
                _ui.UpdateHud(PlayerPercent, _player.Kills, RunElapsed, _leaderboardCache, instant: force, coinsCaptured: coinsCap);
            }
        }

        private void TriggerHitStop(float durationUnscaled)
        {
            if (_hitStopRoutine != null) StopCoroutine(_hitStopRoutine);
            _hitStopRoutine = StartCoroutine(HitStopRoutine(durationUnscaled));
        }

        private IEnumerator HitStopRoutine(float durationUnscaled)
        {
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(durationUnscaled);
            if (State == RunState.Running || State == RunState.Lost || State == RunState.Won)
                Time.timeScale = 1f;
            _hitStopRoutine = null;
        }

        private void SetState(RunState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }
    }
}
