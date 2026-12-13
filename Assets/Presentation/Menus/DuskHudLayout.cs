using UnityEngine;

namespace DuskPresentation.Menus
{
    /// <summary>Axis-aligned HUD bounds in screen pixels, with y increasing upward.</summary>
    public readonly struct DuskHudRect
    {
        public float Left { get; }
        public float Right { get; }
        public float Bottom { get; }
        public float Top { get; }
        public float Width => Mathf.Max(0f, Right - Left);
        public float Height => Mathf.Max(0f, Top - Bottom);
        public bool IsVisible { get; }

        public DuskHudRect(float left, float right, float bottom, float top, bool isVisible = true)
        {
            Left = left;
            Right = right;
            Bottom = bottom;
            Top = top;
            IsVisible = isVisible;
        }

        public bool Overlaps(DuskHudRect other, float margin = 0f)
        {
            if (!IsVisible || !other.IsVisible) return false;
            float safeMargin = Mathf.Max(0f, margin);
            return Left < other.Right - safeMargin && Right > other.Left + safeMargin &&
                Bottom < other.Top - safeMargin && Top > other.Bottom + safeMargin;
        }
    }

    /// <summary>Deterministic geometry for all responsive HUD surfaces.</summary>
    public readonly struct DuskHudLayoutPlan
    {
        public DuskHudRect Vitals { get; }
        public DuskHudRect Status { get; }
        public DuskHudRect Compass { get; }
        public DuskHudRect Weapon { get; }
        public DuskHudRect Clock { get; }
        public DuskHudRect Weather { get; }
        public DuskHudRect Hint { get; }
        public Vector2 VitalsSize { get; }
        public Vector2 StatusSize { get; }
        public Vector2 CompassSize { get; }
        public Vector2 WeaponSize { get; }
        public float PanelScale { get; }
        public float BottomMargin { get; }
        public float TopMargin { get; }
        public bool IsCompact { get; }
        public bool IsUltrawide { get; }
        public bool HintsVisible { get; }

        public bool HasOverlap =>
            Vitals.Overlaps(Weapon) || Vitals.Overlaps(Hint) || Weapon.Overlaps(Hint) ||
            Status.Overlaps(Compass) || Status.Overlaps(Clock) || Status.Overlaps(Weather) ||
            Status.Overlaps(Hint) || Compass.Overlaps(Clock) || Compass.Overlaps(Weather) ||
            Compass.Overlaps(Hint) || Clock.Overlaps(Hint) || Weather.Overlaps(Hint) ||
            Clock.Overlaps(Weather);

        public DuskHudLayoutPlan(DuskHudRect vitals, DuskHudRect status, DuskHudRect compass,
            DuskHudRect weapon, DuskHudRect clock, DuskHudRect weather, DuskHudRect hint,
            Vector2 vitalsSize, Vector2 statusSize, Vector2 compassSize, Vector2 weaponSize,
            float panelScale, float bottomMargin, float topMargin, bool isCompact, bool isUltrawide,
            bool hintsVisible)
        {
            Vitals = vitals;
            Status = status;
            Compass = compass;
            Weapon = weapon;
            Clock = clock;
            Weather = weather;
            Hint = hint;
            VitalsSize = vitalsSize;
            StatusSize = statusSize;
            CompassSize = compassSize;
            WeaponSize = weaponSize;
            PanelScale = panelScale;
            BottomMargin = bottomMargin;
            TopMargin = topMargin;
            IsCompact = isCompact;
            IsUltrawide = isUltrawide;
            HintsVisible = hintsVisible;
        }
    }

    /// <summary>
    /// Calculates one deterministic layout for standard, compact, low-resolution,
    /// and ultrawide displays. The presenter applies the same plan to RectTransforms.
    /// </summary>
    public static class DuskHudLayout
    {
        public const float ReferenceWidth = 1280f;
        public const float ReferenceHeight = 768f;
        private const float StatusHeight = 58f;
        private const float CompassHeight = 42f;
        private const float FooterHeight = 24f;
        private const float WeatherHeight = 22f;
        private const float HintHeight = 20f;
        private const float HorizontalMargin = 14f;

        /// <summary>
        /// Returns the CanvasScaler factor for the configured 1280x768 reference
        /// resolution and 0.5 width/height match. Screen-pixel HUD bounds can then
        /// be converted into canvas units without assuming a particular device.
        /// </summary>
        public static float CalculateCanvasScale(float width, float height)
        {
            if (float.IsNaN(width) || float.IsInfinity(width) || width <= 0f ||
                float.IsNaN(height) || float.IsInfinity(height) || height <= 0f) return 1f;
            return Mathf.Sqrt((width * height) / (ReferenceWidth * ReferenceHeight));
        }

