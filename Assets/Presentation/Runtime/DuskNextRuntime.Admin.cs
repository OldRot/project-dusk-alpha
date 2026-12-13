using System;
using System.Collections.Generic;
using System.Linq;
using DuskCore.Types;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Runtime;
using DuskInfrastructure.Networking;
using DuskFeatures;
using DuskFeatures.Weather;
using DuskFeatures.Combat;
using DuskFeatures.World;
using DuskPresentation.Menus;
using DuskPresentation;
using Mirror;
using UnityEngine;

namespace DuskInfrastructure.Runtime
{
    public sealed partial class DuskNextRuntime
    {
        public bool SetAdminFreezeTime(bool frozen)
        {
            if (!CanAdministerTime)
            {
                Debug.LogWarning("[DuskNext] Only the host can freeze authoritative time.");
                return false;
            }
            AdminFreezeTime = frozen;
            return true;
        }

        public void SetAdminTimeOfDay(float minuteOfDay)
        {
            if (!CanAdministerTime)
            {
                Debug.LogWarning("[DuskNext] Only the host can change authoritative time.");
                return;
            }
            if (!IsFinite(minuteOfDay))
            {
                Debug.LogWarning("[DuskNext] Invalid authoritative time value.");
                return;
            }
            Clock = new DuskGameClock
            {
                Day = Clock.Day,
                MinuteOfDay = Mathf.Repeat(minuteOfDay, 1440f),
                ElapsedSeconds = Clock.ElapsedSeconds
            };

            if (weatherSimulation != null)
            {
                if (AdminWeatherOverride && hasAdminWeatherState)
                {
                    weatherSimulation.TickManual(0f, Clock.Day, Clock.Normalized,
                        adminWeatherState.Precipitation, adminWeatherState.Kind);
                    adminWeatherState.TemperatureC = weatherSimulation.State.TemperatureC;
                    adminWeatherState.Wetness = weatherSimulation.State.Wetness;
                    adminWeatherState.LightningEnergy = weatherSimulation.State.LightningEnergy;
                    Weather = adminWeatherState;
                }
                else
                {
                    weatherSimulation.RefreshTime(Clock.Day, Clock.Normalized);
                    Weather = weatherSimulation.State;
                }
            }

            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        /// <summary>Triggers a complete realistic weather regime from the admin menu.</summary>
        public void SetAdminWeather(WeatherKind kind)
        {
            if (!Enum.IsDefined(typeof(WeatherKind), kind))
            {
                Debug.LogWarning("[DuskNext] Invalid authoritative weather regime.");
                return;
            }
            if (!CanAdministerWeather)
            {
                Debug.LogWarning("[DuskNext] Only the host can change authoritative weather.");
                return;
            }
            AdminWeatherOverride = true;
            if (weatherSimulation != null)
                weatherSimulation.Force(kind, Clock.Day, Clock.Normalized);

            Weather = weatherSimulation != null ? weatherSimulation.State : Weather;
            adminWeatherState = Weather;
            hasAdminWeatherState = true;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        /// <summary>Tunes the active manual regime without replacing its other weather values.</summary>
        public void SetAdminWeather(WeatherKind kind, float cloudiness, float precipitation, float windMps, float visibilityMeters)
        {
            if (!Enum.IsDefined(typeof(WeatherKind), kind))
            {
                Debug.LogWarning("[DuskNext] Invalid authoritative weather regime.");
                return;
            }
            if (!IsFinite(cloudiness) || !IsFinite(precipitation) || !IsFinite(windMps) || !IsFinite(visibilityMeters))
            {
                Debug.LogWarning("[DuskNext] Invalid authoritative weather measurement.");
                return;
            }
            if (!CanAdministerWeather)
            {
                Debug.LogWarning("[DuskNext] Only the host can change authoritative weather.");
                return;
            }
            WeatherState next;
            if (!AdminWeatherOverride || !hasAdminWeatherState || adminWeatherState.Kind != kind)
            {
                AdminWeatherOverride = true;
                if (weatherSimulation != null)
                    weatherSimulation.Force(kind, Clock.Day, Clock.Normalized);
                next = weatherSimulation != null ? weatherSimulation.State : Weather;
            }
            else
            {
                next = adminWeatherState;
            }

            next.Kind = kind;
            next.Cloudiness = Mathf.Clamp01(cloudiness);
            next.Precipitation = Mathf.Clamp01(precipitation);
            next.WindMps = Mathf.Max(0f, windMps);
            next.VisibilityMeters = Mathf.Clamp(visibilityMeters, 40f, 3500f);
            ConstrainAdminWeather(ref next, kind);
            Weather = next;
            adminWeatherState = next;
            hasAdminWeatherState = true;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        public void ClearAdminWeatherOverride()
        {
            if (!CanAdministerWeather)
            {
                Debug.LogWarning("[DuskNext] Only the host can resume authoritative weather.");
                return;
            }
            AdminWeatherOverride = false;
            hasAdminWeatherState = false;
            if (weatherSimulation != null) Weather = weatherSimulation.State;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        public void AdvanceWeatherCycle()
        {
            if (!CanAdministerWeather)
            {
                Debug.LogWarning("[DuskNext] Only the host can advance authoritative weather.");
                return;
            }
            AdminWeatherOverride = false;
            hasAdminWeatherState = false;
            if (weatherSimulation != null)
            {
                weatherSimulation.AdvanceCycle(Clock.Day, Clock.Normalized);
                Weather = weatherSimulation.State;
            }
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            StateChanged?.Invoke(Clock, Weather);
        }

        private static void ConstrainAdminWeather(ref WeatherState state, WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Clear:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, 0f, .25f);
                    state.Precipitation = 0f;
                    state.WindMps = Mathf.Clamp(state.WindMps, 0f, 6f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 2000f, 3500f);
                    break;
                case WeatherKind.Cloudy:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .35f, .9f);
                    state.Precipitation = 0f;
                    state.WindMps = Mathf.Clamp(state.WindMps, 0f, 10f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 1200f, 3500f);
                    break;
                case WeatherKind.Rain:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .7f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, .2f, 1f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 2f, 16f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 300f, 1400f);
                    break;
                case WeatherKind.Storm:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .9f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, .6f, 1f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 8f, 30f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 100f, 600f);
                    break;
                case WeatherKind.Fog:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .2f, .8f);
                    state.Precipitation = 0f;
                    state.WindMps = Mathf.Clamp(state.WindMps, 0f, 3f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 40f, 200f);
                    break;
                case WeatherKind.Snow:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .65f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, .15f, 1f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 1f, 14f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 150f, 900f);
                    break;
                case WeatherKind.AcidRain:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .8f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, .25f, 1f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 3f, 20f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 200f, 1200f);
                    break;
                case WeatherKind.RadiationStorm:
                    state.Cloudiness = Mathf.Clamp(state.Cloudiness, .6f, 1f);
                    state.Precipitation = Mathf.Clamp(state.Precipitation, 0f, .35f);
                    state.WindMps = Mathf.Clamp(state.WindMps, 5f, 25f);
                    state.VisibilityMeters = Mathf.Clamp(state.VisibilityMeters, 100f, 800f);
                    break;
            }
        }
    }
}
