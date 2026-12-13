using DuskInfrastructure.Runtime;
using DuskCore.Runtime;
using DuskFeatures.Player;
using DuskFeatures.Combat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    /// <summary>Responsive survival-shooter HUD with redundant, authoritative state presentation.</summary>
    [DisallowMultipleComponent]
    public sealed partial class DuskNextHud : MonoBehaviour
    {
        public DuskInfrastructure.Runtime.DuskNextRuntime runtime;

        private static readonly Color Ink = new Color(.91f, .91f, .87f, 1f);
        private static readonly Color Muted = new Color(.60f, .63f, .61f, 1f);
        private static readonly Color Accent = new Color(.91f, .57f, .29f, 1f);
        private static readonly Color PanelColor = new Color(.018f, .025f, .027f, .72f);

        private DuskFeatures.Player.DuskNextCameraController view;
        private DuskNextTitleScreen titleScreen;
        private DuskFirstPersonWeapon weapon;
        private GameObject root;
        private RectTransform safeRoot;
        private TMP_Text healthValue;
        private TMP_Text staminaValue;
        private TMP_Text hungerValue;
        private TMP_Text thirstValue;
        private TMP_Text temperatureValue;
        private TMP_Text radiationValue;
        private TMP_Text fatigueValue;
        private TMP_Text moraleValue;
        private TMP_Text statusValue;
        private TMP_Text statusSymbol;
        private TMP_Text threatValue;
        private TMP_Text ammunitionValue;
        private TMP_Text reloadValue;
        private TMP_Text weaponModeValue;
        private TMP_Text flashlightValue;
        private TMP_Text fpsValue;
        private TMP_Text coordValue;
        private Image crosshair;
        private TMP_Text compassValue;
        private TMP_Text compassLeftValue;
        private TMP_Text compassRightValue;
        private GameObject hitMarkerRoot;
        private TMP_Text clockValue;
        private TMP_Text hintValue;
        private TMP_Text weatherValue;
        private Image healthFill;
        private Image staminaFill;
        private Image hungerFill;
        private Image thirstFill;
        private Image temperatureFill;
        private Image radiationFill;
        private Image fatigueFill;
        private Image moraleFill;
        private CanvasGroup canvasGroup;
        private bool built;
        private float nextRefresh;
        private float fpsTimer;
        private int fpsFrames;
        private int fps;
        private Vector2 lastScreenSize;
        private int refreshCount;
        private float nextThreatRefresh;
        private int engagedThreats;
        private int searchingThreats;
        private bool layoutHintsVisible = true;

        public GameObject Root => root;
        public RectTransform VitalsPanel { get; private set; }
        public RectTransform NeedsPanel { get; private set; }
        public RectTransform StatusPanel { get; private set; }
        public RectTransform WeaponPanel { get; private set; }
        public RectTransform CompassPanel { get; private set; }
        public GameObject HitMarkerRoot => hitMarkerRoot;
        public TMP_Text WeaponModeValue => weaponModeValue;
        public int RefreshCount => refreshCount;

        private void Awake() => EnsureBuilt();

        public void EnsureBuilt()
        {
            if (built) return;
            Build();
            built = true;
        }

        private void LateUpdate()
        {
            EnsureBuilt();
            if (runtime == null) runtime = FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            if (view == null) view = FindAnyObjectByType<DuskFeatures.Player.DuskNextCameraController>();
            if (weapon == null) weapon = FindAnyObjectByType<DuskFirstPersonWeapon>();
            if (titleScreen == null) titleScreen = FindAnyObjectByType<DuskNextTitleScreen>();
            bool adminOpen = (bool)(System.Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false);
            bool visible = runtime != null && runtime.HasLocalPlayer && !adminOpen &&
                !DuskOverlayState.AnyGameplayOverlayOpen && (titleScreen == null || !titleScreen.IsVisible);
            if (root.activeSelf != visible) root.SetActive(visible);
            if (!visible) return;

            UpdateSafeArea();
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            RefreshAll();
        }
    }
}



