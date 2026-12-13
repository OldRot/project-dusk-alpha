using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DuskPresentation
{
    /// <summary>Adds restrained, readable cinematic color and lens effects to the gameplay camera.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class DuskCinematicPostFx : MonoBehaviour
    {
        [SerializeField, Range(0f, .5f)] private float bloomIntensity = .18f;
        [SerializeField, Range(.5f, 3f)] private float bloomThreshold = 1.55f;
        [SerializeField, Range(-1f, 1.5f)] private float baseExposure = .45f;
        [SerializeField, Range(0f, .35f)] private float vignetteIntensity = .14f;

        private Volume volume;

        public VolumeProfile Profile => volume != null ? volume.profile : null;

        private void Awake()
        {
            Camera camera = GetComponent<Camera>();
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;

            GameObject volumeObject = new GameObject("Dusk Cinematic Volume");
            volumeObject.transform.SetParent(transform, false);
            volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            // The atmosphere director can override exposure as time and weather change.
            volume.priority = 70f;
            volume.profile = CreateProfile();
        }

        private VolumeProfile CreateProfile()
        {
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = bloomIntensity;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = bloomThreshold;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = .62f;

            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.active = true;
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.Neutral;

            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.active = true;
            color.postExposure.overrideState = true;
            color.postExposure.value = baseExposure;
            color.contrast.overrideState = true;
            color.contrast.value = 10f;
            color.saturation.overrideState = true;
            color.saturation.value = 4f;
            color.colorFilter.overrideState = true;
            color.colorFilter.value = new Color(1f, .99f, .97f, 1f);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = vignetteIntensity;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = .38f;
            vignette.rounded.overrideState = true;
            vignette.rounded.value = true;

            MotionBlur motionBlur = profile.Add<MotionBlur>(true);
            motionBlur.active = false;
            motionBlur.intensity.overrideState = true;
            motionBlur.intensity.value = 0.12f;
            motionBlur.mode.overrideState = true;
            motionBlur.mode.value = MotionBlurMode.CameraOnly;

            FilmGrain grain = profile.Add<FilmGrain>(true);
            grain.active = false;
            grain.type.overrideState = true;
            grain.type.value = FilmGrainLookup.Thin1;
            grain.intensity.overrideState = true;
            grain.intensity.value = 0.12f;
            grain.response.overrideState = true;
            grain.response.value = 0.8f;

            ChromaticAberration chromatic = profile.Add<ChromaticAberration>(true);
            chromatic.active = false;
            chromatic.intensity.overrideState = true;
            chromatic.intensity.value = 0.06f;

            DepthOfField depth = profile.Add<DepthOfField>(true);
            depth.active = false;
            depth.mode.overrideState = true;
            depth.mode.value = DepthOfFieldMode.Gaussian;
            depth.focusDistance.overrideState = true;
            depth.focusDistance.value = 55f;
            depth.aperture.overrideState = true;
            depth.aperture.value = 1.5f;
            depth.focalLength.overrideState = true;
            depth.focalLength.value = 35f;
            return profile;
        }

        private void OnDestroy()
        {
            if (volume != null && volume.profile != null) Destroy(volume.profile);
        }

        private void Update()
        {
            VolumeProfile profile = volume != null ? volume.profile : null;
            if (profile == null) return;
            if (profile.TryGet(out Bloom bloom))
                bloom.active = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadBloom();
            if (profile.TryGet(out Vignette vignette))
                vignette.active = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadVignette();
            if (profile.TryGet(out ColorAdjustments color))
            {
                color.postExposure.value = baseExposure + DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadBrightness();
                color.contrast.value = 10f + DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadGamma() * 20f;
                color.saturation.value = 4f + DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadGamma() * 8f;
                float warmth = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadColorWarmth();
                color.colorFilter.value = new Color(1f + Mathf.Max(0f, warmth) * 0.15f, 1f, 1f + Mathf.Max(0f, -warmth) * 0.15f, 1f);
            }
            if (profile.TryGet(out MotionBlur motionBlur))
                motionBlur.active = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadMotionBlur();
            if (profile.TryGet(out FilmGrain grain))
                grain.active = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadFilmGrain();
            if (profile.TryGet(out ChromaticAberration chromatic))
                chromatic.active = DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadChromatic();
            // AO not in this profile; handled by camera/renderer when available.
        }
    }
}

