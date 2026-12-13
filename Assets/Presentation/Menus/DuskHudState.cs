using DuskCore.Types;
using DuskFeatures.Weather;
using UnityEngine;

namespace DuskPresentation.Menus
{
    public enum DuskHudThreatLevel
    {
        None = 0,
        Searching = 1,
        Engaged = 2
    }

    public readonly struct DuskHudNeedSummary
    {
        public DuskNeedStage Stage { get; }
        public string Label { get; }
        public string Symbol { get; }

        public DuskHudNeedSummary(DuskNeedStage stage, string label, string symbol)
        {
            Stage = stage;
            Label = label ?? string.Empty;
            Symbol = symbol ?? string.Empty;
        }
    }

    public readonly struct DuskHudThreatSummary
    {
        public DuskHudThreatLevel Level { get; }
        public string Label { get; }
        public string Symbol { get; }

        public DuskHudThreatSummary(DuskHudThreatLevel level, string label, string symbol)
        {
            Level = level;
            Label = label ?? string.Empty;
            Symbol = symbol ?? string.Empty;
        }
    }

    /// <summary>Pure HUD state projection with labels and symbols that do not depend on color.</summary>
    public static class DuskHudState
    {
        public static DuskHudNeedSummary EvaluateNeed(DuskPlayerState state)
        {
            DuskNeedStage stage = PlayerSimulation.EvaluateNeedStage(state);
            switch (stage)
            {
                case DuskNeedStage.Emergency:
                    return new DuskHudNeedSummary(stage, "ACİL DURUM", "■");
                case DuskNeedStage.Critical:
                    return new DuskHudNeedSummary(stage, "KRİTİK İHTİYAÇ", "◆");
                case DuskNeedStage.Watch:
                    return new DuskHudNeedSummary(stage, "İZLEME GEREKİYOR", "▲");
                default:
                    return new DuskHudNeedSummary(stage, "DURUM NORMAL", "●");
            }
        }

        public static DuskHudThreatSummary EvaluateThreat(int engagedCount, int searchingCount)
        {
            int engaged = Mathf.Max(0, engagedCount);
            int searching = Mathf.Max(0, searchingCount);
            if (engaged > 0)
                return new DuskHudThreatSummary(DuskHudThreatLevel.Engaged,
                    $"TEHDİT AKTİF ×{engaged}", "!");
            if (searching > 0)
                return new DuskHudThreatSummary(DuskHudThreatLevel.Searching,
                    $"TEHDİT ARANIYOR ×{searching}", "?");
            return new DuskHudThreatSummary(DuskHudThreatLevel.None, "TEHDİT YOK", "—");
        }

        public static string CompassHeading(float yawDegrees)
        {
            if (!float.IsNaN(yawDegrees) && !float.IsInfinity(yawDegrees))
            {
                float yaw = Mathf.Repeat(yawDegrees, 360f);
                int rounded = Mathf.RoundToInt(yaw) % 360;
                string cardinal = rounded < 45 || rounded >= 315 ? "K" :
                    rounded < 135 ? "D" : rounded < 225 ? "G" : "B";
                return $"{cardinal} {rounded:000}°";
            }
            return "— 000°";
        }

        /// <summary>Returns the WCAG relative-luminance contrast ratio of two colors.</summary>
        public static float ContrastRatio(Color foreground, Color background)
        {
            Color opaqueBackground = new Color(
                background.r * background.a,
                background.g * background.a,
                background.b * background.a,
                1f);
            Color compositedForeground = new Color(
                foreground.r * foreground.a + opaqueBackground.r * (1f - foreground.a),
                foreground.g * foreground.a + opaqueBackground.g * (1f - foreground.a),
                foreground.b * foreground.a + opaqueBackground.b * (1f - foreground.a),
                1f);
            float foregroundLuminance = RelativeLuminance(compositedForeground);
            float backgroundLuminance = RelativeLuminance(opaqueBackground);
            float lighter = Mathf.Max(foregroundLuminance, backgroundLuminance);
            float darker = Mathf.Min(foregroundLuminance, backgroundLuminance);
            return (lighter + .05f) / (darker + .05f);
        }

        private static float RelativeLuminance(Color color)
        {
            return .2126f * LinearChannel(color.r) + .7152f * LinearChannel(color.g) +
                .0722f * LinearChannel(color.b);
        }

        private static float LinearChannel(float value)
        {
            value = Mathf.Clamp01(value);
            return value <= .04045f ? value / 12.92f :
                Mathf.Pow((value + .055f) / 1.055f, 2.4f);
        }
    }
}
