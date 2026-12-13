using UnityEngine;

namespace DuskFeatures.Player
{
    /// <summary>Handheld spotlight that follows the local view.</summary>
    [DisallowMultipleComponent]
    public sealed class DuskFlashlight : MonoBehaviour
    {
        private DuskFeatures.Player.DuskNextPlayerController owner;
        private DuskFeatures.Player.DuskNextCameraController view;
        private Transform flashlightRig;
        private Light beam;
        private Material lensMaterial;
        private bool built;

        public bool IsOn { get; private set; }
        public Light Beam => beam;
        public Transform Rig => flashlightRig;

        public static DuskFlashlight Attach(DuskFeatures.Player.DuskNextPlayerController player)
        {
            DuskFlashlight flashlight = player.GetComponent<DuskFlashlight>();
            if (flashlight == null) flashlight = player.gameObject.AddComponent<DuskFlashlight>();
            flashlight.owner = player;
            flashlight.EnsureBuilt();
            return flashlight;
        }

        private void Awake()
        {
            owner = GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (built) return;
            built = true;
            if (owner == null) owner = GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            view = GetComponent<DuskFeatures.Player.DuskNextCameraController>();

            var rig = new GameObject("Flashlight");
            flashlightRig = rig.transform;
            flashlightRig.SetParent(transform, false);

            Material bodyMaterial = CreateMaterial("Flashlight dark metal", new Color(.16f, .17f, .18f), new Color(.06f, .06f, .06f), .4f);
            lensMaterial = CreateMaterial("Flashlight lens", new Color(.72f, .76f, .78f), Color.black, .8f);

            GameObject body = Primitive(PrimitiveType.Cylinder, "Flashlight Body", bodyMaterial);
            Mesh flashlightMesh = Resources.Load<Mesh>("DuskCityAssets/Flashlight");
            if (flashlightMesh != null)
            {
                body.GetComponent<MeshFilter>().sharedMesh = flashlightMesh;
                body.transform.localScale = Vector3.one * 3.0f;
            }
            else
            {
                body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.transform.localScale = new Vector3(.07f, .15f, .07f);
            }

            GameObject head = Primitive(PrimitiveType.Cylinder, "Flashlight Head", bodyMaterial);
            head.transform.localPosition = new Vector3(0f, 0f, .10f);
            head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            head.transform.localScale = new Vector3(.095f, .035f, .095f);

            GameObject lens = Primitive(PrimitiveType.Cylinder, "Flashlight Lens", lensMaterial);
            lens.transform.localPosition = new Vector3(0f, 0f, .132f);
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lens.transform.localScale = new Vector3(.078f, .008f, .078f);

            var lightObject = new GameObject("Flashlight Beam");
            lightObject.transform.SetParent(flashlightRig, false);
            lightObject.transform.localPosition = new Vector3(0f, 0f, .14f);
            beam = lightObject.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.color = new Color(1f, .97f, .88f);
            beam.intensity = 2.6f;
            beam.range = 32f;
            beam.spotAngle = 55f;
            beam.innerSpotAngle = 28f;
            beam.shadows = LightShadows.Soft;
            beam.shadowStrength = .7f;
            beam.renderMode = LightRenderMode.Auto;

            SetOn(false);
            AlignWithView();
        }

        public void Toggle() => SetOn(!IsOn);

        public void SetOn(bool enabled)
        {
            EnsureBuilt();
            IsOn = enabled;
            if (beam != null) beam.enabled = enabled;
            if (lensMaterial != null)
            {
                Color emission = enabled ? new Color(1f, .96f, .82f) * 1.5f : Color.black;
                if (lensMaterial.HasProperty("_EmissionColor")) lensMaterial.SetColor("_EmissionColor", emission);
                if (enabled) lensMaterial.EnableKeyword("_EMISSION");
                else lensMaterial.DisableKeyword("_EMISSION");
            }
        }

        private void LateUpdate() => AlignWithView();

        public void AlignWithView()
        {
            if (flashlightRig == null) return;
            if (view == null) view = GetComponent<DuskFeatures.Player.DuskNextCameraController>();
            Transform camera = transform.Find("Camera");
            if (camera == null) return;
            Vector3 position = camera.position + camera.right * .22f - camera.up * .18f + camera.forward * .42f;
            Quaternion rotation = Quaternion.LookRotation(camera.forward, camera.up);
            flashlightRig.SetPositionAndRotation(position, rotation);
        }

        private GameObject Primitive(PrimitiveType type, string name, Material material)
        {
            GameObject instance = GameObject.CreatePrimitive(type);
            instance.name = name;
            instance.transform.SetParent(flashlightRig, false);
            if (material != null) instance.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = instance.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            return instance;
        }

        private static Material CreateMaterial(string name, Color color, Color emission, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", emission);
            return material;
        }
    }
}
