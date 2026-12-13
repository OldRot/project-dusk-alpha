using DuskCore.Types;
using UnityEngine;

namespace DuskCore.Runtime
{
    /// <summary>Abstraction over survival gameplay so Infrastructure can call it without referencing Features.</summary>
    public interface ISurvivalGameplay
    {
        IDuskGameplayRuntime runtime { get; set; }
        void RestoreState(DuskWorldSnapshot snapshot);
        float GetShelterQuality(Vector3 position);
    }
}