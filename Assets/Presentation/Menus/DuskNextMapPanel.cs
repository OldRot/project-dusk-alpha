using System;
using System.Collections.Generic;
using DuskCore.Types;
using DuskFeatures.Player;
using DuskFeatures.World;
using DuskFeatures.Campfire;
using DuskInfrastructure.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DuskPresentation.Menus
{
    /// <summary>Detailed world/local map panel. Toggle with M.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskNextMapPanel : MonoBehaviour
    {
        private static readonly Color Panel = new Color(.07f, .075f, .08f, .975f);
        private static readonly Color Panel2 = new Color(.12f, .13f, .135f, 1f);
        private static readonly Color TextColor = new Color(.93f, .92f, .88f, 1f);
        private static readonly Color Muted = new Color(.70f, .70f, .67f, 1f);
        private static readonly Color Dim = new Color(.52f, .53f, .51f, 1f);
        private static readonly Color Accent = new Color(.92f, .92f, .90f, 1f);

        private DuskNextRuntime runtime;
        private DuskSurvivalGameplay gameplay;
        private DuskNextTitleScreen titleScreen;
        private GameObject root;
        private RawImage mapImage;
        private RectTransform playerMarker;
        private RectTransform playerDir;
        private TMP_Text coordText;
        private TMP_Text biomeText;
        private TMP_Text modeText;
        private TMP_Text titleText;
        private readonly List<RectTransform> campfireMarkers = new List<RectTransform>();
        private Texture2D worldTexture;
        private Texture2D localTexture;
        private bool built;
        private bool open;
        private float nextRefresh;
        private int mode; // 0 = world, 1 = local
        private Vector2 localCenter;
        private int lastZoom = -1;
        private uint lastSeed;

        private const int TexSize = 512;
        private const float WorldHalfExtent = 1800f;
        private static float LocalHalfExtent => Mathf.Max(220f, DuskPresentation.Menus.DuskNextMainMenuPreferences.MapZoomValue(DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadMapZoom()) * 0.45f);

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
            if (runtime == null) runtime = DuskNextRuntime.Instance ?? FindAnyObjectByType<DuskNextRuntime>();
            if (gameplay == null) gameplay = FindAnyObjectByType<DuskSurvivalGameplay>();
            if (titleScreen == null) titleScreen = FindAnyObjectByType<DuskNextTitleScreen>();

            bool menuVisible = titleScreen != null && titleScreen.IsVisible;
            bool adminOpen = (bool)(Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false);
            if (menuVisible || adminOpen)
            {
                if (open) SetOpen(false);
                return;
            }

            if (Input.GetKeyDown(KeyCode.M)) SetOpen(!open);
            if (open && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab))) SetOpen(false);
            if (open && Input.GetKeyDown(KeyCode.N)) SetMode(1 - mode);
            if (!open) return;
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .12f;
            Refresh();
        }

        public void SetOpen(bool value)
        {
            open = value;
            if (root != null) root.SetActive(open);
            if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                EnsureTextures(force: false);
                Refresh();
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

        private void SetMode(int newMode)
        {
            mode = Mathf.Clamp(newMode, 0, 1);
            if (mode == 1)
            {
                // recenter local map on player when switching
                if (runtime != null && runtime.LocalPlayerTransform != null)
                    localCenter = new Vector2(runtime.LocalPlayerTransform.position.x, runtime.LocalPlayerTransform.position.z);
                if (localTexture != null) { Destroy(localTexture); localTexture = null; }
            }
            EnsureTextures(force: false);
            Refresh();
        }

        private void Refresh()
        {
            if (runtime == null) return;
            Transform player = runtime.LocalPlayerTransform;
            if (player == null) return;
            Vector3 pos = player.position;
            float half = mode == 0 ? WorldHalfExtent : LocalHalfExtent;
            Vector2 center = mode == 0 ? Vector2.zero : localCenter;
            SetMarker(playerMarker, pos.x, pos.z, center, half);
            if (playerDir != null)
            {
                playerDir.anchorMin = playerDir.anchorMax = playerMarker.anchorMin;
                playerDir.anchoredPosition = Vector2.zero;
                playerDir.localEulerAngles = new Vector3(0f, 0f, -player.eulerAngles.y);
            }
            if (coordText != null) coordText.text = $"X {pos.x:0}    Z {pos.z:0}";
            if (biomeText != null)
            {
                var gen = new DuskWorldGenerator(runtime.WorldSeed);
                biomeText.text = BiomeName(gen.Biome(pos.x, pos.z)).ToUpperInvariant();
            }
            if (modeText != null) modeText.text = mode == 0 ? "DUNYA HARITASI" : "BOLGE HARITASI";
            if (titleText != null) titleText.text = mode == 0 ? "HARITA / DUNYA" : "HARITA / BOLGE";

            bool showMarkers = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadShowMapMarkers();
            IReadOnlyList<DuskCampfire> fires = (showMarkers && gameplay != null) ? gameplay.Campfires : null;
            int count = fires != null ? fires.Count : 0;
            while (campfireMarkers.Count < count)
            {
                var m = MakeMarker("CampfireMarker", mapImage.rectTransform, new Color(1f, .45f, .15f, 1f), 10f);
                campfireMarkers.Add(m);
            }
            for (int i = 0; i < campfireMarkers.Count; i++)
            {
                bool active = i < count && fires[i] != null;
                if (active)
                {
                    Vector3 fp = fires[i].transform.position;
                    bool inside = Mathf.Abs(fp.x - center.x) <= half && Mathf.Abs(fp.z - center.y) <= half;
                    campfireMarkers[i].gameObject.SetActive(inside);
                    if (inside) SetMarker(campfireMarkers[i], fp.x, fp.z, center, half);
                }
                else campfireMarkers[i].gameObject.SetActive(false);
            }

            if (mode == 1)
            {
                // recenter local map if player moved far from center
                Vector2 p2 = new Vector2(pos.x, pos.z);
                if (Vector2.Distance(p2, localCenter) > LocalHalfExtent * 0.45f)
                {
                    localCenter = p2;
                    if (localTexture != null) { Destroy(localTexture); localTexture = null; }
                    EnsureTextures(force: false);
                }
            }
        }

        private void SetMarker(RectTransform marker, float worldX, float worldZ, Vector2 center, float halfExtent)
        {
            if (marker == null || mapImage == null) return;
            float u = Mathf.InverseLerp(center.x - halfExtent, center.x + halfExtent, worldX);
            float v = Mathf.InverseLerp(center.y - halfExtent, center.y + halfExtent, worldZ);
            marker.anchorMin = marker.anchorMax = new Vector2(Mathf.Clamp01(u), Mathf.Clamp01(v));
            marker.anchoredPosition = Vector2.zero;
        }

        private void EnsureTextures(bool force)
        {
            if (runtime == null) return;
            if (force || lastSeed != runtime.WorldSeed)
            {
                if (worldTexture != null) Destroy(worldTexture);
                if (localTexture != null) Destroy(localTexture);
                worldTexture = null; localTexture = null;
                lastSeed = runtime.WorldSeed;
            }
            int zoom = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadMapZoom();
            if (zoom != lastZoom && localTexture != null) { Destroy(localTexture); localTexture = null; }
            lastZoom = zoom;

            if (mode == 0)
            {
                if (worldTexture == null) worldTexture = BuildMapTexture(runtime.WorldSeed, Vector2.zero, WorldHalfExtent, TexSize, true);
                mapImage.texture = worldTexture;
            }
            else
            {
                if (localTexture == null) localTexture = BuildMapTexture(runtime.WorldSeed, localCenter, LocalHalfExtent, TexSize, false);
                mapImage.texture = localTexture;
            }
        }

        private static Texture2D BuildMapTexture(uint seed, Vector2 center, float halfExtent, int size, bool worldMode)
        {
            var gen = new DuskWorldGenerator(seed);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = worldMode ? "Dusk World Map" : "Dusk Local Map";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float wz = Mathf.Lerp(center.y - halfExtent, center.y + halfExtent, y / (float)(size - 1));
                for (int x = 0; x < size; x++)
                {
                    float wx = Mathf.Lerp(center.x - halfExtent, center.x + halfExtent, x / (float)(size - 1));
                    BiomeKind biome = gen.Biome(wx, wz);
                    float h = gen.Height(wx, wz);
                    bool road = gen.IsRoad(wx, wz);
                    bool city = DuskCityLayout.TryGetDistrict(seed, wx, wz, out _);
                    Color c = BiomeColor(biome, h);

                    // contour lines
                    float contour = Mathf.Abs(Mathf.Repeat(h + 6f, 24f) - 12f);
                    if (contour < 0.7f) c = Color.Lerp(c, new Color(0f, 0f, 0f, 1f), 0.08f);

                    // gentle slope shading
                    float hR = gen.Height(wx + 6f, wz);
                    float hU = gen.Height(wx, wz + 6f);
                    float slope = Mathf.Clamp01((hR - h + (hU - h)) * 0.015f + 0.5f);
                    c *= Mathf.Lerp(0.92f, 1.08f, slope);

                    if (city)
                    {
                        c = Color.Lerp(c, new Color(.50f, .46f, .42f, 1f), worldMode ? .62f : .72f);
                        // block grid hint
                        float gx = Mathf.Abs(Mathf.Repeat(wx + 2048f, 16f) - 8f);
                        float gz = Mathf.Abs(Mathf.Repeat(wz + 2048f, 16f) - 8f);
                        if (gx < 0.8f || gz < 0.8f) c = Color.Lerp(c, new Color(.20f, .20f, .20f, 1f), .25f);
                    }
                    if (road)
                    {
                        c = Color.Lerp(c, new Color(.62f, .58f, .48f, 1f), worldMode ? .72f : .86f);
                    }

                    // border
                    if (x < 2 || y < 2 || x >= size - 2 || y >= size - 2)
                        c = Color.Lerp(c, new Color(.10f,.10f,.10f,1f), .65f);

                    pixels[y * size + x] = c;
                }
            }

            // grid lines
            int gridLines = worldMode ? 8 : 6;
            Color grid = new Color(1f, 1f, 1f, 0.06f);
            for (int i = 1; i < gridLines; i++)
            {
                int p = Mathf.RoundToInt(i * (size - 1) / (float)gridLines);
                for (int j = 0; j < size; j++)
                {
                    BlendPixel(pixels, size, p, j, grid, 0.35f);
                    BlendPixel(pixels, size, j, p, grid, 0.35f);
                }
            }

            // origin cross
            DrawCross(pixels, size, center, halfExtent, 0f, 0f, new Color(1f, .95f, .85f, 1f), 5);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static void BlendPixel(Color32[] pixels, int size, int x, int y, Color color, float a)
        {
            if (x < 0 || y < 0 || x >= size || y >= size) return;
            int idx = y * size + x;
            Color c = pixels[idx];
            pixels[idx] = Color.Lerp(c, color, a);
        }

        private static void DrawCross(Color32[] pixels, int size, Vector2 center, float halfExtent, float wx, float wz, Color color, int radius)
        {
            int px = Mathf.RoundToInt(Mathf.InverseLerp(center.x - halfExtent, center.x + halfExtent, wx) * (size - 1));
            int py = Mathf.RoundToInt(Mathf.InverseLerp(center.y - halfExtent, center.y + halfExtent, wz) * (size - 1));
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (Mathf.Abs(dx) > 1 && Mathf.Abs(dy) > 1) continue;
                    int x = px + dx; int y = py + dy;
                    if (x < 0 || y < 0 || x >= size || y >= size) continue;
                    pixels[y * size + x] = color;
                }
            }
        }

        private static string BiomeName(BiomeKind biome)
        {
            return biome switch
            {
                BiomeKind.Forest => "Orman",
                BiomeKind.Wetland => "Sulak",
                BiomeKind.Scrub => "Cali",
                BiomeKind.Meadow => "Cayir",
                BiomeKind.Ruins => "Harabe",
                BiomeKind.Industrial => "Sanayi",
                BiomeKind.Ashland => "Kul",
                BiomeKind.Highlands => "Yayla",
                _ => "Duzluk"
            };
        }

        private static Color BiomeColor(BiomeKind biome, float height)
        {
            Color c = biome switch
            {
                BiomeKind.Forest => new Color(.14f, .30f, .14f),
                BiomeKind.Wetland => new Color(.12f, .28f, .24f),
                BiomeKind.Scrub => new Color(.34f, .36f, .20f),
                BiomeKind.Meadow => new Color(.28f, .42f, .18f),
                BiomeKind.Ruins => new Color(.36f, .32f, .28f),
                BiomeKind.Industrial => new Color(.30f, .30f, .31f),
                BiomeKind.Ashland => new Color(.28f, .24f, .21f),
                BiomeKind.Highlands => new Color(.34f, .38f, .26f),
                _ => new Color(.22f, .30f, .18f)
            };
            float shade = Mathf.Lerp(.72f, 1.18f, Mathf.InverseLerp(120f, 320f, height));
            c.r = Mathf.Clamp01(c.r * shade);
            c.g = Mathf.Clamp01(c.g * shade);
            c.b = Mathf.Clamp01(c.b * shade);
            c.a = 1f;
            return c;
        }

        private void Build()
        {
            var canvasGo = new GameObject("Dusk Next Map", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 31900;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;

            root = new GameObject("Root", typeof(RectTransform));
            root.transform.SetParent(canvasGo.transform, false);
            Stretch(root.GetComponent<RectTransform>());

            Image shade = MakeImage("Shade", root.transform, new Color(0f, 0f, 0f, .58f));
            Stretch(shade.rectTransform);

            Image panel = MakeImage("Panel", root.transform, Panel);
            Set(panel.rectTransform, new Vector2(.08f, .06f), new Vector2(.92f, .94f), Vector2.zero, Vector2.zero);
            panel.raycastTarget = false;
            Image top = MakeImage("Top Accent", root.transform, new Color(1f,1f,1f,.14f));
            Set(top.rectTransform, new Vector2(.08f, .936f), new Vector2(.92f, .94f), Vector2.zero, Vector2.zero);
            top.raycastTarget = false;

            titleText = MakeText("Title", root.transform, "HARITA / DUNYA", 34f, TextColor);
            titleText.fontStyle = FontStyles.Bold;
            titleText.characterSpacing = 4f;
            Set(titleText.rectTransform, new Vector2(.10f, .87f), new Vector2(.34f, .92f), Vector2.zero, Vector2.zero);

            modeText = MakeText("Mode", root.transform, "DUNYA HARITASI", 14f, Muted);
            modeText.characterSpacing = 3f;
            Set(modeText.rectTransform, new Vector2(.10f, .84f), new Vector2(.30f, .87f), Vector2.zero, Vector2.zero);

            TMP_Text hint = MakeText("Hint", root.transform, "M / ESC Kapat    N Degistir (Dunya/Bolge)", 13f, Dim);
            hint.alignment = TextAlignmentOptions.Right;
            Set(hint.rectTransform, new Vector2(.55f, .88f), new Vector2(.90f, .915f), Vector2.zero, Vector2.zero);

            // map frame
            Image frame = MakeImage("Map Frame", root.transform, new Color(.18f, .19f, .20f, 1f));
            Set(frame.rectTransform, new Vector2(.24f, .14f), new Vector2(.90f, .83f), Vector2.zero, Vector2.zero);
            frame.raycastTarget = false;

            GameObject mapObj = new GameObject("Map", typeof(RectTransform), typeof(RawImage));
            mapObj.transform.SetParent(root.transform, false);
            mapImage = mapObj.GetComponent<RawImage>();
            mapImage.color = Color.white;
            Set(mapImage.rectTransform, new Vector2(.245f, .145f), new Vector2(.895f, .825f), Vector2.zero, Vector2.zero);

            // info panel left
            Image info = MakeImage("Info", root.transform, Panel2);
            Set(info.rectTransform, new Vector2(.10f, .14f), new Vector2(.225f, .83f), Vector2.zero, Vector2.zero);
            info.raycastTarget = false;

            coordText = MakeText("Coords", root.transform, "X 0    Z 0", 18f, TextColor);
            Set(coordText.rectTransform, new Vector2(.115f, .76f), new Vector2(.215f, .80f), Vector2.zero, Vector2.zero);
            biomeText = MakeText("Biome", root.transform, "-", 16f, Muted);
            biomeText.characterSpacing = 2f;
            Set(biomeText.rectTransform, new Vector2(.115f, .72f), new Vector2(.215f, .76f), Vector2.zero, Vector2.zero);

            MakeLegend(.115f, .64f, new Color(.14f, .30f, .14f), "Orman");
            MakeLegend(.115f, .60f, new Color(.28f, .42f, .18f), "Cayir");
            MakeLegend(.115f, .56f, new Color(.34f, .36f, .20f), "Cali");
            MakeLegend(.115f, .52f, new Color(.34f, .38f, .26f), "Yayla");
            MakeLegend(.115f, .48f, new Color(.12f, .28f, .24f), "Sulak");
            MakeLegend(.115f, .44f, new Color(.36f, .32f, .28f), "Harabe / Sehir");
            MakeLegend(.115f, .40f, new Color(.30f, .30f, .31f), "Sanayi");
            MakeLegend(.115f, .36f, new Color(.62f, .58f, .48f), "Yol");
            MakeLegend(.115f, .32f, new Color(1f, .45f, .15f), "Kamp Atesi");
            MakeLegend(.115f, .28f, new Color(.25f, .90f, .35f), "Oyuncu");
            MakeLegend(.115f, .24f, new Color(1f, .95f, .85f), "Merkez (0,0)");

            TMP_Text north = MakeText("N", root.transform, "N", 16f, Accent);
            north.alignment = TextAlignmentOptions.Center;
            Set(north.rectTransform, new Vector2(.56f, .83f), new Vector2(.58f, .86f), Vector2.zero, Vector2.zero);
            TMP_Text south = MakeText("S", root.transform, "S", 14f, Dim);
            south.alignment = TextAlignmentOptions.Center;
            Set(south.rectTransform, new Vector2(.56f, .115f), new Vector2(.58f, .145f), Vector2.zero, Vector2.zero);
            TMP_Text west = MakeText("W", root.transform, "W", 14f, Dim);
            west.alignment = TextAlignmentOptions.Center;
            Set(west.rectTransform, new Vector2(.225f, .47f), new Vector2(.245f, .50f), Vector2.zero, Vector2.zero);
            TMP_Text east = MakeText("E", root.transform, "E", 14f, Dim);
            east.alignment = TextAlignmentOptions.Center;
            Set(east.rectTransform, new Vector2(.895f, .47f), new Vector2(.915f, .50f), Vector2.zero, Vector2.zero);

            playerMarker = MakeMarker("PlayerMarker", mapImage.rectTransform, new Color(.25f, .90f, .35f, 1f), 14f);
            playerDir = MakeMarker("PlayerDir", mapImage.rectTransform, new Color(.9f, 1f, .9f, .9f), 8f);
            playerDir.sizeDelta = new Vector2(3f, 18f);
            playerDir.pivot = new Vector2(.5f, 0f);

            root.SetActive(false);
            open = false;
        }

        private void MakeLegend(float x, float y, Color color, string label)
        {
            Image swatch = MakeImage("Legend " + label, root.transform, color);
            Set(swatch.rectTransform, new Vector2(x, y), new Vector2(x + .012f, y + .018f), Vector2.zero, Vector2.zero);
            swatch.raycastTarget = false;
            TMP_Text t = MakeText("LegendText " + label, root.transform, label, 13f, Muted);
            Set(t.rectTransform, new Vector2(x + .018f, y - .004f), new Vector2(x + .11f, y + .022f), Vector2.zero, Vector2.zero);
        }

        private static RectTransform MakeMarker(string name, Transform parent, Color color, float size)
        {
            GameObject item = new GameObject(name, typeof(RectTransform), typeof(Image));
            item.transform.SetParent(parent, false);
            Image img = item.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            RectTransform rect = item.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(size, size);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            return rect;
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

        private bool IsOtherOverlayOpen()
        {
            var admin = Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation");
            if (admin != null && (admin.GetProperty("IsOpen")?.GetValue(null) as bool? ?? false)) return true;
            var inv = FindAnyObjectByType<DuskNextInventoryPanel>();
            if (inv != null && inv.IsOpen) return true;
            return false;
        }

        private void OnDestroy()
        {
            if (worldTexture != null) Destroy(worldTexture);
            if (localTexture != null) Destroy(localTexture);
        }
    }
}
