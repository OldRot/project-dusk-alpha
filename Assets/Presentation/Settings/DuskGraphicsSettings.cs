using System;
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DuskPresentation.Settings
{
    /// <summary>Persistent, player-facing graphics settings applied to the active URP asset.</summary>
    public static class DuskGraphicsSettings
    {
        public const string QualityPresetKey = "Dusk.Graphics.QualityPreset";
        public const string AntiAliasingSamplesKey = "Dusk.Graphics.AntiAliasingSamples";
        public const string ShadowsKey = "Dusk.Graphics.Shadows";
        public const string FullscreenKey = "Dusk.Display.Fullscreen";
        public const string ResolutionKey = "Dusk.Display.Resolution";
        public const string TargetFrameRateKey = "Dusk.Display.TargetFrameRate";
        public const int DefaultResolutionIndex = 2;
        public const int DefaultQualityPreset = (int)GraphicsQualityPreset.High;
        public const int DefaultAntiAliasingSamples = 2;
        public const bool DefaultShadowsEnabled = true;

        private static readonly int[] ResolutionWidths = { 1280, 1600, 1920 };
        private static readonly int[] ResolutionHeights = { 720, 900, 1080 };

        public enum GraphicsQualityPreset
        {
            Low = 0,
            Medium = 1,
            High = 2,
            Ultra = 3
        }

        /// <summary>The active URP asset is the single authority for graphics changes.</summary>
        public static UniversalRenderPipelineAsset ActiveUrpAsset
        {
            get
            {
                // UniversalRenderPipeline.asset is the asset owned by the currently
                // active pipeline. GraphicsSettings and QualitySettings expose
                // configured assets, which can differ under quality overrides.
                UniversalRenderPipelineAsset asset = UniversalRenderPipeline.asset;
                if (asset != null) return asset;

                asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (asset != null) return asset;

                return QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            }
        }

        public static int QualityPreset => (int)NormalizeQualityPreset(
            PlayerPrefs.GetInt(QualityPresetKey, DefaultQualityPreset));
        public static int AntiAliasingSamples => NormalizeAntiAliasing(
            PlayerPrefs.GetInt(AntiAliasingSamplesKey, DefaultAntiAliasingSamples));
        public static bool Shadows => PlayerPrefs.GetInt(
            ShadowsKey,
            DefaultShadowsEnabled ? 1 : 0) != 0;
        public static bool Fullscreen => PlayerPrefs.GetInt(FullscreenKey, 1) != 0;
        public static int ResolutionIndex => Mathf.Clamp(
            PlayerPrefs.GetInt(ResolutionKey, DefaultResolutionIndex),
            0,
            ResolutionWidths.Length - 1);
        public static int ResolutionWidth => ResolutionWidths[ResolutionIndex];
        public static int ResolutionHeight => ResolutionHeights[ResolutionIndex];
        public static int TargetFrameRate => NormalizeFrameRate(
            PlayerPrefs.GetInt(TargetFrameRateKey, -1));
        public static int VSyncCount => QualitySettings.vSyncCount;
        internal static bool ForceNextQualityApplicationFailure { get; set; }
        internal static int PipelineRecreationCount { get; private set; }
        public static int ActivePipelineInstanceId
        {
            get
            {
                RenderPipeline pipeline = RenderPipelineManager.currentPipeline;
                return pipeline == null ? 0 : RuntimeHelpers.GetHashCode(pipeline);
            }
        }

        /// <summary>Applies every stored choice and removes obsolete technical preferences.</summary>
        public static bool ApplyStoredPreferences()
        {
            DeleteLegacyPreferenceKeys();

            GraphicsQualityPreset preset = NormalizeQualityPreset(
                PlayerPrefs.GetInt(QualityPresetKey, DefaultQualityPreset));
            int antiAliasing = NormalizeAntiAliasing(
                PlayerPrefs.GetInt(AntiAliasingSamplesKey, DefaultAntiAliasingSamples));
            bool shadows = PlayerPrefs.GetInt(
                ShadowsKey,
                DefaultShadowsEnabled ? 1 : 0) != 0;

            DuskHdrBrightness.DisableHdr();
            bool applied = TryApplyCompleteState(preset, antiAliasing, shadows);
            ApplyDisplayPreferences();
            return applied;
        }

        /// <summary>
        /// Restores the approved player-facing defaults as one transaction. If
        /// the active URP asset rejects the defaults, both the old preferences
        /// and the old URP state are restored.
        /// </summary>
        public static bool ResetToDefaults()
        {
            PreferenceSnapshot preferences = CapturePreferences();
            UrpStateSnapshot urpState = CaptureActiveUrpState();

            PlayerPrefs.SetInt(QualityPresetKey, DefaultQualityPreset);
            PlayerPrefs.SetInt(AntiAliasingSamplesKey, DefaultAntiAliasingSamples);
            PlayerPrefs.SetInt(ShadowsKey, DefaultShadowsEnabled ? 1 : 0);
            PlayerPrefs.SetInt(ResolutionKey, DefaultResolutionIndex);
            PlayerPrefs.SetInt(FullscreenKey, 1);
            PlayerPrefs.SetInt(TargetFrameRateKey, -1);
            PlayerPrefs.Save();

            if (!TryApplyCompleteState(
                    NormalizeQualityPreset(DefaultQualityPreset),
                    DefaultAntiAliasingSamples,
                    DefaultShadowsEnabled))
            {
                RestorePreferences(preferences);
                RestoreActiveUrpState(urpState);
                Debug.LogError("[Dusk Graphics] Defaults were not applied; previous settings restored.");
                return false;
            }

            ApplyDisplayPreferences();
            return true;
        }

        /// <summary>Backward-compatible name for callers that used the old reset action.</summary>
        public static bool ResetToNative() => ResetToDefaults();

        public static bool TrySetQualityPreset(GraphicsQualityPreset preset)
        {
            GraphicsQualityPreset normalizedPreset = NormalizeQualityPreset((int)preset);
            if (!TryApplyQualityProfile(normalizedPreset)) return false;
            PlayerPrefs.SetInt(QualityPresetKey, (int)normalizedPreset);
            PlayerPrefs.Save();
            return true;
        }

        public static bool TrySetAntiAliasingSamples(int samples)
        {
            int normalized = NormalizeAntiAliasing(samples);
            if (!TryApplyAntiAliasing(normalized)) return false;
            PlayerPrefs.SetInt(AntiAliasingSamplesKey, normalized);
            PlayerPrefs.Save();
            return true;
        }

        public static bool TrySetShadows(bool enabled)
        {
            if (!TryApplyShadows(enabled)) return false;
            PlayerPrefs.SetInt(ShadowsKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            return true;
        }

        public static bool TrySetTargetFrameRate(int frameRate)
        {
            int normalized = NormalizeFrameRate(frameRate);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = normalized;
            if (Application.targetFrameRate != normalized || QualitySettings.vSyncCount != 0)
            {
                Debug.LogError("[Dusk Graphics] FPS limit could not be applied: " + normalized);
                return false;
            }
            PlayerPrefs.SetInt(TargetFrameRateKey, normalized);
            PlayerPrefs.Save();
            return true;
        }

        public static void SetFullscreen(bool enabled)
        {
            TrySetFullscreenAsync(enabled, null);
        }

        /// <summary>
        /// Applies fullscreen mode and validates it after Unity processes the
        /// end-of-frame display change. The preference is persisted only after
        /// a successful read-back.
        /// </summary>
        public static void TrySetFullscreenAsync(bool enabled, Action<bool> completed)
        {
            FullScreenMode desiredMode = enabled
                ? FullScreenMode.FullScreenWindow
                : FullScreenMode.Windowed;
            DuskDeferredRoutineHost.RunAfterFrame(ValidateFullscreenRoutine(
                enabled,
                desiredMode,
                ResolutionWidth,
                ResolutionHeight,
                completed));
        }

        public static void SetResolutionIndex(int value)
        {
            TrySetResolutionIndexAsync(value, null);
        }

        /// <summary>
        /// Applies a resolution and validates it after Unity processes the
        /// end-of-frame display change. The preference is persisted only after
        /// a successful read-back.
        /// </summary>
        public static void TrySetResolutionIndexAsync(int value, Action<bool> completed)
        {
            int index = Mathf.Clamp(value, 0, ResolutionWidths.Length - 1);
            DuskDeferredRoutineHost.RunAfterFrame(ValidateResolutionRoutine(
                index,
                ResolutionWidths[index],
                ResolutionHeights[index],
                Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed,
                completed));
        }

        private static IEnumerator ValidateFullscreenRoutine(
            bool enabled,
            FullScreenMode desiredMode,
            int width,
            int height,
            Action<bool> completed)
        {
            FullScreenMode previousMode = Screen.fullScreenMode;
            int previousWidth = Screen.width;
            int previousHeight = Screen.height;

            Screen.SetResolution(width, height, desiredMode);
            yield return null;
            yield return null;

            bool applied = Screen.fullScreenMode == desiredMode;
            if (applied)
            {
                PlayerPrefs.SetInt(FullscreenKey, enabled ? 1 : 0);
                PlayerPrefs.Save();
                Debug.Log("[Dusk Graphics] Fullscreen applied | mode=" + desiredMode +
                    " | resolution=" + width + "x" + height);
            }
            else
            {
                Screen.SetResolution(previousWidth, previousHeight, previousMode);
                Debug.LogError("[Dusk Graphics] Fullscreen mode could not be applied: " + desiredMode);
            }

            if (completed != null) completed(applied);
        }

        private static IEnumerator ValidateResolutionRoutine(
            int resolutionIndex,
            int width,
            int height,
            FullScreenMode mode,
            Action<bool> completed)
        {
            FullScreenMode previousMode = Screen.fullScreenMode;
            int previousWidth = Screen.width;
            int previousHeight = Screen.height;

            Screen.SetResolution(width, height, mode);
            yield return null;
            yield return null;

            bool applied = Screen.width == width && Screen.height == height;
            if (applied)
            {
                PlayerPrefs.SetInt(ResolutionKey, resolutionIndex);
                PlayerPrefs.Save();
                Debug.Log("[Dusk Graphics] Resolution applied | " + width + "x" + height);
            }
            else
            {
                Screen.SetResolution(previousWidth, previousHeight, previousMode);
                Debug.LogError("[Dusk Graphics] Resolution could not be applied: " +
                    width + "x" + height + " | actual=" + Screen.width + "x" + Screen.height);
            }

            if (completed != null) completed(applied);
        }

        public static void ApplyDisplayPreferences()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFrameRate;
            Screen.SetResolution(
                ResolutionWidth,
                ResolutionHeight,
                Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            Debug.Log("[Dusk Graphics] Display applied | resolution=" +
                ResolutionWidth + "x" + ResolutionHeight +
                " | fullscreen=" + Fullscreen +
                " | fps=" + TargetFrameRate +
                " | vsync=off");
        }

        public static int GetUrpMsaa()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset == null ? 0 : asset.msaaSampleCount;
        }

        public static float GetUrpRenderScale()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset == null ? 0f : asset.renderScale;
        }

        public static float GetUrpShadowDistance()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset == null ? 0f : asset.shadowDistance;
        }

        public static int GetUrpShadowCascades()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset == null ? 0 : asset.shadowCascadeCount;
        }

        public static int GetUrpMainShadowResolution()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset == null ? 0 : asset.mainLightShadowmapResolution;
        }

        public static int GetUrpAdditionalShadowResolution()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset == null ? 0 : asset.additionalLightsShadowmapResolution;
        }

        public static int GetUrpMaxAdditionalLights()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset == null ? 0 : asset.maxAdditionalLightsCount;
        }

        public static bool GetUrpMainShadows()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset != null && asset.supportsMainLightShadows;
        }

        public static bool GetUrpAdditionalShadows()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset != null && asset.supportsAdditionalLightShadows;
        }

        private static bool TryApplyCompleteState(
            GraphicsQualityPreset preset,
            int antiAliasingSamples,
            bool shadowsEnabled)
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            if (asset == null)
            {
                Debug.LogError("[Dusk Graphics] No active URP asset is available.");
                return false;
            }

            UrpStateSnapshot snapshot = CaptureState(asset);
            QualityProfile profile = GetProfile(preset);
            try
            {
                ApplyProfile(asset, profile);
                asset.msaaSampleCount = antiAliasingSamples;
                SetShadowSupport(asset, true, shadowsEnabled);
                SetShadowSupport(asset, false, shadowsEnabled);

                if (!ValidateCompleteState(asset, profile, antiAliasingSamples, shadowsEnabled))
                {
                    throw new InvalidOperationException("URP read-back validation failed.");
                }
            }
            catch (Exception exception)
            {
                RestoreState(asset, snapshot);
                TryRecreatePipeline(asset);
                Debug.LogError("[Dusk Graphics] URP settings were not applied; previous state restored. " +
                    exception.Message);
                return false;
            }

            if (!TryRecreatePipeline(asset))
            {
                RestoreState(asset, snapshot);
                TryRecreatePipeline(asset);
                Debug.LogError("[Dusk Graphics] Pipeline recreation failed; previous URP state restored.");
                return false;
            }
            return true;
        }

        private static bool TryApplyQualityProfile(GraphicsQualityPreset preset)
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            if (asset == null)
            {
                Debug.LogError("[Dusk Graphics] No active URP asset is available.");
                return false;
            }

            UrpStateSnapshot snapshot = CaptureState(asset);
            QualityProfile profile = GetProfile(preset);
            try
            {
                ApplyProfile(asset, profile);
                if (ForceNextQualityApplicationFailure)
                {
                    ForceNextQualityApplicationFailure = false;
                    throw new InvalidOperationException("Forced quality application failure.");
                }
                if (!ValidateProfile(asset, profile))
                {
                    throw new InvalidOperationException("URP quality read-back validation failed.");
                }
            }
            catch (Exception exception)
            {
                RestoreState(asset, snapshot);
                TryRecreatePipeline(asset);
                Debug.LogError("[Dusk Graphics] Quality preset was not applied; previous state restored. " +
                    exception.Message);
                return false;
            }

            return TryRecreateOrRestore(asset, snapshot, "quality preset");
        }

        private static bool TryApplyAntiAliasing(int samples)
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            if (asset == null)
            {
                Debug.LogError("[Dusk Graphics] No active URP asset is available.");
                return false;
            }

            UrpStateSnapshot snapshot = CaptureState(asset);
            try
            {
                asset.msaaSampleCount = samples;
                if (asset.msaaSampleCount != samples)
                {
                    throw new InvalidOperationException("URP anti-aliasing read-back validation failed.");
                }
            }
            catch (Exception exception)
            {
                RestoreState(asset, snapshot);
                TryRecreatePipeline(asset);
                Debug.LogError("[Dusk Graphics] Anti-aliasing was not applied; previous state restored. " +
                    exception.Message);
                return false;
            }

            return TryRecreateOrRestore(asset, snapshot, "anti-aliasing");
        }

        private static bool TryApplyShadows(bool enabled)
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            if (asset == null)
            {
                Debug.LogError("[Dusk Graphics] No active URP asset is available.");
                return false;
            }

            UrpStateSnapshot snapshot = CaptureState(asset);
            try
            {
                SetShadowSupport(asset, true, enabled);
                SetShadowSupport(asset, false, enabled);
                if (asset.supportsMainLightShadows != enabled ||
                    asset.supportsAdditionalLightShadows != enabled)
                {
                    throw new InvalidOperationException("URP shadow read-back validation failed.");
                }
            }
            catch (Exception exception)
            {
                RestoreState(asset, snapshot);
                TryRecreatePipeline(asset);
                Debug.LogError("[Dusk Graphics] Shadows were not applied; previous state restored. " +
                    exception.Message);
                return false;
            }

            return TryRecreateOrRestore(asset, snapshot, "shadows");
        }

        private static void ApplyProfile(UniversalRenderPipelineAsset asset, QualityProfile profile)
        {
            asset.renderScale = profile.RenderScale;
            asset.shadowDistance = profile.ShadowDistance;
            asset.shadowCascadeCount = profile.ShadowCascades;
            asset.mainLightShadowmapResolution = profile.MainShadowResolution;
            asset.additionalLightsShadowmapResolution = profile.AdditionalShadowResolution;
            asset.maxAdditionalLightsCount = profile.MaxAdditionalLights;
        }

        private static bool ValidateProfile(
            UniversalRenderPipelineAsset asset,
            QualityProfile profile)
        {
            return Mathf.Approximately(asset.renderScale, profile.RenderScale) &&
                Mathf.Approximately(asset.shadowDistance, profile.ShadowDistance) &&
                asset.shadowCascadeCount == profile.ShadowCascades &&
                asset.mainLightShadowmapResolution == profile.MainShadowResolution &&
                asset.additionalLightsShadowmapResolution == profile.AdditionalShadowResolution &&
                asset.maxAdditionalLightsCount == profile.MaxAdditionalLights;
        }

        private static bool ValidateCompleteState(
            UniversalRenderPipelineAsset asset,
            QualityProfile profile,
            int antiAliasingSamples,
            bool shadowsEnabled)
        {
            return ValidateProfile(asset, profile) &&
                asset.msaaSampleCount == antiAliasingSamples &&
                asset.supportsMainLightShadows == shadowsEnabled &&
                asset.supportsAdditionalLightShadows == shadowsEnabled;
        }

        private static bool TryRecreateOrRestore(
            UniversalRenderPipelineAsset asset,
            UrpStateSnapshot snapshot,
            string settingName)
        {
            if (TryRecreatePipeline(asset)) return true;
            RestoreState(asset, snapshot);
            TryRecreatePipeline(asset);
            Debug.LogError("[Dusk Graphics] Pipeline recreation failed after " + settingName +
                "; previous URP state restored.");
            return false;
        }

        private static bool TryRecreatePipeline(UniversalRenderPipelineAsset asset)
        {
            try
            {
                MethodInfo method = typeof(RenderPipelineManager).GetMethod(
                    "RecreateCurrentPipeline",
                    BindingFlags.Static | BindingFlags.NonPublic,
                    null,
                    new[] { typeof(RenderPipelineAsset) },
                    null);
                if (method == null || method.ReturnType != typeof(void))
                {
                    Debug.LogError("[Dusk Graphics] RenderPipelineManager.RecreateCurrentPipeline signature was not found.");
                    return false;
                }
                method.Invoke(null, new object[] { asset });
                PipelineRecreationCount++;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[Dusk Graphics] Pipeline recreation failed: " + exception.Message);
                return false;
            }
        }

        private static void SetShadowSupport(
            UniversalRenderPipelineAsset asset,
            bool mainLight,
            bool enabled)
        {
            string propertyName = mainLight
                ? "supportsMainLightShadows"
                : "supportsAdditionalLightShadows";
            PropertyInfo property = typeof(UniversalRenderPipelineAsset).GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo setter = property == null ? null : property.GetSetMethod(true);
            ParameterInfo[] parameters = setter == null ? null : setter.GetParameters();
            if (setter == null || setter.ReturnType != typeof(void) ||
                parameters == null || parameters.Length != 1 ||
                parameters[0].ParameterType != typeof(bool))
            {
                throw new MissingMethodException(
                    typeof(UniversalRenderPipelineAsset).FullName + "." + propertyName + " setter");
            }
            setter.Invoke(asset, new object[] { enabled });
        }

        internal static UrpStateSnapshot CaptureActiveUrpState()
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            return asset == null ? default : CaptureState(asset);
        }

        internal static bool RestoreActiveUrpState(UrpStateSnapshot snapshot)
        {
            UniversalRenderPipelineAsset asset = ActiveUrpAsset;
            if (asset == null) return false;
            RestoreState(asset, snapshot);
            return TryRecreatePipeline(asset);
        }

        private static UrpStateSnapshot CaptureState(UniversalRenderPipelineAsset asset)
        {
            return new UrpStateSnapshot
            {
                RenderScale = asset.renderScale,
                ShadowDistance = asset.shadowDistance,
                ShadowCascades = asset.shadowCascadeCount,
                MainShadowResolution = asset.mainLightShadowmapResolution,
                AdditionalShadowResolution = asset.additionalLightsShadowmapResolution,
                MaxAdditionalLights = asset.maxAdditionalLightsCount,
                AntiAliasingSamples = asset.msaaSampleCount,
                MainShadows = asset.supportsMainLightShadows,
                AdditionalShadows = asset.supportsAdditionalLightShadows
            };
        }

        private static void RestoreState(UniversalRenderPipelineAsset asset, UrpStateSnapshot snapshot)
        {
            try
            {
                asset.renderScale = snapshot.RenderScale;
                asset.shadowDistance = snapshot.ShadowDistance;
                asset.shadowCascadeCount = snapshot.ShadowCascades;
                asset.mainLightShadowmapResolution = snapshot.MainShadowResolution;
                asset.additionalLightsShadowmapResolution = snapshot.AdditionalShadowResolution;
                asset.maxAdditionalLightsCount = snapshot.MaxAdditionalLights;
                asset.msaaSampleCount = snapshot.AntiAliasingSamples;
                SetShadowSupport(asset, true, snapshot.MainShadows);
                SetShadowSupport(asset, false, snapshot.AdditionalShadows);
            }
            catch (Exception exception)
            {
                Debug.LogError("[Dusk Graphics] Could not restore previous URP state: " + exception.Message);
            }
        }

        private static QualityProfile GetProfile(GraphicsQualityPreset preset)
        {
            switch (preset)
            {
                case GraphicsQualityPreset.Low:
                    return new QualityProfile
                    {
                        RenderScale = 0.70f,
                        ShadowDistance = 30f,
                        ShadowCascades = 2,
                        MainShadowResolution = 1024,
                        AdditionalShadowResolution = 512,
                        MaxAdditionalLights = 2
                    };
                case GraphicsQualityPreset.Medium:
                    return new QualityProfile
                    {
                        RenderScale = 0.85f,
                        ShadowDistance = 45f,
                        ShadowCascades = 2,
                        MainShadowResolution = 2048,
                        AdditionalShadowResolution = 1024,
                        MaxAdditionalLights = 4
                    };
                case GraphicsQualityPreset.High:
                    return new QualityProfile
                    {
                        RenderScale = 1f,
                        ShadowDistance = 60f,
                        ShadowCascades = 4,
                        MainShadowResolution = 2048,
                        AdditionalShadowResolution = 2048,
                        MaxAdditionalLights = 8
                    };
                case GraphicsQualityPreset.Ultra:
                    return new QualityProfile
                    {
                        RenderScale = 1f,
                        ShadowDistance = 100f,
                        ShadowCascades = 4,
                        MainShadowResolution = 4096,
                        AdditionalShadowResolution = 4096,
                        MaxAdditionalLights = 8
                    };
                default:
                    throw new ArgumentOutOfRangeException(nameof(preset), preset, null);
            }
        }

        private static GraphicsQualityPreset NormalizeQualityPreset(int value)
        {
            return (GraphicsQualityPreset)Mathf.Clamp(value, 0, 3);
        }

        private static int NormalizeAntiAliasing(int value)
        {
            return value == 1 || value == 2 || value == 4 ? value : DefaultAntiAliasingSamples;
        }

        private static int NormalizeFrameRate(int value)
        {
            return value == 60 || value == 120 ? value : -1;
        }

        private static PreferenceSnapshot CapturePreferences()
        {
            return new PreferenceSnapshot
            {
                QualityPreset = CaptureIntPreference(QualityPresetKey, DefaultQualityPreset),
                AntiAliasingSamples = CaptureIntPreference(AntiAliasingSamplesKey, DefaultAntiAliasingSamples),
                Shadows = CaptureIntPreference(ShadowsKey, DefaultShadowsEnabled ? 1 : 0),
                Resolution = CaptureIntPreference(ResolutionKey, DefaultResolutionIndex),
                Fullscreen = CaptureIntPreference(FullscreenKey, 1),
                TargetFrameRate = CaptureIntPreference(TargetFrameRateKey, -1)
            };
        }

        private static int CaptureIntPreference(string key, int fallback)
        {
            return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key, fallback) : fallback;
        }

        private static void RestorePreferences(PreferenceSnapshot snapshot)
        {
            PlayerPrefs.SetInt(QualityPresetKey, snapshot.QualityPreset);
            PlayerPrefs.SetInt(AntiAliasingSamplesKey, snapshot.AntiAliasingSamples);
            PlayerPrefs.SetInt(ShadowsKey, snapshot.Shadows);
            PlayerPrefs.SetInt(ResolutionKey, snapshot.Resolution);
            PlayerPrefs.SetInt(FullscreenKey, snapshot.Fullscreen);
            PlayerPrefs.SetInt(TargetFrameRateKey, snapshot.TargetFrameRate);
            PlayerPrefs.Save();
        }

        private static void DeleteLegacyPreferenceKeys()
        {
            string[] legacyKeys =
            {
                "Dusk.Graphics.AntiAliasing",
                "Dusk.Graphics.Anisotropic",
                "Dusk.Graphics.ShadowResolution",
                "Dusk.Graphics.ShadowCascades",
                "Dusk.Graphics.ShadowDistance",
                "Dusk.Graphics.PixelLights",
                "Dusk.Graphics.ReflectionProbes",
                "Dusk.Graphics.SoftParticles",
                "Dusk.Graphics.SoftVegetation",
                "Dusk.Graphics.LodBias",
                "Dusk.Graphics.MaximumLod",
                "Dusk.Graphics.TextureMipmapLimit",
                "Dusk.Graphics.UrpMsaa",
                "Dusk.Graphics.UrpRenderScale",
                "Dusk.Graphics.UrpShadowDistance",
                "Dusk.Graphics.UrpShadowCascades",
                "Dusk.Graphics.UrpMainShadowResolution",
                "Dusk.Graphics.UrpAdditionalShadowResolution",
                "Dusk.Graphics.UrpAdditionalLightsMode",
                "Dusk.Graphics.UrpMaxAdditionalLights",
                "Dusk.Graphics.UrpMainShadows",
                "Dusk.Graphics.UrpAdditionalShadows",
                "Dusk.Graphics.UrpSoftShadows",
                "Dusk.Graphics.UrpCameraDepth",
                "Dusk.Graphics.UrpCameraOpaque",
                "Dusk.Display.VSyncCount",
                "Dusk.Fullscreen",
                "Dusk.TargetFrameRate",
                "Dusk.GraphicsQuality",
                "particleQuality",
                "shadowQuality"
            };
            for (int i = 0; i < legacyKeys.Length; i++)
            {
                PlayerPrefs.DeleteKey(legacyKeys[i]);
            }
            PlayerPrefs.Save();
        }

        private struct QualityProfile
        {
            public float RenderScale;
            public float ShadowDistance;
            public int ShadowCascades;
            public int MainShadowResolution;
            public int AdditionalShadowResolution;
            public int MaxAdditionalLights;
        }

        internal struct UrpStateSnapshot
        {
            public float RenderScale;
            public float ShadowDistance;
            public int ShadowCascades;
            public int MainShadowResolution;
            public int AdditionalShadowResolution;
            public int MaxAdditionalLights;
            public int AntiAliasingSamples;
            public bool MainShadows;
            public bool AdditionalShadows;
        }

        private struct PreferenceSnapshot
        {
            public int QualityPreset;
            public int AntiAliasingSamples;
            public int Shadows;
            public int Resolution;
            public int Fullscreen;
            public int TargetFrameRate;
        }
    }
}

