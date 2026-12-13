using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    public sealed partial class DuskNextHud
    {
        private void BuildCompassStrip()
        {
            CompassPanel = Panel("Compass Strip", safeRoot, new Vector2(.5f, 1f),
                new Vector2(0f, -82f), new Vector2(480f, 42f), PanelColor);
            compassLeftValue = Label(CompassPanel, "Compass Left", "B 225°",
                new Vector2(14f, -5f), new Vector2(132f, 20f), 10f, Muted, TextAlignmentOptions.Left);
            compassValue = Label(CompassPanel, "Compass Heading", "K 000°",
                new Vector2(178f, -3f), new Vector2(124f, 24f), 13f, Ink, TextAlignmentOptions.Center);
            compassValue.fontStyle = FontStyles.Bold;
            compassRightValue = Label(CompassPanel, "Compass Right", "D 045°",
                new Vector2(334f, -5f), new Vector2(132f, 20f), 10f, Muted, TextAlignmentOptions.Right);

            for (int i = 0; i < 9; i++)
            {
                float x = 26f + i * 53f;
                float width = i % 2 == 0 ? 2f : 1f;
                float height = i == 4 ? 12f : 7f;
                Block("Compass Tick " + i, CompassPanel, new Vector2(x, -30f),
                    new Vector2(width, height), new Color(.66f, .68f, .64f, .78f));
            }
            Block("Compass Center Marker", CompassPanel, new Vector2(238f, -34f),
                new Vector2(3f, 14f), Accent);

            BuildHitMarker();
        }

        private void BuildHitMarker()
        {
            hitMarkerRoot = new GameObject("Hit Marker", typeof(RectTransform));
            hitMarkerRoot.transform.SetParent(safeRoot, false);
            RectTransform root = hitMarkerRoot.GetComponent<RectTransform>();
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.sizeDelta = new Vector2(34f, 34f);
            root.anchoredPosition = Vector2.zero;

            CreateHitMarkerLine("Hit Marker Top", new Vector2(15f, 7f), new Vector2(4f, 10f));
            CreateHitMarkerLine("Hit Marker Bottom", new Vector2(15f, -17f), new Vector2(4f, 10f));
            CreateHitMarkerLine("Hit Marker Left", new Vector2(7f, 15f), new Vector2(10f, 4f));
            CreateHitMarkerLine("Hit Marker Right", new Vector2(-17f, 15f), new Vector2(10f, 4f));
            hitMarkerRoot.SetActive(false);
        }

        private void CreateHitMarkerLine(string name, Vector2 position, Vector2 size)
        {
            var line = new GameObject(name, typeof(RectTransform), typeof(Image));
            line.transform.SetParent(hitMarkerRoot.transform, false);
            RectTransform rect = line.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = line.GetComponent<Image>();
            image.color = new Color(1f, .82f, .38f, 1f);
            image.raycastTarget = false;
        }

        /// <summary>Applies deterministic compact, standard and ultrawide panel geometry.</summary>
        public void ApplyResponsiveLayout(float width, float height)
            => ApplyResponsiveLayout(width, height, width, height);

        private void ApplyResponsiveLayout(float layoutWidth, float layoutHeight,
            float canvasWidth, float canvasHeight)
        {
            if (float.IsNaN(layoutWidth) || float.IsInfinity(layoutWidth) || layoutWidth <= 0f ||
                float.IsNaN(layoutHeight) || float.IsInfinity(layoutHeight) || layoutHeight <= 0f) return;

            DuskHudLayoutPlan plan = DuskHudLayout.Calculate(layoutWidth, layoutHeight);
            float canvasScale = DuskHudLayout.CalculateCanvasScale(canvasWidth, canvasHeight);
            float contentScale = plan.PanelScale / Mathf.Max(.0001f, canvasScale);
            layoutHintsVisible = plan.HintsVisible;

            if (VitalsPanel != null)
            {
                VitalsPanel.sizeDelta = plan.VitalsSize;
                VitalsPanel.localScale = Vector3.one * contentScale;
                VitalsPanel.anchoredPosition = new Vector2(plan.BottomMargin / canvasScale,
                    plan.BottomMargin / canvasScale);
            }
            if (StatusPanel != null)
            {
                StatusPanel.sizeDelta = plan.StatusSize;
                StatusPanel.localScale = Vector3.one * contentScale;
                float statusCenter = (plan.Status.Top + plan.Status.Bottom) * .5f;
                StatusPanel.anchoredPosition = new Vector2(0f, (statusCenter - layoutHeight) / canvasScale);
            }
            if (CompassPanel != null)
            {
                CompassPanel.sizeDelta = plan.CompassSize;
                CompassPanel.localScale = Vector3.one * contentScale;
                float compassCenter = (plan.Compass.Top + plan.Compass.Bottom) * .5f;
                CompassPanel.anchoredPosition = new Vector2(0f, (compassCenter - layoutHeight) / canvasScale);
                LayoutCompassLabels(CompassPanel.sizeDelta.x);
            }
            if (WeaponPanel != null)
            {
                WeaponPanel.sizeDelta = plan.WeaponSize;
                WeaponPanel.localScale = Vector3.one * contentScale;
                WeaponPanel.anchoredPosition = new Vector2(-plan.BottomMargin / canvasScale,
                    plan.BottomMargin / canvasScale);
            }
            if (clockValue != null)
            {
                clockValue.rectTransform.sizeDelta = new Vector2(180f, 24f);
                clockValue.rectTransform.localScale = Vector3.one * contentScale;
                clockValue.rectTransform.anchoredPosition = new Vector2(-plan.BottomMargin / canvasScale,
                    (plan.Clock.Top - layoutHeight) / canvasScale);
            }
            if (weatherValue != null)
            {
                weatherValue.rectTransform.sizeDelta = new Vector2(260f, 22f);
                weatherValue.rectTransform.localScale = Vector3.one * contentScale;
                weatherValue.rectTransform.anchoredPosition = new Vector2(-plan.BottomMargin / canvasScale,
                    (plan.Weather.Top - layoutHeight) / canvasScale);
            }
            if (hintValue != null)
            {
                hintValue.rectTransform.sizeDelta = new Vector2(420f, 20f);
                hintValue.rectTransform.localScale = Vector3.one * contentScale;
                hintValue.rectTransform.anchoredPosition = new Vector2(0f, plan.Hint.Bottom / canvasScale);
            }
            if (flashlightValue != null)
            {
                flashlightValue.rectTransform.sizeDelta = new Vector2(180f, 24f);
                flashlightValue.rectTransform.localScale = Vector3.one * contentScale;
                flashlightValue.rectTransform.anchoredPosition = new Vector2(-plan.BottomMargin / canvasScale,
                    (plan.Weapon.Top + 8f) / canvasScale);
            }
        }

        private void LayoutCompassLabels(float width)
        {
            if (compassLeftValue != null)
            {
                RectTransform rect = compassLeftValue.rectTransform;
                rect.anchoredPosition = new Vector2(14f, -5f);
                rect.sizeDelta = new Vector2(Mathf.Max(90f, width * .27f), 20f);
            }
            if (compassValue != null)
            {
                RectTransform rect = compassValue.rectTransform;
                rect.anchoredPosition = new Vector2(width * .5f - 62f, -3f);
                rect.sizeDelta = new Vector2(124f, 24f);
            }
            if (compassRightValue != null)
            {
                RectTransform rect = compassRightValue.rectTransform;
                rect.anchoredPosition = new Vector2(width - 146f, -5f);
                rect.sizeDelta = new Vector2(132f, 20f);
            }
        }
    }
}
