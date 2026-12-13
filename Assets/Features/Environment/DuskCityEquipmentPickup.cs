using UnityEngine;

namespace DuskFeatures.Environment
{
    /// <summary>World pickup for wearable or carried post-apocalyptic equipment.</summary>
    public sealed class DuskCityEquipmentPickup : MonoBehaviour
    {
        public string EquipmentName { get; private set; } = "Equipment";

        public void Configure(string equipmentName)
        {
            EquipmentName = string.IsNullOrWhiteSpace(equipmentName) ? "Equipment" : equipmentName;
        }
    }
}