        public static DuskHudLayoutPlan Calculate(float width, float height)
        {
            if (float.IsNaN(width) || float.IsInfinity(width)) width = 1280f;
            if (float.IsNaN(height) || float.IsInfinity(height)) height = 768f;
            width = Mathf.Max(1f, width);
            height = Mathf.Max(1f, height);

            float aspect = width / height;
            bool compact = width < 900f || aspect < 1.45f;
            bool ultrawide = aspect > 2.15f;
            float canvasScale = CalculateCanvasScale(width, height);
            float compactScale = .88f * Mathf.Min(1f, Mathf.Min(width / 360f, height / 300f));
            float panelScale = compact
                ? compactScale
                : Mathf.Clamp(canvasScale, 1f, 1.35f);
            float bottomMargin = compact ? 14f : 24f;
            float topMargin = compact ? 12f : 24f;

            Vector2 vitalsSize = compact ? new Vector2(330f, 286f) :
                ultrawide ? new Vector2(360f, 300f) : new Vector2(350f, 300f);
            Vector2 statusSize = compact ? new Vector2(410f, StatusHeight) :
                ultrawide ? new Vector2(520f, StatusHeight) : new Vector2(470f, StatusHeight);
            Vector2 compassSize = compact ? new Vector2(360f, CompassHeight) :
                ultrawide ? new Vector2(520f, CompassHeight) : new Vector2(480f, CompassHeight);
            Vector2 weaponSize = compact ? new Vector2(210f, 98f) : new Vector2(230f, 98f);

            float vitalsLeft = bottomMargin;
            float vitalsBottom = bottomMargin;
            float vitalsRight = vitalsLeft + vitalsSize.x * panelScale;
            float vitalsTop = vitalsBottom + vitalsSize.y * panelScale;

            float weaponRight = width - bottomMargin;
            float weaponLeft = weaponRight - weaponSize.x * panelScale;
            float weaponBottom = bottomMargin;
            float weaponTop = weaponBottom + weaponSize.y * panelScale;

            float statusHalfHeight = statusSize.y * .5f * panelScale;
            float statusCenterY = height - topMargin - statusHalfHeight;
            float statusLeft = width * .5f - statusSize.x * .5f * panelScale;
            float statusRight = width * .5f + statusSize.x * .5f * panelScale;
            var status = new DuskHudRect(statusLeft, statusRight,
                statusCenterY - statusHalfHeight, statusCenterY + statusHalfHeight);

            float compassHalfHeight = compassSize.y * .5f * panelScale;
            float compassGap = compact ? 6f : 8f;
            float compassCenterY = status.Bottom - compassGap - compassHalfHeight;
            float compassLeft = width * .5f - compassSize.x * .5f * panelScale;
            float compassRight = width * .5f + compassSize.x * .5f * panelScale;
            var compass = new DuskHudRect(compassLeft, compassRight,
                compassCenterY - compassHalfHeight, compassCenterY + compassHalfHeight);

            float clockWidth = Mathf.Min(180f * panelScale, Mathf.Max(1f, width - bottomMargin * 2f));
            float weatherWidth = Mathf.Min(260f * panelScale, Mathf.Max(1f, width - bottomMargin * 2f));
            float clockTop = Mathf.Max(0f, compass.Bottom - compassGap);
            float clockBottom = clockTop - FooterHeight;
            float clockLeft = width - bottomMargin - clockWidth;
            var clock = new DuskHudRect(clockLeft, width - bottomMargin, clockBottom, clockTop);

            float weatherTop = clockBottom - 4f;
            float weatherBottom = weatherTop - WeatherHeight;
            float weatherLeft = width - bottomMargin - weatherWidth;
            var weather = new DuskHudRect(weatherLeft, width - bottomMargin, weatherBottom, weatherTop);

            float hintBottom = Mathf.Max(bottomMargin, vitalsTop + 8f, weaponTop + 8f);
            float hintTop = hintBottom + HintHeight;
            float hintWidth = Mathf.Min(420f * panelScale, Mathf.Max(1f, width - bottomMargin * 2f));
            float hintLeft = width * .5f - hintWidth * .5f;
            bool hintsVisible = hintTop <= compass.Bottom - 3f && hintBottom <= height;
            var hint = hintsVisible
                ? new DuskHudRect(hintLeft, hintLeft + hintWidth, hintBottom, hintTop)
                : new DuskHudRect(0f, 0f, 0f, 0f, false);

            return new DuskHudLayoutPlan(
                new DuskHudRect(vitalsLeft, vitalsRight, vitalsBottom, vitalsTop),
                status,
                compass,
                new DuskHudRect(weaponLeft, weaponRight, weaponBottom, weaponTop),
                clock,
                weather,
                hint,
                vitalsSize,
                statusSize,
                compassSize,
                weaponSize,
                panelScale,
                bottomMargin,
                topMargin,
                compact,
                ultrawide,
                hintsVisible);
        }
    }
}
