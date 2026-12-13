using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DuskPresentation.Menus
{
    /// <summary>Persisted camera and AAA graphics preferences shared by the main menu and gameplay.</summary>
    public static class DuskNextMainMenuPreferences
    {
        public const string SensitivityKey = "DuskNext.CameraSensitivity";
        public const string FieldOfViewKey = "DuskNext.CameraFieldOfView";
        public const string PlayerNameKey = "DuskNext.PlayerName";
        public const string QualityPresetKey = "DuskNext.Graphics.QualityPreset";
        public const string RenderScaleKey = "DuskNext.Graphics.RenderScale";
        public const string ShadowQualityKey = "DuskNext.Graphics.ShadowQuality";
        public const string VSyncKey = "DuskNext.Graphics.VSync";
        public const string FullscreenKey = "DuskNext.Graphics.Fullscreen";
        public const string FpsLimitKey = "DuskNext.Graphics.FpsLimit";
        public const string BrightnessKey = "DuskNext.Graphics.Brightness";
        public const string FogKey = "DuskNext.Graphics.Fog";
        public const string BloomKey = "DuskNext.Graphics.Bloom";
        public const string VignetteKey = "DuskNext.Graphics.Vignette";
        public const string ShowFpsKey = "DuskNext.UI.ShowFps";
        public const string ShowCrosshairKey = "DuskNext.UI.ShowCrosshair";
        public const string ShowHintsKey = "DuskNext.UI.ShowHints";
        public const string InvertYKey = "DuskNext.Input.InvertY";
        public const string HeadBobKey = "DuskNext.Camera.HeadBob";
        public const string MasterVolumeKey = "DuskNext.Audio.MasterVolume";
        public const string ShowClockKey = "DuskNext.UI.ShowClock";
        public const string ShowCoordinatesKey = "DuskNext.UI.ShowCoordinates";
        public const string ShowMapMarkersKey = "DuskNext.UI.ShowMapMarkers";
        public const string ShowCompassKey = "DuskNext.UI.ShowCompass";
        public const string CameraSmoothingKey = "DuskNext.Camera.Smoothing";
        public const string SprintFovKey = "DuskNext.Camera.SprintFov";
        public const string HudOpacityKey = "DuskNext.UI.HudOpacity";
        public const string MapZoomKey = "DuskNext.UI.MapZoom";
        public const string AutoSaveHintKey = "DuskNext.UI.AutoSaveHint";
        public const string ReducedMotionKey = "DuskNext.UI.ReducedMotion";
        public const string TooltipsKey = "DuskNext.UI.Tooltips";
        public const string PauseOnFocusLossKey = "DuskNext.Game.PauseOnFocusLoss";
        public const string MotionBlurKey = "DuskNext.Graphics.MotionBlur";
        public const string FilmGrainKey = "DuskNext.Graphics.FilmGrain";
        public const string ChromaticKey = "DuskNext.Graphics.Chromatic";
        public const string AoKey = "DuskNext.Graphics.AO";
        public const string TextureQualityKey = "DuskNext.Graphics.TextureQuality";
        public const string AnisotropicKey = "DuskNext.Graphics.Anisotropic";
        public const string AaKey = "DuskNext.Graphics.AA";
        public const string ShadowDistanceKey = "DuskNext.Graphics.ShadowDistance";
        public const string ColorWarmthKey = "DuskNext.Graphics.ColorWarmth";
        public const string GammaKey = "DuskNext.Graphics.Gamma";
        public static readonly string PlayerNameStorageKey = PlayerNameKey;
        public const float MinSensitivity = 0.5f;
        public const float MaxSensitivity = 6f;
        public const float MinFieldOfView = 55f;
        public const float MaxFieldOfView = 85f;
        public const float DefaultSensitivity = 2.4f;
        public const float DefaultFieldOfView = 65f;
        public const float MinRenderScale = 0.75f;
        public const float MaxRenderScale = 1.25f;
        public const float DefaultRenderScale = 1.0f;

        public static readonly string[] PresetNames = { "LOW", "MEDIUM", "HIGH", "ULTRA" };
        public static readonly string[] ScreenModeNames = { "FULLSCREEN", "BORDERLESS", "WINDOWED" };

        public static float LoadSensitivity() =>
            Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity), MinSensitivity, MaxSensitivity);

        public static float LoadFieldOfView() =>
            Mathf.Clamp(PlayerPrefs.GetFloat(FieldOfViewKey, DefaultFieldOfView), MinFieldOfView, MaxFieldOfView);

        public static void SetSensitivity(float value)
        {
            PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp(value, MinSensitivity, MaxSensitivity));
            PlayerPrefs.Save();
        }

        public static void SetFieldOfView(float value)
        {
            PlayerPrefs.SetFloat(FieldOfViewKey, Mathf.Clamp(value, MinFieldOfView, MaxFieldOfView));
            PlayerPrefs.Save();
        }

        public static int LoadQualityPreset() => Mathf.Clamp(PlayerPrefs.GetInt(QualityPresetKey, 3), 0, 3);
        public static void SetQualityPreset(int preset)
        {
            PlayerPrefs.SetInt(QualityPresetKey, Mathf.Clamp(preset, 0, 3));
            PlayerPrefs.Save();
            ApplyGraphicsSettings();
        }

        public static float LoadRenderScale() =>
            Mathf.Clamp(PlayerPrefs.GetFloat(RenderScaleKey, DefaultRenderScale), MinRenderScale, MaxRenderScale);
        public static void SetRenderScale(float value)
        {
            PlayerPrefs.SetFloat(RenderScaleKey, Mathf.Clamp(value, MinRenderScale, MaxRenderScale));
            PlayerPrefs.Save();
            ApplyGraphicsSettings();
        }

        public static int LoadShadowQuality() => Mathf.Clamp(PlayerPrefs.GetInt(ShadowQualityKey, 3), 0, 3);
        public static void SetShadowQuality(int level)
        {
            PlayerPrefs.SetInt(ShadowQualityKey, Mathf.Clamp(level, 0, 3));
            PlayerPrefs.Save();
            ApplyGraphicsSettings();
        }

        public static bool LoadVSync() => PlayerPrefs.GetInt(VSyncKey, 1) != 0;
        public static void SetVSync(bool enabled)
        {
            PlayerPrefs.SetInt(VSyncKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyGraphicsSettings();
        }

        public static int LoadScreenMode() => Mathf.Clamp(PlayerPrefs.GetInt(FullscreenKey, 1), 0, 2);
        public static void SetScreenMode(int mode)
        {
            PlayerPrefs.SetInt(FullscreenKey, Mathf.Clamp(mode, 0, 2));
            PlayerPrefs.Save();
            ApplyGraphicsSettings();
        }

        public static int LoadFpsLimitIndex() => Mathf.Clamp(PlayerPrefs.GetInt(FpsLimitKey, 2), 0, 4);
        public static int FpsLimitValue(int index) => index switch { 0 => 30, 1 => 60, 2 => 90, 3 => 120, _ => 0 };
        public static string FpsLimitName(int index) => index switch { 0 => "30", 1 => "60", 2 => "90", 3 => "120", _ => "SINIRSIZ" };
        public static void SetFpsLimitIndex(int index) { PlayerPrefs.SetInt(FpsLimitKey, Mathf.Clamp(index, 0, 4)); PlayerPrefs.Save(); ApplyGraphicsSettings(); }

        public static float LoadBrightness() => Mathf.Clamp(PlayerPrefs.GetFloat(BrightnessKey, 0.1f), -0.5f, 1.0f);
        public static void SetBrightness(float value) { PlayerPrefs.SetFloat(BrightnessKey, Mathf.Clamp(value, -0.5f, 1.0f)); PlayerPrefs.Save(); }

        public static bool LoadFog() => PlayerPrefs.GetInt(FogKey, 1) != 0;
        public static void SetFog(bool value) { PlayerPrefs.SetInt(FogKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadBloom() => PlayerPrefs.GetInt(BloomKey, 1) != 0;
        public static void SetBloom(bool value) { PlayerPrefs.SetInt(BloomKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadVignette() => PlayerPrefs.GetInt(VignetteKey, 1) != 0;
        public static void SetVignette(bool value) { PlayerPrefs.SetInt(VignetteKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadShowFps() => PlayerPrefs.GetInt(ShowFpsKey, 0) != 0;
        public static void SetShowFps(bool value) { PlayerPrefs.SetInt(ShowFpsKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadShowCrosshair() => PlayerPrefs.GetInt(ShowCrosshairKey, 1) != 0;
        public static void SetShowCrosshair(bool value) { PlayerPrefs.SetInt(ShowCrosshairKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadShowHints() => PlayerPrefs.GetInt(ShowHintsKey, 1) != 0;
        public static void SetShowHints(bool value) { PlayerPrefs.SetInt(ShowHintsKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadInvertY() => PlayerPrefs.GetInt(InvertYKey, 0) != 0;
        public static void SetInvertY(bool value) { PlayerPrefs.SetInt(InvertYKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadHeadBob() => PlayerPrefs.GetInt(HeadBobKey, 1) != 0;
        public static void SetHeadBob(bool value) { PlayerPrefs.SetInt(HeadBobKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static float LoadMasterVolume() => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
        public static void SetMasterVolume(float value) { PlayerPrefs.SetFloat(MasterVolumeKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); AudioListener.volume = Mathf.Clamp01(value); }

        public static bool LoadShowClock() => PlayerPrefs.GetInt(ShowClockKey, 1) != 0;
        public static void SetShowClock(bool value) { PlayerPrefs.SetInt(ShowClockKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadShowCoordinates() => PlayerPrefs.GetInt(ShowCoordinatesKey, 0) != 0;
        public static void SetShowCoordinates(bool value) { PlayerPrefs.SetInt(ShowCoordinatesKey, value ? 1 : 0); PlayerPrefs.Save(); }

        public static bool LoadShowMapMarkers() => PlayerPrefs.GetInt(ShowMapMarkersKey, 1) != 0;
        public static void SetShowMapMarkers(bool v) { PlayerPrefs.SetInt(ShowMapMarkersKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadShowCompass() => PlayerPrefs.GetInt(ShowCompassKey, 1) != 0;
        public static void SetShowCompass(bool v) { PlayerPrefs.SetInt(ShowCompassKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadCameraSmoothing() => PlayerPrefs.GetInt(CameraSmoothingKey, 1) != 0;
        public static void SetCameraSmoothing(bool v) { PlayerPrefs.SetInt(CameraSmoothingKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadSprintFov() => PlayerPrefs.GetInt(SprintFovKey, 1) != 0;
        public static void SetSprintFov(bool v) { PlayerPrefs.SetInt(SprintFovKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static float LoadHudOpacity() => Mathf.Clamp(PlayerPrefs.GetFloat(HudOpacityKey, 1f), 0.3f, 1f);
        public static void SetHudOpacity(float v) { PlayerPrefs.SetFloat(HudOpacityKey, Mathf.Clamp(v, 0.3f, 1f)); PlayerPrefs.Save(); }
        public static int LoadMapZoom() => Mathf.Clamp(PlayerPrefs.GetInt(MapZoomKey, 1), 0, 2);
        public static string MapZoomName(int i) => i switch { 0 => "YAKIN", 1 => "NORMAL", _ => "UZAK" };
        public static float MapZoomValue(int i) => i switch { 0 => 450f, 1 => 900f, _ => 1400f };
        public static void SetMapZoom(int v) { PlayerPrefs.SetInt(MapZoomKey, Mathf.Clamp(v, 0, 2)); PlayerPrefs.Save(); }
        public static bool LoadAutoSaveHint() => PlayerPrefs.GetInt(AutoSaveHintKey, 1) != 0;
        public static void SetAutoSaveHint(bool v) { PlayerPrefs.SetInt(AutoSaveHintKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadReducedMotion() => PlayerPrefs.GetInt(ReducedMotionKey, 0) != 0;
        public static void SetReducedMotion(bool v) { PlayerPrefs.SetInt(ReducedMotionKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadTooltips() => PlayerPrefs.GetInt(TooltipsKey, 1) != 0;
        public static void SetTooltips(bool v) { PlayerPrefs.SetInt(TooltipsKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadPauseOnFocusLoss() => PlayerPrefs.GetInt(PauseOnFocusLossKey, 0) != 0;
        public static void SetPauseOnFocusLoss(bool v) { PlayerPrefs.SetInt(PauseOnFocusLossKey, v ? 1 : 0); PlayerPrefs.Save(); Application.runInBackground = !v; }

        public static bool LoadMotionBlur() => PlayerPrefs.GetInt(MotionBlurKey, 0) != 0;
        public static void SetMotionBlur(bool v) { PlayerPrefs.SetInt(MotionBlurKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadFilmGrain() => PlayerPrefs.GetInt(FilmGrainKey, 0) != 0;
        public static void SetFilmGrain(bool v) { PlayerPrefs.SetInt(FilmGrainKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadChromatic() => PlayerPrefs.GetInt(ChromaticKey, 0) != 0;
        public static void SetChromatic(bool v) { PlayerPrefs.SetInt(ChromaticKey, v ? 1 : 0); PlayerPrefs.Save(); }
        public static bool LoadAo() => PlayerPrefs.GetInt(AoKey, 1) != 0;
        public static void SetAo(bool v) { PlayerPrefs.SetInt(AoKey, v ? 1 : 0); PlayerPrefs.Save(); }

        public static int LoadTextureQuality() => Mathf.Clamp(PlayerPrefs.GetInt(TextureQualityKey, 1), 0, 3);
        public static string TextureQualityName(int i) => i switch { 0 => "TAM", 1 => "YUKSEK", 2 => "ORTA", _ => "DUSUK" };
        public static void SetTextureQuality(int i) { i = Mathf.Clamp(i,0,3); PlayerPrefs.SetInt(TextureQualityKey, i); PlayerPrefs.Save(); QualitySettings.globalTextureMipmapLimit = i; }
        public static int LoadAnisotropic() => Mathf.Clamp(PlayerPrefs.GetInt(AnisotropicKey, 2), 0, 2);
        public static string AnisotropicName(int i) => i switch { 0 => "KAPALI", 1 => "ACIK", _ => "ZORLA" };
        public static void SetAnisotropic(int i) { i = Mathf.Clamp(i,0,2); PlayerPrefs.SetInt(AnisotropicKey, i); PlayerPrefs.Save(); QualitySettings.anisotropicFiltering = i == 0 ? AnisotropicFiltering.Disable : i == 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable; }
        public static int LoadAntiAliasing() => Mathf.Clamp(PlayerPrefs.GetInt(AaKey, 2), 0, 3);
        public static string AntiAliasingName(int i) => i switch { 0 => "KAPALI", 1 => "FXAA", 2 => "SMAA", _ => "SMAA YUKSEK" };
        public static void SetAntiAliasing(int i) { i = Mathf.Clamp(i,0,3); PlayerPrefs.SetInt(AaKey, i); PlayerPrefs.Save(); ApplyGraphicsSettings(); }
        public static int LoadShadowDistanceIndex() => Mathf.Clamp(PlayerPrefs.GetInt(ShadowDistanceKey, 2), 0, 3);
        public static string ShadowDistanceName(int i) => i switch { 0 => "KISA", 1 => "ORTA", 2 => "UZUN", _ => "COK UZUN" };
        public static float ShadowDistanceValue(int i) => i switch { 0 => 25f, 1 => 40f, 2 => 70f, _ => 110f };
        public static void SetShadowDistanceIndex(int i) { i = Mathf.Clamp(i,0,3); PlayerPrefs.SetInt(ShadowDistanceKey, i); PlayerPrefs.Save(); ApplyGraphicsSettings(); }
        public static float LoadColorWarmth() => Mathf.Clamp(PlayerPrefs.GetFloat(ColorWarmthKey, 0f), -0.5f, 0.5f);
        public static void SetColorWarmth(float v) { PlayerPrefs.SetFloat(ColorWarmthKey, Mathf.Clamp(v,-0.5f,0.5f)); PlayerPrefs.Save(); }
        public static float LoadGamma() => Mathf.Clamp(PlayerPrefs.GetFloat(GammaKey, 0f), -0.5f, 0.5f);
        public static void SetGamma(float v) { PlayerPrefs.SetFloat(GammaKey, Mathf.Clamp(v,-0.5f,0.5f)); PlayerPrefs.Save(); }

        public static void ApplyGraphicsSettings()
        {
            int preset = LoadQualityPreset();
            int shadowLevel = LoadShadowQuality();
            float renderScale = LoadRenderScale();
            bool vsync = LoadVSync();
            int screenMode = LoadScreenMode();

            if (QualitySettings.names != null && QualitySettings.names.Length > 0)
            {
                int targetQuality = Mathf.Clamp(preset, 0, QualitySettings.names.Length - 1);
                if (QualitySettings.GetQualityLevel() != targetQuality)
                    QualitySettings.SetQualityLevel(targetQuality, true);
            }

            QualitySettings.vSyncCount = vsync ? 1 : 0;
            int fps = FpsLimitValue(LoadFpsLimitIndex());
            Application.targetFrameRate = fps <= 0 ? -1 : fps;
            AudioListener.volume = LoadMasterVolume();
            QualitySettings.globalTextureMipmapLimit = LoadTextureQuality();
            int aniso = LoadAnisotropic();
            QualitySettings.anisotropicFiltering = aniso == 0 ? AnisotropicFiltering.Disable : aniso == 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
            Application.runInBackground = !LoadPauseOnFocusLoss();
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Screen.fullScreenMode = screenMode switch
            {
                0 => FullScreenMode.ExclusiveFullScreen,
                1 => FullScreenMode.FullScreenWindow,
                _ => FullScreenMode.Windowed
            };

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = renderScale;
                urp.msaaSampleCount = 1;
                urp.shadowDistance = Mathf.Max(ShadowDistanceValue(LoadShadowDistanceIndex()), shadowLevel switch { 0 => 50f, 1 => 85f, 2 => 120f, _ => 160f });
                int aa = LoadAntiAliasing();
                urp.msaaSampleCount = 1;
                // AA mode is applied on camera; store via URP post-processing where possible.
                _ = aa;
                urp.mainLightShadowmapResolution = shadowLevel switch { 0 => 1024, 1 => 2048, 2 => 2048, _ => 4096 };
                urp.shadowCascadeCount = shadowLevel >= 2 ? 4 : 2;
            }
        }

        public static string LoadPlayerName()
        {
            string value = PlayerPrefs.GetString(PlayerNameKey, string.Empty);
            if (string.IsNullOrWhiteSpace(value)) return "Oyuncu";
            value = value.Trim();
            if (value.Contains("giriniz") || value.Contains("Giriniz") || value.Contains("Enter")) return "Oyuncu";
            return value;
        }

        public static void StorePlayerName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            PlayerPrefs.SetString(PlayerNameKey, value.Trim());
            PlayerPrefs.Save();
        }
    }
}

