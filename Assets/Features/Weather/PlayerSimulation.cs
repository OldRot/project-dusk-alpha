using System;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using UnityEngine;

namespace DuskFeatures.Weather
{
    /// <summary>Authoritative, deterministic survival vitals for one player connection.</summary>
    public sealed class PlayerSimulation
    {
        public const float SprintActivityThreshold = .72f;
        public const float SprintStaminaDrainPerSecond = 14.5f;
        public const float WalkingStaminaDrainPerSecond = 3.5f;
        public const float RestingStaminaRecoveryPerSecond = 9.5f;

        public DuskPlayerState State { get; private set; }
        public DuskNeedStage NeedStage => EvaluateNeedStage(State);
        public event Action<DuskPlayerState> Changed;

        public PlayerSimulation(string playerId, string displayName)
        {
            State = new DuskPlayerState
            {
                PlayerId = playerId ?? "local",
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Dusk Survivor" : displayName.Trim(),
                Health = 100f, Hunger = 100f, Thirst = 100f, Stamina = 100f, Fatigue = 0f,
                Temperature = 37f, Radiation = 0f, Morale = 70f
            };
        }

        public void RestoreState(DuskPlayerState restored)
        {
            DuskPlayerState state = State;
            state.PlayerId = string.IsNullOrWhiteSpace(restored.PlayerId) ? state.PlayerId : restored.PlayerId.Trim();
            state.DisplayName = string.IsNullOrWhiteSpace(restored.DisplayName) ? state.DisplayName : restored.DisplayName.Trim();
            state.Health = Math.Clamp(Finite(restored.Health, state.Health), 0f, 100f);
            state.Hunger = Math.Clamp(Finite(restored.Hunger, state.Hunger), 0f, 100f);
            state.Thirst = Math.Clamp(Finite(restored.Thirst, state.Thirst), 0f, 100f);
            state.Stamina = Math.Clamp(Finite(restored.Stamina, state.Stamina), 0f, 100f);
            state.Fatigue = Math.Clamp(Finite(restored.Fatigue, state.Fatigue), 0f, 100f);
            state.Temperature = Math.Clamp(Finite(restored.Temperature, state.Temperature), 20f, 50f);
            state.Radiation = Math.Clamp(Finite(restored.Radiation, state.Radiation), 0f, 100f);
            state.Morale = Math.Clamp(Finite(restored.Morale, state.Morale), 0f, 100f);
            state.X = Finite(restored.X, state.X);
            state.Y = Finite(restored.Y, state.Y);
            state.Z = Finite(restored.Z, state.Z);
            state.Yaw = Mathf.Repeat(Finite(restored.Yaw, state.Yaw), 360f);
            State = state;
            Changed?.Invoke(State);
        }

        public void Tick(float dt, WeatherState weather, float activity, float shelterQuality, float nearbyThreats)
        {
            dt = Finite(MathF.Max(0f, dt), 0f);
            float effort = Math.Clamp(Finite(activity, 0f), 0f, 2f);
            float temperature = Finite(weather.TemperatureC, 12f);
            float radiation = Math.Clamp(Finite(weather.Radiation, 0f), 0f, 1f);
            float shelter = Math.Clamp(Finite(shelterQuality, 0f), 0f, 1f);
            float threats = Math.Clamp(Finite(nearbyThreats, 0f), 0f, 16f);
            bool sprinting = effort >= SprintActivityThreshold;
            float hungerRate = .11f + effort * .12f;
            float thirstRate = .16f + effort * .17f + Math.Max(0f, temperature - 24f) * .012f;
            float radiationRate = radiation * .055f * Math.Clamp(1f - shelter * .35f, .35f, 1f);
            float thermalDelta = temperature - (12f + shelter * 8f);
            float targetTemperature = 37f + Math.Clamp(thermalDelta, -12f, 12f) * .22f;
            DuskPlayerState state = State;
            state.Temperature += (targetTemperature - state.Temperature) * dt * .018f;
            state.Hunger = Math.Clamp(state.Hunger - hungerRate * dt, 0f, 100f);
            state.Thirst = Math.Clamp(state.Thirst - thirstRate * dt, 0f, 100f);
            state.Radiation = Math.Clamp(state.Radiation + radiationRate * dt, 0f, 100f);

            if (sprinting)
                state.Stamina = Math.Clamp(state.Stamina - SprintStaminaDrainPerSecond * dt, 0f, 100f);
            else if (effort > .45f)
                state.Stamina = Math.Clamp(state.Stamina - WalkingStaminaDrainPerSecond * dt, 0f, 100f);
            else
                state.Stamina = Math.Clamp(state.Stamina + RestingStaminaRecoveryPerSecond * dt, 0f, 100f);

            if (sprinting && state.Stamina <= .05f)
                state.Fatigue = Math.Clamp(state.Fatigue + 32f * dt, 0f, 100f);
            else if (sprinting && state.Stamina < 18f)
                state.Fatigue = Math.Clamp(state.Fatigue + 8f * dt, 0f, 100f);
            else if (state.Stamina > 45f)
                state.Fatigue = Math.Clamp(state.Fatigue - 6.5f * dt, 0f, 100f);
            else
                state.Fatigue = Math.Clamp(state.Fatigue - 1.2f * dt, 0f, 100f);

            DuskNeedStage stage = EvaluateNeedStage(state);
            float critical = 0f;
            if (stage == DuskNeedStage.Emergency) critical = 3.8f;
            else if (stage == DuskNeedStage.Critical) critical = 1.9f;
            else if (stage == DuskNeedStage.Watch) critical = .45f;
            if (threats > 0f) critical += threats * .045f;
            if (critical > 0f) state.Health = Math.Clamp(state.Health - critical * dt, 0f, 100f);
            else if (stage == DuskNeedStage.Stable)
                state.Health = Math.Clamp(state.Health + .45f * dt, 0f, 100f);

            float moraleDelta = (state.Hunger > 45f && state.Thirst > 45f ? .12f : -.18f);
            moraleDelta -= threats * .025f;
            moraleDelta -= Math.Max(0f, state.Fatigue - 35f) * .0018f;
            state.Morale = Math.Clamp(state.Morale + moraleDelta * dt, 0f, 100f);
            State = state;
            Changed?.Invoke(State);
        }

