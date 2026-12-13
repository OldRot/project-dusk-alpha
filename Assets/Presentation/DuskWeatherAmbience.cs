using DuskCore.Types;
using DuskInfrastructure.Runtime;
using UnityEngine;

namespace DuskPresentation
{
    /// <summary>
    /// Deterministic, category-routed weather ambience. Source names intentionally
    /// include "ambient" so the existing preference system routes them to ambience.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DuskWeatherAmbience : MonoBehaviour
    {
        public DuskNextRuntime runtime;
        public float updateIntervalSeconds = .25f;
        public AudioSource WindSource { get; private set; }
        public AudioSource RainSource { get; private set; }

        private AudioClip windClip;
        private AudioClip rainClip;
        private bool initialized;
        private float nextUpdate;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            if (!initialized) EnsureInitialized();
            if (runtime == null) runtime = FindAnyObjectByType<DuskNextRuntime>();
            if (runtime == null || Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + Mathf.Max(.1f, updateIntervalSeconds);
            Apply(runtime.Weather);
        }

        public void EnsureInitialized()
        {
            if (initialized) return;
            windClip = CreateNoiseClip("Dusk Ambient Wind Loop", 4f, 22050, 17321u, true);
            rainClip = CreateNoiseClip("Dusk Ambient Rain Loop", 3f, 22050, 92821u, false);
            WindSource = CreateSource("Dusk Ambient Wind", windClip);
            RainSource = CreateSource("Dusk Ambient Rain", rainClip);
            initialized = true;
        }

        public void Apply(WeatherState state)
        {
            EnsureInitialized();
            float wind = Mathf.Clamp(state.WindMps / 35f, 0f, 1f);
            float precipitation = Mathf.Clamp01(state.Precipitation);
            float storm = state.Kind == WeatherKind.Storm || state.Kind == WeatherKind.RadiationStorm ? 1f : 0f;

            WindSource.pitch = Mathf.Lerp(.72f, 1.18f, wind);
            float windVolume = Mathf.Lerp(.025f, .28f, wind * wind);
            DuskPresentation.Settings.DuskAudioSettings.ApplyNow(WindSource, windVolume);
            bool windPlaying = WindSource.isPlaying;
            if (!windPlaying) WindSource.Play();

            RainSource.pitch = Mathf.Lerp(.88f, 1.14f, storm);
            float rainVolume = state.Kind == WeatherKind.Snow ? 0f :
                Mathf.Lerp(.02f, .34f, Mathf.Sqrt(precipitation));
            DuskPresentation.Settings.DuskAudioSettings.ApplyNow(RainSource, rainVolume);
            bool rainPlaying = RainSource.isPlaying;
            bool shouldRain = state.Kind != WeatherKind.Snow && precipitation > .04f;
            if (shouldRain && !rainPlaying) RainSource.Play();
            else if (!shouldRain && rainPlaying) RainSource.Stop();
        }

        private AudioSource CreateSource(string name, AudioClip clip)
        {
            var sourceObject = new GameObject(name);
            sourceObject.transform.SetParent(transform, false);
            AudioSource source = sourceObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 180;
            return source;
        }

        private static AudioClip CreateNoiseClip(string name, float duration, int sampleRate,
            uint seed, bool filtered)
        {
            int count = Mathf.CeilToInt(duration * sampleRate);
            var samples = new float[count];
            uint state = seed == 0u ? 1u : seed;
            float low = 0f;
            for (int i = 0; i < count; i++)
            {
                state = unchecked(state * 1664525u + 1013904225u);
                float white = state / 4294967295f * 2f - 1f;
                if (filtered)
                {
                    low = Mathf.Lerp(low, white, .035f);
                    samples[i] = Mathf.Lerp(low, white, .18f) * .72f;
                }
                else
                {
                    float droplet = i % 4093 == 0 ? .42f : 0f;
                    samples[i] = Mathf.Clamp(white * .34f + droplet, -1f, 1f);
                }
            }
            AudioClip clip = AudioClip.Create(name, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (WindSource != null) Destroy(WindSource.gameObject);
            if (RainSource != null) Destroy(RainSource.gameObject);
            if (windClip != null) Destroy(windClip);
            if (rainClip != null) Destroy(rainClip);
        }
    }
}
