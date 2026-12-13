using TMPro;
using UnityEngine;

namespace DuskPresentation.Menus
{
    public sealed partial class DuskNextHud
    {
        private void BuildStatus()
        {
            StatusPanel = Panel("Status", safeRoot, new Vector2(.5f, 1f), new Vector2(0f, -24f), new Vector2(460f, 58f), PanelColor);
            statusSymbol = Label(StatusPanel, "Status Symbol", "●", new Vector2(14f, -8f), new Vector2(20f, 22f), 14f, Accent, TextAlignmentOptions.Center);
            statusValue = Label(StatusPanel, "Status Value", "DURUM NORMAL", new Vector2(38f, -8f), new Vector2(250f, 22f), 13f, Ink);
            threatValue = Label(StatusPanel, "Threat Value", "— TEHDİT YOK", new Vector2(290f, -8f), new Vector2(152f, 22f), 11f, Muted, TextAlignmentOptions.Right);
            Label(StatusPanel, "Status Hint", "İHTİYAÇLAR VE ÇEVRE TAKİP EDİLİYOR", new Vector2(18f, -34f), new Vector2(424f, 16f), 9f, Muted);
        }

        private void BuildWeaponStatus()
        {
            WeaponPanel = Panel("Weapon Status", safeRoot, new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(230f, 98f), PanelColor);
            Label(WeaponPanel, "Weapon Name", "SCART", new Vector2(16f, -10f), new Vector2(90f, 20f), 11f, Muted);
            ammunitionValue = Label(WeaponPanel, "Ammunition", "30 / 120", new Vector2(90f, -28f), new Vector2(122f, 36f), 27f, Ink, TextAlignmentOptions.Right);
            ammunitionValue.fontStyle = FontStyles.Bold;
            reloadValue = Label(WeaponPanel, "Reload Status", string.Empty, new Vector2(16f, -52f), new Vector2(196f, 18f), 11f, Accent, TextAlignmentOptions.Right);
            weaponModeValue = Label(WeaponPanel, "Weapon Mode", "SERBEST", new Vector2(16f, -72f), new Vector2(196f, 16f), 9f, Muted, TextAlignmentOptions.Right);
        }

        private void BuildFooter()
        {
            flashlightValue = Label(safeRoot, "Flashlight", "FENER KAPALI", Vector2.zero, new Vector2(180f, 24f), 11f, Muted, TextAlignmentOptions.Right);
            RectTransform flashlightRect = flashlightValue.rectTransform;
            flashlightRect.anchorMin = flashlightRect.anchorMax = flashlightRect.pivot = new Vector2(1f, 0f);
            flashlightRect.anchoredPosition = new Vector2(-24f, 116f);

            clockValue = Label(safeRoot, "Clock", "", Vector2.zero, new Vector2(180f, 24f), 13f, Ink, TextAlignmentOptions.Right);
            RectTransform clockRect = clockValue.rectTransform;
            clockRect.anchorMin = clockRect.anchorMax = clockRect.pivot = new Vector2(1f, 1f);
            clockRect.anchoredPosition = new Vector2(-24f, -24f);

            weatherValue = Label(safeRoot, "Weather", "", Vector2.zero, new Vector2(260f, 22f), 11f, Muted, TextAlignmentOptions.Right);
            RectTransform weatherRect = weatherValue.rectTransform;
            weatherRect.anchorMin = weatherRect.anchorMax = weatherRect.pivot = new Vector2(1f, 1f);
            weatherRect.anchoredPosition = new Vector2(-24f, -48f);

            hintValue = Label(safeRoot, "Hints", string.Empty, Vector2.zero, new Vector2(420f, 20f), 11f, Muted, TextAlignmentOptions.Center);
            RectTransform hintRect = hintValue.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 24f);
        }
    }
}

