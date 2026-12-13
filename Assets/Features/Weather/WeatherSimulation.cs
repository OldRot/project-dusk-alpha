using System;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Math;

namespace DuskFeatures.Weather
{
    /// <summary>
    /// Host-authoritative weather cell simulation. Each regime uses physically coherent
    /// atmospheric values and transitions are blended instead of snapping between presets.
    /// </summary>
    public sealed class WeatherSimulation
    {
        private struct WeatherRegime
        {
            public WeatherKind Kind;
            public float TemperatureOffsetC;
            public float Humidity;
            public float PressureHpa;
            public float WindMps;
            public float WindDirection;
            public float Cloudiness;
            public float Precipitation;
            public float VisibilityMeters;
            public float Radiation;
            public float LightningEnergy;
        }

        private DuskRandom random;
        private WeatherRegime current;
        private WeatherRegime next;
        private bool transitioning;
        private WeatherKind? queuedKind;
        private float transitionProgress;
        private float transitionDuration;
        private float regimeTimeRemaining;
        private float surfaceWetness;
        private float lightningClock;
        private int currentDay = 1;
        private float currentTimeOfDay = .5f;

        public WeatherState State { get; private set; }
        public event Action<WeatherState> Changed;

        public WeatherSimulation(uint seed)
        {
            random = new DuskRandom(seed ^ 0xA341316Cu);
            current = CreateRegime(WeatherKind.Clear);
            next = current;
            regimeTimeRemaining = GetRegimeDuration(WeatherKind.Clear);
            BuildState();
        }

        public void Tick(float dt, int day, float timeOfDay)
        {
            dt = MathF.Max(0f, dt);
            currentDay = day;
            currentTimeOfDay = Math.Clamp(timeOfDay, 0f, 1f);

            if (!transitioning)
            {
                regimeTimeRemaining -= dt;
                if (regimeTimeRemaining <= 0f)
                    BeginTransition(SelectNextRegime(currentDay, currentTimeOfDay));
            }

            if (transitioning)
            {
                transitionProgress += dt / MathF.Max(1f, transitionDuration);
                if (transitionProgress >= 1f)
                {
                    transitionProgress = 1f;
                    current = next;
                    next = current;
                    transitioning = false;
                    regimeTimeRemaining = GetRegimeDuration(current.Kind);
                    if (queuedKind.HasValue)
                    {
                        WeatherKind queued = queuedKind.Value;
                        queuedKind = null;
                        BeginTransition(queued);
                    }
                }
            }

            lightningClock += dt * (3.5f + current.WindMps * .08f);
            BuildState(dt);
            Changed?.Invoke(State);
        }

        /// <summary>Immediately applies a realistic preset, as used by the admin menu.</summary>
        public void Force(WeatherKind kind)
            => Force(kind, currentDay, currentTimeOfDay);

        /// <summary>Immediately applies a realistic preset at the supplied world time.</summary>
        public void Force(WeatherKind kind, int day, float timeOfDay)
        {
            currentDay = day;
            currentTimeOfDay = Math.Clamp(timeOfDay, 0f, 1f);
            current = CreateRegime(kind);
            next = current;
            queuedKind = null;
            transitioning = false;
            transitionProgress = 1f;
            regimeTimeRemaining = GetRegimeDuration(kind);
            BuildState();
            Changed?.Invoke(State);
        }

        /// <summary>Starts a visible transition to the next plausible weather regime.</summary>
        public void AdvanceCycle(int day, float timeOfDay = .5f)
        {
            currentDay = day;
            currentTimeOfDay = Math.Clamp(timeOfDay, 0f, 1f);
            WeatherKind selected = SelectNextRegime(currentDay, currentTimeOfDay);
            if (transitioning)
            {
                // Keep the current visual blend intact. The requested regime starts
                // only after the active transition reaches its endpoint.
                queuedKind = selected;
            }
            else
            {
                BeginTransition(selected, 20f);
            }
            BuildState();
            Changed?.Invoke(State);
        }

        /// <summary>
        /// Re-evaluates the current regime after a time change without advancing the weather cell.
        /// </summary>
        public void RefreshTime(int day, float timeOfDay)
        {
            currentDay = day;
            currentTimeOfDay = Math.Clamp(timeOfDay, 0f, 1f);
            BuildState();
            Changed?.Invoke(State);
        }

