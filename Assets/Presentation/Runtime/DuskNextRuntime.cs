using System;
using System.Collections.Generic;
using System.Linq;
using DuskCore.Types;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Runtime;
using DuskInfrastructure.Networking;
using DuskFeatures;
using DuskFeatures.Weather;
using DuskFeatures.Combat;
using DuskFeatures.World;
using DuskPresentation.Menus;
using DuskPresentation;
using Mirror;
using UnityEngine;

namespace DuskInfrastructure.Runtime
{
    public sealed class DuskNextRuntime : MonoBehaviour, IDuskGameplayRuntime
    {
        public static uint ActiveSeed { get; private set; }
        public static DuskInfrastructure.Runtime.DuskNextRuntime Instance { get; private set; }
        public DuskGameClock Clock { get; private set; }
        public WeatherState Weather { get; private set; }
        public DuskPlayerState? LocalPlayer { get; private set; }
        public bool HasLocalPlayer => LocalPlayer.HasValue;
        public Transform LocalPlayerTransform => playerTransform;
        public DuskPlayerState LocalPlayerState => LocalPlayer ?? default;
        public int EngagedThreatCount { get; private set; }
        public int SearchingThreatCount { get; private set; }
        public uint CombatRequestCount { get; private set; }
        public PlayerSimulation LocalSimulation => localSimulation;
        public string SurvivalContext
        {
            get
            {
                DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
                return gameplay != null ? gameplay.ContextHint : string.Empty;
            }
        }
        public event Action<DuskGameClock, WeatherState> StateChanged;

        public uint worldSeed = 20261203u;
        public uint WorldSeed => worldSeed;
        public float minutesPerRealSecond = 2f;
        public bool AdminWeatherOverride { get; private set; }
        public bool AdminFreezeTime { get; private set; }
        public bool CanAdministerWeather => !NetworkClient.active || NetworkServer.active;
        public bool CanAdministerTime => !NetworkClient.active || NetworkServer.active;
        public bool CanManagePersistence => !NetworkClient.active || NetworkServer.active;
        public bool PersistedStateRestored => persistedStateRestored;
        public MonoBehaviour environment;
        public MonoBehaviour worldRenderer;
        public bool autoStartHost = true;
        public bool createOfflinePlayerOnStart = true;
        public bool showMainMenuOnStart = true;
        public string serverAddress = "127.0.0.1";
        public ushort serverPort = 7777;

        /// <summary>Seconds a host or LAN session may wait for the network to spawn the local player.</summary>
        public float playerSpawnTimeoutSeconds = 20f;

        /// <summary>True while the world of the local player is being streamed behind the loading screen.</summary>
        public static bool IsLoading { get; private set; }
        public bool IsLoadingForSession { get; private set; }
        private DuskLoadingProgress loadingProgress = new DuskLoadingProgress();
        public DuskLoadingProgress LoadingProgress => loadingProgress;
        private int loadingGeneration;
        public event Action<DuskLoadingProgress> LoadingChanged;
        public event Action LoadingFinished;
        public event Action<string> LoadingFailed;

        private WeatherSimulation weatherSimulation;
        private WeatherState adminWeatherState;
        private bool hasAdminWeatherState;
        private EcologySimulation ecology;
        private PlayerSimulation localSimulation;
        private MonoBehaviour survivalGameplay;
        private DuskWorldSnapshot? pendingGameplayState;
        private DuskWorldGenerator generator;
        private Transform playerTransform;
        private float networkTimer;
        private float saveTimer;
        private bool handlersRegistered;
        private readonly DuskNetworkRequestGuard requestGuard = new DuskNetworkRequestGuard();
        private readonly System.Collections.Generic.Dictionary<uint, AuthoritativeWeaponState> authoritativeWeapons =
            new System.Collections.Generic.Dictionary<uint, AuthoritativeWeaponState>();
        private readonly System.Collections.Generic.Dictionary<uint, DuskWeaponResultMessage> authoritativeWeaponResults =
            new System.Collections.Generic.Dictionary<uint, DuskWeaponResultMessage>();
        private readonly System.Collections.Generic.Dictionary<uint, PlayerSimulation> authoritativePlayers =
            new System.Collections.Generic.Dictionary<uint, PlayerSimulation>();
        private DuskInventoryStateMessage? pendingInventoryMessage;
        private DuskCampfireStateMessage? pendingCampfireMessage;
        private bool lastClientActive;
        private bool lastServerActive;
        private bool lastLocalPlayerSpawned;
        private int lastConnectionCount = -1;
        private bool persistedStateRestored;
        private Coroutine loadingRoutine;
        private DuskPresentation.Menus.DuskNextTitleScreen bootLoadingScreen;

        private sealed class AuthoritativeWeaponState
        {
            public int Magazine = DuskFirstPersonWeapon.MagazineCapacity;
            public int Reserve = DuskFirstPersonWeapon.InitialReserveAmmunition;
            public float NextFireTime;
            public float ReloadEnds;
            public uint LastSequence;
            public int ShotIndex;
        }

        private void Awake()
        {
            Instance = this; ActiveSeed = worldSeed; Clock = DuskGameClock.Start(1, 1080f);
            if (GetComponent<DuskPresentation.Menus.DuskAdminWorldMenu>() == null)
                gameObject.AddComponent<DuskPresentation.Menus.DuskAdminWorldMenu>();
            if (GetComponent<DuskPresentation.Menus.DuskNextInventoryPanel>() == null)
                gameObject.AddComponent<DuskPresentation.Menus.DuskNextInventoryPanel>();
            if (GetComponent<DuskPresentation.Menus.DuskNextMapPanel>() == null)
                gameObject.AddComponent<DuskPresentation.Menus.DuskNextMapPanel>();
            weatherSimulation = new WeatherSimulation(worldSeed); ecology = new EcologySimulation(worldSeed);
            generator = new DuskWorldGenerator(worldSeed); Weather = weatherSimulation.State;
            // Immediately destroy any legacy DuskFeature objects to prevent them from running
            // their Awake/Start and creating thousands of trees/props before we can disable them.
            DestroyLegacyFeatureObjects();
            // Persistence is restored only after the session type is known. A LAN
            // client must never seed its local world from a local save before the
            // host publishes the authoritative snapshot.
            DuskInfrastructure.Networking.DuskNextNetworkProtocol.EnsureRegistered();
            RegisterHandlers();
        }

        private static void DestroyLegacyFeatureObjects()
        {
            // Find and destroy all objects with DuskFeatures components before they initialize
            var legacyObjects = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            for (int i = legacyObjects.Length - 1; i >= 0; i--)
            {
                var behaviour = legacyObjects[i];
                if (behaviour == null) continue;
                string fullName = behaviour.GetType().FullName;
                if (fullName != null && fullName.StartsWith("DuskFeatures.", StringComparison.Ordinal))
                {
                    // Skip menu/settings which we want to keep
                    string typeName = behaviour.GetType().FullName ?? "";
                if (typeName.Contains("DuskMainMenu") || typeName.Contains("DuskSettingsPanel")) continue;
                    if (behaviour.gameObject != null)
                    {
                        Debug.Log($"[DuskNext] Destroying legacy object: {behaviour.gameObject.name} ({fullName})");
                        DestroyImmediate(behaviour.gameObject);
                    }
                }
            }
        }

        private void Start()
        {
            StartCoroutine(DisableLegacyFeatures());
            EnsureVisualQuality();
            bool cityShotArgument = HasCommandLineArgument("--dusk-city-shot");
            bool spawnShotArgument = HasCommandLineArgument("--dusk-spawn-shot");
            bool gameplayShotArgument = HasCommandLineArgument("--dusk-gameplay-shot");
            bool campfireShotArgument = HasCommandLineArgument("--dusk-campfire-shot");
            if (HasCommandLineArgument("--dusk-menu-shot")) StartCoroutine(CaptureMenuScreenshot());
            if (gameplayShotArgument) StartCoroutine(CaptureGameplayScreenshot());
            if (campfireShotArgument) StartCoroutine(CaptureCampfireScreenshot());
            if (cityShotArgument) StartCoroutine(CaptureCityScreenshot());
            if (spawnShotArgument) StartCoroutine(CaptureSpawnScreenshot());
            bool startupTestArgument = HasCommandLineArgument("--dusk-startup-test");
            if (startupTestArgument) StartCoroutine(StartupSelfTest());
            bool hostArgument = HasCommandLineArgument("--dusk-next-host");
            bool clientArgument = HasCommandLineArgument("--dusk-next-client");
            string addressOverride = GetCommandLineValue("--dusk-next-server-address");
            if (!string.IsNullOrWhiteSpace(addressOverride)) serverAddress = addressOverride.Trim();
            if (ushort.TryParse(GetCommandLineValue("--dusk-next-server-port"), out ushort portOverride) && portOverride > 0)
                serverPort = portOverride;
            // Automated captures and smoke tests must see the bare scene, not an overlay,
            // and need the whole world synchronously.
            bool automationRequested = startupTestArgument || cityShotArgument || spawnShotArgument || campfireShotArgument ||
                HasCommandLineArgument("--dusk-menu-shot") || gameplayShotArgument;
            if (automationRequested || HasCommandLineArgument("--dusk-next-offline"))
            {
                if (NetworkServer.active) NetworkManager.singleton.StopHost();
                if (NetworkClient.active) NetworkManager.singleton.StopClient();
                if (startupTestArgument)
                {
                    ShowBootLoadingScreen();
                    BeginOfflineLoad();
                }
                else
                {
                    CreateOfflinePlayer();
                }
                return;
            }
            if (!NetworkClient.active && !NetworkServer.active)
            {
                bool cliDirectLaunch = hostArgument || clientArgument;
                if (!cliDirectLaunch && !Application.isBatchMode && showMainMenuOnStart)
                {
                    if (FindAnyObjectByType<DuskPresentation.Menus.DuskNextConnectPanel>() == null)
                    {
                        var menuHost = new GameObject("Dusk Main Menu Controller");
                        var connectPanel = menuHost.AddComponent<DuskPresentation.Menus.DuskNextConnectPanel>();
                        connectPanel.runtime = this;
                    }
                    return;
                }

                // The overlay is shown before any heavy work: the first frame must
                // paint the loading screen, otherwise the window reports "not
                // responding" while everything is built in one blocking frame.
                if (hostArgument || clientArgument || autoStartHost)
                {
                    bool started = hostArgument || autoStartHost ? StartHost() : StartClient();
                    if (started)
                    {
                        ShowBootLoadingScreen();
                        BeginWorldLoad();
                    }
                }
                else if (createOfflinePlayerOnStart)
                {
                    ShowBootLoadingScreen();
                    BeginOfflineLoad();
                }
            }
        }

        private void EnsureVisualQuality()
        {
            DuskAtmosphereDirector director = FindAnyObjectByType<DuskAtmosphereDirector>();
            if (director == null)
            {
                director = gameObject.AddComponent<DuskAtmosphereDirector>();
                director.minutesPerRealSecond = minutesPerRealSecond;
            }
            if (director.runtime == null) director.runtime = this;
            if (director.environment == null)
            {
                director.environment = environment as DuskEnvironmentPresenter ??
                    FindAnyObjectByType<DuskEnvironmentPresenter>();
            }
            DuskPerformanceDiagnostics diagnostics = FindAnyObjectByType<DuskPerformanceDiagnostics>();
            if (diagnostics == null) diagnostics = gameObject.AddComponent<DuskPerformanceDiagnostics>();
            diagnostics.runtime = this;
            DuskWeatherAmbience ambience = FindAnyObjectByType<DuskWeatherAmbience>();
            if (ambience == null) ambience = gameObject.AddComponent<DuskWeatherAmbience>();
            ambience.runtime = this;
        }

