using System;
using System.Collections.Generic;
using DuskCore.Types;
using DuskCore.Runtime;
using DuskFeatures.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    /// <summary>Inventory panel for DuskNext. Toggle with Tab or I. Empty slots for future pickups.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskNextInventoryPanel : MonoBehaviour
    {
        private static readonly Color Panel = new Color(.09f, .10f, .11f, .97f);
        private static readonly Color Panel2 = new Color(.13f, .14f, .15f, 1f);
        private static readonly Color Slot = new Color(1f, 1f, 1f, .035f);
        private static readonly Color SlotBorder = new Color(1f, 1f, 1f, .08f);
        private static readonly Color TextColor = new Color(.93f, .92f, .88f, 1f);
        private static readonly Color Muted = new Color(.70f, .70f, .67f, 1f);
        private static readonly Color Dim = new Color(.50f, .51f, .49f, 1f);
        private static readonly Color Accent = new Color(.90f, .60f, .25f, 1f);

        private DuskNextTitleScreen titleScreen;
        private DuskSurvivalGameplay gameplay;
        private GameObject root;
        private TMP_Text selectedLabel;
        private TMP_Text infoText;
        private TMP_Text footerText;
        private readonly TMP_Text[] slotLabels = new TMP_Text[30];
        private readonly ResourceKind[] slotKinds = new ResourceKind[30];
        private readonly int[] slotAmounts = new int[30];
        private bool built;
        private bool open;
        private int selectedSlot = -1;

        public bool IsOpen => open;

        private void Awake() => EnsureBuilt();

        public void EnsureBuilt()
        {
            if (built) return;
            Build();
            built = true;
        }

        private void Update()
        {
            EnsureBuilt();
            if (titleScreen == null) titleScreen = FindAnyObjectByType<DuskNextTitleScreen>();
            DuskSurvivalGameplay currentGameplay = FindAnyObjectByType<DuskSurvivalGameplay>();
            if (currentGameplay != gameplay)
            {
                UnsubscribeInventory();
                gameplay = currentGameplay;
                SubscribeInventory();
                if (open) RefreshInventory();
            }

            bool menuVisible = titleScreen != null && titleScreen.IsVisible;
            bool adminOpen = (bool)(System.Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false);
            if (menuVisible || adminOpen)
            {
                if (open) SetOpen(false);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I))
                SetOpen(!open);

            if (open && Input.GetKeyDown(KeyCode.Escape))
                SetOpen(false);
        }

        public void SetOpen(bool value)
        {
            open = value;
            DuskOverlayState.SetInventoryOpen(open);
            if (root != null) root.SetActive(open);
            if (open)
            {
                // Map and inventory are mutually exclusive. Closing the map
                // while the inventory is already marked open prevents a brief
                // cursor-lock flicker between the two screens.
                DuskNextMapPanel map = FindAnyObjectByType<DuskNextMapPanel>();
                if (map != null && map.IsOpen) map.SetOpen(false);
                RefreshInventory();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                bool otherOpen = IsOtherOverlayOpen();
                if (!otherOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        private void Build()
        {
            var canvasGo = new GameObject("Dusk Next Inventory", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32000;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;

            root = new GameObject("Root", typeof(RectTransform));
            root.transform.SetParent(canvasGo.transform, false);
            Stretch(root.GetComponent<RectTransform>());

            Image shade = MakeImage("Shade", root.transform, new Color(0f, 0f, 0f, .45f));
            Stretch(shade.rectTransform);

            Image panel = MakeImage("Panel", root.transform, Panel);
            Set(panel.rectTransform, new Vector2(.26f, .16f), new Vector2(.74f, .84f), Vector2.zero, Vector2.zero);
            panel.raycastTarget = false;

            Image top = MakeImage("Top Accent", root.transform, Accent);
            Set(top.rectTransform, new Vector2(.26f, .836f), new Vector2(.74f, .84f), Vector2.zero, Vector2.zero);
            top.raycastTarget = false;

            Image header = MakeImage("Header", root.transform, Panel2);
            Set(header.rectTransform, new Vector2(.26f, .75f), new Vector2(.74f, .836f), Vector2.zero, Vector2.zero);
            header.raycastTarget = false;

            TMP_Text title = MakeText("Title", root.transform, "ENVANTER", 34f, TextColor);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 5f;
            Set(title.rectTransform, new Vector2(.29f, .76f), new Vector2(.50f, .82f), Vector2.zero, Vector2.zero);

            TMP_Text hint = MakeText("Hint", root.transform, "Tab / I  Kapat    |    Esc  Kapat", 13f, Dim);
            hint.alignment = TextAlignmentOptions.Right;
            Set(hint.rectTransform, new Vector2(.50f, .77f), new Vector2(.71f, .81f), Vector2.zero, Vector2.zero);

            infoText = MakeText("Info", root.transform, "Çanta bağlantısı bekleniyor…", 14f, Muted);
            Set(infoText.rectTransform, new Vector2(.29f, .705f), new Vector2(.71f, .74f), Vector2.zero, Vector2.zero);

            // 6x5 empty slots
            int cols = 6;
            int rows = 5;
            float startX = .305f;
            float startY = .655f;
            float slotW = .058f;
            float slotH = .082f;
            float gapX = .012f;
            float gapY = .012f;

            selectedLabel = MakeText("Selected", root.transform, "Secili slot: yok", 13f, Muted);
            Set(selectedLabel.rectTransform, new Vector2(.29f, .18f), new Vector2(.60f, .21f), Vector2.zero, Vector2.zero);

            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    int index = row * cols + col;
                    float x = startX + col * (slotW + gapX);
                    float yTop = startY - row * (slotH + gapY);
                    float yBottom = yTop - slotH;

                    GameObject slotGo = new GameObject($"Slot_{row}_{col}", typeof(RectTransform), typeof(Image), typeof(Button));
                    slotGo.transform.SetParent(root.transform, false);
                    Image bg = slotGo.GetComponent<Image>();
                    bg.color = Slot;
                    Button btn = slotGo.GetComponent<Button>();
                    var colors = btn.colors;
                    colors.normalColor = Color.white;
                    colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
                    colors.selectedColor = new Color(1.6f, 1.6f, 1.6f, 1f);
                    colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                    btn.colors = colors;
                    btn.targetGraphic = bg;
                    int captured = index;
                    btn.onClick.AddListener(() => OnSlotClicked(captured));
                    Set(bg.rectTransform, new Vector2(x, yBottom), new Vector2(x + slotW, yTop), Vector2.zero, Vector2.zero);

                    Image border = MakeImage($"SlotBorder_{row}_{col}", slotGo.transform, SlotBorder);
                    Stretch(border.rectTransform);
                    border.raycastTarget = false;
                    border.color = new Color(1f,1f,1f,.06f);

                    TMP_Text num = MakeText($"SlotNum_{row}_{col}", slotGo.transform, (index + 1).ToString("00"), 11f, new Color(1f,1f,1f,.18f));
                    num.alignment = TextAlignmentOptions.TopLeft;
                    Set(num.rectTransform, new Vector2(.08f, .55f), new Vector2(.5f, .95f), Vector2.zero, Vector2.zero);

                    TMP_Text label = MakeText($"SlotLabel_{row}_{col}", slotGo.transform, string.Empty, 12f, TextColor);
                    label.alignment = TextAlignmentOptions.Center;
                    Set(label.rectTransform, new Vector2(.08f, .12f), new Vector2(.92f, .62f), Vector2.zero, Vector2.zero);
                    slotLabels[index] = label;
                }
            }

            footerText = MakeText("Footer", root.transform, "0 / 30 dolu  |  Sol tik: seç", 12f, Dim);
            footerText.alignment = TextAlignmentOptions.Left;
            Set(footerText.rectTransform, new Vector2(.29f, .155f), new Vector2(.60f, .185f), Vector2.zero, Vector2.zero);

            root.SetActive(false);
            open = false;
        }

        private static TMP_Text MakeText(string name, Transform parent, string value, float size, Color color)
        {
            GameObject item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            TMP_Text text = item.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Left;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
            return text;
        }

        private static Image MakeImage(string name, Transform parent, Color color)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image));
            item.transform.SetParent(parent, false);
            Image image = item.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void Set(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private void OnSlotClicked(int index)
        {
            selectedSlot = index;
            if (selectedLabel == null) return;
            if (index < 0 || index >= slotLabels.Length || slotLabels[index] == null || string.IsNullOrEmpty(slotLabels[index].text))
            {
                selectedLabel.text = $"Seçili slot: {index + 1:00} (boş)";
                return;
            }
            selectedLabel.text = $"Seçili: {ResourceName(slotKinds[index])} x{slotAmounts[index]}";
        }

        private void SubscribeInventory()
        {
            if (gameplay == null) return;
            gameplay.InventoryChanged -= HandleInventoryChanged;
            gameplay.InventoryChanged += HandleInventoryChanged;
        }

        private void UnsubscribeInventory()
        {
            if (gameplay != null) gameplay.InventoryChanged -= HandleInventoryChanged;
        }

        private void HandleInventoryChanged()
        {
            if (open) RefreshInventory();
        }

        private void OnDisable() => UnsubscribeInventory();

        private void OnDestroy()
        {
            UnsubscribeInventory();
            if (open) DuskOverlayState.SetInventoryOpen(false);
        }

        private void RefreshInventory()
        {
            var entries = new List<DuskInventoryEntry>();
            if (gameplay != null)
            {
                IReadOnlyDictionary<ResourceKind, int> inventory = gameplay.Inventory;
                foreach (ResourceKind kind in Enum.GetValues(typeof(ResourceKind)))
                    if (inventory.TryGetValue(kind, out int amount) && amount > 0)
                        entries.Add(new DuskInventoryEntry { Kind = kind, Amount = amount });
            }

            int occupied = Math.Min(entries.Count, slotLabels.Length);
            for (int i = 0; i < slotLabels.Length; i++)
            {
                if (slotLabels[i] == null) continue;
                if (i < occupied)
                {
                    slotKinds[i] = entries[i].Kind;
                    slotAmounts[i] = entries[i].Amount;
                    slotLabels[i].text = ResourceName(entries[i].Kind) + " x" + entries[i].Amount;
                }
                else
                {
                    slotKinds[i] = default;
                    slotAmounts[i] = 0;
                    slotLabels[i].text = string.Empty;
                }
            }

            if (infoText != null)
                infoText.text = occupied > 0
                    ? $"{occupied} kaynak türü • {30 - occupied} boş slot • Değerler sunucudan gelir"
                    : "Çantanda kaynak yok • Değerler sunucudan gelir";
            if (footerText != null) footerText.text = $"{occupied} / 30 dolu  |  Sol tik: seç";
            if (selectedSlot >= 0) OnSlotClicked(selectedSlot);
        }

        private static string ResourceName(ResourceKind kind)
        {
            switch (kind)
            {
                case ResourceKind.Water: return "Su";
                case ResourceKind.Food: return "Yiyecek";
                case ResourceKind.Wood: return "Odun";
                case ResourceKind.Stone: return "Taş";
                case ResourceKind.Scrap: return "Hurda";
                case ResourceKind.Fuel: return "Yakıt";
                case ResourceKind.Medicine: return "İlaç";
                case ResourceKind.Parts: return "Parça";
                case ResourceKind.Ammunition: return "Mühimmat";
                case ResourceKind.Fiber: return "Lif";
                case ResourceKind.Herb: return "Ot";
                default: return kind.ToString();
            }
        }

        private bool IsOtherOverlayOpen()
        {
            var admin = System.Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation");
            if (admin != null && (admin.GetProperty("IsOpen")?.GetValue(null) as bool? ?? false)) return true;
            var inv = FindAnyObjectByType<DuskNextInventoryPanel>();
            if (inv != null && inv != this && inv.IsOpen) return true;
            var map = FindAnyObjectByType<DuskNextMapPanel>();
            if (map != null && map != this && map.IsOpen) return true;
            return false;
        }
    }
}