        /// <summary>
        /// Advances only the continuous environmental effects of a manually selected
        /// regime. The categorical regime and its transition clock remain frozen.
        /// </summary>
        public void TickManual(float dt, int day, float timeOfDay, float precipitation, WeatherKind kind)
        {
            dt = MathF.Max(0f, dt);
            currentDay = day;
            currentTimeOfDay = Math.Clamp(timeOfDay, 0f, 1f);
            if (current.Kind != kind)
            {
                current = CreateRegime(kind);
                next = current;
                transitioning = false;
                transitionProgress = 1f;
            }
            current.Precipitation = Math.Clamp(precipitation, 0f, 1f);
            next = current;
            lightningClock += dt * (3.5f + current.WindMps * .08f);
            BuildState(dt);
            Changed?.Invoke(State);
        }

        /// <summary>Restores a saved weather regime and its measured values.</summary>
        public void RestoreState(WeatherState state, int day, float timeOfDay)
        {
            currentDay = day;
            currentTimeOfDay = Math.Clamp(timeOfDay, 0f, 1f);
            WeatherKind restoredKind = Enum.IsDefined(typeof(WeatherKind), state.Kind)
                ? state.Kind
                : WeatherKind.Clear;
            current = CreateRegime(restoredKind);
            bool hasValidMeasurements = IsFinite(state.TemperatureC) &&
                state.TemperatureC >= -80f && state.TemperatureC <= 65f &&
                state.Humidity >= 0f && state.Humidity <= 1f &&
                state.PressureHpa >= 500f && state.PressureHpa <= 1100f &&
                state.WindMps >= 0f && state.WindMps <= 80f && IsFinite(state.WindDirection) &&
                state.Cloudiness >= 0f && state.Cloudiness <= 1f &&
                state.Precipitation >= 0f && state.Precipitation <= 1f &&
                state.VisibilityMeters >= 40f && state.VisibilityMeters <= 3500f &&
                state.Wetness >= 0f && state.Wetness <= 1f &&
                state.Radiation >= 0f && state.Radiation <= 1f &&
                state.LightningEnergy >= 0f && state.LightningEnergy <= 1f;
            if (hasValidMeasurements)
            {
                current.Humidity = state.Humidity;
                current.PressureHpa = state.PressureHpa;
                current.WindMps = state.WindMps;
                current.WindDirection = state.WindDirection;
                current.Cloudiness = state.Cloudiness;
                current.Precipitation = state.Precipitation;
                current.VisibilityMeters = state.VisibilityMeters;
                current.Radiation = state.Radiation;
                // Start the restored flash envelope at its peak, then let it pulse naturally.
                lightningClock = MathF.PI * .5f;
                current.LightningEnergy = state.LightningEnergy;
                current.TemperatureOffsetC = state.TemperatureC - CalculateBaselineTemperature(currentDay, currentTimeOfDay);
            }
            next = current;
            queuedKind = null;
            transitioning = false;
            transitionProgress = 1f;
            regimeTimeRemaining = GetRegimeDuration(current.Kind);
            surfaceWetness = hasValidMeasurements ? state.Wetness : 0f;
            BuildState();
            Changed?.Invoke(State);
        }

        private void BeginTransition(WeatherKind kind, float duration = 0f)
        {
            next = CreateRegime(kind);
            transitioning = true;
            transitionProgress = 0f;
            transitionDuration = duration > 0f ? duration : GetTransitionDuration(kind);
        }

