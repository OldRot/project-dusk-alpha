using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    /// <summary>Minimal, polished title screen for Project Dusk.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskNextTitleScreen : MonoBehaviour
    {
        public event Action<DuskNextMainMenuCommand> CommandRequested;

        private static readonly Color Bg = new Color(.05f, .05f, .05f, 1f);
        private static readonly Color Panel = new Color(.09f, .09f, .09f, .96f);
        private static readonly Color PanelSoft = new Color(.14f, .14f, .14f, 1f);
        private static readonly Color TextColor = new Color(.94f, .94f, .92f, 1f);
        private static readonly Color Muted = new Color(.66f, .66f, .64f, 1f);
        private static readonly Color Dim = new Color(.44f, .44f, .44f, 1f);
        private static readonly Color Accent = new Color(.94f, .94f, .92f, 1f);

        private readonly List<Button> choices = new List<Button>();
        private readonly List<TMP_Text> choiceLabels = new List<TMP_Text>();
        private GameObject root;
        private GameObject loadingLayer;
        private GameObject settingsLayer;
        private GameObject aboutLayer;
        private TMP_InputField playerName;
        private TMP_InputField address;
        private TMP_Text status;
        private TMP_Text mainStatus;
        private TMP_Text sensitivityValue;
        private TMP_Text fovValue;
        private TMP_Text qualityValue;
        private TMP_Text renderScaleValue;
        private TMP_Text shadowValue;
        private TMP_Text vsyncValue;
        private TMP_Text screenModeValue;
        private Image progressFill;
        private TMP_Text percentLabel;
        private Texture2D bgTexture;
        private RawImage backgroundImage;
        private bool visible;
        private bool built;
        private int shownPercent;

        public bool IsVisible => visible;
        /// <summary>True while the loading layer covers the menu.</summary>
        public bool IsLoading { get; private set; }
        public int LoadingPercent => shownPercent;
        public string PlayerName => playerName == null ? "Rot" : playerName.text.Trim();
        public string ServerAddress => address == null ? "127.0.0.1" : address.text.Trim();

        private void Awake()
        {
            DuskNextMainMenuPreferences.ApplyGraphicsSettings();
            EnsureBuilt();
            Show();
        }

        public void EnsureBuilt()
        {
            if (built) return;
            Build();
            built = true;
        }

        public void Show()
        {
            EnsureBuilt();
            visible = true;
            IsLoading = false;
            SetChoicesInteractable(true);
            root.SetActive(true);
            loadingLayer.SetActive(false);
            settingsLayer.SetActive(false);
            if (aboutLayer != null) aboutLayer.SetActive(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            FocusFirstChoice();
        }

        public void Hide()
        {
            EnsureBuilt();
            visible = false;
            IsLoading = false;
            SetChoicesInteractable(true);
            root.SetActive(false);
        }

        /// <summary>When live, hides the painted background so the streamed world behind the menu shows through.</summary>
        public void SetLiveBackdrop(bool live)
        {
            EnsureBuilt();
            if (backgroundImage != null) backgroundImage.enabled = !live;
        }

        private void SetChoicesInteractable(bool value)
        {
            for (int i = 0; i < choices.Count; i++) if (choices[i] != null) choices[i].interactable = value;
        }

        public void BeginLoading(string message)
        {
            EnsureBuilt();
            if (loadingLayer == null) return;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            IsLoading = true;
            visible = true;
            root.SetActive(true);
            settingsLayer.SetActive(false);
            if (aboutLayer != null) aboutLayer.SetActive(false);
            SetChoicesInteractable(false);
            loadingLayer.SetActive(true);
            SetLoadingProgress(0, message);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;
        }

        /// <summary>Updates the loading bar, the percentage and the phase line under the title.</summary>
        public void SetLoadingProgress(int percent, string message)
        {
            if (loadingLayer == null) return;
            shownPercent = Mathf.Clamp(percent, 0, 100);
            if (progressFill != null)
            {
                RectTransform rect = progressFill.rectTransform;
                rect.anchorMin = new Vector2(.2f, .33f);
                rect.anchorMax = new Vector2(Mathf.Lerp(.2f, .8f, shownPercent / 100f), .336f);
            }
            if (percentLabel != null) percentLabel.text = shownPercent.ToString() + "%";
            if (status != null && !string.IsNullOrEmpty(message)) status.text = message;
        }

        public void SetStatus(string message)
        {
            if (status != null) status.text = message;
            if (mainStatus != null) mainStatus.text = message;
        }

        public void SetPlayerName(string value)
        {
            if (playerName != null) playerName.text = string.IsNullOrWhiteSpace(value) ? "Rot" : value.Trim();
        }

        public void SetServerAddress(string value)
        {
            if (address != null) address.text = string.IsNullOrWhiteSpace(value) ? "127.0.0.1" : value.Trim();
        }

        public void ShowSettings()
        {
            EnsureBuilt();
            if (aboutLayer != null) aboutLayer.SetActive(false);
            settingsLayer.SetActive(true);
            RefreshSettings();
        }

        public void HideSettings()
        {
            EnsureBuilt();
            settingsLayer.SetActive(false);
            FocusFirstChoice();
        }

        public void ShowAbout()
        {
            EnsureBuilt();
            settingsLayer.SetActive(false);
            if (aboutLayer != null) aboutLayer.SetActive(true);
        }

        public void HideAbout()
        {
            EnsureBuilt();
            if (aboutLayer != null) aboutLayer.SetActive(false);
            FocusFirstChoice();
        }

        public void RequestPlayOffline() => CommandRequested?.Invoke(DuskNextMainMenuCommand.PlayOffline);
        public void RequestStartHost() => CommandRequested?.Invoke(DuskNextMainMenuCommand.StartHost);
        public void RequestConnect() => CommandRequested?.Invoke(DuskNextMainMenuCommand.Connect);
        public void RequestQuit() => CommandRequested?.Invoke(DuskNextMainMenuCommand.Quit);

        private void Update()
        {
            UpdateSelectionVisuals();
        }

        private void Build()
        {
            EnsureEventSystem();
            root = new GameObject("Dusk Next Title Screen", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32760;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;

            RawImage bg = RawImage("Background", root.transform);
            backgroundImage = bg;
            Stretch(bg.rectTransform);
            bgTexture = MakeBackgroundTexture(1600, 900);
            bg.texture = bgTexture;
            bg.color = Color.white;
            bg.raycastTarget = false;

            Image vignette = Image("Vignette", root.transform, new Color(0f, 0f, 0f, .18f));
            Stretch(vignette.rectTransform);
            vignette.raycastTarget = false;

            Image leftShade = Image("Left Shade", root.transform, new Color(0f, 0f, 0f, .28f));
            Set(leftShade.rectTransform, new Vector2(0f, 0f), new Vector2(.46f, 1f), Vector2.zero, Vector2.zero);
            leftShade.raycastTarget = false;

            Image panel = Image("Menu Panel", root.transform, new Color(0f, 0f, 0f, 0f));
            Set(panel.rectTransform, new Vector2(.06f, .08f), new Vector2(.44f, .90f), Vector2.zero, Vector2.zero);
            panel.raycastTarget = false;

            Image line = Image("Accent Line", root.transform, new Color(1f, 1f, 1f, .18f));
            Set(line.rectTransform, new Vector2(.06f, .10f), new Vector2(.06f, .86f), new Vector2(0f, 0f), new Vector2(1f, 0f));
            line.raycastTarget = false;

            BuildBrand();
            BuildIdentityFields();
            BuildChoices();
            BuildFooter();
            BuildSettings();
            BuildAbout();
            BuildLoadingLayer();
        }

        private void BuildBrand()
        {
            TMP_Text eyebrow = Tmp("Eyebrow", root.transform, "PROJECT DUSK", 15f, Accent);
            eyebrow.characterSpacing = 8f;
            eyebrow.fontStyle = FontStyles.Bold;
            Set(eyebrow.rectTransform, new Vector2(.09f, .82f), new Vector2(.35f, .85f), Vector2.zero, Vector2.zero);

            TMP_Text title = Tmp("Title", root.transform, "DUSK", 118f, TextColor);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 10f;
            Set(title.rectTransform, new Vector2(.085f, .67f), new Vector2(.44f, .82f), Vector2.zero, Vector2.zero);

            TMP_Text subtitle = Tmp("Subtitle", root.transform, "sessiz dunya / sicak isigik / hayatta kal", 16f, new Color(.58f,.58f,.56f,1f));
            subtitle.characterSpacing = 3f;
            Set(subtitle.rectTransform, new Vector2(.09f, .625f), new Vector2(.42f, .655f), Vector2.zero, Vector2.zero);

            TMP_Text mark = Tmp("Mark", root.transform, "01  —  GECE", 12f, new Color(.46f,.46f,.45f,1f));
            mark.characterSpacing = 6f;
            mark.alignment = TextAlignmentOptions.Right;
            Set(mark.rectTransform, new Vector2(.70f, .82f), new Vector2(.92f, .85f), Vector2.zero, Vector2.zero);

            Image sep = Image("Separator", root.transform, new Color(1f, 1f, 1f, .10f));
            Set(sep.rectTransform, new Vector2(.09f, .595f), new Vector2(.40f, .598f), Vector2.zero, Vector2.zero);
            sep.raycastTarget = false;
        }

        private void BuildIdentityFields()
        {
            TMP_Text nameLabel = Tmp("Name Label", root.transform, "OYUNCU ADI", 13f, Dim);
            nameLabel.characterSpacing = 4f;
            Set(nameLabel.rectTransform, new Vector2(.09f, .545f), new Vector2(.26f, .57f), Vector2.zero, Vector2.zero);

            playerName = Input("Player Name", root.transform, "Rot");
            Set(playerName.GetComponent<RectTransform>(), new Vector2(.09f, .49f), new Vector2(.40f, .54f), Vector2.zero, Vector2.zero);
            playerName.text = DuskNextMainMenuPreferences.LoadPlayerName();
            if (string.IsNullOrWhiteSpace(playerName.text) || playerName.text == "Player")
                playerName.text = "Rot";

            TMP_Text addressLabel = Tmp("Address Label", root.transform, "SUNUCU ADRESI", 13f, Dim);
            addressLabel.characterSpacing = 4f;
            Set(addressLabel.rectTransform, new Vector2(.09f, .445f), new Vector2(.28f, .47f), Vector2.zero, Vector2.zero);

            address = Input("Server Address", root.transform, "127.0.0.1");
            Set(address.GetComponent<RectTransform>(), new Vector2(.09f, .39f), new Vector2(.40f, .44f), Vector2.zero, Vector2.zero);
            address.text = "127.0.0.1";
        }

        private void BuildChoices()
        {
            Button offline = Choice("01", "OYNA", RequestPlayOffline);
            SetChoiceRow(offline, 320f);
            Button host = Choice("02", "SUNUCU KUR", RequestStartHost);
            SetChoiceRow(host, 272f);
            Button connect = Choice("03", "KATIL", RequestConnect);
            SetChoiceRow(connect, 224f);
            Button settings = Choice("04", "AYARLAR", ShowSettings);
            SetChoiceRow(settings, 176f);
            Button exit = Choice("05", "CIKIS", RequestQuit);
            SetChoiceRow(exit, 128f);

            choices.Add(offline);
            choices.Add(host);
            choices.Add(connect);
            choices.Add(settings);
            choices.Add(exit);

            ConfigureNavigation();
        }

        private void BuildFooter()
        {
            mainStatus = Tmp("Main Status", root.transform, "hazir", 13f, new Color(.50f,.50f,.49f,1f));
            Set(mainStatus.rectTransform, new Vector2(.09f, .155f), new Vector2(.40f, .185f), Vector2.zero, Vector2.zero);

            Button about = SmallTextButton("About Button", root.transform, "Hakkinda", ShowAbout);
            Set(about.GetComponent<RectTransform>(), new Vector2(.09f, .11f), new Vector2(.18f, .145f), Vector2.zero, Vector2.zero);

            TMP_Text ver = Tmp("Version", root.transform, "ALPHA 0.1  //  ROT", 12f, new Color(.48f, .49f, .48f, 1f));
            ver.alignment = TextAlignmentOptions.Right;
            ver.characterSpacing = 2f;
            Set(ver.rectTransform, new Vector2(.24f, .11f), new Vector2(.40f, .145f), Vector2.zero, Vector2.zero);
        }

        private GameObject settingsGameplayPage;
        private GameObject settingsGraphicsPage;
        private TMP_Text settingsTabLabel;

        private void BuildSettings()
        {
            settingsLayer = new GameObject("Settings", typeof(RectTransform));
            settingsLayer.transform.SetParent(root.transform, false);
            Stretch(settingsLayer.GetComponent<RectTransform>());

            Image shade = Image("Shade", settingsLayer.transform, new Color(0f, 0f, 0f, .62f));
            Stretch(shade.rectTransform);
            shade.raycastTarget = true;

            Image panel = Image("Panel", settingsLayer.transform, Panel);
            Set(panel.rectTransform, new Vector2(.12f, .08f), new Vector2(.88f, .92f), Vector2.zero, Vector2.zero);
            panel.raycastTarget = false;

            Image top = Image("Top Accent", settingsLayer.transform, Accent);
            Set(top.rectTransform, new Vector2(.12f, .916f), new Vector2(.88f, .92f), Vector2.zero, Vector2.zero);
            top.raycastTarget = false;

            TMP_Text title = Tmp("Settings Title", settingsLayer.transform, "AYARLAR", 38f, TextColor);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 3f;
            Set(title.rectTransform, new Vector2(.15f, .83f), new Vector2(.40f, .89f), Vector2.zero, Vector2.zero);

            TMP_Text hint = Tmp("Settings Hint", settingsLayer.transform, "Tum ayarlar kaydedilir. Degisiklikler geri alinabilir.", 14f, Dim);
            Set(hint.rectTransform, new Vector2(.15f, .80f), new Vector2(.60f, .83f), Vector2.zero, Vector2.zero);

            Button tabGameplay = Choice("G1", "OYNANIS", () => ShowSettingsPage(true), settingsLayer.transform);
            Set(tabGameplay.GetComponent<RectTransform>(), new Vector2(.58f, .84f), new Vector2(.69f, .885f), Vector2.zero, Vector2.zero);
            Button tabGraphics = Choice("G2", "GORUNTU", () => ShowSettingsPage(false), settingsLayer.transform);
            Set(tabGraphics.GetComponent<RectTransform>(), new Vector2(.70f, .84f), new Vector2(.81f, .885f), Vector2.zero, Vector2.zero);
            settingsTabLabel = Tmp("Settings Tab", settingsLayer.transform, "", 10f, Dim);
            Set(settingsTabLabel.rectTransform, new Vector2(.58f, .81f), new Vector2(.81f, .83f), Vector2.zero, Vector2.zero);

            settingsGameplayPage = new GameObject("Gameplay Page", typeof(RectTransform));
            settingsGameplayPage.transform.SetParent(settingsLayer.transform, false);
            Stretch(settingsGameplayPage.GetComponent<RectTransform>());
            settingsGraphicsPage = new GameObject("Graphics Page", typeof(RectTransform));
            settingsGraphicsPage.transform.SetParent(settingsLayer.transform, false);
            Stretch(settingsGraphicsPage.GetComponent<RectTransform>());

            // Gameplay/UI
            TMP_Text gameplayHeader = Tmp("Gameplay Header", settingsGameplayPage.transform, "OYNANIS / ARAYUZ", 13f, Accent);
            gameplayHeader.characterSpacing = 4f;
            Set(gameplayHeader.rectTransform, new Vector2(.15f, .75f), new Vector2(.40f, .78f), Vector2.zero, Vector2.zero);
            sensitivityValue = AddSettingRowTo(settingsGameplayPage.transform, "Sensitivity", "Hassasiyet", .15f, .48f, .69f, () => AdjustSensitivity(-.1f), () => AdjustSensitivity(.1f));
            fovValue = AddSettingRowTo(settingsGameplayPage.transform, "Field Of View", "Gorus Alani (FOV)", .15f, .48f, .63f, () => AdjustFieldOfView(-1f), () => AdjustFieldOfView(1f));
            AddSettingRowTo(settingsGameplayPage.transform, "Invert Y", "Y Ekseni Ters", .15f, .48f, .57f, () => ToggleInvertY(), () => ToggleInvertY());
            AddSettingRowTo(settingsGameplayPage.transform, "Head Bob", "Kafa Sallanmasi", .15f, .48f, .51f, () => ToggleHeadBob(), () => ToggleHeadBob());
            AddSettingRowTo(settingsGameplayPage.transform, "Crosshair", "Nisangah", .15f, .48f, .45f, () => ToggleCrosshair(), () => ToggleCrosshair());
            AddSettingRowTo(settingsGameplayPage.transform, "Show FPS", "FPS Goster", .15f, .48f, .39f, () => ToggleShowFps(), () => ToggleShowFps());
            AddSettingRowTo(settingsGameplayPage.transform, "Show Hints", "Ipuclari", .15f, .48f, .33f, () => ToggleHints(), () => ToggleHints());
            AddSettingRowTo(settingsGameplayPage.transform, "Show Clock", "Saat", .15f, .48f, .27f, () => ToggleClock(), () => ToggleClock());
            AddSettingRowTo(settingsGameplayPage.transform, "Show Coords", "Koordinat", .15f, .48f, .21f, () => ToggleCoords(), () => ToggleCoords());
            AddSettingRowTo(settingsGameplayPage.transform, "Master Volume", "Ana Ses", .15f, .48f, .15f, () => AdjustVolume(-.05f), () => AdjustVolume(.05f));

            AddSettingRowTo(settingsGameplayPage.transform, "Show Map Markers", "Harita Isaretleri", .52f, .85f, .69f, () => ToggleMapMarkers(), () => ToggleMapMarkers());
            AddSettingRowTo(settingsGameplayPage.transform, "Show Compass", "Pusula", .52f, .85f, .63f, () => ToggleCompass(), () => ToggleCompass());
            AddSettingRowTo(settingsGameplayPage.transform, "Camera Smoothing", "Kamera Yumusatma", .52f, .85f, .57f, () => ToggleCameraSmoothing(), () => ToggleCameraSmoothing());
            AddSettingRowTo(settingsGameplayPage.transform, "Sprint FOV", "Kosuda FOV", .52f, .85f, .51f, () => ToggleSprintFov(), () => ToggleSprintFov());
            AddSettingRowTo(settingsGameplayPage.transform, "HUD Opacity", "HUD Opakligi", .52f, .85f, .45f, () => AdjustHudOpacity(-.05f), () => AdjustHudOpacity(.05f));
            AddSettingRowTo(settingsGameplayPage.transform, "Map Zoom", "Harita Yakinlik", .52f, .85f, .39f, () => CycleMapZoom(-1), () => CycleMapZoom(1));
            AddSettingRowTo(settingsGameplayPage.transform, "Auto Save Hint", "Kayit Bildirimi", .52f, .85f, .33f, () => ToggleAutoSaveHint(), () => ToggleAutoSaveHint());
            AddSettingRowTo(settingsGameplayPage.transform, "Reduced Motion", "Azalt. Hareket", .52f, .85f, .27f, () => ToggleReducedMotion(), () => ToggleReducedMotion());
            AddSettingRowTo(settingsGameplayPage.transform, "Tooltips", "Bilgi Etiketleri", .52f, .85f, .21f, () => ToggleTooltips(), () => ToggleTooltips());
            AddSettingRowTo(settingsGameplayPage.transform, "Pause On Focus Loss", "Odak Kaybinda Duraklat", .52f, .85f, .15f, () => TogglePauseOnFocusLoss(), () => TogglePauseOnFocusLoss());

            // Graphics
            TMP_Text gfx = Tmp("Graphics Header", settingsGraphicsPage.transform, "KALITE / EKRAN", 13f, Accent);
            gfx.characterSpacing = 4f;
            Set(gfx.rectTransform, new Vector2(.15f, .75f), new Vector2(.40f, .78f), Vector2.zero, Vector2.zero);
            TMP_Text gfx2 = Tmp("Graphics Header 2", settingsGraphicsPage.transform, "POST ISLEME / DETAY", 13f, Accent);
            gfx2.characterSpacing = 4f;
            Set(gfx2.rectTransform, new Vector2(.52f, .75f), new Vector2(.80f, .78f), Vector2.zero, Vector2.zero);
            qualityValue = AddSettingRowTo(settingsGraphicsPage.transform, "Quality Preset", "Grafik Kalitesi", .15f, .48f, .69f, () => CycleQuality(-1), () => CycleQuality(1));
            renderScaleValue = AddSettingRowTo(settingsGraphicsPage.transform, "Render Scale", "Render Olcegi", .15f, .48f, .63f, () => AdjustRenderScale(-.05f), () => AdjustRenderScale(.05f));
            shadowValue = AddSettingRowTo(settingsGraphicsPage.transform, "Shadow Quality", "Golge Kalitesi", .15f, .48f, .57f, () => CycleShadowQuality(-1), () => CycleShadowQuality(1));
            screenModeValue = AddSettingRowTo(settingsGraphicsPage.transform, "Display Mode", "Ekran Modu", .15f, .48f, .51f, () => CycleScreenMode(-1), () => CycleScreenMode(1));
            vsyncValue = AddSettingRowTo(settingsGraphicsPage.transform, "VSync", "VSync", .15f, .48f, .45f, ToggleVSync, ToggleVSync);
            AddSettingRowTo(settingsGraphicsPage.transform, "FPS Limit", "FPS Limiti", .15f, .48f, .39f, () => CycleFpsLimit(-1), () => CycleFpsLimit(1));
            AddSettingRowTo(settingsGraphicsPage.transform, "Brightness", "Parlaklik", .15f, .48f, .33f, () => AdjustBrightness(-.05f), () => AdjustBrightness(.05f));
            AddSettingRowTo(settingsGraphicsPage.transform, "Fog", "Sis", .15f, .48f, .27f, () => ToggleFog(), () => ToggleFog());
            AddSettingRowTo(settingsGraphicsPage.transform, "Bloom", "Bloom", .15f, .48f, .21f, () => ToggleBloom(), () => ToggleBloom());
            AddSettingRowTo(settingsGraphicsPage.transform, "Vignette", "Vignette", .15f, .48f, .15f, () => ToggleVignette(), () => ToggleVignette());

            AddSettingRowTo(settingsGraphicsPage.transform, "Motion Blur", "Hareket Bulanikligi", .52f, .85f, .69f, () => ToggleMotionBlur(), () => ToggleMotionBlur());
            AddSettingRowTo(settingsGraphicsPage.transform, "Film Grain", "Film Grain", .52f, .85f, .63f, () => ToggleFilmGrain(), () => ToggleFilmGrain());
            AddSettingRowTo(settingsGraphicsPage.transform, "Chromatic", "Kromatik Sapma", .52f, .85f, .57f, () => ToggleChromatic(), () => ToggleChromatic());
            AddSettingRowTo(settingsGraphicsPage.transform, "Ambient Occlusion", "Ortam Golgesi (AO)", .52f, .85f, .51f, () => ToggleAo(), () => ToggleAo());
            AddSettingRowTo(settingsGraphicsPage.transform, "Texture Quality", "Doku Kalitesi", .52f, .85f, .45f, () => CycleTextureQuality(-1), () => CycleTextureQuality(1));
            AddSettingRowTo(settingsGraphicsPage.transform, "Anisotropic", "Anizotropik", .52f, .85f, .39f, () => CycleAnisotropic(-1), () => CycleAnisotropic(1));
            AddSettingRowTo(settingsGraphicsPage.transform, "Anti Aliasing", "Kenar Yumusatma", .52f, .85f, .33f, () => CycleAntiAliasing(-1), () => CycleAntiAliasing(1));
            AddSettingRowTo(settingsGraphicsPage.transform, "Shadow Distance", "Golge Mesafesi", .52f, .85f, .27f, () => CycleShadowDistance(-1), () => CycleShadowDistance(1));
            AddSettingRowTo(settingsGraphicsPage.transform, "Color Warmth", "Renk Sicakligi", .52f, .85f, .21f, () => AdjustColorWarmth(-.05f), () => AdjustColorWarmth(.05f));
            AddSettingRowTo(settingsGraphicsPage.transform, "Gamma", "Gamma", .52f, .85f, .15f, () => AdjustGamma(-.05f), () => AdjustGamma(.05f));

            Button back = Choice("06", "GERI DON", HideSettings, settingsLayer.transform);
            Set(back.GetComponent<RectTransform>(), new Vector2(.15f, .08f), new Vector2(.30f, .12f), Vector2.zero, Vector2.zero);
            ShowSettingsPage(true);
        }

        private void ShowSettingsPage(bool gameplay)
        {
            if (settingsGameplayPage != null) settingsGameplayPage.SetActive(gameplay);
            if (settingsGraphicsPage != null) settingsGraphicsPage.SetActive(!gameplay);
            if (settingsTabLabel != null) settingsTabLabel.text = gameplay ? "Sekme: Oynanis / Arayuz" : "Sekme: Goruntu / Performans";
        }


        private void BuildAbout()
        {
            aboutLayer = new GameObject("About", typeof(RectTransform));
            aboutLayer.transform.SetParent(root.transform, false);
            Stretch(aboutLayer.GetComponent<RectTransform>());

            Image shade = Image("Shade", aboutLayer.transform, new Color(0f, 0f, 0f, .62f));
            Stretch(shade.rectTransform);
            shade.raycastTarget = true;

            Image panel = Image("Panel", aboutLayer.transform, Panel);
            Set(panel.rectTransform, new Vector2(.22f, .20f), new Vector2(.78f, .78f), Vector2.zero, Vector2.zero);
            panel.raycastTarget = false;

            Image top = Image("Top Accent", aboutLayer.transform, Accent);
            Set(top.rectTransform, new Vector2(.22f, .776f), new Vector2(.78f, .78f), Vector2.zero, Vector2.zero);
            top.raycastTarget = false;

            TMP_Text title = Tmp("About Title", aboutLayer.transform, "HAKKINDA", 34f, TextColor);
            title.fontStyle = FontStyles.Bold;
            Set(title.rectTransform, new Vector2(.26f, .67f), new Vector2(.74f, .74f), Vector2.zero, Vector2.zero);

            TMP_Text body = Tmp("About Body", aboutLayer.transform,
                "Project Dusk\n\nKaranlik bir dunyada hayatta kalma oyunu.\nKesfet, topla, insa et ve hayatta kal.\n\nYapimci: Rot\nSurum: Alpha 0.1",
                20f, new Color(.80f, .80f, .77f, 1f));
            body.alignment = TextAlignmentOptions.TopLeft;
            body.textWrappingMode = TextWrappingModes.Normal;
            Set(body.rectTransform, new Vector2(.26f, .35f), new Vector2(.74f, .63f), Vector2.zero, Vector2.zero);

            Button back = SmallTextButton("About Back", aboutLayer.transform, "Geri", HideAbout);
            Set(back.GetComponent<RectTransform>(), new Vector2(.26f, .24f), new Vector2(.36f, .29f), Vector2.zero, Vector2.zero);

            aboutLayer.SetActive(false);
        }

        private readonly System.Collections.Generic.Dictionary<string, TMP_Text> settingValues = new System.Collections.Generic.Dictionary<string, TMP_Text>();

        private TMP_Text AddSettingRow(string key, string label, float xMin, float xMax, float anchorY, Action onMinus, Action onPlus)
        {
            return AddSettingRowTo(settingsLayer.transform, key, label, xMin, xMax, anchorY, onMinus, onPlus);
        }

        private TMP_Text AddSettingRowTo(Transform parent, string key, string label, float xMin, float xMax, float anchorY, Action onMinus, Action onPlus)
        {
            Image row = Image(key + " Row", parent, new Color(1f, 1f, 1f, .025f));
            Set(row.rectTransform, new Vector2(xMin, anchorY - .008f), new Vector2(xMax, anchorY + .048f), Vector2.zero, Vector2.zero);
            row.raycastTarget = false;

            TMP_Text name = Tmp(key, parent, label, 17f, TextColor);
            Set(name.rectTransform, new Vector2(xMin + .01f, anchorY), new Vector2(xMin + (xMax - xMin) * .52f, anchorY + .042f), Vector2.zero, Vector2.zero);

            Button minus = Small("-", parent);
            Set(minus.GetComponent<RectTransform>(), new Vector2(xMax - .11f, anchorY - .002f), new Vector2(xMax - .08f, anchorY + .042f), Vector2.zero, Vector2.zero);
            minus.onClick.AddListener(() => onMinus?.Invoke());

            TMP_Text value = Tmp(key + " Value", parent, "", 16f, Muted);
            value.alignment = TextAlignmentOptions.Center;
            Set(value.rectTransform, new Vector2(xMax - .075f, anchorY), new Vector2(xMax - .035f, anchorY + .042f), Vector2.zero, Vector2.zero);

            Button plus = Small("+", parent);
            Set(plus.GetComponent<RectTransform>(), new Vector2(xMax - .03f, anchorY - .002f), new Vector2(xMax, anchorY + .042f), Vector2.zero, Vector2.zero);
            plus.onClick.AddListener(() => onPlus?.Invoke());

            settingValues[key] = value;
            return value;
        }

        private void BuildLoadingLayer()
        {
            loadingLayer = new GameObject("Loading", typeof(RectTransform));
            loadingLayer.transform.SetParent(root.transform, false);
            Stretch(loadingLayer.GetComponent<RectTransform>());

            RawImage bg = RawImage("Loading Background", loadingLayer.transform);
            Stretch(bg.rectTransform);
            bg.texture = bgTexture;
            bg.color = new Color(.75f, .75f, .78f, 1f);
            bg.raycastTarget = true;

            Image shade = Image("Loading Shade", loadingLayer.transform, new Color(0f, 0f, 0f, .35f));
            Stretch(shade.rectTransform);
            shade.raycastTarget = false;

            TMP_Text mark = Tmp("Mark", loadingLayer.transform, "DUSK", 72f, TextColor);
            mark.fontStyle = FontStyles.Bold;
            mark.characterSpacing = 10f;
            mark.alignment = TextAlignmentOptions.Center;
            Set(mark.rectTransform, new Vector2(.2f, .52f), new Vector2(.8f, .68f), Vector2.zero, Vector2.zero);

            status = Tmp("Status", loadingLayer.transform, "Yukleniyor...", 18f, Muted);
            status.alignment = TextAlignmentOptions.Center;
            Set(status.rectTransform, new Vector2(.2f, .42f), new Vector2(.8f, .48f), Vector2.zero, Vector2.zero);

            Image track = Image("Progress Track", loadingLayer.transform, new Color(.18f, .18f, .18f, 1f));
            Set(track.rectTransform, new Vector2(.2f, .33f), new Vector2(.8f, .336f), Vector2.zero, Vector2.zero);
            track.raycastTarget = false;

            progressFill = Image("Progress", loadingLayer.transform, Accent);
            Set(progressFill.rectTransform, new Vector2(.2f, .33f), new Vector2(.2f, .336f), Vector2.zero, Vector2.zero);
            progressFill.raycastTarget = false;

            percentLabel = Tmp("Percent", loadingLayer.transform, "0%", 16f, Accent);
            percentLabel.alignment = TextAlignmentOptions.Center;
            Set(percentLabel.rectTransform, new Vector2(.45f, .28f), new Vector2(.55f, .32f), Vector2.zero, Vector2.zero);
        }

        private Button Choice(string number, string label, Action action, Transform parent = null)
        {
            GameObject item = new GameObject("Choice " + number, typeof(RectTransform), typeof(Image), typeof(Button));
            item.transform.SetParent(parent == null ? root.transform : parent, false);
            Image background = item.GetComponent<Image>();
            background.color = new Color(0f, 0f, 0f, .001f);
            Button button = item.GetComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.selectedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            colors.pressedColor = new Color(.75f, .75f, .75f, 1f);
            colors.fadeDuration = .06f;
            button.colors = colors;

            TMP_Text text = Tmp("Label", item.transform, label, 30f, new Color(.62f, .62f, .60f, 1f));
            text.fontStyle = FontStyles.Normal;
            text.characterSpacing = 4f;
            Set(text.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f));

            button.onClick.AddListener(() => action?.Invoke());
            choiceLabels.Add(text);
            return button;
        }

        private Button Small(string label, Transform parent)
        {
            GameObject item = new GameObject("Small " + label, typeof(RectTransform), typeof(Image), typeof(Button));
            item.transform.SetParent(parent, false);
            Image image = item.GetComponent<Image>();
            image.color = PanelSoft;
            Button button = item.GetComponent<Button>();
            button.targetGraphic = image;
            TMP_Text text = Tmp("Label", item.transform, label, 20f, TextColor);
            text.alignment = TextAlignmentOptions.Center;
            Stretch(text.rectTransform);
            return button;
        }

        private Button SmallTextButton(string name, Transform parent, string label, Action action)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            item.transform.SetParent(parent, false);
            Image image = item.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, .001f);
            Button button = item.GetComponent<Button>();
            button.targetGraphic = image;
            TMP_Text text = Tmp("Label", item.transform, label, 15f, Muted);
            text.alignment = TextAlignmentOptions.Left;
            Stretch(text.rectTransform);
            button.onClick.AddListener(() => action?.Invoke());
            return button;
        }

        private void ConfigureNavigation()
        {
            if (playerName == null || choices.Count == 0) return;
            Navigation inputNav = playerName.navigation;
            inputNav.mode = Navigation.Mode.Explicit;
            inputNav.selectOnDown = address;
            playerName.navigation = inputNav;

            Navigation addressNav = address.navigation;
            addressNav.mode = Navigation.Mode.Explicit;
            addressNav.selectOnUp = playerName;
            addressNav.selectOnDown = choices[0];
            address.navigation = addressNav;

            for (int i = 0; i < choices.Count; i++)
            {
                Button button = choices[i];
                if (button == null) continue;
                Navigation nav = button.navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = i == 0 ? address : choices[i - 1];
                nav.selectOnDown = i == choices.Count - 1 ? null : choices[i + 1];
                button.navigation = nav;
            }
        }

        private void UpdateSelectionVisuals()
        {
            if (choices.Count == 0) return;
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < choices.Count; i++)
            {
                bool active = choices[i] != null && selected == choices[i].gameObject;
                if (i < choiceLabels.Count && choiceLabels[i] != null)
                {
                    choiceLabels[i].color = active ? new Color(1f, 1f, 1f, 1f) : new Color(.58f, .58f, .56f, 1f);
                    choiceLabels[i].fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                }
            }
        }

        private void AdjustSensitivity(float delta)
        {
            float value = Mathf.Clamp(DuskNextMainMenuPreferences.LoadSensitivity() + delta,
                DuskNextMainMenuPreferences.MinSensitivity, DuskNextMainMenuPreferences.MaxSensitivity);
            DuskNextMainMenuPreferences.SetSensitivity(value);
            RefreshSettings();
        }

        private void AdjustFieldOfView(float delta)
        {
            float value = Mathf.Clamp(DuskNextMainMenuPreferences.LoadFieldOfView() + delta,
                DuskNextMainMenuPreferences.MinFieldOfView, DuskNextMainMenuPreferences.MaxFieldOfView);
            DuskNextMainMenuPreferences.SetFieldOfView(value);
            RefreshSettings();
        }

        private void CycleQuality(int delta)
        {
            int next = (DuskNextMainMenuPreferences.LoadQualityPreset() + delta + 4) % 4;
            DuskNextMainMenuPreferences.SetQualityPreset(next);
            RefreshSettings();
        }

        private void AdjustRenderScale(float delta)
        {
            float next = Mathf.Round((DuskNextMainMenuPreferences.LoadRenderScale() + delta) * 20f) / 20f;
            DuskNextMainMenuPreferences.SetRenderScale(next);
            RefreshSettings();
        }

        private void CycleShadowQuality(int delta)
        {
            int next = (DuskNextMainMenuPreferences.LoadShadowQuality() + delta + 4) % 4;
            DuskNextMainMenuPreferences.SetShadowQuality(next);
            RefreshSettings();
        }

        private void ToggleVSync()
        {
            DuskNextMainMenuPreferences.SetVSync(!DuskNextMainMenuPreferences.LoadVSync());
            RefreshSettings();
        }

        private void CycleScreenMode(int delta)
        {
            int next = (DuskNextMainMenuPreferences.LoadScreenMode() + delta + 3) % 3;
            DuskNextMainMenuPreferences.SetScreenMode(next);
            RefreshSettings();
        }

        private void SetSetting(string key, string value)
        {
            if (settingValues.TryGetValue(key, out TMP_Text t) && t != null) t.text = value;
        }

        private void RefreshSettings()
        {
            if (sensitivityValue != null) sensitivityValue.text = $"{DuskNextMainMenuPreferences.LoadSensitivity():0.0}";
            if (fovValue != null) fovValue.text = $"{DuskNextMainMenuPreferences.LoadFieldOfView():0}";
            if (qualityValue != null) qualityValue.text = DuskNextMainMenuPreferences.PresetNames[DuskNextMainMenuPreferences.LoadQualityPreset()];
            if (renderScaleValue != null) renderScaleValue.text = $"{Mathf.RoundToInt(DuskNextMainMenuPreferences.LoadRenderScale() * 100f)}%";
            if (shadowValue != null) shadowValue.text = DuskNextMainMenuPreferences.PresetNames[DuskNextMainMenuPreferences.LoadShadowQuality()];
            if (vsyncValue != null) vsyncValue.text = DuskNextMainMenuPreferences.LoadVSync() ? "ACIK" : "KAPALI";
            if (screenModeValue != null) screenModeValue.text = DuskNextMainMenuPreferences.ScreenModeNames[DuskNextMainMenuPreferences.LoadScreenMode()];

            SetSetting("Invert Y", DuskNextMainMenuPreferences.LoadInvertY() ? "ACIK" : "KAPALI");
            SetSetting("Head Bob", DuskNextMainMenuPreferences.LoadHeadBob() ? "ACIK" : "KAPALI");
            SetSetting("Crosshair", DuskNextMainMenuPreferences.LoadShowCrosshair() ? "ACIK" : "KAPALI");
            SetSetting("Show FPS", DuskNextMainMenuPreferences.LoadShowFps() ? "ACIK" : "KAPALI");
            SetSetting("Show Hints", DuskNextMainMenuPreferences.LoadShowHints() ? "ACIK" : "KAPALI");
            SetSetting("Show Clock", DuskNextMainMenuPreferences.LoadShowClock() ? "ACIK" : "KAPALI");
            SetSetting("Show Coords", DuskNextMainMenuPreferences.LoadShowCoordinates() ? "ACIK" : "KAPALI");
            SetSetting("Master Volume", $"{Mathf.RoundToInt(DuskNextMainMenuPreferences.LoadMasterVolume() * 100f)}%");
            SetSetting("FPS Limit", DuskNextMainMenuPreferences.FpsLimitName(DuskNextMainMenuPreferences.LoadFpsLimitIndex()));
            SetSetting("Brightness", $"{DuskNextMainMenuPreferences.LoadBrightness():0.00}");
            SetSetting("Fog", DuskNextMainMenuPreferences.LoadFog() ? "ACIK" : "KAPALI");
            SetSetting("Bloom", DuskNextMainMenuPreferences.LoadBloom() ? "ACIK" : "KAPALI");
            SetSetting("Vignette", DuskNextMainMenuPreferences.LoadVignette() ? "ACIK" : "KAPALI");
            SetSetting("Show Map Markers", DuskNextMainMenuPreferences.LoadShowMapMarkers() ? "ACIK" : "KAPALI");
            SetSetting("Show Compass", DuskNextMainMenuPreferences.LoadShowCompass() ? "ACIK" : "KAPALI");
            SetSetting("Camera Smoothing", DuskNextMainMenuPreferences.LoadCameraSmoothing() ? "ACIK" : "KAPALI");
            SetSetting("Sprint FOV", DuskNextMainMenuPreferences.LoadSprintFov() ? "ACIK" : "KAPALI");
            SetSetting("HUD Opacity", $"{Mathf.RoundToInt(DuskNextMainMenuPreferences.LoadHudOpacity() * 100f)}%");
            SetSetting("Map Zoom", DuskNextMainMenuPreferences.MapZoomName(DuskNextMainMenuPreferences.LoadMapZoom()));
            SetSetting("Auto Save Hint", DuskNextMainMenuPreferences.LoadAutoSaveHint() ? "ACIK" : "KAPALI");
            SetSetting("Reduced Motion", DuskNextMainMenuPreferences.LoadReducedMotion() ? "ACIK" : "KAPALI");
            SetSetting("Tooltips", DuskNextMainMenuPreferences.LoadTooltips() ? "ACIK" : "KAPALI");
            SetSetting("Pause On Focus Loss", DuskNextMainMenuPreferences.LoadPauseOnFocusLoss() ? "ACIK" : "KAPALI");
            SetSetting("Motion Blur", DuskNextMainMenuPreferences.LoadMotionBlur() ? "ACIK" : "KAPALI");
            SetSetting("Film Grain", DuskNextMainMenuPreferences.LoadFilmGrain() ? "ACIK" : "KAPALI");
            SetSetting("Chromatic", DuskNextMainMenuPreferences.LoadChromatic() ? "ACIK" : "KAPALI");
            SetSetting("Ambient Occlusion", DuskNextMainMenuPreferences.LoadAo() ? "ACIK" : "KAPALI");
            SetSetting("Texture Quality", DuskNextMainMenuPreferences.TextureQualityName(DuskNextMainMenuPreferences.LoadTextureQuality()));
            SetSetting("Anisotropic", DuskNextMainMenuPreferences.AnisotropicName(DuskNextMainMenuPreferences.LoadAnisotropic()));
            SetSetting("Anti Aliasing", DuskNextMainMenuPreferences.AntiAliasingName(DuskNextMainMenuPreferences.LoadAntiAliasing()));
            SetSetting("Shadow Distance", DuskNextMainMenuPreferences.ShadowDistanceName(DuskNextMainMenuPreferences.LoadShadowDistanceIndex()));
            SetSetting("Color Warmth", $"{DuskNextMainMenuPreferences.LoadColorWarmth():0.00}");
            SetSetting("Gamma", $"{DuskNextMainMenuPreferences.LoadGamma():0.00}");
        }

        private void ToggleInvertY() { DuskNextMainMenuPreferences.SetInvertY(!DuskNextMainMenuPreferences.LoadInvertY()); RefreshSettings(); }
        private void ToggleHeadBob() { DuskNextMainMenuPreferences.SetHeadBob(!DuskNextMainMenuPreferences.LoadHeadBob()); RefreshSettings(); }
        private void ToggleCrosshair() { DuskNextMainMenuPreferences.SetShowCrosshair(!DuskNextMainMenuPreferences.LoadShowCrosshair()); RefreshSettings(); }
        private void ToggleShowFps() { DuskNextMainMenuPreferences.SetShowFps(!DuskNextMainMenuPreferences.LoadShowFps()); RefreshSettings(); }
        private void ToggleHints() { DuskNextMainMenuPreferences.SetShowHints(!DuskNextMainMenuPreferences.LoadShowHints()); RefreshSettings(); }
        private void ToggleClock() { DuskNextMainMenuPreferences.SetShowClock(!DuskNextMainMenuPreferences.LoadShowClock()); RefreshSettings(); }
        private void ToggleCoords() { DuskNextMainMenuPreferences.SetShowCoordinates(!DuskNextMainMenuPreferences.LoadShowCoordinates()); RefreshSettings(); }
        private void AdjustVolume(float delta) { DuskNextMainMenuPreferences.SetMasterVolume(DuskNextMainMenuPreferences.LoadMasterVolume() + delta); RefreshSettings(); }
        private void CycleFpsLimit(int delta) { int n = (DuskNextMainMenuPreferences.LoadFpsLimitIndex() + delta + 5) % 5; DuskNextMainMenuPreferences.SetFpsLimitIndex(n); RefreshSettings(); }
        private void AdjustBrightness(float delta) { DuskNextMainMenuPreferences.SetBrightness(DuskNextMainMenuPreferences.LoadBrightness() + delta); RefreshSettings(); }
        private void ToggleFog() { DuskNextMainMenuPreferences.SetFog(!DuskNextMainMenuPreferences.LoadFog()); RefreshSettings(); }
        private void ToggleBloom() { DuskNextMainMenuPreferences.SetBloom(!DuskNextMainMenuPreferences.LoadBloom()); RefreshSettings(); }
        private void ToggleVignette() { DuskNextMainMenuPreferences.SetVignette(!DuskNextMainMenuPreferences.LoadVignette()); RefreshSettings(); }
        private void ToggleMapMarkers() { DuskNextMainMenuPreferences.SetShowMapMarkers(!DuskNextMainMenuPreferences.LoadShowMapMarkers()); RefreshSettings(); }
        private void ToggleCompass() { DuskNextMainMenuPreferences.SetShowCompass(!DuskNextMainMenuPreferences.LoadShowCompass()); RefreshSettings(); }
        private void ToggleCameraSmoothing() { DuskNextMainMenuPreferences.SetCameraSmoothing(!DuskNextMainMenuPreferences.LoadCameraSmoothing()); RefreshSettings(); }
        private void ToggleSprintFov() { DuskNextMainMenuPreferences.SetSprintFov(!DuskNextMainMenuPreferences.LoadSprintFov()); RefreshSettings(); }
        private void AdjustHudOpacity(float d) { DuskNextMainMenuPreferences.SetHudOpacity(DuskNextMainMenuPreferences.LoadHudOpacity() + d); RefreshSettings(); }
        private void CycleMapZoom(int d) { DuskNextMainMenuPreferences.SetMapZoom((DuskNextMainMenuPreferences.LoadMapZoom() + d + 3) % 3); RefreshSettings(); }
        private void ToggleAutoSaveHint() { DuskNextMainMenuPreferences.SetAutoSaveHint(!DuskNextMainMenuPreferences.LoadAutoSaveHint()); RefreshSettings(); }
        private void ToggleReducedMotion() { DuskNextMainMenuPreferences.SetReducedMotion(!DuskNextMainMenuPreferences.LoadReducedMotion()); RefreshSettings(); }
        private void ToggleTooltips() { DuskNextMainMenuPreferences.SetTooltips(!DuskNextMainMenuPreferences.LoadTooltips()); RefreshSettings(); }
        private void TogglePauseOnFocusLoss() { DuskNextMainMenuPreferences.SetPauseOnFocusLoss(!DuskNextMainMenuPreferences.LoadPauseOnFocusLoss()); RefreshSettings(); }
        private void ToggleMotionBlur() { DuskNextMainMenuPreferences.SetMotionBlur(!DuskNextMainMenuPreferences.LoadMotionBlur()); RefreshSettings(); }
        private void ToggleFilmGrain() { DuskNextMainMenuPreferences.SetFilmGrain(!DuskNextMainMenuPreferences.LoadFilmGrain()); RefreshSettings(); }
        private void ToggleChromatic() { DuskNextMainMenuPreferences.SetChromatic(!DuskNextMainMenuPreferences.LoadChromatic()); RefreshSettings(); }
        private void ToggleAo() { DuskNextMainMenuPreferences.SetAo(!DuskNextMainMenuPreferences.LoadAo()); RefreshSettings(); }
        private void CycleTextureQuality(int d) { DuskNextMainMenuPreferences.SetTextureQuality((DuskNextMainMenuPreferences.LoadTextureQuality() + d + 4) % 4); RefreshSettings(); }
        private void CycleAnisotropic(int d) { DuskNextMainMenuPreferences.SetAnisotropic((DuskNextMainMenuPreferences.LoadAnisotropic() + d + 3) % 3); RefreshSettings(); }
        private void CycleAntiAliasing(int d) { DuskNextMainMenuPreferences.SetAntiAliasing((DuskNextMainMenuPreferences.LoadAntiAliasing() + d + 4) % 4); RefreshSettings(); }
        private void CycleShadowDistance(int d) { DuskNextMainMenuPreferences.SetShadowDistanceIndex((DuskNextMainMenuPreferences.LoadShadowDistanceIndex() + d + 4) % 4); RefreshSettings(); }
        private void AdjustColorWarmth(float d) { DuskNextMainMenuPreferences.SetColorWarmth(DuskNextMainMenuPreferences.LoadColorWarmth() + d); RefreshSettings(); }
        private void AdjustGamma(float d) { DuskNextMainMenuPreferences.SetGamma(DuskNextMainMenuPreferences.LoadGamma() + d); RefreshSettings(); }

        private void FocusFirstChoice()
        {
            if (EventSystem.current == null || choices.Count == 0) return;
            for (int i = 0; i < choices.Count; i++)
                if (choices[i] != null && choices[i].gameObject.activeInHierarchy)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                    EventSystem.current.SetSelectedGameObject(choices[i].gameObject);
                    return;
                }
        }

        /// <summary>
        /// Keeps every main-menu choice in its own horizontal row. Using a stretched
        /// vertical anchor for rows with small offsets makes them overlap on tall
        /// screens, allowing the topmost Exit choice to intercept unrelated clicks.
        /// </summary>
        private static void SetChoiceRow(Button button, float bottom)
        {
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(.09f, 0f);
            rect.anchorMax = new Vector2(.40f, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.offsetMin = new Vector2(0f, bottom);
            rect.offsetMax = new Vector2(0f, bottom + 30f);
        }

        private static TMP_InputField Input(string name, Transform parent, string placeholderValue)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            item.transform.SetParent(parent, false);
            Image background = item.GetComponent<Image>();
            background.color = new Color(.13f, .14f, .145f, 1f);

            GameObject viewportObject = new GameObject("Text Area", typeof(RectTransform));
            viewportObject.transform.SetParent(item.transform, false);
            RectTransform viewport = viewportObject.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(12f, 6f);
            viewport.offsetMax = new Vector2(-12f, -6f);
            TMP_Text text = Tmp("Text", viewportObject.transform, string.Empty, 20f, TextColor);
            Stretch(text.rectTransform);
            TMP_Text placeholder = Tmp("Placeholder", viewportObject.transform, placeholderValue, 20f, new Color(.50f, .50f, .48f, 1f));
            Stretch(placeholder.rectTransform);
            TMP_InputField input = item.GetComponent<TMP_InputField>();
            input.targetGraphic = background;
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.caretColor = Accent;
            input.selectionColor = new Color(Accent.r, Accent.g, Accent.b, .35f);
            input.customCaretColor = true;
            return input;
        }

        private static TMP_Text Tmp(string name, Transform parent, string value, float size, Color color)
        {
            GameObject item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            TMP_Text text = item.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Left;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.richText = false;
            if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
            return text;
        }

        private static Image Image(string name, Transform parent, Color color)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image));
            item.transform.SetParent(parent, false);
            Image image = item.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static RawImage RawImage(string name, Transform parent)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            item.transform.SetParent(parent, false);
            return item.GetComponent<RawImage>();
        }

        private static Texture2D MakeBackgroundTexture(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Dusk Menu Background",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            // Dusk gradient: indigo zenith -> violet mid -> amber horizon glow.
            Color top = new Color(.05f, .07f, .15f, 1f);
            Color mid = new Color(.20f, .16f, .25f, 1f);
            Color low = new Color(.10f, .07f, .05f, 1f);
            var pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)(width - 1);
                    Color c = v > .45f
                        ? Color.Lerp(mid, top, Mathf.InverseLerp(.45f, 1f, v))
                        : Color.Lerp(low, mid, Mathf.InverseLerp(0f, .45f, v));

                    // amber horizon glow (setting sun just below the hill line)
                    float glow = Mathf.Exp(-Mathf.Pow(v - .17f, 2f) * 22f);
                    c = Color.Lerp(c, new Color(1f, .52f, .22f, 1f), glow * .72f);
                    float sunCore = Mathf.Exp(-((u - .74f) * (u - .74f) * 30f + (v - .19f) * (v - .19f) * 90f));
                    c = Color.Lerp(c, new Color(1f, .72f, .38f, 1f), sunCore * .85f);

                    // pale moon
                    float moon = Mathf.Exp(-((u - .78f) * (u - .78f) * 18f + (v - .72f) * (v - .72f) * 34f));
                    c = Color.Lerp(c, new Color(.82f, .82f, .80f, 1f), moon * .20f);

                    // distant hills (dark silhouettes against the amber glow)
                    float hill = .16f + Mathf.PerlinNoise(u * 2.2f, 0.4f) * .09f + Mathf.PerlinNoise(u * 7.5f, 1.9f) * .02f;
                    if (v < hill)
                    {
                        float depth = Mathf.InverseLerp(hill, 0f, v);
                        Color hillColor = Color.Lerp(new Color(.10f, .07f, .06f, 1f), new Color(.02f, .015f, .015f, 1f), depth);
                        c = Color.Lerp(c, hillColor, .95f);
                    }

                    // village silhouette row along the horizon (houses, roofs, lit windows)
                    {
                        float houseT = u * 7f;
                        int houseIndex = Mathf.FloorToInt(houseT);
                        float houseFrac = houseT - houseIndex;
                        float houseHash = houseIndex * .6180339887f % 1f;
                        float houseLeft = houseIndex / 7f + .012f;
                        float houseRight = (houseIndex + 1) / 7f - .012f;
                        float wallTop = .27f + houseHash * .055f;
                        float roofPeak = wallTop + .045f + houseHash * .025f;
                        float roofLine = Mathf.Lerp(wallTop, roofPeak, 1f - Mathf.Abs(houseFrac * 2f - 1f));
                        if (u > houseLeft && u < houseRight && v > .10f)
                        {
                            if (v < wallTop)
                            {
                                c = Color.Lerp(c, new Color(.16f, .11f, .085f, 1f), .94f);
                                float winX = (houseFrac * 3f) % 1f;
                                float winY = (v * 13f) % 1f;
                                if (winX > .58f && winY > .55f)
                                {
                                    bool lit = ((houseIndex * 7 + Mathf.FloorToInt(houseFrac * 3f) * 3 + Mathf.FloorToInt(v * 13f)) % 3) == 0;
                                    c = lit ? new Color(1f, .74f, .38f, 1f) : new Color(.05f, .06f, .07f, 1f);
                                }
                            }
                            else if (v < roofLine)
                            {
                                c = Color.Lerp(c, new Color(.07f, .05f, .045f, 1f), .95f);
                            }
                        }
                        // poplar silhouettes
                        foreach (float px in new[] { .07f, .24f, .52f, .86f })
                        {
                            float halfWidth = .007f * (1f - v * .45f);
                            if (Mathf.Abs(u - px) < halfWidth && v > .16f && v < .52f)
                            {
                                c = Color.Lerp(c, new Color(.02f, .03f, .02f, 1f), .94f);
                            }
                        }
                        // utility poles + sagging wire
                        foreach (float px in new[] { .33f, .63f })
                        {
                            if (Mathf.Abs(u - px) < .0022f && v > .10f && v < .36f)
                            {
                                c = new Color(.05f, .04f, .035f, 1f);
                            }
                            if (v > .335f && v < .35f && Mathf.Abs(u - px) < .022f)
                            {
                                c = new Color(.05f, .04f, .035f, 1f);
                            }
                        }
                        if (u > .335f && u < .625f)
                        {
                            float wireY = .345f - Mathf.Sin((u - .335f) / .29f * Mathf.PI) * .04f;
                            if (Mathf.Abs(v - wireY) < .0012f)
                            {
                                c = new Color(.04f, .035f, .03f, 1f);
                            }
                        }
                    }

                    // subtle grain
                    float grain = (Mathf.PerlinNoise(u * 180f, v * 180f) - .5f) * .03f;
                    c.r = Mathf.Clamp01(c.r + grain);
                    c.g = Mathf.Clamp01(c.g + grain);
                    c.b = Mathf.Clamp01(c.b + grain);

                    // sparse stars
                    float star = Mathf.PerlinNoise(u * 140f, v * 140f);
                    if (star > .988f && v > .55f)
                        c += new Color(.10f, .10f, .10f, 0f) * Mathf.InverseLerp(.988f, 1f, star);

                    pixels[y * width + x] = c;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private void OnDestroy()
        {
            if (bgTexture != null) Destroy(bgTexture);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Set(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void EnsureEventSystem()
        {
            if (!Application.isPlaying || EventSystem.current != null) return;
            var eventObject = new GameObject("Dusk Next Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(eventObject);
        }
    }
}