        /// <summary>
        /// Scenes that boot straight into play have no menu to own the loading
        /// screen, so the runtime raises one itself and removes it once the player is ready.
        /// </summary>
        private void ShowBootLoadingScreen()
        {
            if (FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>() != null) return;
            var host = new GameObject("Dusk Next Loading Screen");
            bootLoadingScreen = host.AddComponent<DuskPresentation.Menus.DuskNextTitleScreen>();
            bootLoadingScreen.BeginLoading("Başlatılıyor");
            LoadingChanged += HandleBootLoadingChanged;
            LoadingFinished += HandleBootLoadingFinished;
            LoadingFailed += HandleBootLoadingFailed;
        }

        private void HandleBootLoadingChanged(DuskLoadingProgress progress)
        {
            if (bootLoadingScreen != null) bootLoadingScreen.SetLoadingProgress(progress.Percent, progress.Phase);
        }

        private void HandleBootLoadingFinished()
        {
            if (bootLoadingScreen != null)
            {
                Destroy(bootLoadingScreen.gameObject);
                bootLoadingScreen = null;
            }
            LoadingChanged -= HandleBootLoadingChanged;
            LoadingFinished -= HandleBootLoadingFinished;
            LoadingFailed -= HandleBootLoadingFailed;
        }

        private void HandleBootLoadingFailed(string message)
        {
            if (bootLoadingScreen != null) bootLoadingScreen.SetStatus(message);
            HandleBootLoadingFinished();
        }

        private void OnDestroy()
        {
            HandleBootLoadingFinished();
            IsLoading = false;
            if (handlersRegistered)
            {
                NetworkServer.OnConnectedEvent -= HandleServerConnected;
                NetworkServer.OnDisconnectedEvent -= HandleServerDisconnected;
                NetworkServer.ReplaceHandler<DuskInputMessage>((connection, message, channel) => { });
                NetworkServer.ReplaceHandler<DuskSurvivalActionMessage>((connection, message, channel) => { });
                NetworkServer.ReplaceHandler<DuskWeaponRequestMessage>((connection, message, channel) => { });
                NetworkServer.ReplaceHandler<DuskWeaponResultMessage>((connection, message, channel) => { });
                NetworkServer.ReplaceHandler<DuskWorldStateMessage>((connection, message, channel) => { });
                NetworkServer.ReplaceHandler<DuskPlayerStateMessage>((connection, message, channel) => { });
                NetworkServer.ReplaceHandler<DuskInventoryStateMessage>((connection, message, channel) => { });
                NetworkServer.ReplaceHandler<DuskCampfireStateMessage>((connection, message, channel) => { });
                NetworkServer.ReplaceHandler<DuskThreatStateMessage>((connection, message, channel) => { });
                NetworkClient.ReplaceHandler<DuskWorldStateMessage>(message => { });
                NetworkClient.ReplaceHandler<DuskPlayerStateMessage>(message => { });
                NetworkClient.ReplaceHandler<DuskWeaponResultMessage>(message => { });
                NetworkClient.ReplaceHandler<DuskInventoryStateMessage>(message => { });
                NetworkClient.ReplaceHandler<DuskCampfireStateMessage>(message => { });
                NetworkClient.ReplaceHandler<DuskThreatStateMessage>(message => { });
            }
        }

        private static bool HasCommandLineArgument(string expected)
        {
            return GetCommandLineValue(expected) != null;
        }