        private WeatherKind SelectNextRegime(int day, float timeOfDay)
        {
            float roll = random.NextFloat();
            bool cold = State.TemperatureC < 1.5f;
            bool fogWindow = timeOfDay < .34f || timeOfDay > .76f;
            bool stormWindow = timeOfDay > .28f && timeOfDay < .72f;

            switch (current.Kind)
            {
                case WeatherKind.Clear:
                    if (fogWindow && roll < .12f) return WeatherKind.Fog;
                    return roll < .72f ? WeatherKind.Cloudy : WeatherKind.Clear;

                case WeatherKind.Cloudy:
                    if (day > 18 && roll < .04f) return WeatherKind.RadiationStorm;
                    if (day > 12 && roll < .10f) return WeatherKind.AcidRain;
                    if (cold && roll < .38f) return WeatherKind.Snow;
                    if (!cold && roll < .42f) return WeatherKind.Rain;
                    if (fogWindow && roll < .52f) return WeatherKind.Fog;
                    return roll < .84f ? WeatherKind.Cloudy : WeatherKind.Clear;

                case WeatherKind.Rain:
                    if (cold)
                    {
                        if (roll < .25f) return WeatherKind.Snow;
                        if (roll < .55f) return WeatherKind.Cloudy;
                        if (roll < .80f) return WeatherKind.Rain;
                        return fogWindow ? WeatherKind.Fog : WeatherKind.Cloudy;
                    }
                    if (day > 18 && roll < .05f) return WeatherKind.RadiationStorm;
                    if (day > 12 && roll < .13f) return WeatherKind.AcidRain;
                    if (stormWindow && roll < .28f) return WeatherKind.Storm;
                    if (roll < .52f) return WeatherKind.Rain;
                    if (roll < .80f) return WeatherKind.Cloudy;
                    return fogWindow ? WeatherKind.Fog : WeatherKind.Cloudy;

                case WeatherKind.Storm:
                    if (cold && roll < .30f) return WeatherKind.Snow;
                    if (roll < .48f) return WeatherKind.Rain;
                    if (roll < .82f) return WeatherKind.Cloudy;
                    return WeatherKind.Clear;

                case WeatherKind.Fog:
                    if (roll < .52f) return WeatherKind.Cloudy;
                    if (roll < .82f) return WeatherKind.Clear;
                    if (cold) return WeatherKind.Snow;
                    // Radiation fog forms during the cold night/early-morning window.
                    return WeatherKind.Cloudy;

                case WeatherKind.Snow:
                    if (!cold && stormWindow && roll < .08f) return WeatherKind.Storm;
                    if (roll < .38f) return WeatherKind.Snow;
                    if (roll < .74f) return WeatherKind.Cloudy;
                    return WeatherKind.Clear;

                case WeatherKind.AcidRain:
                    if (day > 18 && roll < .18f) return WeatherKind.RadiationStorm;
                    if (roll < .48f) return WeatherKind.AcidRain;
                    if (roll < .78f) return WeatherKind.Rain;
                    return WeatherKind.Cloudy;

                case WeatherKind.RadiationStorm:
                    if (day > 18 && roll < .22f) return WeatherKind.AcidRain;
                    if (roll < .55f) return WeatherKind.RadiationStorm;
                    if (roll < .85f) return WeatherKind.Cloudy;
                    return WeatherKind.Clear;

                default:
                    return WeatherKind.Cloudy;
            }
        }

        private WeatherRegime CreateRegime(WeatherKind kind)
        {
            WeatherRegime regime = new WeatherRegime
            {
                Kind = kind,
                WindDirection = random.Range(0f, 360f)
            };

            switch (kind)
            {
                case WeatherKind.Clear:
                    regime.TemperatureOffsetC = 0f;
                    regime.Humidity = .42f;
                    regime.PressureHpa = 1022f;
                    regime.WindMps = 2.4f;
                    regime.Cloudiness = .08f;
                    regime.Precipitation = 0f;
                    regime.VisibilityMeters = 3200f;
                    break;

                case WeatherKind.Cloudy:
                    regime.TemperatureOffsetC = -1.2f;
                    regime.Humidity = .64f;
                    regime.PressureHpa = 1015f;
                    regime.WindMps = 4.8f;
                    regime.Cloudiness = .72f;
                    regime.Precipitation = 0f;
                    regime.VisibilityMeters = 2400f;
                    break;

                case WeatherKind.Rain:
                    regime.TemperatureOffsetC = -2.8f;
                    regime.Humidity = .91f;
                    regime.PressureHpa = 1003f;
                    regime.WindMps = 8.5f;
                    regime.Cloudiness = .94f;
                    regime.Precipitation = .58f;
                    regime.VisibilityMeters = 780f;
                    break;

                case WeatherKind.Storm:
                    regime.TemperatureOffsetC = -3.8f;
                    regime.Humidity = .97f;
                    regime.PressureHpa = 985f;
                    regime.WindMps = 19f;
                    regime.Cloudiness = .99f;
                    regime.Precipitation = .92f;
                    regime.VisibilityMeters = 320f;
                    regime.LightningEnergy = 1f;
                    break;

                case WeatherKind.Fog:
                    regime.TemperatureOffsetC = -1.8f;
                    regime.Humidity = .99f;
                    regime.PressureHpa = 1016f;
                    regime.WindMps = 1.1f;
                    regime.Cloudiness = .52f;
                    regime.Precipitation = 0f;
                    regime.VisibilityMeters = 75f;
                    break;

                case WeatherKind.Snow:
                    regime.TemperatureOffsetC = -10f;
                    regime.Humidity = .84f;
                    regime.PressureHpa = 1007f;
                    regime.WindMps = 6.2f;
                    regime.Cloudiness = .91f;
                    regime.Precipitation = .48f;
                    regime.VisibilityMeters = 460f;
                    break;

                case WeatherKind.AcidRain:
                    regime.TemperatureOffsetC = -2.5f;
                    regime.Humidity = .94f;
                    regime.PressureHpa = 997f;
                    regime.WindMps = 11f;
                    regime.Cloudiness = .98f;
                    regime.Precipitation = .72f;
                    regime.VisibilityMeters = 560f;
                    regime.Radiation = .14f;
                    break;

                case WeatherKind.RadiationStorm:
                    regime.TemperatureOffsetC = -3.2f;
                    regime.Humidity = .74f;
                    regime.PressureHpa = 1001f;
                    regime.WindMps = 14f;
                    regime.Cloudiness = .88f;
                    regime.Precipitation = .14f;
                    regime.VisibilityMeters = 400f;
                    regime.Radiation = .82f;
                    regime.LightningEnergy = .15f;
                    break;
            }

            return regime;
        }

