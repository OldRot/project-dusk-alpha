using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

namespace DuskInfrastructure.Rendering
{
    /// <summary>
    /// Screen-space atmospheric sun shafts for the Project Dusk URP renderer.
    /// The pass runs after opaque geometry so trees, buildings and characters
    /// naturally break up the radial light around the visible sun.
    /// </summary>
    public sealed class DuskSunShaftsFeature : ScriptableRendererFeature
    {
        [Serializable]
        public sealed class Settings
        {
            [ColorUsage(false, true)]
            public Color tint = new Color(1f, 0.78f, 0.48f, 1f);

            [Range(0f, 2f)]
            public float intensity = 0.55f;

            [Range(0.1f, 2f)]
            public float threshold = 0.75f;

            [Range(0.1f, 1.5f)]
            public float density = 0.58f;

            [Range(0.8f, 1f)]
            public float decay = 0.965f;

            [Range(0f, 4f)]
            public float sunGlow = 0.8f;

            [Range(0.25f, 3f)]
            public float exposure = 1.15f;

            [Range(0.5f, 2f)]
            public float sampleWeight = 1f;

            [Range(0f, 0.03f)]
            public float chromaticSplit = 0.008f;

            [Range(0f, 1f)]
            public float vignette = 0.18f;

            [Range(0f, 0.08f)]
            public float grain = 0.012f;

            [Tooltip("Enable the atmospheric light-shaft pass for game cameras.")]
            public bool enableInGame = true;
        }

        [SerializeField]
        private Settings settings = new Settings();

        [SerializeField]
        private Material material;

        private DuskSunShaftsPass pass;

        /// <summary>Validation-only switch used to capture an effect-disabled baseline.</summary>
        public static bool ValidationDisabled { get; set; }

        /// <summary>Latest validation telemetry for runtime smoke tests.</summary>
        public static string LastTelemetry { get; private set; } = "not rendered";

        public void SetMaterial(Material value)
        {
            material = value;
            pass = null;
        }

        public override void Create()
        {
            pass = new DuskSunShaftsPass(settings, material);
        }

        protected override void Dispose(bool disposing)
        {
            if (pass != null)
            {
                pass.DisposeMaterial();
                pass = null;
            }
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!settings.enableInGame || ValidationDisabled || pass == null)
            {
                return;
            }

            CameraData cameraData = renderingData.cameraData;
            if (cameraData.cameraType != CameraType.Game || cameraData.renderType != CameraRenderType.Base)
            {
                return;
            }

            pass.Setup(cameraData.camera);
            renderer.EnqueuePass(pass);
        }

        private sealed class DuskSunShaftsPass : ScriptableRenderPass
        {
            private static readonly int SunScreenPositionId = Shader.PropertyToID("_DuskSunScreenPosition");
            private static readonly int SunDirectionId = Shader.PropertyToID("_DuskSunDirection");
            private static readonly int SunColorId = Shader.PropertyToID("_DuskSunColor");
            private static readonly int IntensityId = Shader.PropertyToID("_DuskSunShaftsIntensity");
            private static readonly int ThresholdId = Shader.PropertyToID("_DuskSunShaftsThreshold");
            private static readonly int DensityId = Shader.PropertyToID("_DuskSunShaftsDensity");
            private static readonly int DecayId = Shader.PropertyToID("_DuskSunShaftsDecay");
            private static readonly int SunGlowId = Shader.PropertyToID("_DuskSunGlow");
            private static readonly int ExposureId = Shader.PropertyToID("_DuskSunShaftsExposure");
            private static readonly int WeightId = Shader.PropertyToID("_DuskSunShaftsWeight");
            private static readonly int ChromaticId = Shader.PropertyToID("_DuskSunShaftsChromatic");
            private static readonly int VignetteId = Shader.PropertyToID("_DuskSunShaftsVignette");
            private static readonly int GrainId = Shader.PropertyToID("_DuskSunShaftsGrain");
            private static readonly int CameraDepthTextureId = Shader.PropertyToID("_CameraDepthTexture");
            private const string LowQualityKeyword = "_DUSK_SUN_SHAFTS_LOW";
            private const string HighQualityKeyword = "_DUSK_SUN_SHAFTS_HIGH";

            private readonly Settings settings;
            private readonly Material material;
            private Camera camera;
            private bool enabledForFrame;

            public DuskSunShaftsPass(Settings settings, Material materialTemplate)
            {
                this.settings = settings;
                renderPassEvent = RenderPassEvent.AfterRenderingSkybox + 1;
                ConfigureInput(ScriptableRenderPassInput.Color | ScriptableRenderPassInput.Depth);

                if (materialTemplate != null)
                {
                    material = new Material(materialTemplate)
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    return;
                }

                Shader shader = Shader.Find("Hidden/Dusk/Volumetric Sun Shafts");
                if (shader == null)
                {
                    Debug.LogError("[Dusk Sun Shafts] Shader 'Hidden/Dusk/Volumetric Sun Shafts' was not found.");
                    material = null;
                    return;
                }

                material = CoreUtils.CreateEngineMaterial(shader);
            }

