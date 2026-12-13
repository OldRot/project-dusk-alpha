using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    public sealed partial class DuskNextHud
    {
        private void Build()
        {
            root = new GameObject("Dusk Next HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(transform, false);
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            canvasGroup = root.AddComponent<CanvasGroup>();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 768f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            safeRoot = Region("Safe Area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            safeRoot.anchorMin = Vector2.zero;
            safeRoot.anchorMax = Vector2.one;
            safeRoot.offsetMin = Vector2.zero;
            safeRoot.offsetMax = Vector2.zero;
            BuildVitals();
            BuildStatus();
            BuildWeaponStatus();
            BuildCompassStrip();
            BuildFooter();
            ApplyResponsiveLayout(1280f, 768f);
        }

        private void BuildVitals()
        {
            VitalsPanel = Panel("Vitals", safeRoot, new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(360f, 300f), PanelColor);
            Block("Health Accent", VitalsPanel, new Vector2(0f, 0f), new Vector2(3f, 300f), new Color(.77f, .28f, .22f, .9f));
            Image healthIcon = Block("Health Icon", VitalsPanel, new Vector2(8f, -8f), new Vector2(10f, 10f), new Color(.82f, .30f, .24f, 1f));
            healthIcon.rectTransform.rotation = Quaternion.Euler(0f, 0f, 45f);
            Label(VitalsPanel, "Health Label", "SAĞLIK", new Vector2(34f, -12f), new Vector2(150f, 24f), 12f, Muted);
            healthValue = Label(VitalsPanel, "Health Value", "100", new Vector2(250f, -8f), new Vector2(84f, 30f), 23f, Ink, TextAlignmentOptions.Right);
            healthValue.fontStyle = FontStyles.Bold;
            Block("Health Track", VitalsPanel, new Vector2(18f, -40f), new Vector2(324f, 4f), new Color(.20f, .22f, .21f, .9f));
            healthFill = Block("Health Fill", VitalsPanel, new Vector2(18f, -40f), new Vector2(324f, 4f), new Color(.82f, .30f, .24f, 1f));
            Image staminaIcon = Block("Stamina Icon", VitalsPanel, new Vector2(8f, -50f), new Vector2(9f, 9f), new Color(.86f, .67f, .31f, 1f));
            staminaIcon.rectTransform.rotation = Quaternion.Euler(0f, 0f, 45f);
            Label(VitalsPanel, "Stamina Label", "ENERJİ", new Vector2(34f, -52f), new Vector2(150f, 22f), 11f, Muted);
            staminaValue = Label(VitalsPanel, "Stamina Value", "100", new Vector2(250f, -50f), new Vector2(84f, 22f), 13f, Ink, TextAlignmentOptions.Right);
            Block("Stamina Track", VitalsPanel, new Vector2(18f, -78f), new Vector2(324f, 3f), new Color(.20f, .22f, .21f, .9f));
            staminaFill = Block("Stamina Fill", VitalsPanel, new Vector2(18f, -78f), new Vector2(324f, 3f), new Color(.86f, .67f, .31f, 1f));

            NeedsPanel = Region("Needs", VitalsPanel, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -88f), new Vector2(324f, 198f));
            BuildNeedRow("Hunger", "AÇLIK", 0f, new Color(.76f, .58f, .25f), ref hungerValue, ref hungerFill);
            BuildNeedRow("Thirst", "SUSUZLUK", 32f, new Color(.28f, .58f, .78f), ref thirstValue, ref thirstFill);
            BuildNeedRow("Temperature", "VÜCUT SICAKLIĞI", 64f, new Color(.82f, .40f, .27f), ref temperatureValue, ref temperatureFill);
            BuildNeedRow("Radiation", "RADYASYON", 96f, new Color(.64f, .42f, .82f), ref radiationValue, ref radiationFill);
            BuildNeedRow("Fatigue", "BİTKİNLİK", 128f, new Color(.54f, .43f, .72f), ref fatigueValue, ref fatigueFill);
            BuildNeedRow("Morale", "MORAL", 160f, new Color(.36f, .68f, .46f), ref moraleValue, ref moraleFill);
        }

        private void BuildNeedRow(string key, string label, float y, Color color,
            ref TMP_Text value, ref Image fill)
        {
            Image icon = Block(key + " Icon", NeedsPanel, new Vector2(5f, -y - 1f), new Vector2(8f, 8f), color);
            icon.rectTransform.rotation = Quaternion.Euler(0f, 0f, 45f);
            Label(NeedsPanel, key + " Label", label, new Vector2(20f, -y), new Vector2(190f, 18f), 10f, Muted);
            value = Label(NeedsPanel, key + " Value", "0", new Vector2(238f, -y), new Vector2(86f, 18f), 11f, Ink, TextAlignmentOptions.Right);
            Block(key + " Track", NeedsPanel, new Vector2(0f, -y - 20f), new Vector2(324f, 3f), new Color(.20f, .22f, .21f, .9f));
            fill = Block(key + " Fill", NeedsPanel, new Vector2(0f, -y - 20f), new Vector2(324f, 3f), color);
        }
    }
}