        public static DuskNeedStage EvaluateNeedStage(DuskPlayerState state)
        {
            float hungerRisk = Math.Clamp((50f - Finite(state.Hunger, 50f)) / 50f, 0f, 1f);
            float thirstRisk = Math.Clamp((50f - Finite(state.Thirst, 50f)) / 50f, 0f, 1f);
            float temperature = Finite(state.Temperature, 37f);
            float coldRisk = Math.Clamp((35f - temperature) / 7f, 0f, 1f);
            float heatRisk = Math.Clamp((temperature - 40f) / 7f, 0f, 1f);
            float radiationRisk = Math.Clamp(Finite(state.Radiation, 0f) / 100f, 0f, 1f);
            float moraleRisk = Math.Clamp((55f - Finite(state.Morale, 55f)) / 55f, 0f, 1f);
            float fatigueRisk = Math.Clamp(Finite(state.Fatigue, 0f) / 100f, 0f, 1f);
            float risk = Math.Max(hungerRisk, Math.Max(thirstRisk, Math.Max(coldRisk,
                Math.Max(heatRisk, Math.Max(radiationRisk, Math.Max(moraleRisk, fatigueRisk))))));
            if (risk >= .82f) return DuskNeedStage.Emergency;
            if (risk >= .52f) return DuskNeedStage.Critical;
            if (risk >= .24f) return DuskNeedStage.Watch;
            return DuskNeedStage.Stable;
        }

        public void Move(Vector3Like position, float yaw)
        {
            DuskPlayerState state = State;
            state.X = Finite(position.X, state.X);
            state.Y = Finite(position.Y, state.Y);
            state.Z = Finite(position.Z, state.Z);
            state.Yaw = Mathf.Repeat(Finite(yaw, state.Yaw), 360f);
            State = state;
            Changed?.Invoke(State);
        }

        public void ApplyDamage(float amount)
        {
            DuskPlayerState state = State;
            float safeAmount = MathF.Max(0f, Finite(amount, 0f));
            state.Health = Math.Clamp(state.Health - safeAmount, 0f, 100f);
            state.Morale = Math.Clamp(state.Morale - safeAmount * .25f, 0f, 100f);
            State = state;
            Changed?.Invoke(State);
        }

        public void RestoreHealth(float amount, float minimum)
        {
            DuskPlayerState state = State;
            float safeAmount = MathF.Max(0f, Finite(amount, 0f));
            float safeMinimum = Math.Clamp(Finite(minimum, 0f), 0f, 100f);
            state.Health = Math.Clamp(MathF.Max(state.Health + safeAmount, safeMinimum), 0f, 100f);
            State = state;
            Changed?.Invoke(State);
        }

        public void RestoreStamina(float amount)
        {
            DuskPlayerState state = State;
            state.Stamina = Math.Clamp(state.Stamina + MathF.Max(0f, amount), 0f, 100f);
            State = state;
            Changed?.Invoke(State);
        }

        public void ApplyMorale(float amount)
        {
            DuskPlayerState state = State;
            state.Morale = Math.Clamp(state.Morale + Finite(amount, 0f), 0f, 100f);
            State = state;
            Changed?.Invoke(State);
        }

        public void ReduceRadiation(float amount)
        {
            DuskPlayerState state = State;
            state.Radiation = Math.Clamp(state.Radiation - MathF.Max(0f, Finite(amount, 0f)), 0f, 100f);
            State = state;
            Changed?.Invoke(State);
        }

        public void RecoverAtCampfire()
        {
            DuskPlayerState state = State;
            state.Stamina = Math.Clamp(state.Stamina + 35f, 0f, 100f);
            state.Fatigue = Math.Clamp(state.Fatigue - 25f, 0f, 100f);
            state.Health = Math.Clamp(state.Health + 5f, 0f, 100f);
            state.Morale = Math.Clamp(state.Morale + 8f, 0f, 100f);
            State = state;
            Changed?.Invoke(State);
        }

        public void Consume(float food, float water, float medicine)
        {
            DuskPlayerState state = State;
            float safeFood = MathF.Max(0f, Finite(food, 0f));
            float safeWater = MathF.Max(0f, Finite(water, 0f));
            float safeMedicine = MathF.Max(0f, Finite(medicine, 0f));
            state.Hunger = Math.Clamp(state.Hunger + safeFood, 0f, 100f);
            state.Thirst = Math.Clamp(state.Thirst + safeWater, 0f, 100f);
            state.Health = Math.Clamp(state.Health + safeMedicine, 0f, 100f);
            state.Morale = Math.Clamp(state.Morale + safeFood * .04f, 0f, 100f);
            State = state;
            Changed?.Invoke(State);
        }

        private static float Finite(float value, float fallback)
            => float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
    }

    public struct Vector3Like
    {
        public float X, Y, Z;
        public Vector3Like(float x, float y, float z) { X = x; Y = y; Z = z; }
    }
}
