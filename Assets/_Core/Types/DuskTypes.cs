using System;

namespace DuskCore.Types
{
    public enum WeatherKind { Clear, Cloudy, Rain, Storm, Fog, Snow, AcidRain, RadiationStorm }
    public enum BiomeKind { Meadow, Forest, Wetland, Scrub, Ruins, Industrial, Ashland, Highlands }
    public enum ThreatKind { Wander, Investigate, Chase, Attack, Flee, Stunned }
    public enum ResourceKind { Water, Food, Wood, Stone, Scrap, Fuel, Medicine, Parts, Ammunition, Fiber, Herb, Filter }
    public enum DuskSurvivalActionKind { DrinkWater, EatFood, BuildCampfire, FeedCampfire, CraftMedicine, CraftBandage, CraftWaterFilter, RepairTools, UseMedicine, Rest }
    public enum DuskNeedStage { Stable, Watch, Critical, Emergency }

    /// <summary>Shared weapon limits used by gameplay, networking, and validation.</summary>
    public static class DuskWeaponContract
    {
        public const int MagazineCapacity = 30;
        public const int MaximumReserveAmmunition = 9999;
        public const float ReloadDurationSeconds = 2.15f;
        public const float BaseDamage = 34f;
        public const float HeadshotMultiplier = 1.75f;
        public const float MaximumDamage = 100f;
        public const float MaximumReloadSeconds = 10f;
    }

    [Serializable]
    public struct DuskGameClock
    {
        public int Day;
        public float MinuteOfDay;
        public long ElapsedSeconds;

        public float Normalized => Mathf01(MinuteOfDay / 1440f);
        public bool IsNight => IsFinite(MinuteOfDay) && (MinuteOfDay < 300f || MinuteOfDay >= 1200f);

        public static DuskGameClock Start(int day = 1, float minute = 480f)
            => new DuskGameClock
            {
                Day = System.Math.Max(1, day),
                MinuteOfDay = IsFinite(minute) ? WrapMinutes(minute) : 480f,
                ElapsedSeconds = 0
            };

        public DuskGameClock Advance(float realSeconds, float minutesPerRealSecond)
        {
            float safeSeconds = IsFinite(realSeconds) ? MathF.Max(0f, realSeconds) : 0f;
            float safeRate = IsFinite(minutesPerRealSecond) ? MathF.Max(0f, minutesPerRealSecond) : 0f;
            ElapsedSeconds = System.Math.Max(0L, ElapsedSeconds + (long)safeSeconds);
            MinuteOfDay = IsFinite(MinuteOfDay) ? MinuteOfDay : 480f;
            Day = System.Math.Max(1, Day);
            MinuteOfDay += safeSeconds * safeRate;
            while (MinuteOfDay >= 1440f) { MinuteOfDay -= 1440f; Day++; }
            while (MinuteOfDay < 0f) { MinuteOfDay += 1440f; Day--; }
            return this;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static float WrapMinutes(float value)
        {
            float wrapped = value % 1440f;
            return wrapped < 0f ? wrapped + 1440f : wrapped;
        }

        private static float Mathf01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }

    [Serializable]
    public struct WeatherState
    {
        public WeatherKind Kind;
        public float TemperatureC;
        public float Humidity;
        public float PressureHpa;
        public float WindMps;
        public float WindDirection;
        public float Cloudiness;
        public float Precipitation;
        public float VisibilityMeters;
        public float Wetness;
        public float Radiation;
        public float FrontProgress;
        public float LightningEnergy;
    }

    [Serializable]
    public struct DuskPlayerState
    {
        public string PlayerId;
        public string DisplayName;
        public float Health;
        public float Hunger;
        public float Thirst;
        public float Stamina;
        public float Fatigue;
        public float Temperature;
        public float Radiation;
        public float Morale;
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
    }

    [Serializable]
    public struct DuskInventoryEntry
    {
        public ResourceKind Kind;
        public int Amount;
    }

    [Serializable]
    public struct DuskCampfireState
    {
        public float X;
        public float Y;
        public float Z;
        public float FuelSeconds;
    }

    [Serializable]
    public struct DuskWorldSnapshot
    {
        public int SchemaVersion;
        public uint Seed;
        public DuskGameClock Clock;
        public WeatherState Weather;
        public int ActiveAnomalies;
        public long LastSaveUnixSeconds;
        // Null means a pre-v3 save: keep the starter inventory. An empty array
        // is a real, saved empty inventory and must not be refilled on load.
        public DuskInventoryEntry[] Inventory;
        public DuskCampfireState[] Campfires;
    }
}
