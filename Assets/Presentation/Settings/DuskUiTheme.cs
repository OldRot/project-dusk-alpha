using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuskPresentation.Settings
{
    public enum DuskButtonTone
    {
        Primary,
        Secondary,
        Success,
        Danger
    }

    public enum DuskTextRole
    {
        Title,
        Operation,
        Body,
        Muted
    }

    /// <summary>Shared visual contract for the Saha Operasyon Terminali.</summary>
    public static class DuskUiTheme
    {
        public static readonly Color Carbon = new Color(9f / 255f, 12f / 255f, 13f / 255f, 1f);
        public static readonly Color Graphite = new Color(18f / 255f, 23f / 255f, 24f / 255f, 1f);
        public static readonly Color RaisedGraphite = new Color(27f / 255f, 34f / 255f, 35f / 255f, 1f);
        public static readonly Color TerminalSurface = new Color(14f / 255f, 19f / 255f, 20f / 255f, 0.98f);
        public static readonly Color TerminalBorder = new Color(68f / 255f, 82f / 255f, 81f / 255f, 1f);
        public static readonly Color TerminalBorderStrong = new Color(91f / 255f, 104f / 255f, 101f / 255f, 1f);
        public static readonly Color SlotSurface = new Color(10f / 255f, 14f / 255f, 15f / 255f, 1f);
        public static readonly Color SlotBorder = new Color(49f / 255f, 61f / 255f, 60f / 255f, 1f);
        public static readonly Color ScrollbarTrack = new Color(13f / 255f, 18f / 255f, 19f / 255f, 1f);
        public static readonly Color ScrollbarHandle = new Color(78f / 255f, 91f / 255f, 87f / 255f, 1f);
        public static readonly Color Amber = new Color(237f / 255f, 135f / 255f, 31f / 255f, 1f);
        public static readonly Color PaleText = new Color(231f / 255f, 234f / 255f, 230f / 255f, 1f);
        public static readonly Color MutedText = new Color(125f / 255f, 136f / 255f, 137f / 255f, 1f);
        public static readonly Color Danger = new Color(199f / 255f, 51f / 255f, 42f / 255f, 1f);
        public static readonly Color Success = new Color(120f / 255f, 185f / 255f, 130f / 255f, 1f);
        public static readonly Color AmberDimForSlider = new Color(92f / 255f, 53f / 255f, 14f / 255f, 1f);

        public const float Space1 = 4f;
        public const float Space2 = 8f;
        public const float Space3 = 12f;
        public const float Space4 = 16f;
        public const float HoverSeconds = 0.14f;
        public const float PanelRevealSeconds = 0.18f;

        private static bool fontsConfigured;

        public static TMP_FontAsset TitleFont => LoadFont("fonts & materials/Anton SDF");
        public static TMP_FontAsset OperationFont => LoadFont("fonts & materials/Oswald Bold SDF");
        public static TMP_FontAsset BodyFont => LoadFont("fonts & materials/LiberationSans SDF - Fallback");

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static void ApplyText(TMP_Text text, DuskTextRole role)
        {
            if (text == null) return;
            ConfigureFonts();
            switch (role)
            {
                case DuskTextRole.Title:
                    ApplyFont(text, TitleFont);
                    text.color = PaleText;
                    break;
                case DuskTextRole.Operation:
                    ApplyFont(text, OperationFont);
                    text.color = PaleText;
                    break;
                case DuskTextRole.Body:
                    ApplyFont(text, BodyFont);
                    text.color = PaleText;
                    break;
                default:
                    ApplyFont(text, OperationFont);
                    text.color = MutedText;
                    break;
            }
        }

        public static void ApplyFont(TMP_Text text, TMP_FontAsset font)
        {
            if (text == null) return;
            ConfigureFonts();
            if (font != null) text.font = font;
        }

        public static void ApplyButton(Button button, DuskButtonTone tone)
        {
            if (button == null) return;
            ConfigureFonts();
            Image surface = button.targetGraphic as Image ?? button.GetComponent<Image>();
            Color foreground = PaleText;
            switch (tone)
            {
                case DuskButtonTone.Primary:
                    if (surface != null) surface.color = Amber;
                    foreground = Carbon;
                    break;
                case DuskButtonTone.Success:
                    if (surface != null) surface.color = Success;
                    foreground = Carbon;
                    break;
                case DuskButtonTone.Danger:
                    if (surface != null) surface.color = Danger;
                    break;
                default:
                    if (surface != null) surface.color = RaisedGraphite;
                    break;
            }

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f, 1f);
            colors.pressedColor = new Color(0.76f, 0.76f, 0.76f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.38f, 0.38f, 0.38f, 0.60f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = HoverSeconds;
            button.colors = colors;

            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.font = OperationFont ?? label.font;
                label.color = foreground;
            }
        }

        private static void ConfigureFonts()
        {
            if (fontsConfigured) return;
            TMP_FontAsset title = LoadFont("fonts & materials/Anton SDF");
            TMP_FontAsset operation = LoadFont("fonts & materials/Oswald Bold SDF");
            TMP_FontAsset body = LoadFont("fonts & materials/LiberationSans SDF - Fallback");
            TMP_FontAsset fallback = Resources.Load<TMP_FontAsset>("fonts & materials/LiberationSans SDF - Fallback");
            AddFallback(title, fallback);
            AddFallback(operation, fallback);
            AddFallback(body, fallback);
            AddFallback(TMP_Settings.defaultFontAsset, fallback);
            fontsConfigured = true;
        }

        private static TMP_FontAsset LoadFont(string resourcePath)
        {
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>(resourcePath);
            if (font != null && !fontsConfigured)
            {
                TMP_FontAsset fallback = Resources.Load<TMP_FontAsset>("fonts & materials/LiberationSans SDF - Fallback");
                if (fallback != null)
                {
                    AddFallback(font, fallback);
                    AddFallback(TMP_Settings.defaultFontAsset, fallback);
                }
                fontsConfigured = true;
            }
            return font;
        }

        private static void AddFallback(TMP_FontAsset primary, TMP_FontAsset fallback)
        {
            if (primary == null || fallback == null || primary == fallback) return;
            if (primary.fallbackFontAssetTable == null)
            {
                primary.fallbackFontAssetTable = new List<TMP_FontAsset>();
            }
            if (!primary.fallbackFontAssetTable.Contains(fallback))
            {
                primary.fallbackFontAssetTable.Add(fallback);
            }
        }
    }
}

