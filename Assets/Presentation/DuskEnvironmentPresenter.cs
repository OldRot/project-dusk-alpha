using DuskCore.Types;
using DuskFeatures.Weather;
using DuskCore.Runtime;
using UnityEngine;

namespace DuskPresentation
{
    public sealed class DuskEnvironmentPresenter : MonoBehaviour, IDuskEnvironmentPresenter
    {
        public Light sun;
        public Light fill;
        public Transform rainRoot;
        public ParticleSystem rain;
        public ParticleSystem snow;
        private Material runtimeSkybox;
        private WeatherState weather;
        private readonly DuskSolarCycle solarCycle = new DuskSolarCycle();

        public void Apply(WeatherState state, DuskGameClock clock)
        {
            EnsureWeatherFx();
            weather = state;
            DuskSolarState solar = solarCycle.Evaluate(clock, state.Cloudiness);
            ApplySolar(solar);
            if (sun != null)
            {
                sun.color = state.Kind == WeatherKind.AcidRain ? new Color(.62f, .72f, .48f) :
                    state.Kind == WeatherKind.RadiationStorm ? new Color(.78f, .50f, .72f) : solar.color;
                sun.shadowStrength = .58f;
                sun.shadows = LightShadows.Soft;
            }
            float daylight = Mathf.Clamp01(Mathf.InverseLerp(-8f, 24f, solar.elevationDegrees));
            if (fill != null)
            {
                // A cool counter-light preserves silhouettes and street detail after
                // sunset without flattening the warmer directional sunlight.
                fill.transform.rotation = Quaternion.Euler(32f, 28f, 0f);
                fill.intensity = Mathf.Lerp(1.05f, 1.3f, daylight);
                fill.color = Color.Lerp(new Color(.52f, .62f, .80f), new Color(.72f, .80f, .90f), daylight);
                fill.shadows = LightShadows.None;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = Mathf.Clamp(state.VisibilityMeters * .82f, 45f, 3500f);
            Color nightFog = new Color(.050f, .062f, .082f);
            Color dayFog = Color.Lerp(new Color(.46f, .42f, .36f), solar.color * .5f, daylight * .65f);
            RenderSettings.fogColor = state.Kind == WeatherKind.Fog ? new Color(.34f, .35f, .34f) :
                Color.Lerp(nightFog, dayFog, daylight);
            RenderSettings.skybox = EnsureCinematicSkybox(solar, daylight);
            Color rainColor = state.Kind == WeatherKind.AcidRain ? new Color(.55f, .72f, .34f, .62f) :
                state.Kind == WeatherKind.RadiationStorm ? new Color(.58f, .39f, .66f, .60f) :
                state.Kind == WeatherKind.Storm ? new Color(.48f, .57f, .70f, .70f) :
                new Color(.70f, .78f, .86f, .55f);
            SetParticles(rain, state.Precipitation > .05f && state.Kind != WeatherKind.Snow, state.Precipitation, rainColor);
            SetParticles(snow, state.Kind == WeatherKind.Snow, state.Precipitation, new Color(.92f, .94f, .96f, .75f));
            if (rainRoot != null)
            {
                if (Camera.main != null)
                {
                    Vector3 p = Camera.main.transform.position;
                    rainRoot.position = new Vector3(p.x, p.y + 18f, p.z);
                }
                float angle = state.WindDirection * Mathf.Deg2Rad;
                rainRoot.rotation = Quaternion.Euler(0f, -angle, 12f + state.WindMps * 1.2f);
            }
        }

        public void ApplySolar(DuskSolarState solar)
        {
            if (sun != null)
            {
                // Direction points from the world toward the sun; a directional
                // light travels along the opposite direction.
                sun.transform.rotation = Quaternion.LookRotation(-solar.sunDirection, Vector3.up);
                sun.intensity = solar.intensity;
                RenderSettings.sun = sun;
            }

            float daylight = Mathf.Clamp01(Mathf.InverseLerp(-8f, 24f, solar.elevationDegrees));
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.24f, .29f, .38f), new Color(.62f, .68f, .74f), daylight);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.20f, .23f, .30f), new Color(.46f, .48f, .46f), daylight);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.13f, .14f, .17f), new Color(.32f, .28f, .20f), daylight);
            RenderSettings.reflectionIntensity = Mathf.Lerp(.2f, .4f, daylight);
        }

        private Material EnsureCinematicSkybox(DuskSolarState solar, float daylight)
        {
            Shader shader = Shader.Find("DuskNext/SoftSky");
            if (shader == null) shader = Shader.Find("Skybox/Procedural");
            if (shader == null) shader = Shader.Find("Skybox/Panoramic");
            if (shader == null) return RenderSettings.skybox;
            if (runtimeSkybox == null || runtimeSkybox.shader != shader)
            {
                Material source = RenderSettings.skybox;
                runtimeSkybox = source != null && source.shader == shader
                    ? new Material(source)
                    : new Material(shader);
                runtimeSkybox.name = "Dusk Cinematic Sky (Runtime)";
            }
            Material sky = runtimeSkybox;
            Color zenith = Color.Lerp(new Color(.025f, .040f, .075f), new Color(.16f, .30f, .50f), daylight);
            Color horizon = Color.Lerp(new Color(.10f, .13f, .18f), new Color(.58f, .66f, .70f), daylight);
            // Golden-hour warmth: blend the horizon toward amber when the sun is low.
            float golden = Mathf.Clamp01(1f - Mathf.Abs(solar.elevationDegrees) / 22f) * Mathf.Clamp01(daylight * 1.6f);
            horizon = Color.Lerp(horizon, new Color(1.05f, .62f, .32f), golden * .55f);
            if (sky.HasProperty("_ZenithColor")) sky.SetColor("_ZenithColor", zenith);
            if (sky.HasProperty("_HorizonColor")) sky.SetColor("_HorizonColor", horizon);
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", Color.Lerp(new Color(.035f, .045f, .05f), new Color(.10f, .13f, .11f), daylight));
            if (sky.HasProperty("_Atmosphere")) sky.SetFloat("_Atmosphere", .58f);
            if (sky.HasProperty("_SunDirection")) sky.SetVector("_SunDirection", solar.sunDirection);
            if (sky.HasProperty("_SunColor")) sky.SetColor("_SunColor", solar.color);
            if (sky.HasProperty("_SunIntensity")) sky.SetFloat("_SunIntensity", solar.sunDirection.y > -.03f ? Mathf.Lerp(.32f, .85f, daylight) : 0f);
            if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", Color.Lerp(new Color(.45f, .53f, .68f), new Color(.62f, .66f, .70f), daylight));
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 1.05f);
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.0f);
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", .014f);
            if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", 5f);
            if (sky.HasProperty("_SunBrightness")) sky.SetFloat("_SunBrightness", 1.25f);
            return sky;
        }

        private static void SetParticles(ParticleSystem particles, bool enabled, float intensity, Color color)
        {
            if (particles == null) return;
            var emission = particles.emission;
            emission.enabled = enabled;
            emission.rateOverTime = Mathf.Lerp(0f, 1500f, Mathf.Sqrt(Mathf.Clamp01(intensity)));
            emission.rateOverTimeMultiplier = 1f;
            var main = particles.main;
            main.startColor = color;
            main.maxParticles = intensity > 0.6f ? 3500 : 1800;
            if (enabled)
            {
                if (!particles.isPlaying) particles.Play();
            }
            else if (particles.isPlaying) particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void EnsureWeatherFx()
        {
            if (rainRoot == null)
            {
                var root = new GameObject("Weather FX");
                root.transform.SetParent(transform, false);
                rainRoot = root.transform;
            }
            if (rain == null) rain = CreateWeatherParticles("Rain", rainRoot, new Color(.70f, .78f, .86f, .55f), new Vector3(.02f, .18f, .02f), 18f, 0.02f);
            if (snow == null) snow = CreateWeatherParticles("Snow", rainRoot, new Color(.92f, .94f, .96f, .75f), new Vector3(.06f, .06f, .06f), 1.8f, 0.08f);
        }

        private static ParticleSystem CreateWeatherParticles(string name, Transform parent, Color color, Vector3 size, float speed, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 18f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 2.2f;
            main.startSpeed = 0f;
            main.startSizeX = size.x;
            main.startSizeY = size.y;
            main.startSizeZ = size.z;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1200;
            main.gravityModifier = gravity;

            var emission = ps.emission;
            emission.enabled = false;
            emission.rateOverTime = 1f;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.y = new ParticleSystem.MinMaxCurve(-speed);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 0.5f, 40f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1.2f;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                var mat = new Material(shader);
                mat.name = name + " Mat";
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                renderer.material = mat;
            }
            return ps;
        }

        private void OnDestroy()
        {
            if (runtimeSkybox == null) return;
            if (Application.isPlaying) Destroy(runtimeSkybox);
            else DestroyImmediate(runtimeSkybox);
            runtimeSkybox = null;
        }
    }
}