        private void BuildState(float deltaSeconds = 0f)
        {
            float blend = transitioning ? SmoothStep(transitionProgress) : 1f;
            float baselineTemperature = CalculateBaselineTemperature(currentDay, currentTimeOfDay);
            float temperature = Lerp(EvaluateTemperature(current, baselineTemperature), EvaluateTemperature(next, baselineTemperature), blend);
            float precipitation = Lerp(current.Precipitation, next.Precipitation, blend);
            WeatherKind kind = ResolveKind(blend, precipitation, temperature);

            UpdateSurfaceWetness(precipitation, temperature, kind, deltaSeconds);

            float lightningBase = Lerp(current.LightningEnergy, next.LightningEnergy, blend);
            float lightningPulse = CalculateLightningPulse();

            State = new WeatherState
            {
                Kind = kind,
                TemperatureC = temperature,
                Humidity = Lerp(current.Humidity, next.Humidity, blend),
                PressureHpa = Lerp(current.PressureHpa, next.PressureHpa, blend),
                WindMps = Lerp(current.WindMps, next.WindMps, blend),
                WindDirection = LerpAngle(current.WindDirection, next.WindDirection, blend),
                Cloudiness = Lerp(current.Cloudiness, next.Cloudiness, blend),
                Precipitation = precipitation,
                VisibilityMeters = Lerp(current.VisibilityMeters, next.VisibilityMeters, blend),
                Wetness = surfaceWetness,
                Radiation = Lerp(current.Radiation, next.Radiation, blend),
                FrontProgress = transitioning ? transitionProgress : 1f,
                LightningEnergy = lightningBase * lightningPulse
            };
        }

        private void UpdateSurfaceWetness(float precipitation, float temperature, WeatherKind kind, float deltaSeconds)
        {
            float effectiveRain = precipitation * (kind == WeatherKind.Snow ? .35f : 1f);
            if (effectiveRain > .01f)
            {
                surfaceWetness += effectiveRain * .012f * deltaSeconds;
            }
            else if (kind == WeatherKind.Fog)
            {
                surfaceWetness += .00025f * deltaSeconds;
            }
            else
            {
                float dryingRate = .003f + MathF.Max(0f, temperature - 10f) * .00012f;
                surfaceWetness -= dryingRate * deltaSeconds;
            }

            surfaceWetness = Math.Clamp(surfaceWetness, 0f, 1f);
        }

        private WeatherKind ResolveKind(float blend, float precipitation, float temperature)
        {
            // Liquid and frozen precipitation change phase at the freezing point,
            // not at an arbitrary animation threshold.
            if (current.Kind == WeatherKind.Snow && next.Kind == WeatherKind.Rain)
                return temperature <= .5f ? WeatherKind.Snow : WeatherKind.Rain;
            if (current.Kind == WeatherKind.Rain && next.Kind == WeatherKind.Snow)
                return temperature <= .5f ? WeatherKind.Snow : WeatherKind.Rain;

            if (current.Kind == WeatherKind.Snow && next.Kind != WeatherKind.Rain && precipitation > .02f)
                return WeatherKind.Snow;
            if (next.Kind == WeatherKind.Snow && current.Kind != WeatherKind.Rain &&
                precipitation > .02f && temperature <= .5f)
                return WeatherKind.Snow;

            return blend < .5f ? current.Kind : next.Kind;
        }

