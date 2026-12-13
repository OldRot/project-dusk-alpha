using System;
using System.Collections;
using System.Reflection;
using TMPro;
using DuskPresentation.Settings;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    /// <summary>Optional command surface used by the DuskNext runtime host.</summary>
    public interface IDuskMainMenuHost
    {
        bool MenuSessionActive { get; }
        string MenuServerAddress { get; }
        void PlayOffline();
        void StartHost();
        void Connect(string address);
    }

    /// <summary>Runtime main menu for the compiled Dusk build.</summary>
    public sealed partial class DuskMainMenu : MonoBehaviour
    {
        private const string PlayerNameKey = "PlayerName";
        private const float HostTimeoutSeconds = 4f;
        private const float SessionShutdownTimeoutSeconds = 8f;

        private static readonly Color BackdropColor = DuskUiTheme.WithAlpha(DuskUiTheme.Carbon, 0.94f);
        private static readonly Color PanelColor = DuskUiTheme.WithAlpha(DuskUiTheme.Graphite, 0.98f);
        private static readonly Color Amber = DuskUiTheme.Amber;
        private static readonly Color AmberDim = DuskUiTheme.AmberDimForSlider;
        private static readonly Color TextPrimary = DuskUiTheme.PaleText;
        private static readonly Color TextMuted = DuskUiTheme.MutedText;
        private static readonly Color Danger = DuskUiTheme.Danger;
        private static TMP_FontAsset fallbackFont;
        private static DuskMainMenu instance;

        private Texture2D backdropTexture;
        private Sprite backdropSprite;
        private GameObject menuRoot;
        private GameObject mainPage;
        private GameObject settingsPage;
        private DuskSettingsPanel settingsPanel;
        private TMP_InputField playerNameInput;
        private TMP_InputField serverAddressInput;
        private TMP_Text statusText;
        private bool inGameSettingsOpen;
        private float previousTimeScale;
        private CursorLockMode previousCursorLockState;
        private bool previousCursorVisible;

        private object loginOwner;
        private IDuskMainMenuHost commandHost;
        private GameObject legacyLoginPanel;
        private TMP_InputField legacyNameInput;
        private MethodInfo hostClickedMethod;
        private Type networkServerType;
        private PropertyInfo networkServerActiveProperty;
        private Type networkClientType;
        private PropertyInfo networkClientActiveProperty;
        private PropertyInfo networkClientLocalPlayerProperty;
        private Type networkManagerType;
        private PropertyInfo networkManagerSingletonProperty;
        private MethodInfo networkManagerStopHostMethod;
        private MethodInfo networkManagerStopClientMethod;
        private Coroutine returnToMenuCoroutine;
        private float hostDeadline;
        private bool hostInProgress;

        /// <summary>Installs the menu using the original LoginManager references.</summary>
        public static void Install(object owner, GameObject legacyPanel, TMP_InputField legacyInput)
        {
            if (owner == null)
            {
                Debug.LogError("[Dusk Main Menu] Install failed: LoginManager owner is null.");
                return;
            }

            GameObject menuObject = new GameObject(
                "Dusk Main Menu",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            DontDestroyOnLoad(menuObject);

            DuskMainMenu menu = menuObject.AddComponent<DuskMainMenu>();
            if (!menu.Configure(owner, legacyPanel, legacyInput))
            {
                Destroy(menuObject);
                return;
            }

            instance = menu;
            Debug.Log("[Dusk Main Menu] Installed | runtime Canvas | legacy LoginManager preserved");
        }

        /// <summary>True while the persistent settings panel is open in gameplay.</summary>
        public static bool InGameSettingsOpen
        {
            get { return instance != null && instance.inGameSettingsOpen; }
        }

        /// <summary>True while the active Mirror host/client session is running.</summary>
        public static bool NetworkSessionActive
        {
            get { return instance != null && instance.IsNetworkSessionActive(); }
        }

        /// <summary>True while the runtime main menu is visible on its main page.</summary>
        public static bool MainMenuVisible
        {
            get
            {
                return instance != null &&
                       instance.menuRoot != null &&
                       instance.menuRoot.activeSelf &&
                       instance.mainPage != null &&
                       instance.mainPage.activeSelf;
            }
        }

        /// <summary>True while any page of the runtime main menu is visible.</summary>
        public static bool MenuVisible
        {
            get { return instance != null && instance.menuRoot != null && instance.menuRoot.activeSelf; }
        }

        /// <summary>
        /// Toggles the settings panel after the local host has started.
        /// Other gameplay menus keep priority and are never covered accidentally.
        /// </summary>
        public static bool TryToggleInGameSettings()
        {
            return instance != null && instance.TryToggleInGameSettingsInternal();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
            if (inGameSettingsOpen)
            {
                SetGameplayMenuOpen(false);
                inGameSettingsOpen = false;
                RestoreGameplayState();
            }
            else if (Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }
            if (returnToMenuCoroutine != null)
            {
                StopCoroutine(returnToMenuCoroutine);
                returnToMenuCoroutine = null;
            }
            if (backdropSprite != null) Destroy(backdropSprite);
            if (backdropTexture != null) Destroy(backdropTexture);
        }

        private bool Configure(object owner, GameObject legacyPanel, TMP_InputField legacyInput)
        {
            menuRoot = gameObject;
            loginOwner = owner;
            commandHost = owner as IDuskMainMenuHost;
            legacyLoginPanel = legacyPanel;
            legacyNameInput = legacyInput;
            hostClickedMethod = owner.GetType().GetMethod(
                "OnHostClicked",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null);
            networkServerType = Type.GetType("Mirror.NetworkServer, Mirror", false);
            if (networkServerType != null)
            {
                networkServerActiveProperty = networkServerType.GetProperty(
                    "active",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            }

            networkClientType = Type.GetType("Mirror.NetworkClient, Mirror", false);
            if (networkClientType != null)
            {
                networkClientActiveProperty = networkClientType.GetProperty(
                    "active",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                networkClientLocalPlayerProperty = networkClientType.GetProperty(
                    "localPlayer",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            }

            networkManagerType = Type.GetType("Mirror.NetworkManager, Mirror", false);
            if (networkManagerType != null)
            {
                networkManagerSingletonProperty = networkManagerType.GetProperty(
                    "singleton",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                networkManagerStopHostMethod = networkManagerType.GetMethod(
                    "StopHost",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);
                networkManagerStopClientMethod = networkManagerType.GetMethod(
                    "StopClient",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);
            }

            if (hostClickedMethod == null && commandHost == null)
            {
                Debug.LogError("[Dusk Main Menu] Install failed: LoginManager.OnHostClicked was not found.");
                return false;
            }

            fallbackFont = legacyInput != null && legacyInput.textComponent != null
                ? legacyInput.textComponent.font
                : null;

            DuskGraphicsSettings.ApplyStoredPreferences();
            DuskAudioSettings.ApplyStoredPreferences();
            DuskInputSettings.ApplyStoredPreferences();
            DuskGameSettings.ApplyStoredPreferences();

            BuildUi();
            LoadPreferences();

            // Hide the old panel only after the replacement UI is fully built.
            if (legacyLoginPanel != null)
            {
                legacyLoginPanel.SetActive(false);
            }
            return true;
        }

        private void LegacyBuildUi()
        {
            Canvas canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32760;

            CanvasScaler scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            Image backdrop = CreateImage("Backdrop", transform, BackdropColor);
            Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = false;
            ApplyProceduralBackdrop(backdrop);

            Image topRule = CreateImage("Top Rule", transform, new Color(Amber.r, Amber.g, Amber.b, 0.32f));
            SetRect(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(0f, 0f));
            topRule.raycastTarget = false;

            Image sideAccent = CreateImage("Side Accent", transform, Amber);
            SetRect(sideAccent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(104f, 0f), new Vector2(110f, 0f));
            sideAccent.raycastTarget = false;

            mainPage = CreatePage("Main Page");
            LegacyBuildMainPage(mainPage.transform);
            settingsPage = CreatePage("Settings Page");
            BuildSettingsPage(settingsPage.transform);
            settingsPage.SetActive(false);
        }

        private void LegacyBuildMainPage(Transform parent)
        {
            RectTransform card = CreateCard("Main Card", parent);
            SetRect(card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(154f, -445f), new Vector2(754f, 445f));

            TMP_Text eyebrow = CreateText("Eyebrow", card, "PROJECT DUSK // ALPHA", 19f, Amber, TextAlignmentOptions.Left);
            SetRect(eyebrow.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -112f), new Vector2(-46f, -62f));

            TMP_Text title = CreateText("Title", card, "DUSK", 84f, TextPrimary, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(42f, -228f), new Vector2(-46f, -110f));

            TMP_Text subtitle = CreateText("Subtitle", card, "LOCAL CO-OP  /  BUILD 0.1", 23f, TextMuted, TextAlignmentOptions.Left);
            SetRect(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -280f), new Vector2(-46f, -232f));

            Image divider = CreateImage("Divider", card, new Color(Amber.r, Amber.g, Amber.b, 0.55f));
            SetRect(divider.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -304f), new Vector2(-46f, -302f));

            TMP_Text nameLabel = CreateText("Player Name Label", card, "OPERATİF ADI", 17f, TextMuted, TextAlignmentOptions.Left);
            SetRect(nameLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -362f), new Vector2(-46f, -326f));

            playerNameInput = CreateInputField("Player Name", card);
            SetRect(playerNameInput.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -438f), new Vector2(-46f, -370f));
            playerNameInput.characterLimit = 24;
            playerNameInput.onValueChanged.AddListener(_ =>
            {
                PlayerPrefs.SetString(PlayerNameKey, playerNameInput.text);
                PlayerPrefs.Save();
            });

            Button playButton = CreateButton("Play Button", card, "OYUNA BAŞLA", Amber, TextPrimary);
            SetRect(playButton.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -518f), new Vector2(-46f, -448f));

            Button settingsButton = CreateButton("Settings Button", card, "AYARLAR", new Color(0.20f, 0.235f, 0.240f, 1f), TextPrimary);
            SetRect(settingsButton.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -588f), new Vector2(-46f, -528f));

            Button exitButton = CreateButton("Exit Button", card, "ÇIKIŞ", new Color(0.20f, 0.235f, 0.240f, 1f), TextPrimary);
            SetRect(exitButton.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -658f), new Vector2(-46f, -598f));

            statusText = CreateText("Status", card, "Yerel oyun • sürüm 0.1", 16f, TextMuted, TextAlignmentOptions.Left);
            SetRect(statusText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(46f, -714f), new Vector2(-46f, -676f));

            TMP_Text buildInfo = CreateText("Build Info", card, "PROJECT DUSK ALPHA  /  COMMUNITY BUILD", 15f, TextMuted, TextAlignmentOptions.Right);
            SetRect(buildInfo.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(46f, 26f), new Vector2(-46f, 58f));

            playButton.onClick.AddListener(BeginHost);
            settingsButton.onClick.AddListener(ShowSettings);
            exitButton.onClick.AddListener(ExitGame);
        }

        private void BuildSettingsPage(Transform parent)
        {
            settingsPanel = DuskSettingsPanel.Build(
                parent,
                fallbackFont,
                HandleSettingsBack,
                BeginReturnToMainMenu);
            if (settingsPanel != null)
            {
                settingsPanel.SetReturnToMainMenuVisible(false);
            }
        }

        private void LoadPreferences()
        {
            string savedName = PlayerPrefs.GetString(PlayerNameKey, "Oyuncu");
            playerNameInput.text = string.IsNullOrWhiteSpace(savedName) ? "Oyuncu" : savedName;
            if (serverAddressInput != null)
            {
                string savedAddress = commandHost != null ? commandHost.MenuServerAddress : "127.0.0.1";
                serverAddressInput.text = string.IsNullOrWhiteSpace(savedAddress) ? "127.0.0.1" : savedAddress;
            }
        }

        private void BeginOffline()
        {
            if (hostInProgress) return;
            if (commandHost == null)
            {
                statusText.color = Danger;
                statusText.text = "Yalnız oyna bu oturumda kullanılamıyor.";
                return;
            }

            SavePlayerName();
            statusText.color = TextMuted;
            statusText.text = "Yalnız oyna başlatılıyor...";
            hostInProgress = true;
            hostDeadline = Time.unscaledTime + HostTimeoutSeconds;
            try
            {
                commandHost.PlayOffline();
            }
            catch (Exception exception)
            {
                hostInProgress = false;
                statusText.color = Danger;
                statusText.text = "Yalnız oyna başlatılamadı.";
                Debug.LogError("[Dusk Main Menu] Offline invocation failed: " + exception);
            }
        }

        private void BeginConnect()
        {
            if (hostInProgress) return;
            if (commandHost == null)
            {
                statusText.color = Danger;
                statusText.text = "LAN bağlantısı bu oturumda kullanılamıyor.";
                return;
            }

            SavePlayerName();
            string address = serverAddressInput != null && !string.IsNullOrWhiteSpace(serverAddressInput.text)
                ? serverAddressInput.text.Trim()
                : commandHost.MenuServerAddress;
            statusText.color = TextMuted;
            statusText.text = "LAN bağlantısı kuruluyor...";
            hostInProgress = true;
            hostDeadline = Time.unscaledTime + HostTimeoutSeconds;
            try
            {
                commandHost.Connect(address);
            }
            catch (Exception exception)
            {
                hostInProgress = false;
                statusText.color = Danger;
                statusText.text = "LAN bağlantısı kurulamadı.";
                Debug.LogError("[Dusk Main Menu] Connect invocation failed: " + exception);
            }
        }

        private void SavePlayerName()
        {
            string playerName = playerNameInput != null && !string.IsNullOrWhiteSpace(playerNameInput.text)
                ? playerNameInput.text.Trim()
                : "Oyuncu";
            if (playerNameInput != null) playerNameInput.text = playerName;
            PlayerPrefs.SetString(PlayerNameKey, playerName);
            PlayerPrefs.Save();
            if (legacyNameInput != null) legacyNameInput.text = playerName;
        }

        private void BeginHost()
        {
            if (hostInProgress) return;

            SavePlayerName();

            statusText.color = TextMuted;
            statusText.text = "Sunucu başlatılıyor...";
            hostInProgress = true;
            hostDeadline = Time.unscaledTime + HostTimeoutSeconds;

            try
            {
                if (commandHost != null)
                {
                    commandHost.StartHost();
                }
                else
                {
                    hostClickedMethod.Invoke(loginOwner, null);
                }
            }
            catch (Exception exception)
            {
                hostInProgress = false;
                statusText.color = Danger;
                statusText.text = "Sunucu başlatılamadı. Yeniden deneyin.";
                Debug.LogError("[Dusk Main Menu] Host invocation failed: " + exception);
            }
        }

        private void LegacyUpdate()
        {
            if (!hostInProgress) return;

            bool serverActive = commandHost != null
                ? commandHost.MenuSessionActive
                : IsServerActive();
            if (serverActive)
            {
                hostInProgress = false;
                if (menuRoot != null && !inGameSettingsOpen && returnToMenuCoroutine == null)
                {
                    menuRoot.SetActive(false);
                }
                Debug.Log("[Dusk Main Menu] Host started successfully; menu closed.");
                return;
            }

            if (Time.unscaledTime >= hostDeadline)
            {
                hostInProgress = false;
                statusText.color = Danger;
                statusText.text = "Sunucu yanıt vermedi. Yeniden deneyin.";
            }
        }

        private bool IsServerActive()
        {
            if (networkServerType == null || networkServerActiveProperty == null) return false;
            try
            {
                return (bool)networkServerActiveProperty.GetValue(null, null);
            }
            catch
            {
                return false;
            }
        }

        private bool IsClientActive()
        {
            if (networkClientType == null || networkClientActiveProperty == null) return false;
            try
            {
                return (bool)networkClientActiveProperty.GetValue(null, null);
            }
            catch
            {
                return false;
            }
        }

        private bool IsNetworkSessionActive()
        {
            return IsServerActive() || IsClientActive();
        }

        private bool HasLocalNetworkPlayer()
        {
            if (networkClientType == null || networkClientLocalPlayerProperty == null) return false;
            try
            {
                object localPlayer = networkClientLocalPlayerProperty.GetValue(null, null);
                return localPlayer is UnityEngine.Object unityPlayer && unityPlayer != null;
            }
            catch
            {
                return false;
            }
        }

        private void ShowSettings()
        {
            mainPage.SetActive(false);
            settingsPage.SetActive(true);
            if (settingsPanel != null) settingsPanel.SetReturnToMainMenuVisible(false);
        }

        private bool TryToggleInGameSettingsInternal()
        {
            if (returnToMenuCoroutine != null)
            {
                return true;
            }

            if (!IsNetworkSessionActive())
            {
                return false;
            }

            if (inGameSettingsOpen)
            {
                CloseInGameSettings();
                return true;
            }

            if (AnyOtherGameplayMenuOpen())
            {
                return false;
            }

            OpenInGameSettings();
            return true;
        }

        private void OpenInGameSettings()
        {
            if (inGameSettingsOpen || settingsPage == null || menuRoot == null)
            {
                return;
            }

            inGameSettingsOpen = true;
            previousTimeScale = Time.timeScale;
            previousCursorLockState = Cursor.lockState;
            previousCursorVisible = Cursor.visible;

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SetGameplayMenuOpen(true);

            mainPage.SetActive(false);
            settingsPage.SetActive(true);
            if (settingsPanel != null) settingsPanel.SetReturnToMainMenuVisible(true);
            menuRoot.SetActive(true);
            Debug.Log("[Dusk In-Game Settings] Opened | ESC or GERİ DÖN closes");
        }

        private void CloseInGameSettings()
        {
            if (!inGameSettingsOpen)
            {
                return;
            }

            inGameSettingsOpen = false;
            SetGameplayMenuOpen(false);
            if (settingsPage != null) settingsPage.SetActive(false);
            if (mainPage != null) mainPage.SetActive(false);
            if (menuRoot != null) menuRoot.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetReturnToMainMenuVisible(false);
            RestoreGameplayState();
            Debug.Log("[Dusk In-Game Settings] Closed");
        }

        private void HandleSettingsBack()
        {
            if (returnToMenuCoroutine != null)
            {
                return;
            }

            if (inGameSettingsOpen)
            {
                CloseInGameSettings();
                return;
            }

            ShowMainPage();
        }

        private void BeginReturnToMainMenu()
        {
            if (returnToMenuCoroutine != null || !inGameSettingsOpen)
            {
                return;
            }

            if (settingsPanel != null) settingsPanel.SetReturnToMainMenuBusy(true);
            returnToMenuCoroutine = StartCoroutine(ReturnToMainMenuRoutine());
        }

        private IEnumerator ReturnToMainMenuRoutine()
        {
            // Let StartCoroutine assign returnToMenuCoroutine before any failure path resets it.
            yield return null;

            bool serverWasActive = IsServerActive();
            bool clientWasActive = IsClientActive();
            bool stopRequested = true;

            if (serverWasActive || clientWasActive)
            {
                try
                {
                    stopRequested = RequestNetworkStop(serverWasActive);
                }
                catch (Exception exception)
                {
                    Debug.LogError("[Dusk Main Menu] Session stop failed: " + exception);
                    stopRequested = false;
                }
            }

            if (!stopRequested)
            {
                FailReturnToMainMenu("Bağlantı kapatılamadı.");
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + SessionShutdownTimeoutSeconds;
            bool sessionInactive = false;
            bool localPlayerCleaned = false;
            while (Time.realtimeSinceStartup < deadline)
            {
                sessionInactive = !IsNetworkSessionActive();
                localPlayerCleaned = !HasLocalNetworkPlayer();
                if (sessionInactive && localPlayerCleaned)
                {
                    CompleteReturnToMainMenu();
                    yield break;
                }

                yield return null;
            }

            FailReturnToMainMenu(
                sessionInactive
                    ? "Yerel oyuncu temizlenemedi."
                    : "Bağlantı zamanında kapatılamadı.");
        }

        private bool RequestNetworkStop(bool serverWasActive)
        {
            if (networkManagerType == null ||
                networkManagerSingletonProperty == null)
            {
                return false;
            }

            object manager = networkManagerSingletonProperty.GetValue(null, null);
            if (!(manager is UnityEngine.Object unityManager) || unityManager == null)
            {
                return false;
            }

            if (serverWasActive)
            {
                if (networkManagerStopHostMethod == null) return false;
                networkManagerStopHostMethod.Invoke(unityManager, null);
            }
            else
            {
                if (networkManagerStopClientMethod == null) return false;
                networkManagerStopClientMethod.Invoke(unityManager, null);
            }

            Debug.Log("[Dusk Main Menu] Mirror session stop requested | role=" +
                      (serverWasActive ? "host" : "client"));
            return true;
        }

        private void LegacyCompleteReturnToMainMenu()
        {
            returnToMenuCoroutine = null;
            inGameSettingsOpen = false;
            SetGameplayMenuOpen(false);

            if (settingsPanel != null)
            {
                settingsPanel.SetReturnToMainMenuBusy(false);
                settingsPanel.SetReturnToMainMenuVisible(false);
            }
            if (settingsPage != null) settingsPage.SetActive(false);
            if (mainPage != null) mainPage.SetActive(true);
            if (menuRoot != null) menuRoot.SetActive(true);

            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            statusText.color = TextMuted;
            statusText.text = "Oturum kapatıldı.";
            Debug.Log("[Dusk Main Menu] Returned to main menu | Mirror session inactive");
        }

        private void FailReturnToMainMenu(string message)
        {
            returnToMenuCoroutine = null;
            if (settingsPanel != null)
            {
                settingsPanel.SetReturnToMainMenuError("ÇIKIŞ YAPILAMADI");
            }
            statusText.color = Danger;
            statusText.text = message;
            Debug.LogError("[Dusk Main Menu] Return to main menu failed: " + message);
        }

        private void RestoreGameplayState()
        {
            Time.timeScale = previousTimeScale;
            Cursor.lockState = previousCursorLockState;
            Cursor.visible = previousCursorVisible;
        }

        private bool AnyOtherGameplayMenuOpen()
        {
            MethodInfo method = GetUiStateMethod("AnyOpenExcept");
            if (method == null)
            {
                return false;
            }

            try
            {
                object result = method.Invoke(null, new object[] { this, null });
                return result is bool && (bool)result;
            }
            catch (Exception exception)
            {
                Debug.LogError("[Dusk In-Game Settings] Could not inspect UIState: " + exception);
                return false;
            }
        }

        private void SetGameplayMenuOpen(bool open)
        {
            MethodInfo method = GetUiStateMethod("SetOpen");
            if (method == null)
            {
                return;
            }

            try
            {
                method.Invoke(null, new object[] { this, open });
            }
            catch (Exception exception)
            {
                Debug.LogError("[Dusk In-Game Settings] Could not update UIState: " + exception);
            }
        }

        private static MethodInfo GetUiStateMethod(string methodName)
        {
            Type uiStateType = Type.GetType("UIState, Assembly-CSharp", false);
            if (uiStateType == null)
            {
                return null;
            }

            return uiStateType.GetMethod(
                methodName,
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        }

        private void LegacyShowMainPage()
        {
            settingsPage.SetActive(false);
            mainPage.SetActive(true);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            DuskGameSettings.ApplyFieldOfView();
            DuskInputSettings.ApplyToPlayerCameras();
            DuskAudioSettings.ApplyNow();
        }

        private static void ExitGame()
        {
            Application.Quit();
        }

        private GameObject CreatePage(string name)
        {
            GameObject page = new GameObject(name, typeof(RectTransform));
            page.transform.SetParent(transform, false);
            RectTransform rect = page.GetComponent<RectTransform>();
            Stretch(rect);
            return page;
        }

        private static RectTransform CreateCard(string name, Transform parent)
        {
            GameObject cardObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            cardObject.transform.SetParent(parent, false);
            Image card = cardObject.GetComponent<Image>();
            card.color = PanelColor;
            card.raycastTarget = true;
            return card.rectTransform;
        }

        private static TMP_Text CreateText(string name, Transform parent, string value, float size, Color color, TextAlignmentOptions alignment)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            TMP_Text text = textObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.richText = false;

            TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
            if (defaultFont == null) defaultFont = fallbackFont;
            if (defaultFont != null) text.font = defaultFont;
            if (name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                DuskUiTheme.ApplyFont(text, DuskUiTheme.TitleFont);
            }
            else if (name.IndexOf("Eyebrow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("Label", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("Status", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                DuskUiTheme.ApplyFont(text, DuskUiTheme.OperationFont);
            }
            else
            {
                DuskUiTheme.ApplyFont(text, DuskUiTheme.BodyFont);
            }
            return text;
        }

        private static Button CreateButton(string name, Transform parent, string label, Color background, Color foreground)
        {
            GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            Image image = buttonObject.GetComponent<Image>();
            image.color = background;
            image.raycastTarget = true;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.35f, 0.35f, 0.35f, 0.65f);
            colors.colorMultiplier = 1f;
            button.colors = colors;

            TMP_Text text = CreateText("Label", buttonObject.transform, label, 20f, foreground, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            return button;
        }

        private static TMP_InputField CreateInputField(string name, Transform parent)
        {
            GameObject inputObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputObject.transform.SetParent(parent, false);
            Image background = inputObject.GetComponent<Image>();
            background.color = new Color(0.09f, 0.11f, 0.115f, 1f);
            background.raycastTarget = true;

            GameObject viewportObject = new GameObject("Text Area", typeof(RectTransform));
            viewportObject.transform.SetParent(inputObject.transform, false);
            RectTransform viewport = viewportObject.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(18f, 8f);
            viewport.offsetMax = new Vector2(-18f, -8f);

            TMP_Text text = CreateText("Text", viewport, string.Empty, 21f, TextPrimary, TextAlignmentOptions.Left);
            Stretch(text.rectTransform);
            TMP_Text placeholder = CreateText("Placeholder", viewport, "Oyuncu", 21f, TextMuted, TextAlignmentOptions.Left);
            Stretch(placeholder.rectTransform);

            TMP_InputField input = inputObject.GetComponent<TMP_InputField>();
            input.targetGraphic = background;
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.caretColor = Amber;
            input.selectionColor = new Color(Amber.r, Amber.g, Amber.b, 0.45f);
            input.customCaretColor = true;
            return input;
        }

        private static Slider CreateSlider(string name, Transform parent)
        {
            GameObject sliderObject = new GameObject(name, typeof(RectTransform));
            sliderObject.transform.SetParent(parent, false);

            Image track = CreateImage("Track", sliderObject.transform, new Color(0.16f, 0.19f, 0.19f, 1f));
            Stretch(track.rectTransform);
            track.rectTransform.offsetMin = new Vector2(0f, 8f);
            track.rectTransform.offsetMax = new Vector2(0f, -8f);
            track.raycastTarget = false;

            GameObject fillAreaObject = new GameObject("Fill Area", typeof(RectTransform));
            fillAreaObject.transform.SetParent(sliderObject.transform, false);
            RectTransform fillArea = fillAreaObject.GetComponent<RectTransform>();
            fillArea.anchorMin = Vector2.zero;
            fillArea.anchorMax = Vector2.one;
            fillArea.offsetMin = Vector2.zero;
            fillArea.offsetMax = Vector2.zero;

            Image fill = CreateImage("Fill", fillArea, Amber);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = new Vector2(0f, 8f);
            fill.rectTransform.offsetMax = new Vector2(0f, -8f);
            fill.raycastTarget = false;

            GameObject handleAreaObject = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaObject.transform.SetParent(sliderObject.transform, false);
            RectTransform handleArea = handleAreaObject.GetComponent<RectTransform>();
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(10f, 0f);
            handleArea.offsetMax = new Vector2(-10f, 0f);

            Image handle = CreateImage("Handle", handleArea, TextPrimary);
            handle.rectTransform.sizeDelta = new Vector2(20f, 20f);

            Slider slider = sliderObject.AddComponent<Slider>();
            slider.targetGraphic = handle;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(parent, false);
            Image image = imageObject.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private void ApplyProceduralBackdrop(Image backdrop)
        {
            const int textureSize = 256;
            backdropTexture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false)
            {
                name = "Dusk Procedural Backdrop",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[textureSize * textureSize];
            for (int y = 0; y < textureSize; y++)
            {
                float vertical = y / (float)(textureSize - 1);
                for (int x = 0; x < textureSize; x++)
                {
                    float horizontal = x / (float)(textureSize - 1);
                    float distance = Mathf.Sqrt(
                        (horizontal - 0.18f) * (horizontal - 0.18f) +
                        (vertical - 0.56f) * (vertical - 0.56f));

                    Color carbon = Color.Lerp(
                        new Color(0.035f, 0.045f, 0.052f, 1f),
                        new Color(0.115f, 0.135f, 0.142f, 1f),
                        Mathf.Clamp01(vertical * 0.7f + horizontal * 0.3f));
                    float glow = Mathf.Clamp01(1f - distance * 1.65f) * 0.14f;
                    float grid = x % 32 == 0 || y % 32 == 0 ? 0.040f : 0f;

                    Color pixel = carbon;
                    pixel.r += Amber.r * glow;
                    pixel.g += Amber.g * glow;
                    pixel.b += Amber.b * glow;
                    pixel.r += grid;
                    pixel.g += grid;
                    pixel.b += grid;
                    pixels[y * textureSize + x] = pixel;
                }
            }

            backdropTexture.SetPixels32(pixels);
            backdropTexture.Apply(false, false);
            backdropSprite = Sprite.Create(
                backdropTexture,
                new Rect(0f, 0f, textureSize, textureSize),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            backdrop.sprite = backdropSprite;
            backdrop.type = Image.Type.Simple;
            backdrop.color = Color.white;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            rect.localScale = Vector3.one;
        }
    }
}

