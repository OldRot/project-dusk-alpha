using System;
using System.Collections;
using System.IO;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DuskInfrastructure.Rendering
{
    internal static class DuskRuntimeSmokeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            // Do not create a persistent runtime object during normal editor/player runs.
            // The smoke test is strictly opt-in through its command-line argument.
            if (!DuskRuntimeSmokeTest.HasArgument("--dusk-smoke-test")) return;

            var smoke = new GameObject("Dusk Runtime Smoke Test");
            UnityEngine.Object.DontDestroyOnLoad(smoke);
            smoke.AddComponent<DuskRuntimeSmokeTest>();
            DisableConflictingSmokeTests();
        }

        internal static void DisableConflictingSmokeTests()
        {
            MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (behaviour == null || behaviour is DuskRuntimeSmokeTest) continue;
                if (string.Equals(behaviour.GetType().FullName, "DuskFeatures.DuskSmokeTest",
                    StringComparison.Ordinal))
                {
                    // Disabling a MonoBehaviour does not stop an already-running
                    // coroutine, so destroy the legacy smoke component itself.
                    UnityEngine.Object.Destroy(behaviour);
                    Debug.Log("[Dusk Source Smoke] destroyed conflicting DuskFeatures.DuskSmokeTest");
                }
            }
        }
    }

    /// <summary>
    /// Opt-in player smoke test. It stays inert unless --dusk-smoke-test is passed.
    /// </summary>
    public sealed class DuskRuntimeSmokeTest : MonoBehaviour
    {
        private const string EnabledArgument = "--dusk-smoke-test";
        private const float CameraTimeout = 25f;
        private const float CaptureTimeout = 10f;

        private static Camera observedGameplayCamera;
        private static int renderedCameraCount;

        private IEnumerator Start()
        {
            if (!HasArgument(EnabledArgument)) yield break;

            // DuskFeature may create its legacy smoke test after the runtime
            // initializer, so repeat the opt-in conflict cleanup here as well.
            DuskRuntimeSmokeBootstrap.DisableConflictingSmokeTests();
            Debug.Log("[Dusk Source Smoke] Runtime started; graphics=" + SystemInfo.graphicsDeviceType
                + " api=" + SystemInfo.graphicsDeviceVersion
                + " renderer=" + SystemInfo.graphicsDeviceName);

            NetworkManager networkManager = NetworkManager.singleton;
            if (networkManager == null)
            {
                Fail("NetworkManager.singleton is missing.");
                yield break;
            }

            LoginManager login = UnityEngine.Object.FindAnyObjectByType<LoginManager>();
            if (login != null) login.OnHostClicked();
            else networkManager.StartHost();

            Camera gameplayCamera = null;
            float cameraDeadline = Time.realtimeSinceStartup + CameraTimeout;
            while (Time.realtimeSinceStartup < cameraDeadline)
            {
                gameplayCamera = FindGameplayCamera();
                if (gameplayCamera != null) break;
                yield return null;
            }

            if (gameplayCamera == null)
            {
                gameplayCamera = FindFallbackGameplayCamera();
                if (gameplayCamera == null)
                {
                    Fail("No active local player or fallback game camera spawned within " + CameraTimeout + " seconds.");
                    yield break;
                }
                Debug.Log("[Dusk Source Smoke] using fallback game camera=" + gameplayCamera.name);
            }

            PrepareDaylight(gameplayCamera);
            DisableDebugHud();
            observedGameplayCamera = gameplayCamera;
            renderedCameraCount = 0;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            Debug.Log("[Dusk Source Smoke] rendered camera probes=" + renderedCameraCount
                + " gameplayObserved=" + (observedGameplayCamera != null));

            string outputDirectory = GetOutputDirectory();
            Directory.CreateDirectory(outputDirectory);
            string baselinePath = Path.Combine(outputDirectory, "dusk-sun-shafts-baseline.png");
            string effectPath = Path.Combine(outputDirectory, "dusk-sun-shafts-effect.png");

            if (File.Exists(baselinePath)) File.Delete(baselinePath);
            if (File.Exists(effectPath)) File.Delete(effectPath);

            DuskSunShaftsFeature.ValidationDisabled = true;
            yield return Capture(gameplayCamera, baselinePath);
            Debug.Log("[Dusk Source Smoke] renderer telemetry=" + DuskSunShaftsFeature.LastTelemetry);
            DuskSunShaftsFeature.ValidationDisabled = false;
            yield return Capture(gameplayCamera, effectPath);
            Debug.Log("[Dusk Source Smoke] renderer telemetry=" + DuskSunShaftsFeature.LastTelemetry);

            float meanDifference = CompareImages(baselinePath, effectPath);
            Debug.Log("[Dusk Source Smoke] sun-shaft mean pixel difference=" + meanDifference.ToString("F4")
                + " baseline=" + baselinePath + " effect=" + effectPath);
            if (meanDifference < 0.002f)
            {
                Fail("Sun-shaft effect and baseline are visually identical (difference=" + meanDifference + ").");
                yield break;
            }

            Debug.Log("[Dusk Source Smoke] PASS gameplay camera=" + gameplayCamera.name
                + " sun=" + ResolveSun().name + " sunShaftsDifference=" + meanDifference.ToString("F4"));
            Debug.Log("[Dusk Source Smoke] Clean shutdown requested.");
            Application.Quit(0);
        }

        private static void OnBeginCameraRendering(
            UnityEngine.Rendering.ScriptableRenderContext context,
            Camera camera)
        {
            renderedCameraCount++;
            if (camera == observedGameplayCamera)
            {
                Debug.Log("[Dusk Source Smoke] gameplay camera entered render pipeline");
            }
        }

        internal static bool HasArgument(string expected)
        {
            string[] arguments = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length; i++)
            {
                if (arguments[i] == expected) return true;
            }

            return false;
        }

        private static Camera FindFallbackGameplayCamera()
        {
            Camera[] cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
            Camera fallback = null;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera candidate = cameras[i];
                if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy)
                    continue;
                if (candidate.cameraType != CameraType.Game) continue;
                if (candidate.CompareTag("MainCamera")) return candidate;
                if (fallback == null) fallback = candidate;
            }
            return fallback;
        }

        private static Camera FindGameplayCamera()
        {
            PlayerCamera[] playerCameras = UnityEngine.Object.FindObjectsByType<PlayerCamera>(FindObjectsInactive.Exclude);
            for (int i = 0; i < playerCameras.Length; i++)
            {
                PlayerCamera playerCamera = playerCameras[i];
                if (playerCamera == null || !playerCamera.isLocalPlayer) continue;

                Camera camera = playerCamera.GetComponentInChildren<Camera>();
                if (camera != null && camera.isActiveAndEnabled) return camera;
            }

            return null;
        }

        private static void PrepareDaylight(Camera gameplayCamera)
        {
            DayNightCycle cycle = DayNightCycle.Instance;
            if (cycle != null)
            {
                if (cycle.clearSkybox != null) RenderSettings.skybox = cycle.clearSkybox;
                cycle.enabled = false;
            }

            Light sun = ResolveSun();
            if (sun == null)
            {
                Fail("The scene has no directional sun light.");
                return;
            }

            sun.enabled = true;
            sun.intensity = 2f;
            sun.color = Color.white;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.fog = false;

            PlayerCamera playerCamera = gameplayCamera.GetComponentInParent<PlayerCamera>();
            if (playerCamera != null) playerCamera.enabled = false;
            PlayerMovement playerMovement = gameplayCamera.GetComponentInParent<PlayerMovement>();
            if (playerMovement != null) playerMovement.enabled = false;

            CreateSunShaftValidationRig(gameplayCamera);
            gameplayCamera.enabled = true;
            gameplayCamera.gameObject.SetActive(true);
            gameplayCamera.clearFlags = CameraClearFlags.SolidColor;
            gameplayCamera.backgroundColor = new Color(0.18f, 0.28f, 0.42f);
            gameplayCamera.fieldOfView = 65f;
            gameplayCamera.nearClipPlane = 0.1f;
            gameplayCamera.farClipPlane = 1000f;

            Debug.Log("[Dusk Source Smoke] camera=" + gameplayCamera.name
                + " position=" + gameplayCamera.transform.position
                + " rotation=" + gameplayCamera.transform.rotation.eulerAngles
                + " active=" + gameplayCamera.gameObject.activeInHierarchy
                + " enabled=" + gameplayCamera.enabled
                + " cameraType=" + gameplayCamera.cameraType
                + " cullingMask=" + gameplayCamera.cullingMask
                + " sun=" + sun.name + " sunIntensity=" + sun.intensity);
        }

        private static void CreateSunShaftValidationRig(Camera gameplayCamera)
        {
            GameObject existing = GameObject.Find("Dusk Sun Shaft Validation Rig");
            if (existing != null) UnityEngine.Object.Destroy(existing);

            GameObject rig = new GameObject("Dusk Sun Shaft Validation Rig");
            Vector3 cameraPosition = new Vector3(0f, 4f, -18f);
            Vector3 cameraTarget = new Vector3(0f, 7f, 18f);
            Vector3 cameraForward = (cameraTarget - cameraPosition).normalized;
            gameplayCamera.transform.SetPositionAndRotation(
                cameraPosition,
                Quaternion.LookRotation(cameraForward, Vector3.up));

            Light sun = ResolveSun();
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-cameraForward, Vector3.up);
            }

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit == null) unlit = Shader.Find("UI/Default");
            if (unlit == null)
            {
                Fail("No runtime shader is available for the sun-shaft validation rig.");
                return;
            }
            Material bright = new Material(unlit) { name = "Dusk Validation Sun" };
            if (bright.HasProperty("_BaseColor")) bright.SetColor("_BaseColor", new Color(5f, 3.4f, 1.8f, 1f));
            if (bright.HasProperty("_Color")) bright.SetColor("_Color", new Color(5f, 3.4f, 1.8f, 1f));

            GameObject sunDisk = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sunDisk.name = "Validation Sun Disk";
            sunDisk.transform.SetParent(rig.transform, false);
            sunDisk.transform.position = new Vector3(0f, 8.5f, 35f);
            sunDisk.transform.rotation = Quaternion.LookRotation(cameraPosition - sunDisk.transform.position, Vector3.up);
            sunDisk.transform.localScale = new Vector3(9f, 9f, 1f);
            sunDisk.GetComponent<Renderer>().sharedMaterial = bright;

            Material dark = new Material(unlit) { name = "Dusk Validation Occluder" };
            Color darkColor = new Color(0.025f, 0.03f, 0.04f, 1f);
            if (dark.HasProperty("_BaseColor")) dark.SetColor("_BaseColor", darkColor);
            if (dark.HasProperty("_Color")) dark.SetColor("_Color", darkColor);
            for (int i = -2; i <= 2; i++)
            {
                GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = "Validation Occluder " + i;
                pillar.transform.SetParent(rig.transform, false);
                pillar.transform.position = new Vector3(i * 2.25f, 4.5f, 7f);
                pillar.transform.localScale = new Vector3(0.9f, 11f, 1.2f);
                pillar.GetComponent<Renderer>().sharedMaterial = dark;
            }

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Validation Floor";
            floor.transform.SetParent(rig.transform, false);
            floor.transform.position = new Vector3(0f, -1f, 8f);
            floor.transform.localScale = new Vector3(6f, 1f, 6f);
            floor.GetComponent<Renderer>().sharedMaterial = dark;

            Debug.Log("[Dusk Source Smoke] validation rig created with bright sun and five occluders");
        }

        private static void DisableDebugHud()
        {
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Canvas[] canvases = roots[i].GetComponentsInChildren<Canvas>(true);
                for (int j = 0; j < canvases.Length; j++)
                {
                    if (canvases[j] != null) canvases[j].gameObject.SetActive(false);
                }

                MonoBehaviour[] behaviours = roots[i].GetComponentsInChildren<MonoBehaviour>(true);
                for (int j = 0; j < behaviours.Length; j++)
                {
                    MonoBehaviour behaviour = behaviours[j];
                    if (behaviour == null) continue;

                    System.Reflection.Assembly assembly = behaviour.GetType().Assembly;
                    if (assembly != null
                        && string.Equals(assembly.GetName().Name, "DuskFeature", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(behaviour.GetType().Name, "DuskDebugHud", StringComparison.Ordinal))
                    {
                        behaviour.enabled = false;
                    }
                }

                Transform[] transforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (int j = 0; j < transforms.Length; j++)
                {
                    string name = transforms[j].name;
                    if (name.IndexOf("NetworkManagerHUD", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("Debug HUD", StringComparison.OrdinalIgnoreCase) >= 0
                        || name.IndexOf("Dusk Debug", StringComparison.OrdinalIgnoreCase) >= 0
                        || string.Equals(name, "hud", StringComparison.OrdinalIgnoreCase))
                    {
                        transforms[j].gameObject.SetActive(false);
                    }
                }
            }
        }

        private static Light ResolveSun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            return DayNightCycle.Instance != null ? DayNightCycle.Instance.sunLight : null;
        }

        private static IEnumerator Capture(Camera gameplayCamera, string path)
        {
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();

            Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
            if (image == null)
            {
                Fail("ScreenCapture returned no texture for " + Path.GetFileName(path));
                yield break;
            }

            try
            {
                int width = image.width;
                int height = image.height;
                Color32[] pixels = image.GetPixels32();
                long totalR = 0;
                long totalG = 0;
                long totalB = 0;
                int opaquePixels = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    totalR += pixels[i].r;
                    totalG += pixels[i].g;
                    totalB += pixels[i].b;
                    if (pixels[i].a > 0) opaquePixels++;
                }

                File.WriteAllBytes(path, image.EncodeToPNG());
                Color centerProbe = image.GetPixel(width / 2, height / 2);
                Debug.Log("[Dusk Source Smoke] capture=" + Path.GetFileName(path)
                    + " size=" + width + "x" + height
                    + " center=" + centerProbe.ToString("F3")
                    + " mean=(" + (totalR / (float)pixels.Length).ToString("F1") + ","
                    + (totalG / (float)pixels.Length).ToString("F1") + ","
                    + (totalB / (float)pixels.Length).ToString("F1") + ")"
                    + " alphaPixels=" + opaquePixels);
            }
            finally
            {
                UnityEngine.Object.Destroy(image);
            }

            float deadline = Time.realtimeSinceStartup + CaptureTimeout;
            while (!File.Exists(path) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForEndOfFrame();
        }

        private static string GetOutputDirectory()
        {
            const string outputArgument = "--dusk-smoke-output=";
            string[] arguments = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length; i++)
            {
                if (arguments[i].StartsWith(outputArgument, System.StringComparison.OrdinalIgnoreCase))
                {
                    string value = arguments[i].Substring(outputArgument.Length);
                    if (!string.IsNullOrWhiteSpace(value)) return value;
                }
            }

            return Path.Combine(Application.persistentDataPath, "DuskSmoke");
        }

        private static float CompareImages(string baselinePath, string effectPath)
        {
            byte[] baselineBytes = File.ReadAllBytes(baselinePath);
            byte[] effectBytes = File.ReadAllBytes(effectPath);
            if (baselineBytes.Length == 0 || effectBytes.Length == 0) return 0f;

            var baseline = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            var effect = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                baseline.LoadImage(baselineBytes);
                effect.LoadImage(effectBytes);
                Color32[] baselinePixels = baseline.GetPixels32();
                Color32[] effectPixels = effect.GetPixels32();
                int pixelCount = Mathf.Min(baselinePixels.Length, effectPixels.Length);
                if (pixelCount == 0) return 0f;

                double total = 0d;
                for (int i = 0; i < pixelCount; i++)
                {
                    Color32 a = baselinePixels[i];
                    Color32 b = effectPixels[i];
                    total += Mathf.Abs(a.r - b.r);
                    total += Mathf.Abs(a.g - b.g);
                    total += Mathf.Abs(a.b - b.b);
                }

                return (float)(total / (pixelCount * 3 * 255d));
            }
            finally
            {
                UnityEngine.Object.Destroy(baseline);
                UnityEngine.Object.Destroy(effect);
            }
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Dusk Source Smoke] FAIL " + message);
            Application.Quit(2);
        }
    }
}