        private static string GetCommandLineValue(string expected)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length; i++)
                if (string.Equals(arguments[i], expected, StringComparison.OrdinalIgnoreCase))
                    return i + 1 < arguments.Length ? arguments[i + 1] : string.Empty;
            return null;
        }

        public bool StartHost()
        {
            RestorePersistedState();
            NetworkManager manager = NetworkManager.singleton;
            if (manager == null)
            {
                Debug.LogError("[DuskNext] NetworkManager yok.");
                return false;
            }
            manager.networkAddress = serverAddress;
            if (manager.transport is PortTransport portTransport) portTransport.Port = serverPort;
            Debug.Log($"[DuskNext LAN] Starting host on port {serverPort}");
            try
            {
                manager.StartHost();
                InstallServerConnectionApprovalShim(manager.transport);
                return NetworkServer.active;
            }
            catch (Exception exception)
            {
                Debug.LogError("[DuskNext LAN] StartHost exception: " + exception);
                return false;
            }
        }

        public bool StartClient()
        {
            NetworkManager manager = NetworkManager.singleton;
            if (manager == null)
            {
                Debug.LogError("[DuskNext] NetworkManager yok.");
                return false;
            }
            manager.networkAddress = BuildTransportAddress(serverAddress, serverPort);
            Debug.Log($"[DuskNext LAN] Starting client at {manager.networkAddress}");
            try
            {
                StartMirrorClient(manager, new Uri(manager.networkAddress));
                Debug.Log($"[DuskNext LAN] StartClient invoked; transport={manager.transport?.GetType().Name}; clientActive={NetworkClient.active}");
                return NetworkClient.active;
            }
            catch (Exception exception)
            {
                Debug.LogError("[DuskNext LAN] StartClient exception: " + exception);
                return false;
            }
        }

        private static void InstallServerConnectionApprovalShim(Transport transport)
        {
            if (transport == null) return;
            transport.OnServerConnectedWithAddress = (connectionId, address) => ApproveServerConnection(connectionId, address);
        }

        private static void ApproveServerConnection(int connectionId, string address)
        {
            System.Reflection.MethodInfo onConnected = typeof(NetworkServer).GetMethod("OnConnected", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (onConnected == null)
            {
                Debug.LogError("[DuskNext LAN] Cannot approve connection: NetworkServer.OnConnected was not found.");
                return;
            }
            var connection = new NetworkConnectionToClient(connectionId, address ?? "unknown");
            onConnected.Invoke(null, new object[] { connection });
        }

        private static void StartMirrorClient(NetworkManager manager, Uri uri)
        {
            // This project's custom Mirror assembly has empty StartClient methods. Recreate the
            // standard client setup, then use the public connection API.
            System.Reflection.PropertyInfo modeProperty = typeof(NetworkManager).GetProperty("mode", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (modeProperty != null && modeProperty.CanWrite) modeProperty.SetValue(manager, Enum.Parse(modeProperty.PropertyType, "ClientOnly"));
            InvokeMirrorMethod(manager, "SetupClient");
            InvokeMirrorMethod(manager, "RegisterClientMessages");
            NetworkClient.Connect(uri);
        }

        private static void InvokeMirrorMethod(NetworkManager manager, string methodName)
        {
            System.Reflection.MethodInfo method = typeof(NetworkManager).GetMethod(methodName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (method == null) throw new MissingMethodException(typeof(NetworkManager).FullName, methodName);
            method.Invoke(manager, null);
        }

        private static string BuildTransportAddress(string address, int port)
        {
            string value = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            if (value.Contains("://"))
            {
                Uri parsed = Uri.TryCreate(value, UriKind.Absolute, out Uri absolute) ? absolute : null;
                if (parsed != null && parsed.Port <= 0)
                    return $"{value}:{port}";
                return value;
            }
            return $"kcp://{value}:{port}";
        }

        public float GroundHeight(float x, float z) => generator.Height(x, z);

        public void Consume(float food, float water, float medicine)
        {
            localSimulation?.Consume(food, water, medicine);
        }

        public void RestoreHealth(float amount, float minimum)
        {
            localSimulation?.RestoreHealth(amount, minimum);
        }

        public void AdjustMorale(float amount)
        {
            localSimulation?.ApplyMorale(amount);
            if (LocalPlayer.HasValue) LocalPlayer = localSimulation.State;
        }

        public void ReduceRadiation(float amount)
        {
            localSimulation?.ReduceRadiation(amount);
            if (LocalPlayer.HasValue) LocalPlayer = localSimulation.State;
        }

        public bool ApplyAuthoritativeDamage(uint ownerId, float amount)
        {
            if (!CanManagePersistence) return false;
            if (!IsFinite(amount) || amount <= 0f || amount > 1000f) return false;
            PlayerSimulation simulation = GetAuthoritativeSimulation(ownerId);
            simulation.ApplyDamage(amount);
            if (ownerId == 0)
            {
                if (LocalPlayer.HasValue) LocalPlayer = simulation.State;
                return true;
            }
            SendPlayerStateToConnection(ownerId, simulation);
            return true;
        }

        public void RecoverAtCampfire()
        {
            localSimulation?.RecoverAtCampfire();
        }

        public bool StartOffline()
        {
            autoStartHost = false;
            if (!StopNetworkSession()) return false;
            RestorePersistedState();

            if (playerTransform == null) CreateOfflinePlayer();
            else
            {
                EnsureSurvivalGameplay();
                InitializeLocalPlayer(playerTransform, GetStoredPlayerName("Yalnız Hayatta Kal"));
            }
            // Synchronous entry point for tests and automated captures: the world is whole when this returns.
            (worldRenderer as IDuskWorldRenderer)?.CompleteStreaming();
            return playerTransform != null && LocalPlayer.HasValue && FindObjectsByType(typeof(MonoBehaviour)).Any(x => (x.GetType().FullName ?? "").Contains("DuskSurvivalGameplay"));
        }

        /// <summary>
        /// Starts the offline session and streams the world behind the loading screen.
        /// The session is ready once LoadingFinished has fired, not when this returns.
        /// Returns null if the active network session could not be stopped.
        /// </summary>
        public Coroutine BeginOfflineLoad()
        {
            if (loadingRoutine != null && IsLoadingForSession) return loadingRoutine;
            loadingRoutine = null;
            autoStartHost = false;
            if ((NetworkServer.active || NetworkClient.active) && !StopNetworkSession()) return null;
            RestorePersistedState();
            // The player is created inside the routine, after the loading screen
            // has painted at least one frame.
            return BeginWorldLoad(true);
        }

        /// <summary>Streams the world around the local player and reports step-counted progress.</summary>
        public Coroutine BeginWorldLoad()
        {
            return BeginWorldLoad(false);
        }

        private Coroutine BeginWorldLoad(bool offlineSession)
        {
            if (loadingRoutine != null)
            {
                if (IsLoadingForSession) return loadingRoutine;
                StopCoroutine(loadingRoutine);
                loadingRoutine = null;
            }
            int generation = ++loadingGeneration;
            DuskLoadingProgress progress = new DuskLoadingProgress();
            loadingProgress = progress;
            loadingRoutine = StartCoroutine(LoadWorldRoutine(offlineSession, generation, progress));
            return loadingRoutine;
        }

        private System.Collections.IEnumerator LoadWorldRoutine(bool offlineSession, int generation, DuskLoadingProgress progress)
        {
            IsLoading = true;
            IsLoadingForSession = true;
            try
            {
                // Offline sessions build the player and the world in separate frames:
                // each yield lets the loading screen paint, so the window never stops
                // responding even though some setup is still single-frame work.
                Transform loadingPlayer = playerTransform;
                if (offlineSession && loadingPlayer == null)
                {
                    progress.SetPhase("Başlatılıyor");
                    LoadingChanged?.Invoke(progress);
                    yield return null;
                    CreateOfflinePlayer(deferWorldInit: true);
                    loadingPlayer = playerTransform;
                }

                // Host and LAN sessions begin loading before the network has spawned the local player.
                float waitDeadline = Time.realtimeSinceStartup + Mathf.Max(0f, playerSpawnTimeoutSeconds);
                while (loadingPlayer == null)
                {
                    progress.SetPhase("Oyuncu bekleniyor");
                    LoadingChanged?.Invoke(progress);
                    yield return null;
                    loadingPlayer = playerTransform;
                    if (loadingPlayer == null && Time.realtimeSinceStartup >= waitDeadline)
                    {
                        LoadingFailed?.Invoke("Oyuncu oluşturulamadı. Bağlantıyı kontrol edin.");
                        yield break;
                    }
                }

                // The player stands at the deterministic spawn until the ground exists.
                Vector3 spawn = generator.FindSafeSpawn();
                loadingPlayer.position = spawn;

                if (worldRenderer != null)
                {
                    progress.SetPhase("Malzeme hazırlanıyor");
                    LoadingChanged?.Invoke(progress);
                    yield return null;
                    (worldRenderer as IDuskWorldRenderer).PrepareMaterials(worldSeed);
                    yield return null; // Extra yield to let the frame breathe after material prep
                    progress.SetPhase("Arazi planlanıyor");
                    LoadingChanged?.Invoke(progress);
                    yield return null;
                    (worldRenderer as IDuskWorldRenderer).FinalizeWorld(loadingPlayer);
                    yield return null; // Extra yield after world finalization
                }

                // Loading progress is based on the nine chunks that make the local
                // 3x3 area playable. Distant chunks continue streaming after the
                // loading screen closes and never delay the player's first frame.
                int playableChunkTotal = (int)(Type.GetType("DuskFeatures.World.DuskWorldRenderer, Features")?.GetField("PlayableChunkTotal")?.GetValue(null) ?? 9);
                int loadingTotalSteps = playableChunkTotal + 2;
                progress.SetPhase("Dünya hazırlanıyor");
                progress.Set(0, loadingTotalSteps);
                LoadingChanged?.Invoke(progress);
                while (worldRenderer != null && !(worldRenderer as IDuskWorldRenderer).IsPlayableAreaReady)
                {
                    // A scene transition can destroy a network-owned player between
                    // frames. Recreate the offline player instead of writing through
                    // a stale Transform reference, then rebuild the chunk plan.
                    if (loadingPlayer == null)
                    {
                        if (!offlineSession)
                        {
                            LoadingFailed?.Invoke("Oyuncu bağlantısı koptu. Lütfen tekrar deneyin.");
                            yield break;
                        }
                        CreateOfflinePlayer(deferWorldInit: true);
                        loadingPlayer = playerTransform;
                        spawn = generator.FindSafeSpawn();
                        loadingPlayer.position = spawn;
                        (worldRenderer as IDuskWorldRenderer)?.FinalizeWorld(loadingPlayer);
                    }

                    // Pin the player until confirmed ground exists so it can never
                    // fall through terrain that has not been built yet.
                    loadingPlayer.position = spawn;
                    progress.Set((worldRenderer as IDuskWorldRenderer).PlayableChunkCount, loadingTotalSteps);
                    LoadingChanged?.Invoke(progress);
                    Debug.Log("[DuskNext Loading] PERCENT " + progress.Percent + " PHASE " + progress.Phase);
                    yield return null;
                }

                // The last two steps are the player: survival gameplay attached and
                // one frame of the finished world rendered before the screen lifts.
                progress.SetPhase("Hayatta kalan hazırlanıyor");
                progress.Set(loadingTotalSteps - 1, loadingTotalSteps);
                LoadingChanged?.Invoke(progress);
                // Release the pin only onto confirmed ground, one metre above the surface.
                if (loadingPlayer == null)
                {
                    if (!offlineSession)
                    {
                        LoadingFailed?.Invoke("Oyuncu bağlantısı koptu. Lütfen tekrar deneyin.");
                        yield break;
                    }
                    CreateOfflinePlayer(deferWorldInit: true);
                    loadingPlayer = playerTransform;
                }
                loadingPlayer.position = new Vector3(spawn.x, generator.Height(spawn.x, spawn.z) + 1.2f, spawn.z);
                EnsureSurvivalGameplay();
                yield return null;
                yield return null;
                progress.Complete();
                progress.SetPhase("Hazır");
                // Publish the ready state only after the final progress value exists.
                // There is no yield between these assignments, so observers cannot
                // see 100% while this session still reports that it is loading.
                if (generation != loadingGeneration) yield break;
                IsLoading = false;
                IsLoadingForSession = false;
                LoadingChanged?.Invoke(progress);
                Debug.Log("[DuskNext Loading] READY PERCENT 100 PLAYABLE " + (worldRenderer != null ? (worldRenderer as IDuskWorldRenderer).PlayableChunkCount : 0) + "/" + (int)(Type.GetType("DuskFeatures.World.DuskWorldRenderer, Features")?.GetField("PlayableChunkTotal")?.GetValue(null) ?? 9));
                LoadingFinished?.Invoke();
            }
            finally
            {
                // Also runs when the coroutine is stopped, so player input is never left frozen.
                // Do not clear a newer session's state if another load was started
                // while this coroutine was winding down.
                if (generation == loadingGeneration)
                {
                    IsLoading = false;
                    IsLoadingForSession = false;
                    loadingRoutine = null;
                }
            }
        }

        private static bool StopNetworkSession()
        {
            NetworkManager manager = NetworkManager.singleton;
            if (NetworkServer.active)
            {
                if (manager == null) return false;
                manager.StopHost();
            }
            if (NetworkClient.active)
            {
                if (manager == null) return false;
                manager.StopClient();
            }
            return true;
        }

        private void CreateOfflinePlayer(bool deferWorldInit = false)
        {
            GameObject player = CreatePlayerVisual("DuskNext Local Player");
            player.transform.position = generator.FindSafeSpawn();
            player.AddComponent<NetworkIdentity>();
            player.AddComponent<CharacterController>().height = 1.8f;
            player.AddComponent<DuskFeatures.Player.DuskNextPlayerController>();
            player.AddComponent<DuskFeatures.Player.DuskNextCameraController>();
            player.AddComponent<DuskFeatures.Combat.DuskFirstPersonWeapon>();
            InitializeLocalPlayer(player.transform, GetStoredPlayerName("Yalnız Hayatta Kal"), initializeWorld: !deferWorldInit);
            if (!deferWorldInit) EnsureSurvivalGameplay();
        }

        private void EnsureSurvivalGameplay()
        {
            survivalGameplay = FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskSurvivalGameplay")) as MonoBehaviour;
            if (survivalGameplay == null)
            {
                GameObject gameplayObject = new GameObject("Dusk Next Survival Gameplay");
                gameplayObject.transform.SetParent(transform, false);
                survivalGameplay = gameplayObject.AddComponent<DuskFeatures.Player.DuskSurvivalGameplay>();
            }
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay == null) return;
            gameplay.runtime = this;
            gameplay.ActiveInventoryOwnerId = 0;
            bool canGrantLocalStarterResources = !NetworkClient.active || NetworkServer.active;
            gameplay.EnsureInventoryOwner(0, canGrantLocalStarterResources);
            if (pendingGameplayState.HasValue)
            {
                gameplay.RestoreState(pendingGameplayState.Value);
                pendingGameplayState = null;
            }
            if (pendingInventoryMessage.HasValue)
            {
                gameplay.ReplaceInventory(0, pendingInventoryMessage.Value.Entries);
                pendingInventoryMessage = null;
            }
            if (pendingCampfireMessage.HasValue)
            {
                gameplay.ApplyCampfireSnapshot(pendingCampfireMessage.Value.Campfires);
                pendingCampfireMessage = null;
            }
        }

        private void RemoveLegacyWorldRenderers()
        {
            Transform nextWorldRoot = worldRenderer != null ? worldRenderer.transform : null;
            Transform survivalRoot = survivalGameplay != null ? survivalGameplay.transform : null;
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Include);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                Transform owner = renderer.transform;
                if (nextWorldRoot != null && (owner == nextWorldRoot || owner.IsChildOf(nextWorldRoot))) continue;
                if (survivalRoot != null && (owner == survivalRoot || owner.IsChildOf(survivalRoot))) continue;
                if (owner.GetComponentInParent<NetworkIdentity>() != null) continue;
                Destroy(renderer.gameObject);
            }
        }

        private static void HideLocalPlayerRenderers(GameObject player)
        {
            Renderer[] renderers = player.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = false;
        }

        private System.Collections.IEnumerator DisableLegacyFeatures()
        {
            yield return null;
            // Reduced from 6 to 3 passes; cache the array to avoid repeated FindObjectsByType calls
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < behaviours.Length; i++)
                {
                    MonoBehaviour behaviour = behaviours[i];
                    if (behaviour == null || behaviour is DuskInfrastructure.Runtime.DuskNextRuntime) continue;
                    // These components belong to the active Dusk Next runtime, not
                    // to the legacy feature stack. Disabling them prevents the
                    // world renderer from streaming and freezes survival gameplay.
                    if (behaviour is IDuskWorldRenderer || behaviour is ISurvivalGameplay ||
                        behaviour is DuskFeatures.Player.DuskNextPlayerController ||
                        behaviour is DuskFeatures.Player.DuskNextCameraController) continue;
                    string typeName = behaviour.GetType().FullName ?? "";
                    if (typeName.Contains("DuskMainMenu") || typeName.Contains("DuskSettingsPanel")) continue;
                    string fullName = typeName;
                    if (!fullName.StartsWith("DuskFeatures.", StringComparison.Ordinal)) continue;
                    // Disabling a MonoBehaviour does not stop its coroutines. Legacy world
                    // organizers must be stopped explicitly or they recreate loose props after cleanup.
                    behaviour.StopAllCoroutines();
                    behaviour.enabled = false;
                }
                yield return null;
            }
            RemoveLegacyWorldRenderers();
        }

        public static GameObject CreatePlayerVisual(string name)
        {
            var root = new GameObject(name);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body"; body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(.8f, 1f, .8f); body.transform.localPosition = new Vector3(0f, 1f, 0f);
            Material material = CreateSurvivorMaterial();
            body.GetComponent<Renderer>().sharedMaterial = material;
            Collider bodyCollider = body.GetComponent<Collider>();
            if (bodyCollider != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(bodyCollider);
                else UnityEngine.Object.DestroyImmediate(bodyCollider);
            }
            var cameraObject = new GameObject("Camera"); cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(root.transform, false); cameraObject.transform.localPosition = new Vector3(0f, 1.65f, .1f);
            var camera = cameraObject.AddComponent<Camera>(); camera.nearClipPlane = .05f; camera.farClipPlane = 900f;
            cameraObject.AddComponent<AudioListener>(); return root;
        }

        public static Material CreateSurvivorMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var material = new Material(shader) { name = "Dusk Survivor Suit" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(.34f, .43f, .36f));
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .18f);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", new Color(.035f, .055f, .045f));
            return material;
        }

        public static void AddSurvivorDetails(Transform root, Material material)
        {
            AddPart(root, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.72f, 0f), new Vector3(.42f, .46f, .42f), material);
            AddPart(root, "Backpack", PrimitiveType.Cube, new Vector3(0f, 1.15f, -.34f), new Vector3(.56f, .72f, .28f), material);
            AddPart(root, "LeftArm", PrimitiveType.Capsule, new Vector3(-.48f, 1.12f, 0f), new Vector3(.18f, .62f, .18f), material);
            AddPart(root, "RightArm", PrimitiveType.Capsule, new Vector3(.48f, 1.12f, 0f), new Vector3(.18f, .62f, .18f), material);
            AddPart(root, "LeftBoot", PrimitiveType.Cube, new Vector3(-.22f, .18f, .05f), new Vector3(.28f, .34f, .48f), material);
            AddPart(root, "RightBoot", PrimitiveType.Cube, new Vector3(.22f, .18f, .05f), new Vector3(.28f, .34f, .48f), material);
        }

        private static void AddPart(Transform root, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name; part.transform.SetParent(root, false); part.transform.localPosition = position; part.transform.localScale = scale;
            if (material != null) part.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
        }

        private static string GetStoredPlayerName(string fallback)
        {
            string value = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadPlayerName();
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        private void InitializeLocalPlayer(Transform player, string playerName, bool initializeWorld = true)
        {
            playerTransform = player; localSimulation = new PlayerSimulation("local", playerName); LocalPlayer = localSimulation.State;
            if (worldRenderer == null)
            {
                var go = new GameObject("Dusk Next World Renderer"); go.transform.SetParent(transform, false);
                worldRenderer = go.AddComponent<DuskFeatures.World.DuskWorldRenderer>();
            }
            if (initializeWorld)
            {
                var renderer = (DuskFeatures.World.DuskWorldRenderer)worldRenderer;
                renderer.Initialize(worldSeed, player);
            }
            // The spawn reservation is intentionally empty. Authored village
            // content is not created in local or networked sessions.
            GameObject fallback = GameObject.Find("Offline Fallback Camera");
            if (fallback != null) fallback.SetActive(false);
            GameObject persistentMenu = GameObject.Find("Dusk Main Menu");
            if (persistentMenu != null) persistentMenu.SetActive(false);
            environment ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskEnvironmentPresenter")) as MonoBehaviour;
        }

        private void Update()
        {
            LogNetworkState();
            if (NetworkClient.active && NetworkClient.localPlayer != null && playerTransform != NetworkClient.localPlayer.transform)
            {
                playerTransform = NetworkClient.localPlayer.transform;
                // Place the player first: the world is planned around wherever the player stands.
                if (NetworkServer.active)
                {
                    playerTransform.position = generator.FindSafeSpawn();
                    // DuskNextWorldHeight.Ensure(worldSeed); // moved to DuskWorldGenerator initialization
                }
                InitializeLocalPlayer(playerTransform, GetStoredPlayerName("Dusk Survivor"));
                EnsureSurvivalGameplay();
            }
            if (!NetworkClient.active || NetworkServer.active) TickAuthority(Time.deltaTime);
            (worldRenderer as IDuskWorldRenderer)?.RebuildVisibleChunks();
            (worldRenderer as DuskWorldRenderer)?.ApplyEnvironmentWetness(Weather.Wetness);
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            networkTimer -= Time.deltaTime;
            if (networkTimer <= 0f)
            {
                networkTimer = .5f;
                if (NetworkServer.active) BroadcastState();
            }
            saveTimer += Time.deltaTime;
            if (saveTimer >= 60f)
            {
                saveTimer = 0f;
                if (CanManagePersistence) Save();
            }
        }

        private void OnApplicationQuit()
        {
            if (CanManagePersistence) Save();
        }

        private void LogNetworkState()
        {
            bool clientActive = NetworkClient.active;
            bool serverActive = NetworkServer.active;
            bool localPlayerSpawned = NetworkClient.localPlayer != null;
            int connectionCount = NetworkServer.active ? NetworkServer.connections.Count : 0;
            if (clientActive != lastClientActive) { lastClientActive = clientActive; Debug.Log("[DuskNext LAN] Client active: " + clientActive); }
            if (serverActive != lastServerActive) { lastServerActive = serverActive; Debug.Log("[DuskNext LAN] Server active: " + serverActive); }
            if (localPlayerSpawned != lastLocalPlayerSpawned) { lastLocalPlayerSpawned = localPlayerSpawned; Debug.Log("[DuskNext LAN] Local player spawned: " + localPlayerSpawned); }
            if (connectionCount != lastConnectionCount) { lastConnectionCount = connectionCount; Debug.Log("[DuskNext LAN] Connection count: " + connectionCount); }
        }

        private void TickAuthority(float dt)
        {
            if (!AdminFreezeTime)
                Clock = Clock.Advance(dt, minutesPerRealSecond);
            if (!AdminWeatherOverride)
            {
                weatherSimulation.Tick(dt, Clock.Day, Clock.Normalized);
                Weather = weatherSimulation.State;
            }
            else if (hasAdminWeatherState && weatherSimulation != null)
            {
                // A manual regime stays fixed, while temperature, surface wetness
                // and lightning continue to evolve continuously.
                weatherSimulation.TickManual(dt, Clock.Day, Clock.Normalized,
                    adminWeatherState.Precipitation, adminWeatherState.Kind);
                adminWeatherState.TemperatureC = weatherSimulation.State.TemperatureC;
                adminWeatherState.Wetness = weatherSimulation.State.Wetness;
                adminWeatherState.LightningEnergy = weatherSimulation.State.LightningEnergy;
                Weather = adminWeatherState;
            }
            ecology.Tick(dt, Weather, Clock.Day, 0);
            if (localSimulation != null && playerTransform != null)
            {
                DuskFeatures.Player.DuskNextPlayerController controller = playerTransform.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
                float shelter = survivalGameplay != null ? (survivalGameplay as ISurvivalGameplay).GetShelterQuality(playerTransform.position) : 0f;
                localSimulation.Tick(dt, Weather, controller != null ? controller.Activity : 0f, shelter, 0f);
                localSimulation.Move(new Vector3Like(playerTransform.position.x, playerTransform.position.y, playerTransform.position.z), playerTransform.eulerAngles.y);
                LocalPlayer = localSimulation.State;
            }
            TickRemotePlayers(dt);
            TickAuthoritativeWeapons(Time.unscaledTime);
            StateChanged?.Invoke(Clock, Weather);
        }

        private void BroadcastState()
        {
            var message = new DuskWorldStateMessage
            {
                Seed = worldSeed, Day = Clock.Day, Minute = Clock.MinuteOfDay, WeatherKind = (int)Weather.Kind,
                Temperature = Weather.TemperatureC, Humidity = Weather.Humidity, Pressure = Weather.PressureHpa,
                Wind = Weather.WindMps, WindDirection = Weather.WindDirection, Cloudiness = Weather.Cloudiness,
                Precipitation = Weather.Precipitation, Visibility = Weather.VisibilityMeters, Wetness = Weather.Wetness,
                Radiation = Weather.Radiation
            };
            NetworkServer.SendToAll(message, DuskNextNetworkProtocol.ReliableChannel, true);

            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay != null)
            {
                NetworkServer.SendToAll(new DuskCampfireStateMessage
                {
                    Campfires = gameplay.CaptureCampfireSnapshot()
                }, DuskNextNetworkProtocol.ReliableChannel, true);
            }

            DuskThreatStateMessage threat = CaptureAuthoritativeThreatState();
            EngagedThreatCount = threat.Engaged;
            SearchingThreatCount = threat.Searching;
            NetworkServer.SendToAll(threat, DuskNextNetworkProtocol.ReliableChannel, true);

            foreach (KeyValuePair<uint, PlayerSimulation> pair in authoritativePlayers)
            {
                if (pair.Key == 0) continue;
                SendInventoryToConnection(pair.Key);
                SendPlayerStateToConnection(pair.Key, pair.Value);
            }
        }

        private void RegisterHandlers()
        {
            if (handlersRegistered) return;
            handlersRegistered = true;
            NetworkServer.ReplaceHandler<DuskInputMessage>((connection, message, channel) =>
                HandleServerInput(connection, message));
            NetworkServer.ReplaceHandler<DuskSurvivalActionMessage>((connection, message, channel) =>
                HandleServerSurvivalAction(connection, message));
            NetworkServer.ReplaceHandler<DuskWeaponRequestMessage>((connection, message, channel) =>
                HandleServerWeaponRequest(connection, message));
            // These message types are server-to-client snapshots. Registering an
            // explicit reject handler prevents a modified client from using
            // the same protocol types to mutate authoritative host state.
            NetworkServer.ReplaceHandler<DuskWorldStateMessage>((connection, message, channel) =>
                RejectClientWorldState((uint)connection.connectionId, message));
            NetworkServer.ReplaceHandler<DuskPlayerStateMessage>((connection, message, channel) =>
                RejectClientPlayerState((uint)connection.connectionId, message));
            NetworkServer.ReplaceHandler<DuskInventoryStateMessage>((connection, message, channel) =>
                RejectClientInventoryState((uint)connection.connectionId, message));
            NetworkServer.ReplaceHandler<DuskCampfireStateMessage>((connection, message, channel) =>
                RejectClientCampfireState((uint)connection.connectionId, message));
            NetworkServer.ReplaceHandler<DuskWeaponResultMessage>((connection, message, channel) =>
                RejectClientWeaponResult((uint)connection.connectionId, message));
            NetworkServer.ReplaceHandler<DuskThreatStateMessage>((connection, message, channel) =>
                RejectClientThreatState((uint)connection.connectionId, message));
            NetworkServer.OnConnectedEvent += HandleServerConnected;
            NetworkServer.OnDisconnectedEvent += HandleServerDisconnected;
            NetworkClient.ReplaceHandler<DuskWorldStateMessage>(message => ApplyWorldMessage(message));
            NetworkClient.ReplaceHandler<DuskPlayerStateMessage>(message => ApplyPlayerMessage(message));
            NetworkClient.ReplaceHandler<DuskWeaponResultMessage>(message => ApplyWeaponResult(message));
            NetworkClient.ReplaceHandler<DuskInventoryStateMessage>(message => ApplyInventoryMessage(message));
            NetworkClient.ReplaceHandler<DuskCampfireStateMessage>(message => ApplyCampfireMessage(message));
            NetworkClient.ReplaceHandler<DuskThreatStateMessage>(message => ApplyThreatMessage(message));
        }

        private void HandleServerInput(NetworkConnectionToClient connection, DuskInputMessage message)
        {
            if (connection == null) return;
            ProcessAuthoritativeMovement((uint)connection.connectionId, message);
        }

        private void HandleServerSurvivalAction(NetworkConnectionToClient connection, DuskSurvivalActionMessage message)
        {
            if (connection == null) return;
            if (!Enum.IsDefined(typeof(DuskSurvivalActionKind), message.Kind)) return;
            ProcessAuthoritativeSurvivalRequest(
                (uint)connection.connectionId,
                (DuskSurvivalActionKind)message.Kind,
                message.Sequence);
        }

        private void HandleServerWeaponRequest(NetworkConnectionToClient connection, DuskWeaponRequestMessage message)
        {
            if (connection == null) return;
            ProcessAuthoritativeWeaponRequest((uint)connection.connectionId, message);
        }

        public bool ProcessAuthoritativeWeaponRequest(uint ownerId, DuskWeaponRequestMessage message)
        {
            if (!NetworkServer.active) return false;
            CombatRequestCount++;
            DuskNetworkRequestDecision decision = requestGuard.TryAcceptWeapon(
                ownerId, message.Sequence, message.Kind, Time.unscaledTime);
            if (!TryGetRemoteConnection(ownerId, out NetworkConnectionToClient connection) || connection.identity == null)
                return false;

            AuthoritativeWeaponState weapon = GetAuthoritativeWeapon(ownerId);
            DuskWeaponResultMessage result = new DuskWeaponResultMessage
            {
                Sequence = message.Sequence,
                Magazine = weapon.Magazine,
                Reserve = weapon.Reserve,
                ReloadRemaining = Mathf.Max(0f, weapon.ReloadEnds - Time.unscaledTime)
            };
            if (decision != DuskNetworkRequestDecision.Accepted)
            {
                SendWeaponResult(connection, result);
                return false;
            }

            if (message.Kind == (int)DuskWeaponCommandKind.Reload)
            {
                if (weapon.Magazine >= DuskFirstPersonWeapon.MagazineCapacity || weapon.ReloadEnds > Time.unscaledTime)
                {
                    SendWeaponResult(connection, result);
                    return false;
                }
                weapon.ReloadEnds = Time.unscaledTime + DuskCombatBallistics.ReloadDurationSeconds;
                weapon.LastSequence = message.Sequence;
                result.Accepted = true;
                result.ReloadRemaining = DuskCombatBallistics.ReloadDurationSeconds;
                SendWeaponResult(connection, result);
                return true;
            }

            if (message.Kind != (int)DuskWeaponCommandKind.Fire ||
                !DuskCombatBallistics.IsValidAim(message.AimYaw, message.AimPitch) ||
                weapon.Magazine <= 0 || weapon.ReloadEnds > Time.unscaledTime ||
                Time.unscaledTime < weapon.NextFireTime)
            {
                SendWeaponResult(connection, result);
                return false;
            }

            weapon.Magazine--;
            weapon.NextFireTime = Time.unscaledTime + DuskCombatBallistics.FireIntervalSeconds;
            weapon.LastSequence = message.Sequence;
            int shotIndex = weapon.ShotIndex;
            weapon.ShotIndex++;
            DuskPlayerState playerState = GetAuthoritativeSimulation(ownerId).State;
            DuskFeatures.Player.DuskNextPlayerController controller =
                connection.identity.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            bool moving = controller != null && controller.CurrentSpeed > .5f;
            DuskShotSolution solution = DuskCombatBallistics.Solve(message.AimYaw, message.AimPitch,
                message.IsAiming, moving, playerState.Fatigue, shotIndex);
            Vector3 origin = connection.identity.transform.position + Vector3.up * 1.5f;
            // Network requests can arrive before the next fixed physics step.
            // Synchronize once per accepted shot so newly spawned colliders are
            // authoritative hit targets without relying on frame timing.
            Physics.SyncTransforms();
            if (Physics.Raycast(origin, solution.Direction, out RaycastHit hit,
                    DuskCombatBallistics.MaximumRangeMeters, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
            {
                ZombieHealth health = hit.collider.GetComponentInParent<ZombieHealth>();
                if (health != null)
                {
                    float damage = DuskCombatBallistics.BaseDamage;
                    if (hit.collider.bounds.max.y - hit.point.y <= .35f)
                        damage *= DuskCombatBallistics.HeadshotMultiplier;
                    health.TakeDamage(damage);
                    result.Hit = true;
                    result.Damage = damage;
                }
            }
            result.Accepted = true;
            result.Magazine = weapon.Magazine;
            result.Reserve = weapon.Reserve;
            SendWeaponResult(connection, result);
            return true;
        }

        private void ApplyWeaponResult(DuskWeaponResultMessage message)
        {
            if (playerTransform == null) return;
            DuskFirstPersonWeapon weapon = playerTransform.GetComponent<DuskFirstPersonWeapon>();
            weapon?.ApplyAuthoritativeResult(message);
        }

        public bool RejectClientWeaponResult(uint ownerId, DuskWeaponResultMessage message) => false;

        private AuthoritativeWeaponState GetAuthoritativeWeapon(uint ownerId)
        {
            if (!authoritativeWeapons.TryGetValue(ownerId, out AuthoritativeWeaponState weapon))
            {
                weapon = new AuthoritativeWeaponState();
                authoritativeWeapons.Add(ownerId, weapon);
            }
            return weapon;
        }

        private void TickAuthoritativeWeapons(float now)
        {
            if (!NetworkServer.active) return;
            foreach (KeyValuePair<uint, AuthoritativeWeaponState> pair in authoritativeWeapons)
            {
                AuthoritativeWeaponState weapon = pair.Value;
                if (weapon.ReloadEnds <= 0f || now < weapon.ReloadEnds) continue;
                int needed = DuskFirstPersonWeapon.MagazineCapacity - weapon.Magazine;
                int loaded = Mathf.Min(needed, weapon.Reserve);
                weapon.Magazine += loaded;
                weapon.Reserve -= loaded;
                weapon.ReloadEnds = 0f;
                if (!TryGetRemoteConnection(pair.Key, out NetworkConnectionToClient connection)) continue;
                SendWeaponResult(connection, new DuskWeaponResultMessage
                {
                    Sequence = weapon.LastSequence,
                    Accepted = true,
                    Hit = false,
                    Magazine = weapon.Magazine,
                    Reserve = weapon.Reserve,
                    Damage = 0f,
                    ReloadRemaining = 0f
                });
            }
        }

        private void SendWeaponResult(NetworkConnectionToClient connection, DuskWeaponResultMessage result)
        {
            if (connection == null) return;
            authoritativeWeaponResults[(uint)connection.connectionId] = result;
            connection.Send(result, DuskNextNetworkProtocol.ReliableChannel);
        }

        /// <summary>Returns the latest host-resolved result for one weapon owner.</summary>
        public DuskWeaponResultMessage GetLastAuthoritativeWeaponResult(uint ownerId)
        {
            return authoritativeWeaponResults.TryGetValue(ownerId, out DuskWeaponResultMessage result)
                ? result
                : default;
        }

        private void HandleServerConnected(NetworkConnectionToClient connection)
        {
            if (connection == null) return;
            uint ownerId = (uint)connection.connectionId;
            requestGuard.RemoveConnection(ownerId);
            EnsureSurvivalGameplay();
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay != null)
            {
                gameplay.EnsureInventoryOwner(ownerId, true);
                SendInventoryToConnection(ownerId);
                NetworkServer.SendToAll(new DuskCampfireStateMessage
                {
                    Campfires = gameplay.CaptureCampfireSnapshot()
                }, DuskNextNetworkProtocol.ReliableChannel, true);
            }
            if (!authoritativePlayers.ContainsKey(ownerId))
                authoritativePlayers[ownerId] = new PlayerSimulation("connection:" + ownerId, "Dusk Survivor " + ownerId);
        }

        private void HandleServerDisconnected(NetworkConnectionToClient connection)
        {
            if (connection == null) return;
            uint ownerId = (uint)connection.connectionId;
            requestGuard.RemoveConnection(ownerId);
            authoritativePlayers.Remove(ownerId);
            authoritativeWeapons.Remove(ownerId);
            authoritativeWeaponResults.Remove(ownerId);
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay != null) gameplay.RemoveInventoryOwner(ownerId);
        }

        private void ApplyWorldMessage(DuskWorldStateMessage message)
        {
            if (message.Seed == 0 || !Enum.IsDefined(typeof(WeatherKind), message.WeatherKind)) return;
            if (!IsFinite(message.Minute) || !IsFinite(message.Temperature) || !IsFinite(message.Humidity) ||
                !IsFinite(message.Pressure) || !IsFinite(message.Wind) || !IsFinite(message.WindDirection) ||
                !IsFinite(message.Cloudiness) || !IsFinite(message.Precipitation) || !IsFinite(message.Visibility) ||
                !IsFinite(message.Wetness) || !IsFinite(message.Radiation)) return;

            if (message.Seed != worldSeed)
            {
                RebuildWorldForSeed(message.Seed);
            }
            Clock = DuskGameClock.Start(message.Day, message.Minute);
            Weather = new WeatherState
            {
                Kind = (WeatherKind)message.WeatherKind,
                TemperatureC = Mathf.Clamp(message.Temperature, -80f, 65f),
                Humidity = Mathf.Clamp01(message.Humidity),
                PressureHpa = Mathf.Clamp(message.Pressure, 800f, 1200f),
                WindMps = Mathf.Clamp(message.Wind, 0f, 80f),
                WindDirection = Mathf.Repeat(message.WindDirection, 360f),
                Cloudiness = Mathf.Clamp01(message.Cloudiness),
                Precipitation = Mathf.Clamp01(message.Precipitation),
                VisibilityMeters = Mathf.Clamp(message.Visibility, 20f, 5000f),
                Wetness = Mathf.Clamp01(message.Wetness),
                Radiation = Mathf.Clamp01(message.Radiation)
            };
            StateChanged?.Invoke(Clock, Weather);
        }

        private void ApplyPlayerMessage(DuskPlayerStateMessage message)
        {
            if (!DuskNextNetworkProtocol.IsValidPlayerState(message)) return;
            DuskPlayerState previous = LocalPlayer ?? default;
            var state = new DuskPlayerState
            {
                PlayerId = "network", DisplayName = "Dusk Survivor", Health = message.Health, Hunger = message.Hunger,
                Thirst = message.Thirst, Stamina = message.Stamina, Fatigue = message.Fatigue, Temperature = message.Temperature,
                Radiation = message.Radiation, Morale = message.Morale, X = previous.X, Y = previous.Y,
                Z = previous.Z, Yaw = previous.Yaw
            };
            localSimulation?.RestoreState(state);
            LocalPlayer = state;
        }

        private void ApplyInventoryMessage(DuskInventoryStateMessage message)
        {
            EnsureSurvivalGameplay();
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay == null)
            {
                pendingInventoryMessage = message;
                return;
            }
            gameplay.ReplaceInventory(0, message.Entries);
        }

        private DuskThreatStateMessage CaptureAuthoritativeThreatState()
        {
            int engaged = 0;
            int searching = 0;
            ZombieAI[] zombies = FindObjectsByType<ZombieAI>(FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);
            for (int i = 0; i < zombies.Length; i++)
            {
                ZombieAwarenessState state = zombies[i].AwarenessState;
                if (state == ZombieAwarenessState.Engaged) engaged++;
                else if (state == ZombieAwarenessState.Searching) searching++;
            }
            return new DuskThreatStateMessage
            {
                Engaged = Mathf.Min(engaged, DuskNextNetworkProtocol.MaximumThreatCount),
                Searching = Mathf.Min(searching, DuskNextNetworkProtocol.MaximumThreatCount)
            };
        }

        private void ApplyThreatMessage(DuskThreatStateMessage message)
        {
            if (message.Engaged < 0 || message.Engaged > DuskNextNetworkProtocol.MaximumThreatCount ||
                message.Searching < 0 || message.Searching > DuskNextNetworkProtocol.MaximumThreatCount) return;
            EngagedThreatCount = message.Engaged;
            SearchingThreatCount = message.Searching;
        }

        /// <summary>Rejects a threat snapshot sent by a client.</summary>
        public bool RejectClientThreatState(uint ownerId, DuskThreatStateMessage message) => false;

        /// <summary>Applies a host-authoritative threat snapshot to the local HUD context.</summary>
        public bool ApplyAuthoritativeThreatSnapshot(DuskThreatStateMessage message)
        {
            ApplyThreatMessage(message);
            return EngagedThreatCount == message.Engaged && SearchingThreatCount == message.Searching;
        }

        /// <summary>
        /// Rejects a world snapshot sent by a client. World state is always
        /// produced by the host and broadcast through the server-to-client path.
        /// </summary>
        public bool RejectClientWorldState(uint ownerId, DuskWorldStateMessage message) => false;

        /// <summary>Rejects player vitals sent by a client.</summary>
        public bool RejectClientPlayerState(uint ownerId, DuskPlayerStateMessage message) => false;

        /// <summary>Rejects an inventory snapshot sent by a client.</summary>
        public bool RejectClientInventoryState(uint ownerId, DuskInventoryStateMessage message) => false;

        /// <summary>Rejects a campfire snapshot sent by a client.</summary>
        public bool RejectClientCampfireState(uint ownerId, DuskCampfireStateMessage message) => false;

        /// <summary>Applies a host-authoritative world snapshot to a client runtime.</summary>
        public bool ApplyAuthoritativeWorldSnapshot(DuskWorldStateMessage message)
        {
            ApplyWorldMessage(message);
            return worldSeed == message.Seed && Weather.Kind == (WeatherKind)message.WeatherKind;
        }

        /// <summary>Applies a host-authoritative inventory snapshot to the local client bag.</summary>
        public bool ApplyAuthoritativeInventorySnapshot(DuskInventoryStateMessage message)
        {
            ApplyInventoryMessage(message);
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay == null) return false;
            DuskInventoryEntry[] entries = gameplay.CaptureInventory(0);
            int expectedWood = entries.FirstOrDefault(entry => entry.Kind == ResourceKind.Wood).Amount;
            return gameplay.GetResource(0, ResourceKind.Wood) == expectedWood;
        }

        /// <summary>Returns the authoritative inventory snapshot for one connection owner.</summary>
        public DuskInventoryEntry[] CaptureAuthoritativeInventory(uint ownerId)
        {
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            return gameplay == null ? Array.Empty<DuskInventoryEntry>() : gameplay.CaptureInventory(ownerId);
        }

        /// <summary>Grants starter resources to one host-owned connection.</summary>
        public void EnsureAuthoritativeInventoryOwner(uint ownerId, bool grantStarterResources)
        {
            EnsureSurvivalGameplay();
            (survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay)?
                .EnsureInventoryOwner(ownerId, grantStarterResources);
        }

        /// <summary>Removes all inventory owned by a disconnected connection.</summary>
        public void RemoveAuthoritativeInventoryOwner(uint ownerId)
        {
            (survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay)?
                .RemoveInventoryOwner(ownerId);
        }

        /// <summary>Returns the current seed used by the generated world.</summary>
        public uint CurrentWorldSeed => worldSeed;

        /// <summary>Returns the current world renderer for integration assertions.</summary>
        public DuskWorldRenderer CurrentWorldRenderer => worldRenderer as DuskWorldRenderer;

        /// <summary>Sets the seed and rebuilds the generated world on a client.</summary>
        public bool RebuildWorldForSeed(uint seed)
        {
            if (seed == 0) return false;
            bool changed = worldSeed != seed;
            worldSeed = seed;
            ActiveSeed = seed;
            generator = new DuskWorldGenerator(seed);
            weatherSimulation = new WeatherSimulation(seed);
            if (worldRenderer != null && playerTransform != null)
                ((DuskWorldRenderer)worldRenderer).Initialize(seed, playerTransform);
            return changed;
        }

        /// <summary>
        /// Test seam for the authority boundary. A remote request is reduced to
        /// an action kind and sequence; the server supplies every mutable value.
        /// </summary>
        public bool ProcessAuthoritativeSurvivalRequest(uint ownerId, DuskSurvivalActionKind kind, uint sequence)
        {
            if (!NetworkServer.active) return false;
            DuskNetworkRequestDecision decision = requestGuard.TryAcceptAction(
                ownerId, sequence, (int)kind, Time.unscaledTime);
            if (decision != DuskNetworkRequestDecision.Accepted) return false;

            EnsureSurvivalGameplay();
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay == null) return false;
            gameplay.EnsureInventoryOwner(ownerId, false);

            Transform authoritativeTransform = null;
            if (TryGetRemoteConnection(ownerId, out NetworkConnectionToClient connection) && connection.identity != null)
                authoritativeTransform = connection.identity.transform;
            if (authoritativeTransform == null)
            {
                if (ownerId != 0 || playerTransform == null) return false;
                authoritativeTransform = playerTransform;
            }

            if (!gameplay.ApplyAuthoritativeAction(
                    kind,
                    authoritativeTransform.position,
                    authoritativeTransform.eulerAngles.y,
                    ownerId))
                return false;

            ApplyAuthoritativeVitals(ownerId, kind);
            SendInventoryToConnection(ownerId);
            SendPlayerStateToConnection(ownerId, GetAuthoritativeSimulation(ownerId));
            if (kind == DuskSurvivalActionKind.BuildCampfire || kind == DuskSurvivalActionKind.FeedCampfire)
            {
                NetworkServer.SendToAll(new DuskCampfireStateMessage
                {
                    Campfires = gameplay.CaptureCampfireSnapshot()
                }, DuskNextNetworkProtocol.ReliableChannel, true);
                Save();
            }
            return true;
        }

        /// <summary>Reads a resource from one authoritative connection inventory.</summary>
        public int GetAuthoritativeResource(uint ownerId, ResourceKind kind)
        {
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            return gameplay == null ? 0 : gameplay.GetResource(ownerId, kind);
        }

        /// <summary>Adds resources to one authoritative connection inventory.</summary>
        public bool AddAuthoritativeResource(uint ownerId, ResourceKind kind, int amount)
        {
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            return gameplay != null && gameplay.AddResource(ownerId, kind, amount);
        }

        /// <summary>Removes resources from one authoritative connection inventory.</summary>
        public bool RemoveAuthoritativeResource(uint ownerId, ResourceKind kind, int amount)
        {
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            return gameplay != null && gameplay.RemoveResource(ownerId, kind, amount);
        }

        /// <summary>Returns the player vitals owned by one authoritative connection.</summary>
        public DuskPlayerState GetAuthoritativePlayerState(uint ownerId)
        {
            return GetAuthoritativeSimulation(ownerId).State;
        }

        /// <summary>
        /// Restores one owner's vitals on the host. Remote clients cannot call
        /// this path because the server session is the only accepted authority.
        /// </summary>
        public bool RestoreAuthoritativePlayerState(uint ownerId, DuskPlayerState state)
        {
            if (!NetworkServer.active || !CanManagePersistence) return false;
            PlayerSimulation simulation = GetAuthoritativeSimulation(ownerId);
            simulation.RestoreState(state);
            if (ownerId == 0)
            {
                LocalPlayer = simulation.State;
                return true;
            }
            SendPlayerStateToConnection(ownerId, simulation);
            return true;
        }

        /// <summary>Captures one owner's vitals as a host-authoritative snapshot.</summary>
        public DuskPlayerStateMessage CaptureAuthoritativePlayerSnapshot(uint ownerId)
        {
            if (!CanManagePersistence) return default;
            DuskPlayerState state = GetAuthoritativeSimulation(ownerId).State;
            return new DuskPlayerStateMessage
            {
                ConnectionId = ownerId,
                Health = state.Health,
                Hunger = state.Hunger,
                Thirst = state.Thirst,
                Stamina = state.Stamina,
                Fatigue = state.Fatigue,
                Temperature = state.Temperature,
                Radiation = state.Radiation,
                Morale = state.Morale
            };
        }

        /// <summary>Sends one owner's vitals only to that owner's connection.</summary>
        public bool SendAuthoritativePlayerSnapshot(uint ownerId)
        {
            if (!TryGetRemoteConnection(ownerId, out NetworkConnectionToClient connection)) return false;
            SendPlayerStateToConnection(ownerId, GetAuthoritativeSimulation(ownerId));
            return connection != null;
        }

        /// <summary>Applies a trusted host vitals snapshot to the local client view.</summary>
        public bool ApplyAuthoritativePlayerSnapshot(DuskPlayerStateMessage message)
        {
            if (!DuskNextNetworkProtocol.IsValidPlayerState(message)) return false;

            ApplyPlayerMessage(message);
            return LocalPlayer.HasValue && Mathf.Abs(LocalPlayer.Value.Stamina - message.Stamina) < .0001f &&
                Mathf.Abs(LocalPlayer.Value.Fatigue - message.Fatigue) < .0001f;
        }

        /// <summary>Returns the current authoritative world/weather state.</summary>
        public WeatherState CurrentAuthoritativeWeather => Weather;

        /// <summary>Returns the current authoritative clock.</summary>
        public DuskGameClock CurrentAuthoritativeClock => Clock;

        /// <summary>Applies one validated client movement payload to the host controller.</summary>
        public bool ProcessAuthoritativeMovement(uint ownerId, DuskInputMessage message)
        {
            if (!NetworkServer.active) return false;
            DuskNetworkRequestDecision decision = requestGuard.TryAcceptInput(
                ownerId, message, Time.unscaledTime);
            if (decision != DuskNetworkRequestDecision.Accepted) return false;
            if (!TryGetRemoteConnection(ownerId, out NetworkConnectionToClient connection) || connection.identity == null)
                return false;
            DuskFeatures.Player.DuskNextPlayerController controller =
                connection.identity.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            if (controller == null) return false;
            DuskPlayerState authoritativeState = GetAuthoritativeSimulation(ownerId).State;
            bool moving = new Vector2(message.MoveX, message.MoveZ).sqrMagnitude > .0001f;
            DuskInputMessage authoritativeInput = message;
            authoritativeInput.Sprint = DuskFeatures.Player.DuskMovementRules.EffectiveSprint(
                authoritativeState, message.Sprint, moving);
            float movementScale = DuskFeatures.Player.DuskMovementRules.SpeedMultiplier(authoritativeState);
            controller.ApplyInput(authoritativeInput, movementScale);
            return true;
        }

        private void ApplyCampfireMessage(DuskCampfireStateMessage message)
        {
            EnsureSurvivalGameplay();
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay == null)
            {
                pendingCampfireMessage = message;
                return;
            }
            gameplay.ApplyCampfireSnapshot(message.Campfires);
        }

        private PlayerSimulation GetAuthoritativeSimulation(uint ownerId)
        {
            if (ownerId == 0)
            {
                if (localSimulation == null) localSimulation = new PlayerSimulation("local", "Dusk Survivor");
                return localSimulation;
            }
            if (!authoritativePlayers.TryGetValue(ownerId, out PlayerSimulation simulation))
            {
                simulation = new PlayerSimulation("connection:" + ownerId, "Dusk Survivor " + ownerId);
                authoritativePlayers.Add(ownerId, simulation);
            }
            return simulation;
        }

        private void ApplyAuthoritativeVitals(uint ownerId, DuskSurvivalActionKind kind)
        {
            PlayerSimulation simulation = GetAuthoritativeSimulation(ownerId);
            switch (kind)
            {
                case DuskSurvivalActionKind.DrinkWater:
                    simulation.Consume(0f, 28f, 0f);
                    break;
                case DuskSurvivalActionKind.EatFood:
                    simulation.Consume(24f, 0f, 0f);
                    break;
                case DuskSurvivalActionKind.UseMedicine:
                    simulation.RestoreHealth(35f, 60f);
                    break;
                case DuskSurvivalActionKind.CraftBandage:
                    simulation.ApplyMorale(3f);
                    break;
                case DuskSurvivalActionKind.CraftWaterFilter:
                    simulation.ReduceRadiation(4f);
                    simulation.ApplyMorale(2f);
                    break;
                case DuskSurvivalActionKind.Rest:
                    simulation.RecoverAtCampfire();
                    break;
            }
        }

        private bool TryGetRemoteConnection(uint ownerId, out NetworkConnectionToClient connection)
        {
            connection = null;
            return ownerId != 0 && NetworkServer.active &&
                   NetworkServer.connections.TryGetValue((int)ownerId, out connection);
        }

        private bool SendInventoryToConnection(uint ownerId)
        {
            if (!TryGetRemoteConnection(ownerId, out NetworkConnectionToClient connection)) return false;
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            if (gameplay == null) return false;
            connection.Send(new DuskInventoryStateMessage
            {
                Entries = gameplay.CaptureInventory(ownerId)
            }, DuskNextNetworkProtocol.ReliableChannel);
            return true;
        }

        /// <summary>
        /// Sends one connection's authoritative inventory only to that
        /// connection. Returns false when the owner is not connected.
        /// </summary>
        public bool SendAuthoritativeInventorySnapshot(uint ownerId)
        {
            return SendInventoryToConnection(ownerId);
        }

        private void SendPlayerStateToConnection(uint ownerId, PlayerSimulation simulation)
        {
            if (simulation == null || !TryGetRemoteConnection(ownerId, out NetworkConnectionToClient connection)) return;
            DuskPlayerState state = simulation.State;
            connection.Send(new DuskPlayerStateMessage
            {
                ConnectionId = ownerId, Health = state.Health, Hunger = state.Hunger, Thirst = state.Thirst,
                Stamina = state.Stamina, Fatigue = state.Fatigue, Temperature = state.Temperature,
                Radiation = state.Radiation, Morale = state.Morale
            }, DuskNextNetworkProtocol.ReliableChannel);
        }

        private void TickRemotePlayers(float dt)
        {
            if (!NetworkServer.active) return;
            DuskFeatures.Player.DuskSurvivalGameplay gameplay = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            foreach (KeyValuePair<uint, PlayerSimulation> pair in authoritativePlayers)
            {
                if (pair.Key == 0) continue;
                if (!TryGetRemoteConnection(pair.Key, out NetworkConnectionToClient connection) || connection.identity == null) continue;
                Transform player = connection.identity.transform;
                DuskFeatures.Player.DuskNextPlayerController controller = connection.identity.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
                float shelter = gameplay != null ? gameplay.GetShelterQuality(player.position) : 0f;
                pair.Value.Tick(dt, Weather, controller != null ? controller.Activity : 0f, shelter, 0f);
                pair.Value.Move(new Vector3Like(player.position.x, player.position.y, player.position.z), player.eulerAngles.y);
            }
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private System.Collections.IEnumerator CaptureMenuScreenshot()
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            LogMenuDiagnostics();
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "menu-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Menu verification screenshot: " + path);
            yield return null;
        }

        private System.Collections.IEnumerator CaptureGameplayScreenshot()
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            Debug.Log("[DuskNext GameplayShot] StartOffline=" + started);
            yield return null;
            yield return new WaitForEndOfFrame();
            LogGameplayDiagnostics();
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "gameplay-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Gameplay verification screenshot: " + path);
            yield return null;
        }

        private System.Collections.IEnumerator CaptureCampfireScreenshot()
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            EnsureSurvivalGameplay();
            DuskFeatures.Player.DuskSurvivalGameplay survival = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            survival.RestoreState(new DuskWorldSnapshot
            {
                Inventory = new DuskInventoryEntry[0], Campfires = new DuskCampfireState[0]
            });
            survival.AddResource(ResourceKind.Wood, 6);
            survival.AddResource(ResourceKind.Stone, 3);
            bool built = survival.TryBuildCampfire();
            Clock = DuskGameClock.Start(1, 1140f);
            Weather = weatherSimulation.State;
            environment ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskEnvironmentPresenter")) as MonoBehaviour;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            DuskFeatures.Player.DuskNextCameraController view = FindAnyObjectByType<DuskFeatures.Player.DuskNextCameraController>();
            view?.SetViewAngles(0f, 24f);
            (worldRenderer as IDuskWorldRenderer)?.RebuildVisibleChunks(true);
            (worldRenderer as IDuskWorldRenderer)?.CompleteStreaming();
            for (int i = 0; i < 8; i++) yield return null;
            float shelter = playerTransform != null ? (survivalGameplay as ISurvivalGameplay).GetShelterQuality(playerTransform.position) : 0f;
            bool passed = started && built && survival.CampfireCount == 1 && survival.Campfires[0].IsLit && shelter > 0f;
            Debug.Log("[DuskNext CampfireShot] RESULT started=" + started + " built=" + built + " fires=" + survival.CampfireCount
                + " lit=" + (survival.CampfireCount > 0 && survival.Campfires[0].IsLit)
                + " shelter=" + shelter.ToString("F2") + " chunks=" + (worldRenderer != null ? (worldRenderer as DuskFeatures.World.DuskWorldRenderer).StreamedChunkCount : 0));
            yield return new WaitForEndOfFrame();
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "campfire-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Campfire verification screenshot: " + path);
            yield return null;
            yield return null;
            Application.Quit(passed ? 0 : 1);
        }

        private System.Collections.IEnumerator CaptureCityScreenshot()
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            Debug.Log("[DuskNext CityShot] StartOffline=" + started);
            yield return null;
            Vector2 cityCenter = FindNearestCityCenter();
            if (playerTransform == null) { Debug.LogError("[DuskNext CityShot] Player missing"); yield break; }
            DuskCityLayout.TryGetDistrict(worldSeed, cityCenter.x, cityCenter.y, out DuskCityDistrict district);
            Vector2 streetPoint = DuskCityLayout.LocalToWorld(district, new Vector2(0f, -28f));
            playerTransform.position = new Vector3(streetPoint.x, generator.Height(streetPoint.x, streetPoint.y) + 1.2f, streetPoint.y);
            playerTransform.rotation = Quaternion.Euler(0f, -district.Rotation * Mathf.Rad2Deg, 0f);
            // Use a repeatable 18:00 evening capture instead of a persisted world state.
            Clock = DuskGameClock.Start(1, 1080f);
            Weather = weatherSimulation.State;
            environment ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskEnvironmentPresenter")) as MonoBehaviour;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            (worldRenderer as IDuskWorldRenderer)?.RebuildVisibleChunks(true);
            (worldRenderer as IDuskWorldRenderer)?.CompleteStreaming();
            yield return null;
            yield return new WaitForEndOfFrame();
            Debug.Log("[DuskNext CityShot] center=" + cityCenter + " player=" + playerTransform.position + " urban=" + generator.IsUrban(cityCenter.x, cityCenter.y));
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "city-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] City verification screenshot: " + path);
            yield return null;
            Application.Quit(0);
        }

        private System.Collections.IEnumerator CaptureSpawnScreenshot()
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            Debug.Log("[DuskNext SpawnShot] StartOffline=" + started);
            // Verification captures the deterministic evening opening, not a persisted world state.
            bool flashlightRequested = HasCommandLineArgument("--dusk-flashlight-on");
            Clock = DuskGameClock.Start(1, flashlightRequested ? 1320f : 1080f);
            Weather = weatherSimulation.State;
            environment ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskEnvironmentPresenter")) as MonoBehaviour;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            DuskFeatures.Player.DuskNextPlayerController controller = playerTransform != null ? playerTransform.GetComponent<DuskFeatures.Player.DuskNextPlayerController>() : null;
            if (flashlightRequested && survivalGameplay != null)
            {
                DuskWorldSnapshot captureState = CreateSnapshot();
                captureState.Campfires = new DuskCampfireState[0];
                (survivalGameplay as ISurvivalGameplay).RestoreState(captureState);
            }
            controller?.Flashlight.SetOn(flashlightRequested);
            if (flashlightRequested)
            {
                DuskFeatures.Player.DuskNextCameraController view = controller.GetComponent<DuskFeatures.Player.DuskNextCameraController>();
                view?.SetViewAngles(0f, 10f);
            }
            yield return null;
            (worldRenderer as IDuskWorldRenderer)?.RebuildVisibleChunks(true);
            if (flashlightRequested) yield return new WaitForSeconds(.15f);
            yield return null;

            int protectedRenderers = 0;
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                Bounds bounds = renderer.bounds;
                float closestX = Mathf.Clamp(0f, bounds.min.x, bounds.max.x);
                float closestZ = Mathf.Clamp(0f, bounds.min.z, bounds.max.z);
                if (closestX * closestX + closestZ * closestZ > DuskSpawnProtection.ProtectedRadius * DuskSpawnProtection.ProtectedRadius) continue;
                // The origin terrain and the player/camera are not world props.
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                bool isTerrain = filter != null && filter.sharedMesh != null &&
                                 filter.sharedMesh.name.StartsWith("Terrain_", StringComparison.Ordinal);
                if (isTerrain || renderer.transform.IsChildOf(playerTransform)) continue;
                protectedRenderers++;
                Debug.Log("[DuskNext SpawnShot] protectedRenderer=" + renderer.name + " bounds=" + bounds);
            }
            bool flashlightReady = !flashlightRequested || (controller != null && controller.Flashlight != null &&
                controller.Flashlight.IsOn && controller.Flashlight.Beam.enabled && Camera.main != null &&
                Quaternion.Angle(controller.Flashlight.Rig.rotation, Camera.main.transform.rotation) < .01f);
            Debug.Log("[DuskNext SpawnShot] RESULT protectedRadius=" + DuskSpawnProtection.ProtectedRadius + " protectedRenderers=" + protectedRenderers
                + " flashlightRequested=" + flashlightRequested + " flashlightReady=" + flashlightReady);

            yield return new WaitForEndOfFrame();
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "spawn-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Spawn verification screenshot: " + path);
            yield return null;
            Application.Quit(started && flashlightReady ? 0 : 1);
        }

        private Vector2 FindNearestCityCenter()
        {
            for (int radius = 1; radius <= 8; radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius) continue;
                float wx = (x + .5f) * DuskCityLayout.AnchorSpacing;
                float wz = (z + .5f) * DuskCityLayout.AnchorSpacing;
                if (!DuskCityLayout.TryGetDistrict(worldSeed, wx, wz, out DuskCityDistrict district)) continue;
                if ((district.Center - new Vector2(wx, wz)).sqrMagnitude > 250f * 250f) continue;
                return district.Center;
            }
            for (int radius = 1; radius <= 8; radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius) continue;
                float wx = (x + .5f) * DuskCityLayout.AnchorSpacing;
                float wz = (z + .5f) * DuskCityLayout.AnchorSpacing;
                if (!DuskCityLayout.TryGetDistrict(worldSeed, wx, wz, out DuskCityDistrict district)) continue;
                if ((district.Center - new Vector2(wx, wz)).sqrMagnitude > 250f * 250f) continue;
                return district.Center;
            }
            return Vector2.zero;
        }

        private void LogGameplayDiagnostics()
        {
            Camera camera = Camera.main;
            DuskFeatures.Player.DuskNextPlayerController controller = playerTransform == null ? null : playerTransform.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            Debug.Log("[DuskNext GameplayShot] player=" + (playerTransform == null ? "<null>" : playerTransform.position.ToString("F2"))
                + " localPlayer=" + LocalPlayer.HasValue
                + " survival=" + (FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskSurvivalGameplay")) as MonoBehaviour != null)
                + " camera=" + (camera == null ? "<null>" : camera.name)
                + " cameraEnabled=" + (camera != null && camera.enabled)
                + " cameraPosition=" + (camera == null ? "<null>" : camera.transform.position.ToString("F2"))
                + " controller=" + (controller == null ? "<null>" : controller.LocalControl.ToString()));
            if (camera == null) return;
            Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(camera);
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            System.Collections.Generic.List<string> visible = new System.Collections.Generic.List<string>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                Bounds bounds = renderer.bounds;
                if (!GeometryUtility.TestPlanesAABB(frustum, bounds)) continue;
                float distance = Vector3.Distance(camera.transform.position, bounds.center);
                if (distance > 18f) continue;
                visible.Add(renderer.name + "@" + bounds.center.ToString("F1") + "+" + bounds.size.ToString("F1") + ":d" + distance.ToString("F1"));
            }
            visible.Sort();
            for (int i = 0; i < visible.Count; i++) Debug.Log("[DuskNext GameplayShot] nearRenderer=" + visible[i]);
        }

        /// <summary>
        /// Headless-friendly smoke test: boots directly into play, verifies the local
        /// player, survival runtime, playable area and camera, then closes the player.
        /// Enabled with the --dusk-startup-test command line argument.
        /// </summary>
        private System.Collections.IEnumerator StartupSelfTest()
        {
            const float budgetSeconds = 120f;
            const int expectedPlayableChunks = 9;
            const int expectedLiveRingChunks = 121;
            float start = Time.realtimeSinceStartup;
            float deadline = start + budgetSeconds;
            int frames = 0;
            float readySeconds = -1f;
            bool localPlayerSeen = false;
            bool survivalSeen = false;
            bool playableAreaSeen = false;
            bool cameraSeen = false;
            bool loadingCompletedSeen = false;
            bool liveRingCompletedSeen = false;
            var runtimeErrors = new List<string>();
            Application.LogCallback captureError = (condition, stackTrace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception) return;
                string detail = string.IsNullOrWhiteSpace(condition) ? "unknown error" : condition;
                if (detail.Length > 300) detail = detail.Substring(0, 300);
                runtimeErrors.Add(type + ": " + detail);
            };
            Application.logMessageReceived += captureError;
            string resultPath = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "startup-test-result.txt");
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(resultPath));
                System.IO.File.WriteAllText(resultPath, "status=started");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[DuskNext StartupTest] Could not write start marker: " + exception.Message);
            }

            try
            {
                while (Time.realtimeSinceStartup < deadline)
                {
                    frames++;
                    localPlayerSeen |= HasLocalPlayer && playerTransform != null;
                    survivalSeen |= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskSurvivalGameplay")) as MonoBehaviour != null;
                    DuskWorldRenderer renderer = worldRenderer as DuskWorldRenderer;
                    playableAreaSeen |= renderer != null && renderer.IsPlayableAreaReady &&
                        renderer.PlayableChunkCount == expectedPlayableChunks;
                    Camera camera = Camera.main;
                    cameraSeen |= camera != null && camera.enabled;
                    loadingCompletedSeen |= !IsLoadingForSession && loadingProgress.IsComplete &&
                        loadingProgress.Percent == 100;
                    liveRingCompletedSeen |= renderer != null && renderer.StreamingComplete &&
                        renderer.PlannedChunkCount == expectedLiveRingChunks &&
                        renderer.StreamedChunkCount == expectedLiveRingChunks &&
                        renderer.ChunkCount == expectedLiveRingChunks;
                    if (readySeconds < 0f && localPlayerSeen && survivalSeen && playableAreaSeen &&
                        cameraSeen && loadingCompletedSeen && liveRingCompletedSeen)
                        readySeconds = Time.realtimeSinceStartup - start;
                    if (readySeconds >= 0f) break;
                    yield return null;
                }
            }
            finally
            {
                Application.logMessageReceived -= captureError;
            }

            DuskWorldRenderer finalRenderer = worldRenderer as DuskWorldRenderer;
            bool passed = localPlayerSeen && survivalSeen && playableAreaSeen && cameraSeen &&
                loadingCompletedSeen && liveRingCompletedSeen && runtimeErrors.Count == 0;
            string playerPosition = playerTransform == null ? "<null>" : playerTransform.position.ToString("F2");
            string result = $"localPlayer={localPlayerSeen} survival={survivalSeen} playableArea={playableAreaSeen} camera={cameraSeen} loadingComplete={loadingCompletedSeen} liveRing={liveRingCompletedSeen} runtimeErrors={runtimeErrors.Count} ready={readySeconds:F2}s frames={frames} budget={budgetSeconds}s passed={passed}";
            result += $" renderer={worldRenderer != null} playableChunks={finalRenderer?.PlayableChunkCount ?? 0}/{expectedPlayableChunks} chunks={finalRenderer?.ChunkCount ?? 0} streamed={finalRenderer?.StreamedChunkCount ?? 0}/{finalRenderer?.PlannedChunkCount ?? 0} streamingComplete={finalRenderer?.StreamingComplete ?? false} progress={loadingProgress.Percent} playerPosition={playerPosition}";
            if (runtimeErrors.Count > 0)
                result += " errors=" + string.Join(" | ", runtimeErrors.GetRange(0, Math.Min(3, runtimeErrors.Count)));
            Debug.Log("[DuskNext StartupTest] RESULT " + result);
            try
            {
                System.IO.File.WriteAllText(resultPath, "status=completed " + result);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[DuskNext StartupTest] Could not write result marker: " + exception.Message);
            }
            Application.Quit(passed ? 0 : 1);
        }

        private static void LogMenuDiagnostics()
        {
            Debug.Log("[DuskNext TMP] defaultFontAsset=" + (TMPro.TMP_Settings.defaultFontAsset == null ? "<null>" : TMPro.TMP_Settings.defaultFontAsset.name)
                + " atlas=" + (TMPro.TMP_Settings.defaultFontAsset != null && TMPro.TMP_Settings.defaultFontAsset.atlasTexture != null ? TMPro.TMP_Settings.defaultFontAsset.atlasTexture.name : "<null>"));
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
            for (int i = 0; i < canvases.Length; i++)
            {
                Debug.Log("[DuskNext Canvas] " + canvases[i].gameObject.name + " order=" + canvases[i].sortingOrder
                    + " children=" + canvases[i].transform.childCount);
            }
        }

        private void RestorePersistedState()
        {
            if (persistedStateRestored) return;
            if (!CanManagePersistence)
            {
                Debug.LogWarning("[DuskNext] A LAN client cannot restore local persistence before a host snapshot.");
                return;
            }
            persistedStateRestored = true;
            if (!DuskPersistence.TryLoad(out DuskWorldSnapshot snapshot, out string error))
            {
                Debug.Log("[DuskNext] Kayıt bulunamadı, yeni vardiya başlatılıyor: " + error);
                return;
            }
            worldSeed = snapshot.Seed == 0 ? worldSeed : snapshot.Seed;
            ActiveSeed = worldSeed;
            Clock = snapshot.Clock;
            generator = new DuskWorldGenerator(worldSeed);
            weatherSimulation = new WeatherSimulation(worldSeed);
            weatherSimulation.RestoreState(snapshot.Weather, Clock.Day, Clock.Normalized);
            AdminWeatherOverride = false;
            hasAdminWeatherState = false;
            Weather = weatherSimulation.State;
            pendingGameplayState = snapshot;
            Debug.Log("[DuskNext] Kayıt geri yüklendi: " + DuskPersistence.SavePath);
        }

        public DuskWorldSnapshot CreateSnapshot()
        {
            var snapshot = new DuskWorldSnapshot { Seed = worldSeed, Clock = Clock, Weather = Weather };
            if (survivalGameplay == null) survivalGameplay = FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskSurvivalGameplay")) as MonoBehaviour;
            if (survivalGameplay != null) (survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay).CaptureState(ref snapshot);
            return snapshot;
        }

        public void Save()
        {
            if (!CanManagePersistence)
            {
                Debug.LogWarning("[DuskNext] Only the host can save authoritative session state.");
                return;
            }
            DuskWorldSnapshot snapshot = CreateSnapshot();
            if (!DuskPersistence.TrySave(snapshot, out string error)) Debug.LogError("[DuskNext] Save failed: " + error);
        }

        public void Load()
        {
            if (!CanManagePersistence)
            {
                Debug.LogWarning("[DuskNext] Only the host can load authoritative session state.");
                return;
            }
            if (!DuskPersistence.TryLoad(out DuskWorldSnapshot snapshot, out string error)) { Debug.LogError("[DuskNext] Load failed: " + error); return; }
            worldSeed = snapshot.Seed == 0 ? worldSeed : snapshot.Seed;
            ActiveSeed = worldSeed; Clock = snapshot.Clock;
            generator = new DuskWorldGenerator(worldSeed); weatherSimulation = new WeatherSimulation(worldSeed);
            weatherSimulation.RestoreState(snapshot.Weather, Clock.Day, Clock.Normalized);
            if (worldRenderer != null && playerTransform != null)
                ((DuskFeatures.World.DuskWorldRenderer)worldRenderer).Initialize(worldSeed, playerTransform);
            AdminWeatherOverride = false;
            hasAdminWeatherState = false;
            Weather = weatherSimulation.State;
            EnsureSurvivalGameplay();
            (survivalGameplay as ISurvivalGameplay).RestoreState(snapshot);
            pendingGameplayState = null;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        public bool SetAdminFreezeTime(bool frozen)
        {
            if (!CanAdministerTime)
            {
                Debug.LogWarning("[DuskNext] Only the host can freeze authoritative time.");
                return false;
            }
            AdminFreezeTime = frozen;
            return true;
        }

        public void SetAdminTimeOfDay(float minuteOfDay)
        {
            if (!CanAdministerTime)
            {
                Debug.LogWarning("[DuskNext] Only the host can change authoritative time.");
                return;
            }
            if (!IsFinite(minuteOfDay))
            {
                Debug.LogWarning("[DuskNext] Invalid authoritative time value.");
                return;
            }
            Clock = new DuskGameClock
            {
                Day = Clock.Day,
                MinuteOfDay = Mathf.Repeat(minuteOfDay, 1440f),
                ElapsedSeconds = Clock.ElapsedSeconds
            };

            if (weatherSimulation != null)
            {
                if (AdminWeatherOverride && hasAdminWeatherState)
                {
                    weatherSimulation.TickManual(0f, Clock.Day, Clock.Normalized,
                        adminWeatherState.Precipitation, adminWeatherState.Kind);
                    adminWeatherState.TemperatureC = weatherSimulation.State.TemperatureC;
                    adminWeatherState.Wetness = weatherSimulation.State.Wetness;
                    adminWeatherState.LightningEnergy = weatherSimulation.State.LightningEnergy;
                    Weather = adminWeatherState;
                }
                else
                {
                    weatherSimulation.RefreshTime(Clock.Day, Clock.Normalized);
                    Weather = weatherSimulation.State;
                }
            }

            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        /// <summary>Triggers a complete realistic weather regime from the admin menu.</summary>
        public void SetAdminWeather(WeatherKind kind)
        {
            if (!Enum.IsDefined(typeof(WeatherKind), kind))
            {
                Debug.LogWarning("[DuskNext] Invalid authoritative weather regime.");
                return;
            }
            if (!CanAdministerWeather)
            {
                Debug.LogWarning("[DuskNext] Only the host can change authoritative weather.");
                return;
            }
            AdminWeatherOverride = true;
            if (weatherSimulation != null)
                weatherSimulation.Force(kind, Clock.Day, Clock.Normalized);

            Weather = weatherSimulation != null ? weatherSimulation.State : Weather;
            adminWeatherState = Weather;
            hasAdminWeatherState = true;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        /// <summary>Tunes the active manual regime without replacing its other weather values.</summary>
        public void SetAdminWeather(WeatherKind kind, float cloudiness, float precipitation, float windMps, float visibilityMeters)
        {
            if (!Enum.IsDefined(typeof(WeatherKind), kind))
            {
                Debug.LogWarning("[DuskNext] Invalid authoritative weather regime.");
                return;
            }
            if (!IsFinite(cloudiness) || !IsFinite(precipitation) || !IsFinite(windMps) || !IsFinite(visibilityMeters))
            {
                Debug.LogWarning("[DuskNext] Invalid authoritative weather measurement.");
                return;
            }
            if (!CanAdministerWeather)
            {
                Debug.LogWarning("[DuskNext] Only the host can change authoritative weather.");
                return;
            }
            WeatherState next;
            if (!AdminWeatherOverride || !hasAdminWeatherState || adminWeatherState.Kind != kind)
            {
                AdminWeatherOverride = true;
                if (weatherSimulation != null)
                    weatherSimulation.Force(kind, Clock.Day, Clock.Normalized);
                next = weatherSimulation != null ? weatherSimulation.State : Weather;
            }
            else
            {
                next = adminWeatherState;
            }

            next.Kind = kind;
            next.Cloudiness = Mathf.Clamp01(cloudiness);
            next.Precipitation = Mathf.Clamp01(precipitation);
            next.WindMps = Mathf.Max(0f, windMps);
            next.VisibilityMeters = Mathf.Clamp(visibilityMeters, 40f, 3500f);
            ConstrainAdminWeather(ref next, kind);
            Weather = next;
            adminWeatherState = next;
            hasAdminWeatherState = true;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        public void ClearAdminWeatherOverride()
        {
            if (!CanAdministerWeather)
            {
                Debug.LogWarning("[DuskNext] Only the host can resume authoritative weather.");
                return;
            }
            AdminWeatherOverride = false;
            hasAdminWeatherState = false;
            if (weatherSimulation != null) Weather = weatherSimulation.State;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        public void AdvanceWeatherCycle()
        {
            if (!CanAdministerWeather)
            {
                Debug.LogWarning("[DuskNext] Only the host can advance authoritative weather.");
                return;
            }
            AdminWeatherOverride = false;
            hasAdminWeatherState = false;
            if (weatherSimulation != null)
            {
                weatherSimulation.AdvanceCycle(Clock.Day, Clock.Normalized);
                Weather = weatherSimulation.State;
            }
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        private static void ConstrainAdminWeather(ref WeatherState state, WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Clear:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, 0f, .25f);
                    state.Precipitation = 0f;
                    state.WindMps = Mathf.Clamp(state.WindMps, 0f, 6f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 2000f, 3500f);
                    break;
                case WeatherKind.Cloudy:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .35f, .9f);
                    state.Precipitation = 0f;
                    state.WindMps = Mathf.Clamp(state.WindMps, 0f, 10f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 1200f, 3500f);
                    break;
                case WeatherKind.Rain:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .7f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, .2f, 1f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 2f, 16f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 300f, 1400f);
                    break;
                case WeatherKind.Storm:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .9f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, .6f, 1f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 8f, 30f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 100f, 600f);
                    break;
                case WeatherKind.Fog:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .2f, .8f);
                    state.Precipitation = 0f;
                    state.WindMps = Mathf.Clamp(state.WindMps, 0f, 3f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 40f, 200f);
                    break;
                case WeatherKind.Snow:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .65f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, .15f, 1f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 1f, 14f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 150f, 900f);
                    break;
                case WeatherKind.AcidRain:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .8f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, .25f, 1f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 3f, 20f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 200f, 1200f);
                    break;
                case WeatherKind.RadiationStorm:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .6f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, 0f, .35f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 5f, 25f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 100f, 800f);
                    break;
            }
        }
    }
}





