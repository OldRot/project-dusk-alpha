using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskFeatures.Weather;
using UnityEngine;
using UnityEngine.Rendering;

namespace DuskFeatures.Campfire
{
    /// <summary>A placed, persistent campfire with fuel-driven light and animated flames.</summary>
    public sealed class DuskCampfire : MonoBehaviour
    {
        public DuskCampfireState State { get; private set; }
        public bool IsLit => DuskCampfireLogic.IsLit(State);
        private Light fireLight;
        private Transform[] flames;
        private Renderer[] flameRenderers;
        private Vector3[] flameBaseScales;

        public void Configure(DuskCampfireState state)
        {
            State = state;
            transform.position = new Vector3(state.X, state.Y, state.Z);
            BuildVisual();
            UpdateBurnState(0f);
        }

        public void Tick(float deltaSeconds, float time)
        {
            DuskCampfireState state = State;
            DuskCampfireLogic.Tick(ref state, deltaSeconds);
            State = state;
            UpdateBurnState(time);
        }

        public bool AddWood()
        {
            DuskCampfireState state = State;
            if (!DuskCampfireLogic.AddWood(ref state)) return false;
            State = state;
            UpdateBurnState(Time.time);
            return true;
        }

        public float Warmth(Vector3 position)
            => DuskCampfireLogic.Warmth(State, new Vector3Like(position.x, position.y, position.z));

        private void UpdateBurnState(float time)
        {
            bool lit = IsLit;
            if (fireLight != null)
            {
                fireLight.enabled = lit;
                fireLight.intensity = 2.25f + Mathf.Sin(time * 13.7f) * .22f + Mathf.Sin(time * 21.3f) * .12f;
            }
            if (flames == null) return;
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null || flameRenderers[i] == null) continue;
                flameRenderers[i].enabled = lit;
                if (!lit) continue;
                float pulse = 1f + Mathf.Sin(time * (8.5f + i * 1.7f) + i * 2.1f) * .16f;
                Vector3 scale = flameBaseScales[i];
                flames[i].localScale = new Vector3(scale.x / pulse, scale.y * pulse, scale.z / pulse);
                flames[i].localRotation = Quaternion.Euler(0f, time * (24f + i * 9f), Mathf.Sin(time * 5f + i) * 7f);
            }
        }

        private void BuildVisual()
        {
            if (flames != null) return;
            Material stone = CreateMaterial("Campfire stone", new Color(.20f, .22f, .21f), Color.black, .05f);
            Material wood = CreateMaterial("Campfire charred wood", new Color(.12f, .055f, .025f), new Color(.12f, .018f, .002f), .08f);
            Material orange = CreateMaterial("Campfire orange flame", new Color(1f, .20f, .015f), new Color(1f, .16f, .008f) * 1.05f, 0f);
            Material yellow = CreateMaterial("Campfire gold flame", new Color(1f, .68f, .08f), new Color(1f, .48f, .025f) * 1.1f, 0f);
            for (int i = 0; i < 12; i++)
            {
                float angle = i / 12f * Mathf.PI * 2f;
                GameObject rock = Primitive(PrimitiveType.Cube, "Fire ring stone", stone);
                rock.transform.localPosition = new Vector3(Mathf.Cos(angle) * .82f, .12f, Mathf.Sin(angle) * .82f);
                rock.transform.localRotation = Quaternion.Euler((i % 3 - 1) * 7f, -angle * Mathf.Rad2Deg, (i % 2) * 5f);
                rock.transform.localScale = new Vector3(.43f, .24f, .30f);
            }
            for (int i = 0; i < 3; i++)
            {
                GameObject log = Primitive(PrimitiveType.Cylinder, "Firewood log", wood);
                log.transform.localPosition = new Vector3(0f, .25f + i * .055f, 0f);
                log.transform.localRotation = Quaternion.Euler(0f, i * 60f, 90f);
                log.transform.localScale = new Vector3(.14f, .64f, .14f);
            }
            flames = new Transform[4];
            flameRenderers = new Renderer[4];
            flameBaseScales = new Vector3[4];
            for (int i = 0; i < flames.Length; i++)
            {
                GameObject flame = Primitive(PrimitiveType.Sphere, "Flame", i % 2 == 0 ? orange : yellow);
                float angle = i * 1.9f;
                flame.transform.localPosition = new Vector3(Mathf.Cos(angle) * .18f, .52f + i * .10f, Mathf.Sin(angle) * .18f);
                flameBaseScales[i] = new Vector3(.34f - i * .035f, .66f - i * .06f, .34f - i * .035f);
                flame.transform.localScale = flameBaseScales[i];
                flames[i] = flame.transform;
                flameRenderers[i] = flame.GetComponent<Renderer>();
                flameRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                flameRenderers[i].receiveShadows = false;
            }
            var lightObject = new GameObject("Campfire light");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            fireLight = lightObject.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, .40f, .12f);
            fireLight.range = 12f;
            fireLight.shadows = LightShadows.None;
        }

        private GameObject Primitive(PrimitiveType type, string name, Material material)
        {
            GameObject instance = GameObject.CreatePrimitive(type);
            instance.name = name;
            instance.transform.SetParent(transform, false);
            instance.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = instance.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            return instance;
        }

        private static Material CreateMaterial(string name, Color color, Color emission, float smoothness)
        {
            Material material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetColor("_EmissionColor", emission);
            if (emission.maxColorComponent > 0f) material.EnableKeyword("_EMISSION");
            return material;
        }
    }
}


