using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using UnityEngine;

namespace DuskFeatures.Weather
{
    public readonly struct DuskSolarState
    {
        public readonly Vector3 sunDirection;
        public readonly float elevationDegrees;
        public readonly float azimuthDegrees;
        public readonly float intensity;
        public readonly Color color;

        public DuskSolarState(Vector3 sunDirection, float elevationDegrees, float azimuthDegrees, float intensity, Color color)
        {
            this.sunDirection = sunDirection;
            this.elevationDegrees = elevationDegrees;
            this.azimuthDegrees = azimuthDegrees;
            this.intensity = intensity;
            this.color = color;
        }
    }

    /// <summary>Deterministic 24-hour solar curve shared by local and remote clients.</summary>
    public sealed class DuskSolarCycle
    {
        public const float SunriseMinute = 330f;
        public const float SolarNoonMinute = 720f;
        public const float SunsetMinute = 1110f;
        public const float MaximumElevationDegrees = 68f;

        public DuskSolarState Evaluate(DuskGameClock clock, float cloudiness = 0f)
        {
            float minute = Mathf.Repeat(clock.MinuteOfDay, 1440f);
            bool daytime = minute > SunriseMinute && minute < SunsetMinute;
            float dayProgress = Mathf.InverseLerp(SunriseMinute, SunsetMinute, minute);
            float elevation = daytime ? Mathf.Sin(dayProgress * Mathf.PI) * MaximumElevationDegrees : -12f;
            float azimuth = Mathf.Lerp(65f, 295f, dayProgress);
            Vector3 direction = Direction(elevation, azimuth);

            float horizon = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-3f, 22f, elevation));
            float daylightArc = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(dayProgress * Mathf.PI)), .75f);
            float clearIntensity = daytime ? Mathf.Lerp(.15f, 3.25f, daylightArc) : 0f;
            float cloudTransmission = Mathf.Lerp(1f, .18f, Mathf.Clamp01(cloudiness));
            float intensity = clearIntensity * cloudTransmission;

            Color night = new Color(.18f, .24f, .38f);
            Color dawn = new Color(1f, .42f, .16f);
            Color noon = new Color(1f, .91f, .76f);
            Color color = daytime ? Color.Lerp(dawn, noon, horizon) : night;
            if (cloudiness > 0f) color = Color.Lerp(color, new Color(.48f, .52f, .57f), cloudiness * .48f);

            return new DuskSolarState(direction, elevation, azimuth, intensity, color);
        }

        private static Vector3 Direction(float elevation, float azimuth)
        {
            float elevationRadians = elevation * Mathf.Deg2Rad;
            float azimuthRadians = azimuth * Mathf.Deg2Rad;
            float horizontal = Mathf.Cos(elevationRadians);
            return new Vector3(
                Mathf.Sin(azimuthRadians) * horizontal,
                Mathf.Sin(elevationRadians),
                Mathf.Cos(azimuthRadians) * horizontal).normalized;
        }
    }
}


