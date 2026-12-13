using System;
using System.Collections.Generic;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    /// <summary>Modern AAA uGUI Admin Panel (F8) for live control of world time, weather, atmosphere, and graphics.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskAdminWorldMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        private static readonly Color BgDark = new Color(0.055f, 0.062f, 0.078f, 0.94f);
        private static readonly Color CardBg = new Color(0.095f, 0.106f, 0.132f, 0.92f);
        private static readonly Color AccentGold = new Color(0.84f, 0.68f, 0.38f, 1f);
        private static readonly Color AccentGoldMuted = new Color(0.84f, 0.68f, 0.38f, 0.25f);
        private static readonly Color TextPrimary = new Color(0.94f, 0.93f, 0.90f, 1f);
        private static readonly Color TextSecondary = new Color(0.62f, 0.65f, 0.72f, 1f);
        private static readonly Color ButtonNormal = new Color(0.145f, 0.162f, 0.198f, 1f);
        private static readonly Color ButtonActive = new Color(0.76f, 0.56f, 0.22f, 1f);

        private GameObject canvasRoot;
        private GameObject panelRoot;
        private GameObject badgeRoot;

        private TMP_Text timeLabel;
        private TMP_Text speedLabel;
        private TMP_Text freezeBtnText;
        private Image freezeBtnBg;
        private Button freezeButton;
        private Slider timeSlider;
        private Slider speedSlider;
        private readonly List<Button> timePresetButtons = new List<Button>();

        private TMP_Text weatherHeaderStatus;
        private GameObject resumeAutoWeatherObj;
        private Button resumeAutoWeatherButton;
        private Button nextCycleWeatherButton;
        private readonly Dictionary<WeatherKind, Image> weatherBtnBgs = new Dictionary<WeatherKind, Image>();
        private readonly Dictionary<WeatherKind, Button> weatherButtons = new Dictionary<WeatherKind, Button>();
        private TMP_Text cloudLabel;
        private TMP_Text precipLabel;
        private TMP_Text windLabel;
        private TMP_Text visLabel;
        private Slider cloudSlider;
        private Slider precipSlider;
        private Slider windSlider;
        private Slider visSlider;

        private TMP_Text fogLabel;
        private TMP_Text exposureLabel;
        private TMP_Text warmthLabel;
        private TMP_Text sunLabel;
        private GameObject autoFogObj;
        private Slider fogSlider;
        private Slider exposureSlider;
        private Slider warmthSlider;
        private Slider sunSlider;

        private readonly List<Image> qualityBtnBgs = new List<Image>();
        private bool built;
        private bool suppressCallbacks;

        private void Awake()
        {
            EnsureBuilt();
            SetOpen(false);
        }

        private void OnDisable()
        {
            if (IsOpen) SetOpen(false);
        }

        private void OnDestroy()
        {
            if (IsOpen) IsOpen = false;
        }

        private void Update()
        {
            if (DuskInfrastructure.Runtime.DuskNextRuntime.IsLoading)
            {
                if (badgeRoot != null) badgeRoot.SetActive(false);
                if (IsOpen) SetOpen(false);
                return;
            }

            EnsureBuilt();
            if (badgeRoot != null)
            {
                bool showBadge = !IsOpen && DuskInfrastructure.Runtime.DuskNextRuntime.Instance != null && DuskInfrastructure.Runtime.DuskNextRuntime.Instance.HasLocalPlayer;
                badgeRoot.SetActive(showBadge);
            }

            if (Input.GetKeyDown(KeyCode.F8))
            {
                SetOpen(!IsOpen);
            }
            else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                SetOpen(false);
            }

            if (IsOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SyncUI();
            }
        }

        public static void SetOpen(bool open)
        {
            if (IsOpen == open && FindAnyObjectByType<DuskAdminWorldMenu>() is var m && m != null && m.panelRoot != null && m.panelRoot.activeSelf == open)
                return;

            IsOpen = open;
            var instance = FindAnyObjectByType<DuskAdminWorldMenu>();
            if (instance != null)
            {
                instance.EnsureBuilt();
                if (instance.panelRoot != null) instance.panelRoot.SetActive(open);
                if (open) instance.SyncUI();
            }

            if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (DuskInfrastructure.Runtime.DuskNextRuntime.Instance != null && DuskInfrastructure.Runtime.DuskNextRuntime.Instance.HasLocalPlayer && !DuskInfrastructure.Runtime.DuskNextRuntime.IsLoading)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void EnsureBuilt()
        {
            if (built) return;
            built = true;
            EnsureEventSystem();

            canvasRoot = new GameObject("Dusk Admin Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasRoot.transform.SetParent(transform, false);
            var canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 31000;

            var scaler = canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            BuildBadge();
            BuildPanel();
            panelRoot.SetActive(false);
        }

        private void BuildBadge()
        {
            badgeRoot = CreatePanel("Admin Badge", canvasRoot.transform, new Color(0.05f, 0.06f, 0.08f, 0.78f));
            var rt = badgeRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-20f, -16f);
            rt.sizeDelta = new Vector2(150f, 32f);
            var outline = badgeRoot.AddComponent<Outline>();
            outline.effectColor = AccentGoldMuted;
            outline.effectDistance = new Vector2(1f, -1f);

            var btn = badgeRoot.AddComponent<Button>();
            btn.onClick.AddListener(() => SetOpen(true));
            var txt = CreateText("Label", badgeRoot.transform, "[F8] ADMIN", 12f, AccentGold, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(txt.rectTransform);
        }

        private void BuildPanel()
        {
            panelRoot = CreatePanel("Admin Backdrop", canvasRoot.transform, new Color(0.01f, 0.012f, 0.016f, 0.52f));
            Stretch(panelRoot.GetComponent<RectTransform>());
            panelRoot.GetComponent<Image>().raycastTarget = true;

            var window = CreatePanel("Admin Window", panelRoot.transform, BgDark);
            var winRt = window.GetComponent<RectTransform>();
            winRt.anchorMin = new Vector2(0.5f, 0.5f);
            winRt.anchorMax = new Vector2(0.5f, 0.5f);
            winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(1040f, 680f);

            var border = window.AddComponent<Outline>();
            border.effectColor = AccentGoldMuted;
            border.effectDistance = new Vector2(1.5f, -1.5f);

            // Header bar
            var header = CreatePanel("Header", window.transform, new Color(0.04f, 0.045f, 0.058f, 0.96f));
            SetRect(header.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), Vector2.zero);

            var accentLine = CreatePanel("Gold Line", header.transform, AccentGold);
            SetRect(accentLine.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f));

            var title = CreateText("Title", header.transform, "ADMIN CONTROL CENTER", 22f, TextPrimary, FontStyles.Bold, TextAlignmentOptions.Left);
            title.characterSpacing = 4f;
            SetRect(title.rectTransform, new Vector2(0f, 0f), new Vector2(0.6f, 1f), new Vector2(28f, 0f), Vector2.zero);

            var sub = CreateText("Subtitle", header.transform, "WORLD CONDITIONS & GRAPHICS  [F8]", 12f, AccentGold, FontStyles.Normal, TextAlignmentOptions.Right);
            sub.characterSpacing = 2f;
            SetRect(sub.rectTransform, new Vector2(0.55f, 0f), new Vector2(0.86f, 1f), Vector2.zero, Vector2.zero);

            var closeBtn = CreateButton("Close", header.transform, "CLOSE", new Color(0.28f, 0.14f, 0.14f, 1f), () => SetOpen(false));
            SetRect(closeBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-118f, -18f), new Vector2(-20f, 18f));

            // Two-column body
            var leftCol = CreatePanel("Left Column", window.transform, CardBg);
            SetRect(leftCol.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(22f, 22f), new Vector2(-10f, -82f));

            var rightCol = CreatePanel("Right Column", window.transform, CardBg);
            SetRect(rightCol.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(10f, 22f), new Vector2(-22f, -82f));

            BuildLeftColumn(leftCol.transform);
            BuildRightColumn(rightCol.transform);
        }

        private void BuildLeftColumn(Transform parent)
        {
            float y = -18f;
            AddSectionHeader(parent, "TIME & SOLAR CYCLE", ref y);

            timeLabel = CreateText("Time Label", parent, "Day 1 — 18:00", 14f, TextPrimary, FontStyles.Bold, TextAlignmentOptions.Left);
            SetTopRow(timeLabel.rectTransform, ref y, 22f, 22f, -160f);

            var freezeBtn = CreateButton("Freeze", parent, "RUNNING", ButtonNormal, ToggleFreezeTime);
            freezeButton = freezeBtn.GetComponent<Button>();
            freezeBtnBg = freezeBtn.GetComponent<Image>();
            freezeBtnText = freezeBtn.GetComponentInChildren<TMP_Text>();
            SetRect(freezeBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-150f, y + 2f), new Vector2(-22f, y + 28f));

            timeSlider = CreateSlider(parent, 0f, 1439f, ref y, v =>
            {
                if (suppressCallbacks || DuskInfrastructure.Runtime.DuskNextRuntime.Instance == null) return;
                DuskInfrastructure.Runtime.DuskNextRuntime.Instance.SetAdminTimeOfDay(v);
            });

            // Quick time pills
            var presets = new (string label, float min)[] { ("DAWN", 360f), ("NOON", 720f), ("DUSK", 1110f), ("NIGHT", 1380f) };
            float btnW = 104f;
            for (int i = 0; i < presets.Length; i++)
            {
                float targetMin = presets[i].min;
                var b = CreateButton("Time_" + presets[i].label, parent, presets[i].label, ButtonNormal, () =>
                {
                    if (DuskInfrastructure.Runtime.DuskNextRuntime.Instance != null) DuskInfrastructure.Runtime.DuskNextRuntime.Instance.SetAdminTimeOfDay(targetMin);
                });
                timePresetButtons.Add(b.GetComponent<Button>());
                float x = 22f + i * (btnW + 8f);
                SetRect(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y - 30f), new Vector2(x + btnW, y));
            }
            y -= 44f;

            speedLabel = CreateText("Speed Label", parent, "Time Speed: 2.0 min/s", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(speedLabel.rectTransform, ref y, 20f);
            speedSlider = CreateSlider(parent, 0f, 8f, ref y, v =>
            {
                if (suppressCallbacks || DuskInfrastructure.Runtime.DuskNextRuntime.Instance == null ||
                    !DuskInfrastructure.Runtime.DuskNextRuntime.Instance.CanAdministerTime) return;
                DuskInfrastructure.Runtime.DuskNextRuntime.Instance.minutesPerRealSecond = v;
                var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
                if (dir != null) dir.minutesPerRealSecond = v;
            });

            y -= 14f;
            AddSectionHeader(parent, "ATMOSPHERE & LIGHTING", ref y);

            var autoFogBtn = CreateButton("Auto Fog", parent, "AUTO FOG", ButtonActive, () =>
            {
                var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
                if (dir != null) dir.manualFogOverride = false;
            });
            autoFogObj = autoFogBtn.gameObject;
            SetRect(autoFogBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-120f, y + 26f), new Vector2(-22f, y + 50f));

            fogLabel = CreateText("Fog Label", parent, "Fog Density: 0.008", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(fogLabel.rectTransform, ref y, 20f);
            fogSlider = CreateSlider(parent, 0f, 0.05f, ref y, v =>
            {
                if (suppressCallbacks) return;
                var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
                if (dir != null) { dir.fogDensity = v; dir.manualFogOverride = true; }
            });

            exposureLabel = CreateText("Exposure Label", parent, "Exposure: 0.00", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(exposureLabel.rectTransform, ref y, 20f);
            exposureSlider = CreateSlider(parent, -1.5f, 1.5f, ref y, v =>
            {
                if (suppressCallbacks) return;
                var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
                if (dir != null) dir.exposure = v;
            });

            warmthLabel = CreateText("Warmth Label", parent, "Warmth: 0.18", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(warmthLabel.rectTransform, ref y, 20f);
            warmthSlider = CreateSlider(parent, -1f, 1f, ref y, v =>
            {
                if (suppressCallbacks) return;
                var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
                if (dir != null) dir.warmth = v;
            });

            sunLabel = CreateText("Sun Label", parent, "Sun Intensity: 1.00x", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(sunLabel.rectTransform, ref y, 20f);
            sunSlider = CreateSlider(parent, 0.25f, 3f, ref y, v =>
            {
                if (suppressCallbacks) return;
                var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
                if (dir != null) dir.softLightMultiplier = v;
            });
        }

        private void BuildRightColumn(Transform parent)
        {
            float y = -18f;
            AddSectionHeader(parent, "HAVA DURUMU & TETİKLEME", ref y);

            weatherHeaderStatus = CreateText("Weather Status", parent, "Açık • OTO\n16°C  •  Nem %42  •  1022 hPa", 13f, TextPrimary, FontStyles.Bold, TextAlignmentOptions.Left);
            SetTopRow(weatherHeaderStatus.rectTransform, ref y, 38f, 22f, -150f);

            var resumeBtn = CreateButton("Resume Auto", parent, "OTOMATİĞE DÖN", ButtonActive, () =>
            {
                if (DuskInfrastructure.Runtime.DuskNextRuntime.Instance != null) DuskInfrastructure.Runtime.DuskNextRuntime.Instance.ClearAdminWeatherOverride();
                var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
                if (dir != null) dir.manualFogOverride = false;
            });
            resumeAutoWeatherObj = resumeBtn.gameObject;
            resumeAutoWeatherButton = resumeBtn;
            SetRect(resumeBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-145f, y + 2f), new Vector2(-22f, y + 28f));

            var nextCycleBtn = CreateButton("Next Weather Cycle", parent, "SONRAKİ HAVA", ButtonNormal, () =>
            {
                if (DuskInfrastructure.Runtime.DuskNextRuntime.Instance != null) DuskInfrastructure.Runtime.DuskNextRuntime.Instance.AdvanceWeatherCycle();
                var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
                if (dir != null) dir.manualFogOverride = false;
            });
            nextCycleWeatherButton = nextCycleBtn;
            SetRect(nextCycleBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-272f, y + 2f), new Vector2(-152f, y + 28f));

            WeatherKind[] kinds = (WeatherKind[])Enum.GetValues(typeof(WeatherKind));
            float colW = 216f;
            for (int i = 0; i < kinds.Length; i++)
            {
                WeatherKind k = kinds[i];
                int col = i % 2;
                int row = i / 2;
                float x = 22f + col * (colW + 10f);
                float btnTop = y - row * 34f;
                var b = CreateButton("Weather_" + k, parent, WeatherButtonLabel(k), ButtonNormal, () => ApplyWeatherPreset(k));
                weatherBtnBgs[k] = b.GetComponent<Image>();
                weatherButtons[k] = b;
                SetRect(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, btnTop - 28f), new Vector2(x + colW, btnTop));
            }
            y -= ((kinds.Length + 1) / 2) * 34f + 10f;

            cloudLabel = CreateText("Cloud Label", parent, "Bulutluluk: 0.20", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(cloudLabel.rectTransform, ref y, 20f);
            cloudSlider = CreateSlider(parent, 0f, 1f, ref y, _ => ApplyWeatherSliders());

            precipLabel = CreateText("Precip Label", parent, "Yağış: 0.00", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(precipLabel.rectTransform, ref y, 20f);
            precipSlider = CreateSlider(parent, 0f, 1f, ref y, _ => ApplyWeatherSliders());

            windLabel = CreateText("Wind Label", parent, "Rüzgâr Hızı: 4.0 m/s", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(windLabel.rectTransform, ref y, 20f);
            windSlider = CreateSlider(parent, 0f, 30f, ref y, _ => ApplyWeatherSliders());

            visLabel = CreateText("Vis Label", parent, "Görüş Mesafesi: 800 m", 13f, TextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            SetTopRow(visLabel.rectTransform, ref y, 20f);
            visSlider = CreateSlider(parent, 40f, 3500f, ref y, _ => ApplyWeatherSliders());

            y -= 14f;
            AddSectionHeader(parent, "GRAFİK PRESETİ", ref y);
            float qW = 104f;
            for (int i = 0; i < DuskNextMainMenuPreferences.PresetNames.Length; i++)
            {
                int idx = i;
                var b = CreateButton("Quality_" + idx, parent, DuskNextMainMenuPreferences.PresetNames[i], ButtonNormal, () =>
                {
                    DuskNextMainMenuPreferences.SetQualityPreset(idx);
                    SyncUI();
                });
                qualityBtnBgs.Add(b.GetComponent<Image>());
                float x = 22f + i * (qW + 8f);
                SetRect(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y - 34f), new Vector2(x + qW, y));
            }
        }

        private void ToggleFreezeTime()
        {
            if (DuskInfrastructure.Runtime.DuskNextRuntime.Instance == null) return;
            DuskInfrastructure.Runtime.DuskNextRuntime.Instance.SetAdminFreezeTime(
                !DuskInfrastructure.Runtime.DuskNextRuntime.Instance.AdminFreezeTime);
            SyncUI();
        }

        private void ApplyWeatherPreset(WeatherKind kind)
        {
            if (DuskInfrastructure.Runtime.DuskNextRuntime.Instance == null ||
                !DuskInfrastructure.Runtime.DuskNextRuntime.Instance.CanAdministerWeather) return;
            var dir = EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime.Instance);
            if (dir != null) dir.manualFogOverride = false;
            DuskInfrastructure.Runtime.DuskNextRuntime.Instance.SetAdminWeather(kind);
            SyncUI();
        }

        private void ApplyWeatherSliders()
        {
            if (suppressCallbacks || DuskInfrastructure.Runtime.DuskNextRuntime.Instance == null ||
                !DuskInfrastructure.Runtime.DuskNextRuntime.Instance.CanAdministerWeather) return;
            DuskInfrastructure.Runtime.DuskNextRuntime.Instance.SetAdminWeather(
                DuskInfrastructure.Runtime.DuskNextRuntime.Instance.Weather.Kind,
                cloudSlider.value,
                precipSlider.value,
                windSlider.value,
                visSlider.value);
        }

        private void SyncUI()
        {
            suppressCallbacks = true;
            var runtime = DuskInfrastructure.Runtime.DuskNextRuntime.Instance;
            var dir = EnsureAtmosphere(runtime);

            if (runtime != null)
            {
                bool canAdministerTime = runtime.CanAdministerTime;
                int h = Mathf.FloorToInt(runtime.Clock.MinuteOfDay / 60f);
                int m = Mathf.FloorToInt(runtime.Clock.MinuteOfDay % 60f);
                timeLabel.text = $"Day {runtime.Clock.Day}  —  {h:00}:{m:00}" +
                    (canAdministerTime ? string.Empty : "  •  YALNIZCA HOST");
                timeSlider.SetValueWithoutNotify(runtime.Clock.MinuteOfDay);
                timeSlider.interactable = canAdministerTime;
                speedSlider.interactable = canAdministerTime;
                if (freezeButton != null) freezeButton.interactable = canAdministerTime;
                for (int i = 0; i < timePresetButtons.Count; i++)
                    if (timePresetButtons[i] != null) timePresetButtons[i].interactable = canAdministerTime;

                freezeBtnText.text = runtime.AdminFreezeTime ? "FROZEN" : "RUNNING";
                freezeBtnBg.color = runtime.AdminFreezeTime ? ButtonActive : ButtonNormal;

                speedLabel.text = $"Time Speed: {runtime.minutesPerRealSecond:0.0} min/s";
                speedSlider.SetValueWithoutNotify(runtime.minutesPerRealSecond);

                bool canAdminister = runtime.CanAdministerWeather;
                string mode = !canAdminister ? "YALNIZCA HOST" : runtime.AdminWeatherOverride ? "MANUEL" : "OTO";
                weatherHeaderStatus.text = $"{WeatherDisplayName(runtime.Weather.Kind)} • {mode}\n" +
                    $"{runtime.Weather.TemperatureC:0}°C  •  Nem %{runtime.Weather.Humidity * 100f:0}  •  {runtime.Weather.PressureHpa:0} hPa";
                resumeAutoWeatherObj.SetActive(runtime.AdminWeatherOverride);
                if (resumeAutoWeatherButton != null) resumeAutoWeatherButton.interactable = runtime.AdminWeatherOverride;
                if (nextCycleWeatherButton != null) nextCycleWeatherButton.interactable = canAdminister;

                foreach (var kv in weatherBtnBgs)
                    kv.Value.color = kv.Key == runtime.Weather.Kind ? ButtonActive : ButtonNormal;
                foreach (var kv in weatherButtons)
                    kv.Value.interactable = canAdminister;
                cloudSlider.interactable = canAdminister;
                precipSlider.interactable = canAdminister;
                windSlider.interactable = canAdminister;
                visSlider.interactable = canAdminister;

                cloudLabel.text = $"Bulutluluk: {runtime.Weather.Cloudiness:0.00}";
                cloudSlider.SetValueWithoutNotify(runtime.Weather.Cloudiness);
                precipLabel.text = $"Yağış: {runtime.Weather.Precipitation:0.00}";
                precipSlider.SetValueWithoutNotify(runtime.Weather.Precipitation);
                windLabel.text = $"Rüzgâr Hızı: {runtime.Weather.WindMps:0.0} m/s";
                windSlider.SetValueWithoutNotify(runtime.Weather.WindMps);
                visLabel.text = $"Görüş Mesafesi: {runtime.Weather.VisibilityMeters:0} m";
                visSlider.SetValueWithoutNotify(runtime.Weather.VisibilityMeters);
            }

            if (dir != null)
            {
                autoFogObj.SetActive(dir.manualFogOverride);
                fogLabel.text = $"Fog Density: {dir.fogDensity:0.000} {(dir.manualFogOverride ? "(Manual)" : "(Auto)")}";
                fogSlider.SetValueWithoutNotify(dir.fogDensity);
                exposureLabel.text = $"Exposure: {dir.exposure:0.00}";
                exposureSlider.SetValueWithoutNotify(dir.exposure);
                warmthLabel.text = $"Warmth: {dir.warmth:0.00}";
                warmthSlider.SetValueWithoutNotify(dir.warmth);
                sunLabel.text = $"Sun Intensity: {dir.softLightMultiplier:0.00}x";
                sunSlider.SetValueWithoutNotify(dir.softLightMultiplier);
            }

            int preset = DuskNextMainMenuPreferences.LoadQualityPreset();
            for (int i = 0; i < qualityBtnBgs.Count; i++)
                qualityBtnBgs[i].color = i == preset ? ButtonActive : ButtonNormal;

            suppressCallbacks = false;
        }

        private static string WeatherButtonLabel(WeatherKind kind) => kind switch
        {
            WeatherKind.Clear => "AÇIK",
            WeatherKind.Cloudy => "BULUTLU",
            WeatherKind.Rain => "YAĞMUR",
            WeatherKind.Storm => "FIRTINA",
            WeatherKind.Fog => "SİS",
            WeatherKind.Snow => "KAR",
            WeatherKind.AcidRain => "ASİT YAĞMURU",
            WeatherKind.RadiationStorm => "RADYASYON FIRT.",
            _ => kind.ToString().ToUpperInvariant()
        };

        private static string WeatherDisplayName(WeatherKind kind) => kind switch
        {
            WeatherKind.Clear => "Açık",
            WeatherKind.Cloudy => "Bulutlu",
            WeatherKind.Rain => "Yağmurlu",
            WeatherKind.Storm => "Fırtına",
            WeatherKind.Fog => "Sisli",
            WeatherKind.Snow => "Karlı",
            WeatherKind.AcidRain => "Asit Yağmuru",
            WeatherKind.RadiationStorm => "Radyasyon Fırtınası",
            _ => kind.ToString()
        };

        private DuskAtmosphereDirector EnsureAtmosphere(DuskInfrastructure.Runtime.DuskNextRuntime runtime)
        {
            var director = FindAnyObjectByType<DuskAtmosphereDirector>();
            if (director == null && runtime != null)
            {
                director = runtime.gameObject.AddComponent<DuskAtmosphereDirector>();
                director.runtime = runtime;
                director.minutesPerRealSecond = runtime.minutesPerRealSecond;
                director.environment = runtime.environment as DuskEnvironmentPresenter ?? FindAnyObjectByType<DuskEnvironmentPresenter>();
            }
            return director;
        }

        private static void AddSectionHeader(Transform parent, string titleText, ref float y)
        {
            var t = CreateText("Sec_" + titleText, parent, titleText, 12f, AccentGold, FontStyles.Bold, TextAlignmentOptions.Left);
            t.characterSpacing = 3f;
            SetTopRow(t.rectTransform, ref y, 18f);
            var bar = CreatePanel("Bar_" + titleText, parent, AccentGoldMuted);
            SetRect(bar.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, y - 2f), new Vector2(-22f, y));
            y -= 10f;
        }

        private static void SetTopRow(RectTransform rt, ref float y, float height, float leftPad = 22f, float rightPad = -22f)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(leftPad, y - height);
            rt.offsetMax = new Vector2(rightPad, y);
            y -= height + 4f;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, Color color, FontStyles style, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = align;
            t.raycastTarget = false;
            if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
            return t;
        }

        private static Button CreateButton(string name, Transform parent, string label, Color bgColor, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = bgColor;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateText("Label", go.transform, label, 11f, TextPrimary, FontStyles.Bold, TextAlignmentOptions.Center);
            txt.characterSpacing = 1.5f;
            Stretch(txt.rectTransform);
            return btn;
        }

        private static Slider CreateSlider(Transform parent, float min, float max, ref float y, Action<float> onChanged)
        {
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SetTopRow(rt, ref y, 18f);

            var bg = CreatePanel("Background", go.transform, new Color(0.04f, 0.045f, 0.06f, 1f));
            SetRect(bg.GetComponent<RectTransform>(), new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), Vector2.zero, Vector2.zero);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            SetRect(fillArea.GetComponent<RectTransform>(), new Vector2(0f, 0.3f), new Vector2(1f, 0.7f), Vector2.zero, Vector2.zero);

            var fill = CreatePanel("Fill", fillArea.transform, AccentGold);
            Stretch(fill.GetComponent<RectTransform>());

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            Stretch(handleArea.GetComponent<RectTransform>());

            var handle = CreatePanel("Handle", handleArea.transform, TextPrimary);
            var handleRt = handle.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(14f, 18f);
            handle.GetComponent<Image>().raycastTarget = true;

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handleRt;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            return slider;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetRect(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }

        private static void EnsureEventSystem()
        {
            if (!Application.isPlaying || EventSystem.current != null) return;
            var es = new GameObject("Dusk Next Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }
    }
}




