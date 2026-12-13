using Debug = UnityEngine.Debug;
using DuskPresentation.Menus;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuskEditor.Debug
{
    public sealed class DuskNextHudTests
    {
        [Test]
        public void Hud_BuildsScaledSafeAreaLayoutAnchoredToScreenEdges()
        {
            var host = new GameObject("HUD layout test");
            try
            {
                var hud = host.AddComponent<DuskNextHud>();
                hud.EnsureBuilt();
                Assert.That(hud.Root, Is.Not.Null);
                CanvasScaler scaler = hud.Root.GetComponent<CanvasScaler>();
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1280f, 768f)));
                Assert.That(hud.VitalsPanel.anchorMin, Is.EqualTo(new Vector2(0f, 0f)));
                Assert.That(hud.WeaponPanel.anchorMin, Is.EqualTo(new Vector2(1f, 0f)));
                Assert.That(hud.Root.transform.Find("Safe Area"), Is.Not.Null);
                TMP_Text[] labels = hud.Root.GetComponentsInChildren<TMP_Text>(true);
                Assert.That(labels, Is.Not.Empty);
                for (int i = 0; i < labels.Length; i++)
                    Assert.That(labels[i].font, Is.Not.Null, labels[i].name + " needs a readable Turkish font.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Hud_ResponsiveLayoutPlanAvoidsOverlapAcrossSupportedResolutions()
        {
            Vector2[] resolutions =
            {
                new Vector2(320f, 180f),
                new Vector2(640f, 360f),
                new Vector2(800f, 600f),
                new Vector2(1280f, 768f),
                new Vector2(1920f, 1080f),
                new Vector2(3440f, 1440f)
            };

            for (int i = 0; i < resolutions.Length; i++)
            {
                DuskHudLayoutPlan plan = DuskHudLayout.Calculate(resolutions[i].x, resolutions[i].y);
                Assert.That(plan.HasOverlap, Is.False,
                    "HUD overlap at " + resolutions[i].x + "x" + resolutions[i].y);
                Assert.That(plan.Vitals.Left, Is.GreaterThanOrEqualTo(0f));
                Assert.That(plan.Vitals.Right, Is.LessThanOrEqualTo(resolutions[i].x));
                Assert.That(plan.Status.Top, Is.LessThanOrEqualTo(resolutions[i].y));
                Assert.That(plan.Status.Bottom, Is.GreaterThanOrEqualTo(0f));
                Assert.That(plan.Weapon.Right, Is.LessThanOrEqualTo(resolutions[i].x));
                Assert.That(plan.Weapon.Bottom, Is.GreaterThanOrEqualTo(0f));
            }
        }

        [Test]
        public void Hud_ResponsiveLayoutConvertsScreenBoundsToCanvasCoordinates()
        {
            var host = new GameObject("HUD canvas coordinate test");
            try
            {
                var hud = host.AddComponent<DuskNextHud>();
                hud.EnsureBuilt();
                hud.ApplyResponsiveLayout(1920f, 1080f);

                DuskHudLayoutPlan plan = DuskHudLayout.Calculate(1920f, 1080f);
                float canvasScale = DuskHudLayout.CalculateCanvasScale(1920f, 1080f);
                Assert.That(canvasScale, Is.GreaterThan(1f));
                Assert.That(hud.StatusPanel.anchoredPosition.y, Is.LessThan(0f));
                Assert.That(hud.CompassPanel.anchoredPosition.y, Is.LessThan(0f));
                Assert.That(hud.StatusPanel.localScale.x,
                    Is.EqualTo(plan.PanelScale / canvasScale).Within(.0001f));
                Assert.That(hud.VitalsPanel.anchoredPosition.x,
                    Is.EqualTo(plan.BottomMargin / canvasScale).Within(.0001f));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Hud_GraphicsDoNotStealFocusAndTextHasReadableContrast()
        {
            var host = new GameObject("HUD accessibility test");
            try
            {
                var hud = host.AddComponent<DuskNextHud>();
                hud.EnsureBuilt();
                Graphic[] graphics = hud.Root.GetComponentsInChildren<Graphic>(true);
                Assert.That(graphics, Is.Not.Empty);
                for (int i = 0; i < graphics.Length; i++)
                    Assert.That(graphics[i].raycastTarget, Is.False,
                        graphics[i].name + " must not intercept gameplay focus.");

                CanvasGroup group = hud.Root.GetComponentInChildren<CanvasGroup>(true);
                Assert.That(group, Is.Not.Null);
                Assert.That(group.blocksRaycasts, Is.False);
                Assert.That(group.interactable, Is.False);

                TMP_Text[] labels = hud.Root.GetComponentsInChildren<TMP_Text>(true);
                var panelBackground = new Color(.018f, .025f, .027f, .72f);
                for (int i = 0; i < labels.Length; i++)
                {
                    float ratio = DuskHudState.ContrastRatio(labels[i].color, panelBackground);
                    Assert.That(ratio, Is.GreaterThanOrEqualTo(4.5f),
                        labels[i].name + " needs WCAG AA text contrast.");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Hud_ContainsNoGuidanceOrControlsPrompts()
        {
            var host = new GameObject("HUD guidance test");
            try
            {
                var hud = host.AddComponent<DuskNextHud>();
                hud.EnsureBuilt();
                Assert.That(hud.Root.transform.Find("Safe Area/Controls"), Is.Null);
                Assert.That(hud.Root.transform.Find("Safe Area/Context"), Is.Null);
                Assert.That(hud.Root.transform.Find("Safe Area/Compass"), Is.Null);
                Assert.That(hud.Root.transform.Find("Safe Area/Inventory"), Is.Null);
                TMP_Text[] labels = hud.Root.GetComponentsInChildren<TMP_Text>(true);
                string[] prohibited = { "TAB", "WASD", "KONTROLLER", "ETKİLEŞİM", "ODUN +", "1. ŞAHIS", "L   •" };
                foreach (TMP_Text label in labels)
                foreach (string text in prohibited)
                    Assert.That(label.text, Does.Not.Contain(text));
                Assert.That(hud.WeaponPanel.Find("Ammunition"), Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}


