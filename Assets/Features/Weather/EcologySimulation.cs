using System;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Math;

namespace DuskFeatures.Weather
{
    public sealed class EcologySimulation
    {
        private readonly DuskRandom random;
        private float biomass = .72f;
        private float wildlife = .68f;
        private float plantHealth = .8f;
        private float regenerationTimer;

        public float Biomass => biomass;
        public float Wildlife => wildlife;
        public float PlantHealth => plantHealth;
        public event Action<float, float, float> Changed;

        public EcologySimulation(uint seed)
        {
            random = new DuskRandom(seed ^ 0x7F4A7C15u);
        }

        public void Tick(float dt, WeatherState weather, int day, int nearbyThreats)
        {
            dt = MathF.Max(0f, dt);
            float moisture = Math.Clamp(weather.Humidity * .7f + weather.Precipitation * .6f, 0f, 1.4f);
            float temperatureStress = Math.Clamp(MathF.Abs(weather.TemperatureC - 17f) / 28f, 0f, 1f);
            float harvestPressure = Math.Clamp(nearbyThreats / 12f, 0f, .7f);
            plantHealth = Math.Clamp(plantHealth + dt * ((moisture - .52f) * .035f - temperatureStress * .015f - harvestPressure * .02f), .05f, 1f);
            biomass = Math.Clamp(biomass + dt * ((plantHealth - .45f) * .012f - harvestPressure * .025f), .02f, 1f);
            regenerationTimer += dt;
            if (regenerationTimer >= 60f)
            {
                regenerationTimer -= 60f;
                float nightBonus = day > 0 ? 1.08f : 1f;
                wildlife = Math.Clamp(wildlife + (float)((random.NextFloat() - .48f) * .035f * nightBonus), .05f, 1f);
            }
            Changed?.Invoke(biomass, wildlife, plantHealth);
        }

        public float ResourceDensity(ResourceKind kind, BiomeKind biome) => kind switch
        {
            ResourceKind.Wood => biome == BiomeKind.Forest ? .85f : biome == BiomeKind.Scrub ? .35f : .12f,
            ResourceKind.Fiber => biome == BiomeKind.Meadow ? .7f : biome == BiomeKind.Wetland ? .8f : .25f,
            ResourceKind.Herb => biome == BiomeKind.Meadow ? .6f : biome == BiomeKind.Forest ? .45f : .15f,
            ResourceKind.Water => biome == BiomeKind.Wetland ? .95f : .3f,
            ResourceKind.Stone => biome == BiomeKind.Highlands ? .85f : biome == BiomeKind.Ruins ? .55f : .2f,
            ResourceKind.Scrap => biome == BiomeKind.Industrial ? .9f : biome == BiomeKind.Ruins ? .7f : .12f,
            ResourceKind.Fuel => biome == BiomeKind.Industrial ? .65f : .2f,
            ResourceKind.Parts => biome == BiomeKind.Industrial ? .8f : .15f,
            ResourceKind.Food => biome == BiomeKind.Meadow ? .6f : biome == BiomeKind.Wetland ? .45f : .25f,
            _ => .3f
        };
    }
}


