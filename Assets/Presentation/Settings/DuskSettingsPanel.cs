using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DuskPresentation.Settings
{
    /// <summary>Programmatic, tabbed runtime settings panel.</summary>
    public sealed class DuskSettingsPanel : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.055f, 0.070f, 0.075f, 0.98f);
        private static readonly Color SurfaceColor = new Color(0.075f, 0.092f, 0.095f, 1f);
        private static readonly Color SurfaceRaised = new Color(0.105f, 0.125f, 0.125f, 1f);
        private static readonly Color Amber = new Color(0.92f, 0.55f, 0.18f, 1f);
        private static readonly Color AmberDim = new Color(0.42f, 0.24f, 0.08f, 1f);
        private static readonly Color TextPrimary = new Color(0.91f, 0.92f, 0.90f, 1f);
        private static readonly Color TextMuted = new Color(0.50f, 0.55f, 0.55f, 1f);
        private static readonly Color Danger = new Color(0.48f, 0.13f, 0.11f, 1f);

        private static TMP_FontAsset fallbackFont;
        private static int builtPanelCount;
        public static int BuiltPanelCount => builtPanelCount;
        private UnityAction onBack;
        private UnityAction onReturnToMainMenu;
        private GameObject[] pageRoots;
        private Image[] tabImages;
        private Button[] tabButtons;
        private Button returnToMainMenuButton;
        private TMP_Text returnToMainMenuLabel;
        private int activeTab;

        public static DuskSettingsPanel Build(
            Transform parent,
            TMP_FontAsset font,
            UnityAction back,
            UnityAction returnToMainMenu)
        {
            GameObject panelObject = new GameObject("Dusk Settings Panel", typeof(RectTransform));
            panelObject.transform.SetParent(parent, false);
            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            DuskSettingsPanel panel = panelObject.AddComponent<DuskSettingsPanel>();
            fallbackFont = font;
            panel.onBack = back;
            panel.onReturnToMainMenu = returnToMainMenu;
            panel.BuildVisual();
            return panel;
        }

        private void BuildVisual()
        {
            RectTransform card = CreateImage("Settings Card", transform, PanelColor).rectTransform;
            SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-780f, -435f), new Vector2(780f, 435f));

            Image topRule = CreateImage("Top Rule", card, new Color(Amber.r, Amber.g, Amber.b, 0.45f));
            SetRect(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(0f, 0f));
            topRule.raycastTarget = false;

            TMP_Text eyebrow = CreateText("Eyebrow", card, "PROJECT DUSK // CONFIGURATION", 17f, Amber, TextAlignmentOptions.Left);
            SetRect(eyebrow.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(42f, -70f), new Vector2(520f, -38f));
            TMP_Text title = CreateText("Title", card, "AYARLAR", 44f, TextPrimary, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;
            SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(38f, -126f), new Vector2(320f, -68f));
            TMP_Text note = CreateText("Header Note", card, "Her değer bağımsız kaydedilir", 17f, TextMuted, TextAlignmentOptions.Right);
            SetRect(note.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-650f, -92f), new Vector2(-42f, -58f));

            string[] tabNames = { "OYUN", "GRAFİK", "SES", "INPUT" };
            tabButtons = new Button[tabNames.Length];
            tabImages = new Image[tabNames.Length];
            for (int i = 0; i < tabNames.Length; i++)
            {
                int index = i;
                Button button = CreateButton("Tab " + tabNames[i], card, tabNames[i], SurfaceColor, TextPrimary);
                SetRect(button.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(42f + i * 172f, -190f), new Vector2(202f + i * 172f, -132f));
                button.onClick.AddListener(() => SetActiveTab(index));
                tabButtons[i] = button;
                tabImages[i] = button.GetComponent<Image>();
            }

            RectTransform viewportHost = CreateImage("Page Host", card, new Color(0.025f, 0.032f, 0.034f, 1f)).rectTransform;
            SetRect(viewportHost, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(34f, 72f), new Vector2(-34f, -204f));

            pageRoots = new GameObject[4];
            pageRoots[0] = BuildGamePage(viewportHost);
            pageRoots[1] = BuildGraphicsPage(viewportHost);
            pageRoots[2] = BuildAudioPage(viewportHost);
            pageRoots[3] = BuildInputPage(viewportHost);

            Button back = CreateButton("Back Button", card, "GERİ DÖN", AmberDim, TextPrimary);
            SetRect(back.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(42f, 22f), new Vector2(202f, 60f));
            back.onClick.AddListener(() => { if (onBack != null) onBack.Invoke(); });

            Button reset = CreateButton("Reset Graphics Button", card, "GRAFİK VARSAYILANLARI", SurfaceRaised, TextPrimary);
            SetRect(reset.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-562f, 22f), new Vector2(-294f, 60f));
            reset.onClick.AddListener(() =>
            {
                if (!DuskGraphicsSettings.ResetToNative())
                {
                    Debug.LogError("[Dusk Settings] Graphics defaults could not be applied.");
                    return;
                }

                if (pageRoots[1] != null)
                {
                    pageRoots[1].SetActive(false);
                    Destroy(pageRoots[1]);
                }
                pageRoots[1] = BuildGraphicsPage(viewportHost);
                SetActiveTab(1);
            });

            returnToMainMenuButton = CreateButton("Main Menu Button", card, "ANA MENÜYE DÖN", Danger, TextPrimary);
            SetRect(returnToMainMenuButton.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-274f, 22f), new Vector2(-42f, 60f));
            returnToMainMenuLabel = returnToMainMenuButton.GetComponentInChildren<TMP_Text>(true);
            returnToMainMenuButton.onClick.AddListener(() =>
            {
                if (onReturnToMainMenu != null) onReturnToMainMenu.Invoke();
            });
            returnToMainMenuButton.gameObject.SetActive(false);

            SetActiveTab(0);
            builtPanelCount++;
            Debug.Log("[Dusk Settings] Installed | tabs: Oyun / Grafik / Ses / Input");
        }

        private GameObject BuildGamePage(Transform parent)
        {
            GameObject page = CreatePage("Game Page", parent);
            RectTransform content = CreateScrollContent(page.transform);
            float y = -18f;

            AddSection(content, ref y, "GÖRÜNÜM");
            AddSlider(content, ref y, "Görüş açısı", 55f, 110f, 1f, DuskGameSettings.FieldOfView,
                value => { DuskGameSettings.FieldOfView = value; }, value => value.ToString("0") + "°");
            AddToggle(content, ref y, "HUD", DuskGameSettings.HudVisible,
                value => { DuskGameSettings.HudVisible = value; });
            AddSlider(content, ref y, "Başlangıç saati",
                DuskGameSettings.MinimumOpeningTimeOfDay,
                DuskGameSettings.MaximumOpeningTimeOfDay,
                0.01f,
                DuskGameSettings.OpeningTimeOfDay,
                value => { DuskGameSettings.OpeningTimeOfDay = value; },
                value => (value * 24f).ToString("0.00") + " saat");

            AddSection(content, ref y, "GİRİŞ");
            AddInfo(content, ref y, "Oyuncu adı", "Ana menüden değiştirilebilir");
            AddInfo(content, ref y, "Dil", "Türkçe (derlenmiş oyun dili)");
            FinishScrollContent(content, y);
            return page;
        }

        private GameObject BuildGraphicsPage(Transform parent)
        {
            GameObject page = CreatePage("Graphics Page", parent);
            RectTransform content = CreateScrollContent(page.transform);
            float y = -18f;

            AddSection(content, ref y, "EKRAN");
            AddAsyncValidatedChoice(content, ref y, "Çözünürlük", new[] { "1280 X 720", "1600 X 900", "1920 X 1080" },
                () => DuskGraphicsSettings.ResolutionIndex,
                (value, completed) => DuskGraphicsSettings.TrySetResolutionIndexAsync(value, completed),
                value => Mathf.Clamp(value, 0, 2));
            AddAsyncValidatedToggle(content, ref y, "Tam ekran", DuskGraphicsSettings.Fullscreen,
                (value, completed) => DuskGraphicsSettings.TrySetFullscreenAsync(value, completed),
                () => DuskGraphicsSettings.Fullscreen);
            AddValidatedChoice(content, ref y, "FPS sınırı", new[] { "SINIRSIZ", "60 FPS", "120 FPS" },
                () => DuskGraphicsSettings.TargetFrameRate,
                value => DuskGraphicsSettings.TrySetTargetFrameRate(
                    value == 0 ? -1 : value == 1 ? 60 : 120),
                value => value < 0 ? 0 : value == 60 ? 1 : 2);

            AddSection(content, ref y, "GÖRÜNTÜ");
            AddValidatedChoice(content, ref y, "Kalite", new[] { "DÜŞÜK", "ORTA", "YÜKSEK", "ULTRA" },
                () => DuskGraphicsSettings.QualityPreset,
                value => DuskGraphicsSettings.TrySetQualityPreset(
                    (DuskGraphicsSettings.GraphicsQualityPreset)value),
                value => Mathf.Clamp(value, 0, 3));
            AddValidatedToggle(content, ref y, "Gölgeler", DuskGraphicsSettings.Shadows,
                value => DuskGraphicsSettings.TrySetShadows(value),
                () => DuskGraphicsSettings.Shadows);
            AddValidatedChoice(content, ref y, "Kenar yumuşatma", new[] { "KAPALI", "2X", "4X" },
                () => DuskGraphicsSettings.AntiAliasingSamples,
                value => DuskGraphicsSettings.TrySetAntiAliasingSamples(
                    value == 0 ? 1 : value == 1 ? 2 : 4),
                value => value <= 1 ? 0 : value == 2 ? 1 : 2);

            FinishScrollContent(content, y);
            return page;
        }

        private GameObject BuildAudioPage(Transform parent)
        {
            GameObject page = CreatePage("Audio Page", parent);
            RectTransform content = CreateScrollContent(page.transform);
            float y = -18f;

            AddSection(content, ref y, "ANA SES");
            AddSlider(content, ref y, "Ana ses", 0f, 1f, 0.01f, DuskAudioSettings.MasterVolume,
                value => { DuskAudioSettings.MasterVolume = value; }, value => (value * 100f).ToString("0") + "%");
            AddToggle(content, ref y, "Ana sesi sustur", DuskAudioSettings.MasterMuted,
                value => { DuskAudioSettings.MasterMuted = value; });

            AddSection(content, ref y, "KATEGORİLER");
            AddSlider(content, ref y, "Müzik", 0f, 1f, 0.01f, DuskAudioSettings.MusicVolume,
                value => { DuskAudioSettings.MusicVolume = value; }, value => (value * 100f).ToString("0") + "%");
            AddToggle(content, ref y, "Müziği sustur", DuskAudioSettings.MusicMuted,
                value => { DuskAudioSettings.MusicMuted = value; });
            AddSlider(content, ref y, "Efektler", 0f, 1f, 0.01f, DuskAudioSettings.SfxVolume,
                value => { DuskAudioSettings.SfxVolume = value; }, value => (value * 100f).ToString("0") + "%");
            AddToggle(content, ref y, "Efektleri sustur", DuskAudioSettings.SfxMuted,
                value => { DuskAudioSettings.SfxMuted = value; });
            AddSlider(content, ref y, "Ortam sesi", 0f, 1f, 0.01f, DuskAudioSettings.AmbienceVolume,
                value => { DuskAudioSettings.AmbienceVolume = value; }, value => (value * 100f).ToString("0") + "%");
            AddToggle(content, ref y, "Ortam sesini sustur", DuskAudioSettings.AmbienceMuted,
                value => { DuskAudioSettings.AmbienceMuted = value; });
            AddInfo(content, ref y, "Kategori eşlemesi", "AudioSource / klip adından algılanır");

            FinishScrollContent(content, y);
            return page;
        }

        private GameObject BuildInputPage(Transform parent)
        {
            GameObject page = CreatePage("Input Page", parent);
            RectTransform content = CreateScrollContent(page.transform);
            float y = -18f;

            AddSection(content, ref y, "FARE");
            AddSlider(content, ref y, "Yatay hassasiyet", 0.1f, 4f, 0.05f, DuskInputSettings.HorizontalSensitivity,
                value => { DuskInputSettings.HorizontalSensitivity = value; DuskInputSettings.ApplyToPlayerCameras(); }, value => value.ToString("0.00"));
            AddSlider(content, ref y, "Dikey hassasiyet", 0.1f, 4f, 0.05f, DuskInputSettings.VerticalSensitivity,
                value => { DuskInputSettings.VerticalSensitivity = value; }, value => value.ToString("0.00"));
            AddToggle(content, ref y, "Dikey ekseni ters çevir", DuskInputSettings.InvertY,
                value => { DuskInputSettings.InvertY = value; });
            AddSlider(content, ref y, "Yumuşatma", 0f, 0.9f, 0.05f, DuskInputSettings.Smoothing,
                value => { DuskInputSettings.Smoothing = value; }, value => (value * 100f).ToString("0") + "%");
            AddInfo(content, ref y, "Girdi modu", "Fare (derlenmiş oyun girdisi)");

            FinishScrollContent(content, y);
            return page;
        }

        /// <summary>Shows or hides the gameplay-only return action.</summary>
        public void SetReturnToMainMenuVisible(bool visible)
        {
            if (returnToMainMenuButton == null) return;
            returnToMainMenuButton.gameObject.SetActive(visible);
            if (!visible && returnToMainMenuLabel != null)
            {
                returnToMainMenuLabel.text = "ANA MENÜYE DÖN";
            }
        }

        /// <summary>Prevents duplicate clicks while the session is shutting down.</summary>
        public void SetReturnToMainMenuBusy(bool busy)
        {
            if (returnToMainMenuButton != null) returnToMainMenuButton.interactable = !busy;
            if (returnToMainMenuLabel != null)
            {
                returnToMainMenuLabel.text = busy ? "ÇIKIŞ YAPILIYOR..." : "ANA MENÜYE DÖN";
            }
        }

        /// <summary>Explains a failed return attempt without leaving the settings panel.</summary>
        public void SetReturnToMainMenuError(string message)
        {
            if (returnToMainMenuButton != null) returnToMainMenuButton.interactable = true;
            if (returnToMainMenuLabel != null)
            {
                returnToMainMenuLabel.text = string.IsNullOrWhiteSpace(message)
                    ? "ÇIKIŞ YAPILAMADI"
                    : message;
            }
        }

        private void SetActiveTab(int index)
        {
            activeTab = Mathf.Clamp(index, 0, pageRoots.Length - 1);
            for (int i = 0; i < pageRoots.Length; i++)
            {
                if (pageRoots[i] != null) pageRoots[i].SetActive(i == activeTab);
                if (tabImages[i] != null)
                {
                    tabImages[i].color = i == activeTab ? AmberDim : SurfaceColor;
                }
                if (tabButtons[i] != null)
                {
                    ColorBlock colors = tabButtons[i].colors;
                    colors.normalColor = i == activeTab ? new Color(1.22f, 1.10f, 0.92f, 1f) : Color.white;
                    colors.highlightedColor = i == activeTab ? new Color(1.40f, 1.22f, 0.96f, 1f) : new Color(1.12f, 1.12f, 1.12f, 1f);
                    colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
                    tabButtons[i].colors = colors;
                }
            }
        }

        private static GameObject CreatePage(string name, Transform parent)
        {
            GameObject page = new GameObject(name, typeof(RectTransform));
            page.transform.SetParent(parent, false);
            RectTransform rect = page.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return page;
        }

        private static RectTransform CreateScrollContent(Transform parent)
        {
            GameObject scrollObject = new GameObject("Scroll Rect", typeof(RectTransform), typeof(ScrollRect));
            scrollObject.transform.SetParent(parent, false);
            RectTransform scrollRectTransform = scrollObject.GetComponent<RectTransform>();
            scrollRectTransform.anchorMin = Vector2.zero;
            scrollRectTransform.anchorMax = Vector2.one;
            scrollRectTransform.offsetMin = Vector2.zero;
            scrollRectTransform.offsetMax = Vector2.zero;

            GameObject viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportObject.transform.SetParent(scrollObject.transform, false);
            RectTransform viewport = viewportObject.GetComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(12f, 10f);
            viewport.offsetMax = new Vector2(-12f, -10f);
            viewportObject.GetComponent<Image>().color = new Color(0.025f, 0.032f, 0.034f, 1f);
            viewportObject.GetComponent<RectMask2D>().softness = new Vector2Int(0, 0);

            GameObject contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.transform.SetParent(viewportObject.transform, false);
            RectTransform content = contentObject.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 100f);

            ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;
            return content;
        }

        private static void FinishScrollContent(RectTransform content, float finalY)
        {
            content.sizeDelta = new Vector2(0f, Mathf.Max(100f, -finalY + 24f));
        }

        private static void AddSection(RectTransform content, ref float y, string title)
        {
            TMP_Text text = CreateText("Section " + title, content, title, 16f, Amber, TextAlignmentOptions.Left);
            text.fontStyle = FontStyles.Bold;
            SetTopRow(text.rectTransform, 24f, y, 0f, 34f);
            y -= 38f;
        }

        private static void AddInfo(RectTransform content, ref float y, string label, string value)
        {
            TMP_Text labelText = CreateText("Label " + label, content, label, 18f, TextPrimary, TextAlignmentOptions.Left);
            SetTopRow(labelText.rectTransform, 24f, y, 0f, 48f);
            TMP_Text valueText = CreateText("Value " + label, content, value, 16f, TextMuted, TextAlignmentOptions.Right);
            SetTopControl(valueText.rectTransform, y, 24f, 760f, 48f);
            y -= 54f;
        }

        private static void AddToggle(RectTransform content, ref float y, string label, bool current, Action<bool> apply)
        {
            TMP_Text labelText = CreateText("Label " + label, content, label, 18f, TextPrimary, TextAlignmentOptions.Left);
            SetTopRow(labelText.rectTransform, 24f, y, 0f, 48f);
            bool state = current;
            Button button = CreateButton("Toggle " + label, content, state ? "AÇIK" : "KAPALI",
                state ? AmberDim : SurfaceRaised, TextPrimary);
            SetTopControl(button.GetComponent<RectTransform>(), y, 24f, 210f, 42f);
            button.onClick.AddListener(() =>
            {
                state = !state;
                button.GetComponentInChildren<TMP_Text>(true).text = state ? "AÇIK" : "KAPALI";
                button.GetComponent<Image>().color = state ? AmberDim : SurfaceRaised;
                apply(state);
            });
            y -= 54f;
        }


        private static void AddValidatedToggle(RectTransform content, ref float y, string label,
            bool current, Func<bool, bool> apply, Func<bool> getCurrent)
        {
            TMP_Text labelText = CreateText("Label " + label, content, label, 18f, TextPrimary, TextAlignmentOptions.Left);
            SetTopRow(labelText.rectTransform, 24f, y, 0f, 48f);
            bool state = current;
            Button button = CreateButton("Toggle " + label, content, state ? "AÇIK" : "KAPALI",
                state ? AmberDim : SurfaceRaised, TextPrimary);
            SetTopControl(button.GetComponent<RectTransform>(), y, 24f, 210f, 42f);
            button.onClick.AddListener(() =>
            {
                bool requested = !state;
                bool applied = apply(requested);
                state = applied && getCurrent();
                TMP_Text buttonLabel = button.GetComponentInChildren<TMP_Text>(true);
                buttonLabel.text = state ? "AÇIK" : "KAPALI";
                button.GetComponent<Image>().color = state ? AmberDim : SurfaceRaised;
                if (!applied)
                {
                    buttonLabel.text = "UYGULANAMADI";
                    Debug.LogError("[Dusk Settings] " + label + " could not be applied.");
                }
            });
            y -= 54f;
        }

        private static void AddChoice(RectTransform content, ref float y, string label, string[] options,
            Func<int> getValue, Action<int> apply, Func<int, int> toIndex)
        {
            TMP_Text labelText = CreateText("Label " + label, content, label, 18f, TextPrimary, TextAlignmentOptions.Left);
            SetTopRow(labelText.rectTransform, 24f, y, 0f, 48f);
            int stateIndex = Mathf.Clamp(toIndex(getValue()), 0, options.Length - 1);
            Button button = CreateButton("Choice " + label, content, options[stateIndex], SurfaceRaised, TextPrimary);
            SetTopControl(button.GetComponent<RectTransform>(), y, 24f, 300f, 42f);
            button.onClick.AddListener(() =>
            {
                stateIndex = (stateIndex + 1) % options.Length;
                button.GetComponentInChildren<TMP_Text>(true).text = options[stateIndex];
                apply(stateIndex);
            });
            y -= 54f;
        }

        private static void AddValidatedChoice(RectTransform content, ref float y, string label, string[] options,
            Func<int> getValue, Func<int, bool> apply, Func<int, int> toIndex)
        {
            TMP_Text labelText = CreateText("Label " + label, content, label, 18f, TextPrimary, TextAlignmentOptions.Left);
            SetTopRow(labelText.rectTransform, 24f, y, 0f, 48f);
            int stateIndex = Mathf.Clamp(toIndex(getValue()), 0, options.Length - 1);
            Button button = CreateButton("Choice " + label, content, options[stateIndex], SurfaceRaised, TextPrimary);
            SetTopControl(button.GetComponent<RectTransform>(), y, 24f, 300f, 42f);
            button.onClick.AddListener(() =>
            {
                int requestedIndex = (stateIndex + 1) % options.Length;
                bool applied = apply(requestedIndex);
                int effectiveIndex = Mathf.Clamp(toIndex(getValue()), 0, options.Length - 1);
                stateIndex = applied ? effectiveIndex : stateIndex;
                TMP_Text buttonLabel = button.GetComponentInChildren<TMP_Text>(true);
                buttonLabel.text = options[stateIndex];
                if (!applied)
                {
                    buttonLabel.text = "UYGULANAMADI";
                    Debug.LogError("[Dusk Settings] " + label + " could not be applied.");
                }
            });
            y -= 54f;
        }

        private static void AddAsyncValidatedToggle(RectTransform content, ref float y, string label,
            bool current, Action<bool, Action<bool>> apply, Func<bool> getCurrent)
        {
            TMP_Text labelText = CreateText("Label " + label, content, label, 18f, TextPrimary, TextAlignmentOptions.Left);
            SetTopRow(labelText.rectTransform, 24f, y, 0f, 48f);
            bool state = current;
            Button button = CreateButton("Toggle " + label, content, state ? "AÇIK" : "KAPALI",
                state ? AmberDim : SurfaceRaised, TextPrimary);
            SetTopControl(button.GetComponent<RectTransform>(), y, 24f, 210f, 42f);
            button.onClick.AddListener(() =>
            {
                bool requested = !state;
                button.interactable = false;
                apply(requested, applied =>
                {
                    state = applied && getCurrent();
                    TMP_Text buttonLabel = button.GetComponentInChildren<TMP_Text>(true);
                    buttonLabel.text = state ? "AÇIK" : "KAPALI";
                    button.GetComponent<Image>().color = state ? AmberDim : SurfaceRaised;
                    button.interactable = true;
                    if (!applied)
                    {
                        buttonLabel.text = "UYGULANAMADI";
                        Debug.LogError("[Dusk Settings] " + label + " could not be applied.");
                    }
                });
            });
            y -= 54f;
        }

        private static void AddAsyncValidatedChoice(RectTransform content, ref float y, string label, string[] options,
            Func<int> getValue, Action<int, Action<bool>> apply, Func<int, int> toIndex)
        {
            TMP_Text labelText = CreateText("Label " + label, content, label, 18f, TextPrimary, TextAlignmentOptions.Left);
            SetTopRow(labelText.rectTransform, 24f, y, 0f, 48f);
            int stateIndex = Mathf.Clamp(toIndex(getValue()), 0, options.Length - 1);
            Button button = CreateButton("Choice " + label, content, options[stateIndex], SurfaceRaised, TextPrimary);
            SetTopControl(button.GetComponent<RectTransform>(), y, 24f, 300f, 42f);
            button.onClick.AddListener(() =>
            {
                int requestedIndex = (stateIndex + 1) % options.Length;
                button.interactable = false;
                apply(requestedIndex, applied =>
                {
                    int effectiveIndex = Mathf.Clamp(toIndex(getValue()), 0, options.Length - 1);
                    stateIndex = applied ? effectiveIndex : stateIndex;
                    TMP_Text buttonLabel = button.GetComponentInChildren<TMP_Text>(true);
                    buttonLabel.text = options[stateIndex];
                    button.interactable = true;
                    if (!applied)
                    {
                        buttonLabel.text = "UYGULANAMADI";
                        Debug.LogError("[Dusk Settings] " + label + " could not be applied.");
                    }
                });
            });
            y -= 54f;
        }

        private static void AddSlider(RectTransform content, ref float y, string label, float min, float max,
            float step, float current, Action<float> apply, Func<float, string> format)
        {
            TMP_Text labelText = CreateText("Label " + label, content, label, 18f, TextPrimary, TextAlignmentOptions.Left);
            SetTopRow(labelText.rectTransform, 24f, y, 0f, 48f);
            TMP_Text valueText = CreateText("Value " + label, content, format(current), 16f, Amber, TextAlignmentOptions.Right);
            SetTopControl(valueText.rectTransform, y, 24f, 170f, 48f);

            Slider slider = CreateSlider("Slider " + label, content);
            SetTopControl(slider.GetComponent<RectTransform>(), y + 4f, 214f, 370f, 34f);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = step >= 1f;
            slider.value = Mathf.Clamp(current, min, max);
            slider.onValueChanged.AddListener(value =>
            {
                float stepped = step < 1f ? Mathf.Round(value / step) * step : Mathf.Round(value);
                valueText.text = format(stepped);
                apply(stepped);
            });
            y -= 58f;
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

            TMP_Text text = CreateText("Label", buttonObject.transform, label, 18f, foreground, TextAlignmentOptions.Center);
            SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return button;
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(parent, false);
            Image image = imageObject.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static Slider CreateSlider(string name, Transform parent)
        {
            GameObject sliderObject = new GameObject(name, typeof(RectTransform));
            sliderObject.transform.SetParent(parent, false);

            Image track = CreateImage("Track", sliderObject.transform, new Color(0.16f, 0.19f, 0.19f, 1f));
            SetRect(track.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 8f), new Vector2(0f, -8f));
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

        private static void SetTopRow(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(left, top - height);
            rect.offsetMax = new Vector2(right, top);
            rect.localScale = Vector3.one;
        }

        private static void SetTopControl(RectTransform rect, float top, float right, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-right, top);
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = Vector3.one;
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