        private static float EvaluateTemperature(WeatherRegime regime, float baselineTemperature)
        {
            float temperature = baselineTemperature + regime.TemperatureOffsetC;
            if (regime.Kind == WeatherKind.Snow) return MathF.Min(temperature, .5f);
            if (regime.Kind == WeatherKind.Rain || regime.Kind == WeatherKind.Storm || regime.Kind == WeatherKind.AcidRain)
                return MathF.Max(temperature, 1f);
            return temperature;
        }

        private float GetRegimeDuration(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Clear: return random.Range(300f, 600f);
                case WeatherKind.Cloudy: return random.Range(240f, 480f);
                case WeatherKind.Rain: return random.Range(180f, 420f);
                case WeatherKind.Storm: return random.Range(120f, 300f);
                case WeatherKind.Fog: return random.Range(150f, 330f);
                case WeatherKind.Snow: return random.Range(240f, 480f);
                case WeatherKind.AcidRain: return random.Range(120f, 300f);
                case WeatherKind.RadiationStorm: return random.Range(90f, 240f);
                default: return random.Range(240f, 480f);
            }
        }

        private static float GetTransitionDuration(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Clear: return 65f;
                case WeatherKind.Cloudy: return 50f;
                case WeatherKind.Rain: return 40f;
                case WeatherKind.Storm: return 25f;
                case WeatherKind.Fog: return 45f;
                case WeatherKind.Snow: return 60f;
                case WeatherKind.AcidRain: return 35f;
                case WeatherKind.RadiationStorm: return 30f;
                default: return 45f;
            }
        }

        private float CalculateLightningPulse() => .72f + .28f * MathF.Abs(MathF.Sin(lightningClock));

        private static float CalculateBaselineTemperature(int day, float timeOfDay)
        {
            float dayInSeason = PositiveModulo(day - 1, 30) / 30f;
            float seasonalOffset = 8f * MathF.Sin(dayInSeason * MathF.PI * 2f);
            float diurnalOffset = 4.5f * MathF.Sin((timeOfDay - .25f) * MathF.PI * 2f);
            return 12f + seasonalOffset + diurnalOffset;
        }

        private static int PositiveModulo(int value, int modulus)
        {
            int result = value % modulus;
            return result < 0 ? result + modulus : result;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float LerpAngle(float a, float b, float t)
        {
            float delta = (b - a + 540f) % 360f - 180f;
            return (a + delta * t + 360f) % 360f;
        }

        private static float SmoothStep(float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}


namespace DuskFeatures.Weather
{
    public static class WeatherStateExtensions
    {
        public static WeatherState Lerp(this WeatherState a, WeatherState b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return new WeatherState
            {
                Kind = t < .5f ? a.Kind : b.Kind,
                TemperatureC = a.TemperatureC + (b.TemperatureC - a.TemperatureC) * t,
                Humidity = a.Humidity + (b.Humidity - a.Humidity) * t,
                PressureHpa = a.PressureHpa + (b.PressureHpa - a.PressureHpa) * t,
                WindMps = a.WindMps + (b.WindMps - a.WindMps) * t,
                WindDirection = LerpAngle(a.WindDirection, b.WindDirection, t),
                Cloudiness = a.Cloudiness + (b.Cloudiness - a.Cloudiness) * t,
                Precipitation = a.Precipitation + (b.Precipitation - a.Precipitation) * t,
                VisibilityMeters = a.VisibilityMeters + (b.VisibilityMeters - a.VisibilityMeters) * t,
                Wetness = a.Wetness + (b.Wetness - a.Wetness) * t,
                Radiation = a.Radiation + (b.Radiation - a.Radiation) * t,
                FrontProgress = t,
                LightningEnergy = a.LightningEnergy + (b.LightningEnergy - a.LightningEnergy) * t
            };
        }

        private static float LerpAngle(float a, float b, float t)
        {
            float delta = (b - a + 540f) % 360f - 180f;
            return (a + delta * t + 360f) % 360f;
        }
    }
}
