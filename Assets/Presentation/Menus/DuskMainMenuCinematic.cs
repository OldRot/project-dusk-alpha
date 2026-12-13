using System;
using System.Collections;
using TMPro;
using DuskPresentation.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    /// <summary>
    /// Cinematic presentation layer for the runtime main menu. Behaviour and
    /// networking hooks remain in the isolated baseline implementation.
    /// </summary>
    public sealed partial class DuskMainMenu
    {
        private static readonly Color CinematicCarbon = new Color(0.025f, 0.030f, 0.031f, 0.985f);
        private static readonly Color CinematicGraphite = new Color(0.055f, 0.065f, 0.065f, 0.965f);
        private static readonly Color CinematicRaised = new Color(0.105f, 0.115f, 0.110f, 0.985f);
        private static readonly Color CinematicAmber = new Color(0.94f, 0.54f, 0.17f, 1f);
        private static readonly Color CinematicAmberSoft = new Color(0.55f, 0.29f, 0.08f, 1f);
        private static readonly Color CinematicText = new Color(0.94f, 0.94f, 0.90f, 1f);
        private static readonly Color CinematicMuted = new Color(0.56f, 0.60f, 0.58f, 1f);
        private static readonly Color CinematicSignal = new Color(0.38f, 0.78f, 0.57f, 1f);
        private static readonly Color CinematicDanger = new Color(0.82f, 0.20f, 0.16f, 1f);

        private CanvasGroup cinematicHeroGroup;
        private CanvasGroup cinematicNavGroup;
        private CanvasGroup cinematicChromeGroup;
        private Button cinematicPrimaryButton;
        private TMP_InputField cinematicNameInput;
        private Image cinematicStatusIndicator;
        private readonly Image[] cinematicButtonAccents = new Image[5];
        private readonly Button[] cinematicButtons = new Button[5];
        private RectTransform cinematicHeroRect;
        private RectTransform cinematicNavigationRect;
        private Coroutine cinematicEntranceRoutine;
        private bool cinematicFocusApplied;
        private float cinematicPulse;

        private void BuildUi()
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

            Image backdrop = CreateImage("Cinematic Backdrop", transform, CinematicCarbon);
            Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = false;
            ApplyCinematicBackdrop(backdrop);

            Image atmosphere = CreateImage("Atmosphere Wash", transform, new Color(0.16f, 0.085f, 0.025f, 0.16f));
            SetRect(atmosphere.rectTransform, new Vector2(0.38f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            atmosphere.raycastTarget = false;

            Image topRule = CreateImage("Top Rule", transform, new Color(CinematicAmber.r, CinematicAmber.g, CinematicAmber.b, 0.52f));
            SetRect(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), new Vector2(0f, 0f));
            topRule.raycastTarget = false;

            Image leftAccent = CreateImage("Left Accent", transform, CinematicAmber);
            SetRect(leftAccent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(68f, 0f), new Vector2(73f, 0f));
            leftAccent.raycastTarget = false;

            mainPage = CreatePage("Main Page");
            BuildMainPage(mainPage.transform);
            settingsPage = CreatePage("Settings Page");
            BuildSettingsPage(settingsPage.transform);
            settingsPage.SetActive(false);

            StartCinematicEntrance();
        }

        private void BuildMainPage(Transform parent)
        {
            Image layoutImage = CreateImage("Cinematic Layout", parent, new Color(0f, 0f, 0f, 0.001f));
            layoutImage.raycastTarget = false;
            RectTransform layout = layoutImage.rectTransform;
            Stretch(layout);

            RectTransform hero = CreateImage("Hero Column", layout, new Color(0f, 0f, 0f, 0.001f)).rectTransform;
            SetRect(hero, new Vector2(0f, 0f), new Vector2(0.58f, 1f), new Vector2(92f, 72f), new Vector2(-32f, -68f));
            cinematicHeroRect = hero;
            cinematicHeroGroup = hero.gameObject.AddComponent<CanvasGroup>();
            cinematicHeroGroup.alpha = 0f;

            RectTransform navigation = CreateImage("Navigation Column", layout, new Color(0f, 0f, 0f, 0.001f)).rectTransform;
            SetRect(navigation, new Vector2(0.61f, 0f), new Vector2(1f, 1f), new Vector2(0f, 72f), new Vector2(-92f, -68f));
            cinematicNavigationRect = navigation;
            cinematicNavGroup = navigation.gameObject.AddComponent<CanvasGroup>();
            cinematicNavGroup.alpha = 0f;

            BuildScreenFurniture(layout);
            BuildCinematicHero(hero);
            BuildCinematicNavigation(navigation);
            BuildCinematicChrome(layout);
        }

        private void BuildCinematicHero(Transform parent)
        {
            TMP_Text eyebrow = CreateCinematicText("Eyebrow", parent, "PROJECT DUSK  /  ALPHA", 15f, CinematicAmber, TextAlignmentOptions.Left);
            eyebrow.characterSpacing = 7f;
            SetRect(eyebrow.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -108f), new Vector2(0f, -74f));

            TMP_Text title = CreateCinematicText("Title", parent, "DUSK", 138f, CinematicText, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 14f;
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -278f), new Vector2(0f, -96f));

            TMP_Text edition = CreateCinematicText("Edition", parent, "SURVIVAL  /  CO-OP  /  BUILD 0.1", 15f, CinematicMuted, TextAlignmentOptions.Left);
            edition.characterSpacing = 4f;
            SetRect(edition.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(2f, -322f), new Vector2(0f, -290f));

            Image divider = CreateImage("Divider", parent, new Color(CinematicAmber.r, CinematicAmber.g, CinematicAmber.b, 0.50f));
            SetRect(divider.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -354f), new Vector2(0f, -353f));
            divider.raycastTarget = false;

            TMP_Text nameLabel = CreateCinematicText("Player Name Label", parent, "O YUNCU ADI", 14f, CinematicMuted, TextAlignmentOptions.Left);
            nameLabel.characterSpacing = 4f;
            SetRect(nameLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(2f, -402f), new Vector2(0f, -374f));

            cinematicNameInput = CreateCinematicInputField(parent, "Oyuncu");
            playerNameInput = cinematicNameInput;
            SetRect(cinematicNameInput.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0.72f, 1f), new Vector2(0f, -474f), new Vector2(0f, -410f));
            cinematicNameInput.characterLimit = 24;
            cinematicNameInput.onValueChanged.AddListener(value =>
            {
                PlayerPrefs.SetString("PlayerName", value);
                PlayerPrefs.Save();
            });

            TMP_Text addressLabel = CreateCinematicText("Server Address Label", parent, "LAN ADRESİ", 12f, CinematicMuted, TextAlignmentOptions.Left);
            addressLabel.characterSpacing = 3f;
            SetRect(addressLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(2f, -518f), new Vector2(0f, -494f));

            serverAddressInput = CreateCinematicInputField(parent, "127.0.0.1");
            SetRect(serverAddressInput.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0.72f, 1f), new Vector2(0f, -574f), new Vector2(0f, -524f));
            serverAddressInput.characterLimit = 64;

            Image telemetry = CreateImage("Session Telemetry", parent, new Color(0.055f, 0.061f, 0.060f, 0.80f));
            SetRect(telemetry.rectTransform, new Vector2(0f, 0f), new Vector2(0.78f, 0f), new Vector2(0f, 80f), new Vector2(0f, 170f));
            telemetry.raycastTarget = false;

            TMP_Text telemetryTitle = CreateCinematicText("Telemetry Title", telemetry.rectTransform, "SESSION", 12f, CinematicMuted, TextAlignmentOptions.Left);
            telemetryTitle.characterSpacing = 4f;
            SetRect(telemetryTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0.50f, 1f), new Vector2(20f, -32f), new Vector2(0f, -8f));

            TMP_Text modeLabel = CreateCinematicText("Mode Label", telemetry.rectTransform, "MODE", 11f, CinematicMuted, TextAlignmentOptions.Left);
            modeLabel.characterSpacing = 3f;
            SetRect(modeLabel.rectTransform, new Vector2(0.50f, 1f), new Vector2(0.73f, 1f), new Vector2(0f, -61f), new Vector2(0f, -35f));

            TMP_Text modeValue = CreateCinematicText("Mode Value", telemetry.rectTransform, "LOCAL", 14f, CinematicText, TextAlignmentOptions.Left);
            modeValue.fontStyle = FontStyles.Bold;
            SetRect(modeValue.rectTransform, new Vector2(0.50f, 1f), new Vector2(0.73f, 1f), new Vector2(0f, -88f), new Vector2(0f, -61f));

            TMP_Text buildLabel = CreateCinematicText("Build Label", telemetry.rectTransform, "BUILD", 11f, CinematicMuted, TextAlignmentOptions.Left);
            buildLabel.characterSpacing = 3f;
            SetRect(buildLabel.rectTransform, new Vector2(0.73f, 1f), new Vector2(0.96f, 1f), new Vector2(0f, -61f), new Vector2(0f, -35f));

            TMP_Text buildValue = CreateCinematicText("Build Value", telemetry.rectTransform, "0.1", 14f, CinematicText, TextAlignmentOptions.Left);
            buildValue.fontStyle = FontStyles.Bold;
            SetRect(buildValue.rectTransform, new Vector2(0.73f, 1f), new Vector2(0.96f, 1f), new Vector2(0f, -88f), new Vector2(0f, -61f));

            cinematicStatusIndicator = CreateImage("Status Indicator", parent, CinematicSignal);
            SetRect(cinematicStatusIndicator.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(2f, 44f), new Vector2(10f, 52f));
            cinematicStatusIndicator.raycastTarget = false;

            statusText = CreateCinematicText("Status", parent, "Hazır", 13f, CinematicMuted, TextAlignmentOptions.Left);
            SetRect(statusText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 37f), new Vector2(760f, 61f));
        }

        private void BuildCinematicNavigation(Transform parent)
        {
            TMP_Text index = CreateCinematicText("Navigation Index", parent, "MENU / 01", 13f, CinematicAmber, TextAlignmentOptions.Left);
            index.characterSpacing = 5f;
            SetRect(index.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -94f), new Vector2(0f, -64f));

            TMP_Text title = CreateCinematicText("Navigation Title", parent, "ANA MENÜ", 38f, CinematicText, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 3f;
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -150f), new Vector2(0f, -92f));

            Image rule = CreateImage("Navigation Rule", parent, new Color(CinematicAmber.r, CinematicAmber.g, CinematicAmber.b, 0.28f));
            SetRect(rule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -176f), new Vector2(0f, -175f));
            rule.raycastTarget = false;

            Button offline = CreateCinematicButton("Offline Button", parent, "01", "YALNIZ OYNA", "OFFLINE", true);
            SetRect(offline.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -284f), new Vector2(0f, -198f));

            Button play = CreateCinematicButton("Play Button", parent, "02", "YEREL SUNUCU", "HOST / TCP", false);
            SetRect(play.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -374f), new Vector2(0f, -288f));

            Button connect = CreateCinematicButton("Connect Button", parent, "03", "LAN’A BAĞLAN", "JOIN / TCP", false);
            SetRect(connect.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -464f), new Vector2(0f, -378f));

            Button settings = CreateCinematicButton("Settings Button", parent, "04", "AYARLAR", "DISPLAY / AUDIO", false);
            SetRect(settings.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -554f), new Vector2(0f, -468f));

            Button exit = CreateCinematicButton("Exit Button", parent, "05", "ÇIKIŞ", "SHUTDOWN", false);
            SetRect(exit.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -644f), new Vector2(0f, -558f));

            Image footer = CreateImage("Navigation Footer", parent, new Color(CinematicGraphite.r, CinematicGraphite.g, CinematicGraphite.b, 0.90f));
            SetRect(footer.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 78f));
            footer.raycastTarget = false;

            TMP_Text footerText = CreateCinematicText("Navigation Footer Text", footer.rectTransform, "KLAVYE / GAMEPAD\nYÖNLERİ TUŞLARI    ENTER    ONAYLA", 12f, CinematicMuted, TextAlignmentOptions.Left);
            footerText.characterSpacing = 2f;
            footerText.lineSpacing = 8f;
            SetRect(footerText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(20f, 12f), new Vector2(-20f, -12f));

            cinematicPrimaryButton = offline;
            cinematicButtons[0] = offline;
            cinematicButtons[1] = play;
            cinematicButtons[2] = connect;
            cinematicButtons[3] = settings;
            cinematicButtons[4] = exit;
            offline.onClick.AddListener(BeginOffline);
            play.onClick.AddListener(BeginHost);
            connect.onClick.AddListener(BeginConnect);
            settings.onClick.AddListener(ShowSettings);
            exit.onClick.AddListener(ExitGame);

            ConfigureCinematicNavigation(cinematicNameInput, offline, play, connect, settings, exit);
        }

        private void BuildCinematicChrome(Transform parent)
        {
            Image chromeImage = CreateImage("Chrome Layer", parent, new Color(0f, 0f, 0f, 0.001f));
            chromeImage.raycastTarget = false;
            RectTransform chrome = chromeImage.rectTransform;
            Stretch(chrome);
            cinematicChromeGroup = chrome.gameObject.AddComponent<CanvasGroup>();
            cinematicChromeGroup.alpha = 0f;

            TMP_Text brand = CreateCinematicText("Top Brand", chrome, "PROJECT DUSK", 13f, CinematicText, TextAlignmentOptions.Left);
            brand.fontStyle = FontStyles.Bold;
            brand.characterSpacing = 5f;
            SetRect(brand.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, -40f), new Vector2(240f, -16f));

            TMP_Text build = CreateCinematicText("Top Build", chrome, "ALPHA BUILD  /  0.1", 12f, CinematicMuted, TextAlignmentOptions.Right);
            build.characterSpacing = 3f;
            SetRect(build.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-700f, -40f), new Vector2(-430f, -16f));

            TMP_Text mode = CreateCinematicText("Top Mode", chrome, "LOCAL SINGLE INSTANCE", 11f, CinematicMuted, TextAlignmentOptions.Right);
            mode.characterSpacing = 3f;
            SetRect(mode.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-360f, -40f), new Vector2(-92f, -16f));
        }

        private void BuildScreenFurniture(Transform parent)
        {
            Image divider = CreateImage("Column Divider", parent, new Color(0.28f, 0.30f, 0.28f, 0.34f));
            SetRect(divider.rectTransform, new Vector2(0.595f, 0f), new Vector2(0.595f, 1f), new Vector2(0f, 72f), new Vector2(1f, -68f));
            divider.raycastTarget = false;

            Image dividerAccent = CreateImage("Column Divider Accent", parent, CinematicAmber);
            SetRect(dividerAccent.rectTransform, new Vector2(0.595f, 1f), new Vector2(0.595f, 1f), new Vector2(0f, -118f), new Vector2(1f, -68f));
            dividerAccent.raycastTarget = false;

            for (int index = 0; index < 5; index++)
            {
                float y = 150f + index * 18f;
                Image tick = CreateImage("Scale Tick " + index, parent, new Color(CinematicAmber.r, CinematicAmber.g, CinematicAmber.b, 0.22f));
                SetRect(tick.rectTransform, new Vector2(0.595f, 0f), new Vector2(0.595f, 0f), new Vector2(-8f, y), new Vector2(8f, y + 1f));
                tick.raycastTarget = false;
            }

            TMP_Text monogram = CreateCinematicText("Background Monogram", parent, "D", 520f, new Color(CinematicText.r, CinematicText.g, CinematicText.b, 0.022f), TextAlignmentOptions.Left);
            monogram.fontStyle = FontStyles.Bold;
            SetRect(monogram.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(105f, -42f), new Vector2(610f, 455f));

            Image diagonal = CreateImage("Diagonal Guide", parent, new Color(CinematicAmber.r, CinematicAmber.g, CinematicAmber.b, 0.09f));
            SetRect(diagonal.rectTransform, new Vector2(0.565f, 0f), new Vector2(0.565f, 1f), new Vector2(-16f, 72f), new Vector2(16f, -68f));
            diagonal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -8f);
            diagonal.raycastTarget = false;

            Image frameTop = CreateImage("Frame Top", parent, new Color(0.32f, 0.34f, 0.31f, 0.22f));
            SetRect(frameTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(92f, -62f), new Vector2(-92f, -61f));
            frameTop.raycastTarget = false;

            Image frameBottom = CreateImage("Frame Bottom", parent, new Color(0.32f, 0.34f, 0.31f, 0.22f));
            SetRect(frameBottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(92f, 60f), new Vector2(-92f, 61f));
            frameBottom.raycastTarget = false;
        }

        private TMP_InputField CreateCinematicInputField(Transform parent, string placeholderText)
        {
            GameObject inputObject = new GameObject("Player Name", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inputObject.transform.SetParent(parent, false);
            Image background = inputObject.GetComponent<Image>();
            background.color = CinematicRaised;
            background.raycastTarget = true;

            GameObject viewportObject = new GameObject("Text Area", typeof(RectTransform));
            viewportObject.transform.SetParent(inputObject.transform, false);
            RectTransform viewport = viewportObject.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(20f, 8f);
            viewport.offsetMax = new Vector2(-20f, -8f);

            TMP_Text text = CreateCinematicText("Text", viewportObject.transform, string.Empty, 21f, CinematicText, TextAlignmentOptions.Left);
            Stretch(text.rectTransform);
            TMP_Text placeholder = CreateCinematicText("Placeholder", viewportObject.transform, placeholderText, 21f, CinematicMuted, TextAlignmentOptions.Left);
            Stretch(placeholder.rectTransform);

            TMP_InputField input = inputObject.GetComponent<TMP_InputField>();
            input.targetGraphic = background;
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.caretColor = CinematicAmber;
            input.selectionColor = new Color(CinematicAmber.r, CinematicAmber.g, CinematicAmber.b, 0.42f);
            input.customCaretColor = true;
            return input;
        }

        private Button CreateCinematicButton(string name, Transform parent, string number, string label, string description, bool primary)
        {
            GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);
            Image background = buttonObject.GetComponent<Image>();
            background.color = primary ? new Color(0.19f, 0.12f, 0.055f, 1f) : CinematicRaised;
            background.raycastTarget = true;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.22f, 1.16f, 1.02f, 1f);
            colors.pressedColor = new Color(0.78f, 0.76f, 0.70f, 1f);
            colors.selectedColor = new Color(1.16f, 1.08f, 0.92f, 1f);
            colors.disabledColor = new Color(0.36f, 0.36f, 0.36f, 0.58f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;

            Image accent = CreateImage("Accent", buttonObject.transform, primary ? CinematicAmber : CinematicAmberSoft);
            SetRect(accent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 0f));
            accent.raycastTarget = false;

            Image topRule = CreateImage("Top Rule", buttonObject.transform, new Color(CinematicAmber.r, CinematicAmber.g, CinematicAmber.b, primary ? 0.42f : 0.18f));
            SetRect(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), new Vector2(0f, 0f));
            topRule.raycastTarget = false;

            TMP_Text index = CreateCinematicText("Index", buttonObject.transform, number, 13f, CinematicAmber, TextAlignmentOptions.Left);
            index.fontStyle = FontStyles.Bold;
            index.characterSpacing = 3f;
            SetRect(index.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(22f, 0f), new Vector2(66f, 0f));

            TMP_Text title = CreateCinematicText("Label", buttonObject.transform, label, 18f, CinematicText, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 3f;
            SetRect(title.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(76f, 30f), new Vector2(-160f, 62f));

            TMP_Text detail = CreateCinematicText("Description", buttonObject.transform, description, 12f, CinematicMuted, TextAlignmentOptions.Right);
            detail.characterSpacing = 2f;
            SetRect(detail.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(-176f, 31f), new Vector2(-48f, 58f));

            TMP_Text arrow = CreateCinematicText("Arrow", buttonObject.transform, "›", 26f, CinematicAmber, TextAlignmentOptions.Right);
            arrow.fontStyle = FontStyles.Bold;
            SetRect(arrow.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-42f, 0f), new Vector2(-18f, 0f));

            int buttonIndex = name == "Offline Button" ? 0 : name == "Play Button" ? 1 : name == "Connect Button" ? 2 : name == "Settings Button" ? 3 : name == "Exit Button" ? 4 : -1;
            if (buttonIndex >= 0)
            {
                cinematicButtonAccents[buttonIndex] = accent;
            }
            return button;
        }

        private static TMP_Text CreateCinematicText(string name, Transform parent, string value, float size, Color color, TextAlignmentOptions alignment)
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

            if (name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Monogram", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                DuskUiTheme.ApplyFont(text, DuskUiTheme.TitleFont);
            }
            else if (name.IndexOf("Eyebrow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("Index", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("Label", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("Status", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     name.IndexOf("Description", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                DuskUiTheme.ApplyFont(text, DuskUiTheme.OperationFont);
            }
            else
            {
                DuskUiTheme.ApplyFont(text, DuskUiTheme.BodyFont);
            }
            return text;
        }

        private void ConfigureCinematicNavigation(TMP_InputField input, Button offline, Button play, Button connect, Button settings, Button exit)
        {
            Navigation inputNavigation = input.navigation;
            inputNavigation.mode = Navigation.Mode.Explicit;
            inputNavigation.selectOnDown = offline;
            inputNavigation.selectOnUp = null;
            input.navigation = inputNavigation;

            Navigation offlineNavigation = offline.navigation;
            offlineNavigation.mode = Navigation.Mode.Explicit;
            offlineNavigation.selectOnUp = input;
            offlineNavigation.selectOnDown = play;
            offline.navigation = offlineNavigation;

            Navigation playNavigation = play.navigation;
            playNavigation.mode = Navigation.Mode.Explicit;
            playNavigation.selectOnUp = offline;
            playNavigation.selectOnDown = connect;
            play.navigation = playNavigation;

            Navigation connectNavigation = connect.navigation;
            connectNavigation.mode = Navigation.Mode.Explicit;
            connectNavigation.selectOnUp = play;
            connectNavigation.selectOnDown = settings;
            connect.navigation = connectNavigation;

            Navigation settingsNavigation = settings.navigation;
            settingsNavigation.mode = Navigation.Mode.Explicit;
            settingsNavigation.selectOnUp = connect;
            settingsNavigation.selectOnDown = exit;
            settings.navigation = settingsNavigation;

            Navigation exitNavigation = exit.navigation;
            exitNavigation.mode = Navigation.Mode.Explicit;
            exitNavigation.selectOnUp = settings;
            exitNavigation.selectOnDown = null;
            exit.navigation = exitNavigation;
        }

        private void StartCinematicEntrance()
        {
            if (cinematicEntranceRoutine != null) StopCoroutine(cinematicEntranceRoutine);
            cinematicEntranceRoutine = StartCoroutine(CinematicEntranceRoutine());
        }

        private IEnumerator CinematicEntranceRoutine()
        {
            float elapsed = 0f;
            const float duration = 0.72f;
            Vector3 heroStart = cinematicHeroRect.anchoredPosition;
            Vector3 navigationStart = cinematicNavigationRect.anchoredPosition;
            heroStart.x -= 34f;
            navigationStart.x += 34f;
            cinematicHeroRect.anchoredPosition = heroStart;
            cinematicNavigationRect.anchoredPosition = navigationStart;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                cinematicHeroGroup.alpha = eased;
                cinematicNavGroup.alpha = eased;
                cinematicChromeGroup.alpha = Mathf.Clamp01((t - 0.35f) / 0.65f);
                cinematicHeroRect.anchoredPosition = Vector3.Lerp(heroStart, heroStart + Vector3.right * 34f, eased);
                cinematicNavigationRect.anchoredPosition = Vector3.Lerp(navigationStart, navigationStart - Vector3.right * 34f, eased);
                yield return null;
            }

            cinematicHeroGroup.alpha = 1f;
            cinematicNavGroup.alpha = 1f;
            cinematicChromeGroup.alpha = 1f;
            cinematicEntranceRoutine = null;
            ApplyCinematicFocus();
        }

        private void ApplyCinematicFocus()
        {
            if (cinematicFocusApplied || cinematicPrimaryButton == null || EventSystem.current == null) return;
            if (!mainPage.activeSelf) return;
            EventSystem.current.SetSelectedGameObject(cinematicPrimaryButton.gameObject);
            cinematicFocusApplied = true;
        }

        private void Update()
        {
            LegacyUpdate();
            ApplyCinematicFocus();
            cinematicPulse += Time.unscaledDeltaTime;
            if (cinematicStatusIndicator != null)
            {
                float pulse = 0.72f + Mathf.Sin(cinematicPulse * 3.2f) * 0.22f;
                cinematicStatusIndicator.color = new Color(CinematicSignal.r, CinematicSignal.g, CinematicSignal.b, pulse);
            }
            UpdateCinematicSelection();
        }

        private void UpdateCinematicSelection()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int index = 0; index < cinematicButtons.Length; index++)
            {
                Button button = cinematicButtons[index];
                Image accent = cinematicButtonAccents[index];
                if (button == null || accent == null) continue;
                bool isSelected = selected == button.gameObject;
                accent.color = isSelected ? CinematicAmber : CinematicAmberSoft;
                accent.rectTransform.offsetMax = new Vector2(isSelected ? 7f : 4f, 0f);
            }
        }

        private void ShowMainPage()
        {
            LegacyShowMainPage();
            cinematicFocusApplied = false;
            StartCinematicEntrance();
        }

        private void CompleteReturnToMainMenu()
        {
            LegacyCompleteReturnToMainMenu();
            cinematicFocusApplied = false;
            StartCinematicEntrance();
        }

        private void ApplyCinematicBackdrop(Image backdrop)
        {
            const int size = 256;
            backdropTexture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "Dusk Cinematic Backdrop",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (size - 1f);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (size - 1f);
                    float diagonal = Mathf.Clamp01((u * 0.72f) + (v * 0.28f));
                    float glow = Mathf.Clamp01(1f - Mathf.Sqrt((u - 0.72f) * (u - 0.72f) + (v - 0.48f) * (v - 0.48f)) * 2.25f);
                    float vignette = 1f - Mathf.Clamp01(Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 1.65f);
                    float grid = (x % 32 == 0 || y % 32 == 0) ? 0.018f : 0f;

                    Color color = Color.Lerp(new Color(0.012f, 0.018f, 0.019f), new Color(0.072f, 0.078f, 0.071f), diagonal);
                    color += CinematicAmber * (glow * glow * 0.12f);
                    color.r *= 0.72f + vignette * 0.28f;
                    color.g *= 0.72f + vignette * 0.28f;
                    color.b *= 0.72f + vignette * 0.28f;
                    color.r += grid;
                    color.g += grid * 0.82f;
                    color.b += grid * 0.55f;
                    pixels[y * size + x] = color;
                }
            }

            backdropTexture.SetPixels32(pixels);
            backdropTexture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            backdropSprite = Sprite.Create(backdropTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            backdrop.sprite = backdropSprite;
            backdrop.type = Image.Type.Simple;
            backdrop.color = Color.white;
        }

        //__DUSK_CINEMATIC_CONTINUE__
    }
}