            public void Setup(Camera camera)
            {
                this.camera = camera;
                enabledForFrame = TryPrepareMaterial();
            }

            private sealed class PassData
            {
                public TextureHandle Source;
                public TextureHandle Destination;
                public Material Material;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (!enabledForFrame || material == null)
                {
                    return;
                }

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer)
                {
                    return;
                }

                TextureHandle source = resourceData.activeColorTexture;
                TextureDesc descriptor = renderGraph.GetTextureDesc(source);
                descriptor.name = "CameraColor-DuskVolumetricSunShafts";
                descriptor.clearBuffer = false;
                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = MSAASamples.None;
                TextureHandle destination = renderGraph.CreateTexture(descriptor);

                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
                    "Dusk Volumetric Sun Shafts", out PassData passData))
                {
                    passData.Source = source;
                    passData.Destination = destination;
                    passData.Material = material;

                    builder.UseTexture(source);
                    builder.UseGlobalTexture(CameraDepthTextureId);
                    builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                    {
                        Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f),
                            data.Material, 0);
                    });
                }

                resourceData.cameraColor = destination;
            }

            public void DisposeMaterial()
            {
                CoreUtils.Destroy(material);
            }

            private bool TryPrepareMaterial()
            {
                Light sun = ResolveSun();
                if (camera == null || sun == null || sun.intensity <= 0.015f)
                {
                    LastTelemetry = "skipped camera=" + (camera != null) + " sun=" + (sun != null);
                    return false;
                }

                Vector3 directionToSun = -sun.transform.forward;
                Vector3 screenPosition = camera.WorldToScreenPoint(
                    camera.transform.position + directionToSun * 10000f);
                if (screenPosition.z <= 0f)
                {
                    return false;
                }

                Vector2 normalizedSun = new Vector2(
                    screenPosition.x / Mathf.Max(1f, camera.pixelWidth),
                    screenPosition.y / Mathf.Max(1f, camera.pixelHeight));
                float edgeDistance = Mathf.Min(
                    Mathf.Min(normalizedSun.x, 1f - normalizedSun.x),
                    Mathf.Min(normalizedSun.y, 1f - normalizedSun.y));
                float visibility = Mathf.Clamp01(edgeDistance / 0.08f);
                float daylight = Mathf.Clamp01(sun.intensity / 0.75f);
                float effectiveIntensity = settings.intensity * daylight * visibility;
                if (effectiveIntensity <= 0.001f)
                {
                    LastTelemetry = "skipped intensity=" + effectiveIntensity
                        + " sunScreen=" + normalizedSun.ToString("F3");
                    return false;
                }

                material.SetVector(SunScreenPositionId, new Vector4(normalizedSun.x, normalizedSun.y, 0f, 0f));
                material.SetVector(SunDirectionId, directionToSun);
                material.SetColor(SunColorId, settings.tint);
                material.SetFloat(IntensityId, effectiveIntensity);
                material.SetFloat(ThresholdId, settings.threshold);
                material.SetFloat(DensityId, settings.density);
                material.SetFloat(DecayId, settings.decay);
                material.SetFloat(SunGlowId, settings.sunGlow * daylight * visibility);
                material.SetFloat(ExposureId, settings.exposure);
                material.SetFloat(WeightId, settings.sampleWeight);
                material.SetFloat(ChromaticId, settings.chromaticSplit);
                material.SetFloat(VignetteId, settings.vignette);
                material.SetFloat(GrainId, settings.grain);
                ApplyQualityVariant();
                LastTelemetry = "rendered sunScreen=" + normalizedSun.ToString("F3")
                    + " edgeDistance=" + edgeDistance.ToString("F3")
                    + " intensity=" + effectiveIntensity.ToString("F3")
                    + " visibility=" + visibility.ToString("F3");
                return true;
            }

            private void ApplyQualityVariant()
            {
                if (material == null) return;

                // Keep the expensive radial blur proportional to the player's
                // graphics preset. Low uses 12 samples, medium 24, high 40.
                int preset = PlayerPrefs.GetInt("Dusk.Graphics.QualityPreset", 2);
                material.DisableKeyword(LowQualityKeyword);
                material.DisableKeyword(HighQualityKeyword);
                if (preset <= 0)
                {
                    material.EnableKeyword(LowQualityKeyword);
                }
                else if (preset >= 2)
                {
                    material.EnableKeyword(HighQualityKeyword);
                }
            }

            private static Light ResolveSun()
            {
                Light sun = RenderSettings.sun;
                if (sun != null)
                {
                    return sun;
                }

                DayNightCycle cycle = DayNightCycle.Instance;
                return cycle != null ? cycle.sunLight : null;
            }
        }
    }
}
