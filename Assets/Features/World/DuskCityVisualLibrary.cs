using System.Collections.Generic;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Loads extracted city visuals from Resources without legacy gameplay scripts.</summary>
    public static class DuskCityVisualLibrary
    {
        public const string ResourceFolder = "DuskCityAssets/";
        public const string AbandonedCarMesh = "DuskCityAssets/AbandonedCar";
        public const string DerelictCarMesh = "DuskCityAssets/DerelictCar";
        public const string BicycleMesh = "DuskCityAssets/AbandonedBicycle";
        public const string ScooterMesh = "DuskCityAssets/AbandonedScooter";
        public const string FlashlightMesh = "DuskCityAssets/Flashlight";
        public const string GasMaskMesh = "DuskCityAssets/GasMask";
        public const string RadiationSuitMesh = "DuskCityAssets/RadiationSuit";
        public const string WoodenArmorMesh = "DuskCityAssets/WoodenArmor";
        public const string MetalArmorMesh = "DuskCityAssets/MetalArmor";
        public const string TitaniumArmorMesh = "DuskCityAssets/TitaniumArmor";
        public const string WatchMesh = "DuskCityAssets/Wristwatch";

        private static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static Mesh LoadMesh(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return null;
            if (Cache.TryGetValue(resourcePath, out Mesh cached)) return cached;
            Mesh mesh = Resources.Load<Mesh>(resourcePath);
            Cache[resourcePath] = mesh;
            return mesh;
        }

        public static GameObject CreateMeshObject(string name, string resourcePath, Transform parent, Material fallback = null)
        {
            Mesh mesh = LoadMesh(resourcePath);
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            if (fallback != null) renderer.sharedMaterial = fallback;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return go;
        }
    }
}

