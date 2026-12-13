using DuskCore.Types;
using UnityEngine;

namespace DuskCore.Runtime
{
    /// <summary>Abstraction over the environment presenter so upper layers can call it without assembly cycles.</summary>
    public interface IDuskEnvironmentPresenter
    {
        void Apply(WeatherState weather, DuskGameClock clock);
    }

    /// <summary>Type-safe gameplay surface shared by the runtime and feature assemblies.</summary>
    public interface IDuskGameplayRuntime
    {
        bool HasLocalPlayer { get; }
        Transform LocalPlayerTransform { get; }
        DuskPlayerState LocalPlayerState { get; }
        uint WorldSeed { get; }
        float GroundHeight(float x, float z);
        void Save();
        void Consume(float food, float water, float medicine);
        void RestoreHealth(float amount, float minimum);
        void AdjustMorale(float amount);
        void ReduceRadiation(float amount);
        bool ApplyAuthoritativeDamage(uint ownerId, float amount);
        void RecoverAtCampfire();
    }
}