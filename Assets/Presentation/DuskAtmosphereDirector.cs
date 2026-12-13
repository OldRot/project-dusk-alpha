using DuskCore.Types;
using DuskFeatures.Weather;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DuskPresentation
{
    /// <summary>Soft adjustable atmosphere layered above the deterministic solar cycle.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskAtmosphereDirector : MonoBehaviour
    {
        public DuskInfrastructure.Runtime.DuskNextRuntime runtime;
        public DuskEnvironmentPresenter environment;

        [Header("Gün döngüsü")]
        [Range(.25f, 8f)] public float minutesPerRealSecond = 1f;
        [Range(.25f, 3f)] public float softLightMultiplier = 1f;

        [Header("Atmosfer")]
        [Range(0f, .03f)] public float fogDensity = .0018f;
        public bool manualFogOverride;
        [Range(-1f, 1f)] public float warmth = .08f;
        [Range(-1.5f, 1.5f)] public float exposure = .35f;
        [Range(-1f, 1f)] public float colorTemperature = .04f;

        private readonly DuskSolarCycle solarCycle = new DuskSolarCycle();
        private Volume volume;
        private ColorAdjustments colorAdjustments;
        private Camera postFxCamera;
        private bool initialized;

        public bool IsReady => initialized && runtime != null && environment != null;
        public DuskSolarState SolarState { get; private set; }

        private void Awake()
        {
            ResolveReferences();
            EnsureVolume();
            initialized = true;
        }

        private void OnEnable()
        {
            if (!initialized) Awake();
        }

        private void LateUpdate()
        {
            ResolveReferences();
            if (!initialized || runtime == null || environment == null) return;

            runtime.minutesPerRealSecond = minutesPerRealSecond;
            SolarState = solarCycle.Evaluate(runtime.Clock, runtime.Weather.Cloudiness);
            ApplySoftLighting();
            EnsureCameraPostFx();
        }

        private void EnsureCameraPostFx()
        {
            Camera activeCamera = Camera.main;
            if (activeCamera == null) return;
            if (postFxCamera != activeCamera)
            {
                postFxCamera = activeCamera;
            }
            if (activeCamera.GetComponent<DuskCinematicPostFx>() == null)
            {
                activeCamera.gameObject.AddComponent<DuskCinematicPostFx>();
            }
        }

        private void ResolveReferences()
        {
            if (runtime == null) runtime = FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            if (environment == null) environment = FindAnyObjectByType<DuskEnvironmentPresenter>();
        }

        private void EnsureVolume()
        {
            if (volume != null) return;
            var volumeObject = new GameObject("Dusk Atmosphere Volume");
            volumeObject.transform.SetParent(transform, false);
            volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 80f;
            volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            colorAdjustments = volume.profile.Add<ColorAdjustments>(true);
            colorAdjustments.active = true;
            colorAdjustments.postExposure.overrideState = true;
            colorAdjustments.contrast.overrideState = true;
            colorAdjustments.saturation.overrideState = true;
            colorAdjustments.colorFilter.overrideState = true;
        }

        private void ApplySoftLighting()
        {
            float daylight = Mathf.Clamp01(Mathf.InverseLerp(-8f, 24f, SolarState.elevationDegrees));
            Color ambient = Color.Lerp(new Color(.26f, .31f, .40f), new Color(.68f, .71f, .73f), daylight);
            ambient.r += warmth * .025f;
            ambient.b -= warmth * .018f;
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, ambient, .35f);

            if (environment.sun != null)
            {
                Color solar = Color.Lerp(SolarState.color, new Color(1f, .72f, .48f), Mathf.Max(0f, warmth));
                if (runtime.Weather.Kind == WeatherKind.AcidRain)
                    solar = Color.Lerp(solar, new Color(.62f, .76f, .38f), .58f);
                else if (runtime.Weather.Kind == WeatherKind.RadiationStorm)
                    solar = Color.Lerp(solar, new Color(.72f, .42f, .78f), .62f);
                environment.sun.color = solar;
                environment.sun.intensity = SolarState.intensity * softLightMultiplier;
            }
            if (environment.fill != null)
            {
                Color fillColor = Color.Lerp(new Color(.43f, .53f, .72f), new Color(.66f, .72f, .78f), daylight);
                fillColor.r += warmth * .035f;
                fillColor.b -= warmth * .025f;
                environment.fill.color = fillColor;
                environment.fill.intensity = Mathf.Lerp(1.05f, 1.2f, daylight) * softLightMultiplier;
            }

            float weatherVisibility = Mathf.Max(40f, runtime.Weather.VisibilityMeters);
            bool weatherRequiresFog = runtime.Weather.Kind == WeatherKind.Fog || weatherVisibility < 250f;
            RenderSettings.fog = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadFog() || weatherRequiresFog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (!manualFogOverride)
            {
                float baseDensity = Mathf.Lerp(.0012f, .0008f, daylight);
                // Derive density from visibility so fog thins continuously instead of
                // jumping when the categorical WeatherKind changes mid-transition.
                float weatherFactor = Mathf.Clamp(900f / weatherVisibility, .7f, 12f);
                fogDensity = Mathf.Clamp(baseDensity * weatherFactor, .0012f, .016f);
            }
            RenderSettings.fogDensity = fogDensity;
            Color fog = Color.Lerp(new Color(.055f, .070f, .095f), new Color(.34f, .40f, .44f), daylight);
            float fogAmount = Mathf.Clamp01(1f - Mathf.InverseLerp(80f, 700f, weatherVisibility));
            if (fogAmount > 0f)
                fog = Color.Lerp(fog, new Color(.38f, .40f, .37f), fogAmount * .58f);
            if (runtime.Weather.Kind == WeatherKind.AcidRain)
                fog = Color.Lerp(fog, new Color(.31f, .38f, .27f), .42f);
            else if (runtime.Weather.Kind == WeatherKind.RadiationStorm)
                fog = Color.Lerp(fog, new Color(.29f, .20f, .34f), .50f);
            fog.r += warmth * .018f;
            fog.b -= warmth * .012f;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, fog, .45f);

            if (colorAdjustments == null) return;
            colorAdjustments.postExposure.value = exposure;
            colorAdjustments.contrast.value = 6f + daylight * 4f;
            colorAdjustments.saturation.value = -2f + warmth * 4f;
            Color filter = Color.Lerp(Color.white, new Color(1f, .78f, .58f), Mathf.Clamp01(colorTemperature * .5f + .5f) * .38f);
            colorAdjustments.colorFilter.value = filter;
        }

        public void ResetProfile()
        {
            minutesPerRealSecond = 1f;
            softLightMultiplier = 1f;
            fogDensity = .0018f;
            manualFogOverride = false;
            warmth = .08f;
            exposure = .45f;
            colorTemperature = .05f;
        }

        private void OnDestroy()
        {
            if (volume != null && volume.profile != null) Destroy(volume.profile);
        }
    }
}

