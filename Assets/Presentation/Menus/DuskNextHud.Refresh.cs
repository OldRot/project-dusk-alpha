using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskFeatures.Player;
using DuskFeatures.Combat;
using DuskFeatures.Weather;
using DuskFeatures.World;
using UnityEngine;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    public sealed partial class DuskNextHud
    {
        private void RefreshAll()
        {
            EnsureOverlay();
            if (canvasGroup == null) canvasGroup = GetComponentInChildren<CanvasGroup>();
            if (canvasGroup == null)
            {
                var canvas = GetComponentInChildren<Canvas>();
                if (canvas != null) canvasGroup = canvas.gameObject.AddComponent<CanvasGroup>();
            }
            if (canvasGroup != null)
            {
                canvasGroup.alpha = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadHudOpacity();
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            if (runtime == null || !runtime.HasLocalPlayer) return;
            DuskPlayerState player = runtime.LocalPlayer.Value;
            healthValue.text = Mathf.CeilToInt(player.Health).ToString();
            staminaValue.text = Mathf.CeilToInt(player.Stamina).ToString();
            healthFill.rectTransform.sizeDelta = new Vector2(324f * Mathf.Clamp01(player.Health / 100f), 4f);
            staminaFill.rectTransform.sizeDelta = new Vector2(324f * Mathf.Clamp01(player.Stamina / 100f), 3f);
            hungerValue.text = Mathf.CeilToInt(player.Hunger).ToString();
            thirstValue.text = Mathf.CeilToInt(player.Thirst).ToString();
            temperatureValue.text = $"{player.Temperature:0.0}°C";
            radiationValue.text = Mathf.CeilToInt(player.Radiation).ToString();
            fatigueValue.text = Mathf.CeilToInt(player.Fatigue).ToString();
            moraleValue.text = Mathf.CeilToInt(player.Morale).ToString();
            hungerFill.rectTransform.sizeDelta = new Vector2(324f * Mathf.Clamp01(player.Hunger / 100f), 3f);
            thirstFill.rectTransform.sizeDelta = new Vector2(324f * Mathf.Clamp01(player.Thirst / 100f), 3f);
            temperatureFill.rectTransform.sizeDelta = new Vector2(324f * Mathf.Clamp01((player.Temperature - 20f) / 30f), 3f);
            radiationFill.rectTransform.sizeDelta = new Vector2(324f * Mathf.Clamp01(player.Radiation / 100f), 3f);
            fatigueFill.rectTransform.sizeDelta = new Vector2(324f * Mathf.Clamp01(player.Fatigue / 100f), 3f);
            moraleFill.rectTransform.sizeDelta = new Vector2(324f * Mathf.Clamp01(player.Morale / 100f), 3f);

            DuskHudNeedSummary need = DuskHudState.EvaluateNeed(player);
            if (statusValue != null) statusValue.text = need.Label;
            if (statusSymbol != null)
            {
                statusSymbol.text = need.Symbol;
                statusSymbol.color = NeedColor(need.Stage);
            }
            DuskHudThreatSummary threat = DuskHudState.EvaluateThreat(
                runtime.EngagedThreatCount, runtime.SearchingThreatCount);
            if (threatValue != null) threatValue.text = $"{threat.Symbol} {threat.Label}";
            refreshCount++;

            if (weapon == null) weapon = runtime.LocalPlayerTransform != null
                ? runtime.LocalPlayerTransform.GetComponent<DuskFirstPersonWeapon>() : null;
            ammunitionValue.text = weapon != null ? $"{weapon.Ammunition:00} / {weapon.ReserveAmmunition:000}" : "-- / ---";
            reloadValue.text = weapon != null && weapon.IsReloading ? "DOLDURULUYOR" : string.Empty;
            if (weaponModeValue != null)
            {
                weaponModeValue.text = weapon == null ? "BELİRİTİLMEDİ" :
                    weapon.IsReloading ? "DOLDURMA" : weapon.IsAiming ? "ADS" : "SERBEST";
            }
            if (hitMarkerRoot != null) hitMarkerRoot.SetActive(weapon != null && weapon.HasHitMarker);

            DuskFeatures.Player.DuskNextPlayerController controller = runtime.LocalPlayerTransform != null
                ? runtime.LocalPlayerTransform.GetComponent<DuskFeatures.Player.DuskNextPlayerController>() : null;
            bool flashlightOn = controller != null && controller.Flashlight != null && controller.Flashlight.IsOn;
            flashlightValue.text = flashlightOn ? "FENER AÇIK" : "FENER KAPALI";
            flashlightValue.color = flashlightOn ? Accent : Muted;

            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f) { fps = Mathf.RoundToInt(fpsFrames / fpsTimer); fpsFrames = 0; fpsTimer = 0f; }
            bool showFps = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowFps();
            if (fpsValue != null) { fpsValue.gameObject.SetActive(showFps); if (showFps) fpsValue.text = $"FPS {fps}"; }
            bool showCoords = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowCoordinates();
            if (coordValue != null)
            {
                coordValue.gameObject.SetActive(showCoords);
                if (showCoords && runtime.LocalPlayerTransform != null)
                {
                    Vector3 p = runtime.LocalPlayerTransform.position;
                    coordValue.text = $"X {p.x:0}  Y {p.y:0}  Z {p.z:0}";
                }
            }
            if (crosshair != null) crosshair.gameObject.SetActive(DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowCrosshair());
            if (flashlightValue != null) flashlightValue.gameObject.SetActive(DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowHints());
            bool showCompass = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowCompass();
            if (CompassPanel != null) CompassPanel.gameObject.SetActive(showCompass);
            if (compassValue != null)
            {
                compassValue.gameObject.SetActive(showCompass);
                if (showCompass && runtime.LocalPlayerTransform != null)
                {
                    float y = runtime.LocalPlayerTransform.eulerAngles.y;
                    compassValue.text = DuskHudState.CompassHeading(y);
                    if (compassLeftValue != null) compassLeftValue.text = DuskHudState.CompassHeading(y - 45f);
                    if (compassRightValue != null) compassRightValue.text = DuskHudState.CompassHeading(y + 45f);
                }
            }

            bool showClock = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowClock();
            if (clockValue != null)
            {
                clockValue.gameObject.SetActive(showClock);
                if (showClock)
                {
                    int totalMinutes = Mathf.FloorToInt(runtime.Clock.MinuteOfDay);
                    int hour = Mathf.Clamp(totalMinutes / 60, 0, 23);
                    int minute = Mathf.Clamp(totalMinutes % 60, 0, 59);
                    clockValue.text = $"GUN {runtime.Clock.Day}  {hour:00}:{minute:00}";
                }
            }
            if (hintValue != null)
                hintValue.gameObject.SetActive(layoutHintsVisible &&
                    DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowHints());

            if (weatherValue != null)
            {
                bool show = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowHints();
                weatherValue.gameObject.SetActive(show);
                if (show)
                {
                    var w = runtime.Weather;
                    weatherValue.text = $"{WeatherName(w.Kind)}  {w.TemperatureC:0}C  Ruzgar {w.WindMps:0}m/s";
                }
            }
        }

        private static Color NeedColor(DuskNeedStage stage)
        {
            switch (stage)
            {
                case DuskNeedStage.Emergency:
                    return new Color(.92f, .30f, .24f, 1f);
                case DuskNeedStage.Critical:
                    return new Color(.95f, .52f, .24f, 1f);
                case DuskNeedStage.Watch:
                    return new Color(.92f, .76f, .32f, 1f);
                default:
                    return Accent;
            }
        }

        private static string WeatherName(DuskCore.Types.WeatherKind kind)
        {
            return kind switch
            {
                DuskCore.Types.WeatherKind.Clear => "Açık",
                DuskCore.Types.WeatherKind.Cloudy => "Bulutlu",
                DuskCore.Types.WeatherKind.Rain => "Yağmurlu",
                DuskCore.Types.WeatherKind.Storm => "Fırtına",
                DuskCore.Types.WeatherKind.Fog => "Sisli",
                DuskCore.Types.WeatherKind.Snow => "Karlı",
                DuskCore.Types.WeatherKind.AcidRain => "Asit Yağmuru",
                DuskCore.Types.WeatherKind.RadiationStorm => "Radyasyon Fırtınası",
                _ => kind.ToString()
            };
        }

        private void EnsureOverlay()
        {
            if (safeRoot == null) return;
            if (fpsValue == null)
                fpsValue = MakeOverlayText("FPS", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), TMPro.TextAlignmentOptions.Left);
            if (coordValue == null)
                coordValue = MakeOverlayText("Coords", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -46f), TMPro.TextAlignmentOptions.Left);
            if (compassValue == null)
                compassValue = MakeOverlayText("Compass", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), TMPro.TextAlignmentOptions.Center);
            if (crosshair == null)
            {
                var go = new GameObject("Crosshair", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                go.transform.SetParent(safeRoot, false);
                crosshair = go.GetComponent<UnityEngine.UI.Image>();
                crosshair.color = new Color(1f, 1f, 1f, .55f);
                crosshair.raycastTarget = false;
                RectTransform r = crosshair.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
                r.sizeDelta = new Vector2(4f, 4f);
            }
        }

        private TMPro.TMP_Text MakeOverlayText(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, TMPro.TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(safeRoot, false);
            TMPro.TMP_Text t = go.AddComponent<TMPro.TextMeshProUGUI>();
            t.fontSize = 16f;
            t.color = Ink;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            if (TMPro.TMP_Settings.defaultFontAsset != null) t.font = TMPro.TMP_Settings.defaultFontAsset;
            RectTransform r = t.rectTransform;
            r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.pivot = anchorMin;
            r.anchoredPosition = pos; r.sizeDelta = new Vector2(260f, 24f);
            return t;
        }
    }
}