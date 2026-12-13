using System.Collections;
using DuskCore.Types;
using DuskPresentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace DuskNext.Tests
{
    public sealed class DuskVisualQualityTests
    {
        [UnityTest]
        public IEnumerator CinematicPostFx_EnablesPostProcessing_AndUsesRestrainedPreset()
        {
            var host = new GameObject("Visual Quality Test Camera");
            yield return null;
            try
            {
                Camera camera = host.AddComponent<Camera>();
                DuskCinematicPostFx postFx = host.AddComponent<DuskCinematicPostFx>();
                yield return null;

                Assert.That(camera.GetUniversalAdditionalCameraData().renderPostProcessing, Is.True);
                Assert.That(postFx.Profile, Is.Not.Null);
                Assert.That(postFx.Profile.TryGet(out Bloom bloom), Is.True);
                Assert.That(bloom.intensity.value, Is.EqualTo(.18f).Within(.001f));
                Assert.That(bloom.threshold.value, Is.EqualTo(1.55f).Within(.001f));
                Assert.That(postFx.Profile.TryGet(out ColorAdjustments color), Is.True);
                float expectedExposure = .45f +
                    DuskPresentation.Menus.DuskNextMainMenuPreferences.LoadBrightness();
                Assert.That(color.postExposure.value, Is.EqualTo(expectedExposure).Within(.001f));
                Assert.That(postFx.Profile.TryGet(out Tonemapping tonemapping), Is.True);
                Assert.That(tonemapping.mode.value, Is.EqualTo(TonemappingMode.Neutral));
                Assert.That(color.saturation.value, Is.GreaterThan(0f));
                Assert.That(postFx.Profile.TryGet(out Vignette vignette), Is.True);
                Assert.That(vignette.intensity.value, Is.LessThanOrEqualTo(.15f));
            }
            finally
            {
                Object.Destroy(host);
            }
        }

        [Test]
        public void EnvironmentPresenter_WeatherParticles_UseBoundedEmissionAndFallingVelocity()
        {
            var host = new GameObject("Visual Quality Test Rain");
            AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            Color previousAmbientSky = RenderSettings.ambientSkyColor;
            Color previousAmbientEquator = RenderSettings.ambientEquatorColor;
            Color previousAmbientGround = RenderSettings.ambientGroundColor;
            float previousReflectionIntensity = RenderSettings.reflectionIntensity;
            Material previousSkybox = RenderSettings.skybox;
            bool previousFog = RenderSettings.fog;
            FogMode previousFogMode = RenderSettings.fogMode;
            float previousFogDensity = RenderSettings.fogDensity;
            float previousFogStart = RenderSettings.fogStartDistance;
            float previousFogEnd = RenderSettings.fogEndDistance;
            Color previousFogColor = RenderSettings.fogColor;
            try
            {
                DuskEnvironmentPresenter presenter = host.AddComponent<DuskEnvironmentPresenter>();
                presenter.Apply(new WeatherState
                {
                    Kind = WeatherKind.Rain,
                    Precipitation = .25f,
                    Cloudiness = .9f,
                    VisibilityMeters = 800f
                }, DuskGameClock.Start(1, 720f));

                Assert.That(presenter.rain, Is.Not.Null);
                Assert.That(presenter.rain.emission.rateOverTime.constant, Is.GreaterThan(0f));
                Assert.That(presenter.rain.emission.rateOverTime.constant, Is.LessThanOrEqualTo(1500f));
                Assert.That(presenter.rain.main.startSpeed.constant, Is.EqualTo(0f).Within(.0001f));
                Assert.That(presenter.rain.velocityOverLifetime.enabled, Is.True);
                Assert.That(presenter.rain.velocityOverLifetime.y.constant, Is.LessThan(0f));
            }
            finally
            {
                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientSkyColor = previousAmbientSky;
                RenderSettings.ambientEquatorColor = previousAmbientEquator;
                RenderSettings.ambientGroundColor = previousAmbientGround;
                RenderSettings.reflectionIntensity = previousReflectionIntensity;
                RenderSettings.skybox = previousSkybox;
                RenderSettings.fog = previousFog;
                RenderSettings.fogMode = previousFogMode;
                RenderSettings.fogDensity = previousFogDensity;
                RenderSettings.fogStartDistance = previousFogStart;
                RenderSettings.fogEndDistance = previousFogEnd;
                RenderSettings.fogColor = previousFogColor;
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void EnvironmentPresenter_NightLighting_KeepsAmbientDetailReadable()
        {
            var host = new GameObject("Visual Quality Test Environment");
            var sunObject = new GameObject("Visual Quality Test Sun");
            var fillObject = new GameObject("Visual Quality Test Fill");
            AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            Color previousSky = RenderSettings.ambientSkyColor;
            Color previousEquator = RenderSettings.ambientEquatorColor;
            Color previousGround = RenderSettings.ambientGroundColor;
            float previousReflectionIntensity = RenderSettings.reflectionIntensity;
            Material previousSkybox = RenderSettings.skybox;
            Light previousSun = RenderSettings.sun;
            bool previousFog = RenderSettings.fog;
            FogMode previousFogMode = RenderSettings.fogMode;
            float previousFogDensity = RenderSettings.fogDensity;
            float previousFogStart = RenderSettings.fogStartDistance;
            float previousFogEnd = RenderSettings.fogEndDistance;
            Color previousFogColor = RenderSettings.fogColor;
            Material captureSkybox = null;
            try
            {
                DuskEnvironmentPresenter presenter = host.AddComponent<DuskEnvironmentPresenter>();
                Light sun = sunObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                Light fill = fillObject.AddComponent<Light>();
                fill.type = LightType.Directional;
                presenter.sun = sun;
                presenter.fill = fill;
                var weather = new WeatherState
                {
                    Kind = WeatherKind.Clear,
                    Cloudiness = .2f,
                    VisibilityMeters = 900f
                };

                presenter.Apply(weather, DuskGameClock.Start(1, 1320f));
                captureSkybox = RenderSettings.skybox;

                Assert.That(fill.intensity, Is.GreaterThanOrEqualTo(.60f));
                Assert.That(RenderSettings.ambientSkyColor.r, Is.GreaterThanOrEqualTo(.16f));
                Assert.That(RenderSettings.ambientEquatorColor.r, Is.GreaterThanOrEqualTo(.12f));
                Assert.That(RenderSettings.ambientGroundColor.r, Is.GreaterThanOrEqualTo(.08f));
            }
            finally
            {
                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientSkyColor = previousSky;
                RenderSettings.ambientEquatorColor = previousEquator;
                RenderSettings.ambientGroundColor = previousGround;
                RenderSettings.reflectionIntensity = previousReflectionIntensity;
                RenderSettings.skybox = previousSkybox;
                RenderSettings.sun = previousSun;
                RenderSettings.fog = previousFog;
                RenderSettings.fogMode = previousFogMode;
                RenderSettings.fogDensity = previousFogDensity;
                RenderSettings.fogStartDistance = previousFogStart;
                RenderSettings.fogEndDistance = previousFogEnd;
                RenderSettings.fogColor = previousFogColor;
                if (captureSkybox != null && captureSkybox != previousSkybox) Object.DestroyImmediate(captureSkybox);
                Object.DestroyImmediate(fillObject);
                Object.DestroyImmediate(sunObject);
                Object.DestroyImmediate(host);
            }
        }
    }
}
