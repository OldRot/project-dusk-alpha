using System.IO;
using DuskInfrastructure.Runtime;
using DuskFeatures.Player;
using DuskFeatures.Combat;
using DuskFeatures.World;
using DuskFeatures.Environment;
using DuskPresentation;
using DuskPresentation.Menus;
using kcp2k;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DuskEditor.BuildTools
{
    /// <summary>Creates the isolated Dusk Next playable scene and its network player prefab.</summary>
    public static class DuskNextSceneBuilder
    {
        public const string ScenePath = "Assets/DuskNext/Scenes/DuskNext.unity";
        public const string PrefabPath = "Assets/DuskNext/Prefabs/DuskNextNetworkPlayer.prefab";

        [MenuItem("Tools/Project Dusk/Build Dusk Next Scene")]
        public static void BuildScene()
        {
            BuildSceneAndSave();
        }

        /// <summary>Batch-mode entry point: -executeMethod DuskEditor.BuildTools.DuskNextSceneBuilder.BuildSceneBatch.</summary>
        public static void BuildSceneBatch()
        {
            BuildSceneAndSave();
            Debug.Log("[DuskNext] Scene generation completed: " + ScenePath);
        }

        /// <summary>Batch-mode entry point: -executeMethod DuskEditor.BuildTools.DuskNextSceneBuilder.BuildWindowsBatch.</summary>
        public static void BuildWindowsBatch()
        {
            BuildSceneAndSave();
            const string outputDirectory = "Builds/DuskNext-Realism";
            // Incremental Unity builds leave obsolete managed assemblies in the
            // player folder. A stale script assembly can then execute alongside
            // the current one and produce duplicate runtime types. Always start
            // from a clean player output so only current assemblies are shipped.
            if (Directory.Exists(outputDirectory)) Directory.Delete(outputDirectory, true);
            Directory.CreateDirectory(outputDirectory);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outputDirectory, "DuskNext-Realism.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.InvalidOperationException("DuskNext Windows build failed: " + report.summary.result);
            Debug.Log("[DuskNext] Windows build completed: " + outputDirectory + " size=" + report.summary.totalSize);
            UpdateDesktopShortcut();
        }

        private static void UpdateDesktopShortcut()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (string.IsNullOrWhiteSpace(projectRoot)) return;
            string tool = Path.Combine(projectRoot, "Tools", "Update-DuskNextShortcut.ps1");
            string executable = Path.Combine(projectRoot, "Builds", "DuskNext-Realism", "DuskNext-Realism.exe");
            if (!File.Exists(tool) || !File.Exists(executable)) return;
            System.Diagnostics.ProcessStartInfo start = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true
            };
            start.ArgumentList.Add("-NoProfile");
            start.ArgumentList.Add("-ExecutionPolicy");
            start.ArgumentList.Add("Bypass");
            start.ArgumentList.Add("-File");
            start.ArgumentList.Add(tool);
            start.ArgumentList.Add("-ExecutablePath");
            start.ArgumentList.Add(executable);
            System.Diagnostics.Process process = System.Diagnostics.Process.Start(start);
            process?.WaitForExit(15000);
            Debug.Log("[DuskNext] Desktop shortcut update attempted for: " + executable);
        }

        private static void BuildSceneAndSave()
        {
            EnsureFolder("Assets/DuskNext/Scenes");
            EnsureFolder("Assets/DuskNext/Prefabs");
            EnsureTerrainShaderIncluded();
            EnsureSkyShaderIncluded();
            EnsureRealismResources();
            GameObject playerPrefab = CreateNetworkPlayerPrefab();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateEnvironment();
            CreateNetworkManager(playerPrefab);
            CreateRuntime();
            CreatePresentation();
            CreateFallbackCamera();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static GameObject CreateNetworkPlayerPrefab()
        {
            var root = new GameObject("DuskNext Network Player");
            try
            {
                NetworkIdentity identity = root.AddComponent<NetworkIdentity>();
                SetNetworkIdentityAssetId(identity, 20261203u);
                NetworkTransformReliable networkTransform = root.AddComponent<NetworkTransformReliable>();
                networkTransform.syncDirection = SyncDirection.ServerToClient;
                CharacterController controller = root.AddComponent<CharacterController>();
                controller.height = 1.8f;
                controller.radius = .35f;
                controller.center = new Vector3(0f, .9f, 0f);
                root.AddComponent<DuskFeatures.Player.DuskNextPlayerController>();
                root.AddComponent<DuskFeatures.Player.DuskNextCameraController>();
                root.AddComponent<DuskFeatures.Combat.DuskFirstPersonWeapon>();

                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Body";
                body.transform.SetParent(root.transform, false);
                body.transform.localPosition = Vector3.up;
                body.transform.localScale = new Vector3(.72f, .9f, .72f);
                Material material = DuskInfrastructure.Runtime.DuskNextRuntime.CreateSurvivorMaterial();
                body.GetComponent<Renderer>().sharedMaterial = material;
                UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
                DuskInfrastructure.Runtime.DuskNextRuntime.AddSurvivorDetails(root.transform, material);
                var cameraObject = new GameObject("Camera");
                cameraObject.tag = "MainCamera";
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.transform.localPosition = new Vector3(0f, 1.65f, .1f);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.nearClipPlane = .05f;
                camera.farClipPlane = 1200f;
                cameraObject.AddComponent<AudioListener>();
                cameraObject.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void EnsureTerrainShaderIncluded()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/DuskNext/Presentation/DuskNextTerrain.shader");
            if (shader == null) return;
            var graphics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphics == null || graphics.Length == 0) return;
            var serialized = new SerializedObject(graphics[0]);
            SerializedProperty included = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (included == null) return;
            bool exists = false;
            for (int i = 0; i < included.arraySize; i++)
                if (included.GetArrayElementAtIndex(i).objectReferenceValue == shader) { exists = true; break; }
            if (!exists)
            {
                included.InsertArrayElementAtIndex(included.arraySize);
                included.GetArrayElementAtIndex(included.arraySize - 1).objectReferenceValue = shader;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureSkyShaderIncluded()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/DuskNext/Presentation/DuskNextSky.shader");
            if (shader == null) return;
            var graphics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphics == null || graphics.Length == 0) return;
            var serialized = new SerializedObject(graphics[0]);
            SerializedProperty included = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (included == null) return;
            bool exists = false;
            for (int i = 0; i < included.arraySize; i++)
                if (included.GetArrayElementAtIndex(i).objectReferenceValue == shader) { exists = true; break; }
            if (!exists)
            {
                included.InsertArrayElementAtIndex(included.arraySize);
                included.GetArrayElementAtIndex(included.arraySize - 1).objectReferenceValue = shader;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureRealismResources()
        {
            DuskRevisionAssetConfigurator.ConfigureWeaponMaterials();
            EnsureFolder("Assets/DuskNext/Resources/DuskRealism");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/Asphalt.mat", "Assets/Texture2D/Asphalt024A_2K-JPG_Color.png", "Assets/Texture2D/Asphalt024A_2K-JPG_NormalGL.png", new Color(.55f, .52f, .48f), .18f, 12f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/Ground.mat", "Assets/Texture2D/GroundDirtWeedsPatchy004_COL_8K.png", "Assets/Texture2D/GroundDirtWeedsPatchy004_NRM_8K.png", new Color(.48f, .45f, .32f), .08f, 24f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/Plaster.mat", "Assets/Texture2D/peeling_painted_wall_diff_2k.png", "Assets/Texture2D/peeling_painted_wall_nor_gl_2k.png", new Color(.72f, .68f, .58f), .12f, 3f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/Stone.mat", "Assets/Texture2D/stone_wall_diff_2k.png", "Assets/Texture2D/stone_wall_nor_gl_2k.png", new Color(.48f, .43f, .35f), .14f, 3f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/Roof.mat", "Assets/Texture2D/204_clay roof texture seamless.png", "Assets/Texture2D/204_clay roof texture seamless_bump.png", new Color(.48f, .22f, .12f), .16f, 4f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/Bark.mat", "Assets/Texture2D/BarkPoplar001_COL_1K.png", null, new Color(.48f, .34f, .21f), .09f, 2f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/Foliage.mat", null, null, new Color(.20f, .29f, .075f), .07f, 1f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/DarkTrim.mat", "Assets/Texture2D/weathered_brown_planks_diff_2k.png", "Assets/Texture2D/weathered_brown_planks_nor_gl_2k.png", new Color(.16f, .13f, .10f), .12f, 2f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/Window.mat", null, null, new Color(.08f, .14f, .18f), .82f, 1f);
            CreateMaterial("Assets/DuskNext/Resources/DuskRealism/RoadMarking.mat", null, null, new Color(.72f, .67f, .52f), .18f, 1f);
        }

        private static void CreateMaterial(string path, string colorPath, string normalPath, Color tint, float smoothness, float tiling)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            if (!string.IsNullOrEmpty(colorPath))
            {
                Texture2D color = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
                if (color != null)
                {
                    material.SetTexture("_BaseMap", color);
                    material.SetTexture("_MainTex", color);
                    material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                }
            }
            if (!string.IsNullOrEmpty(normalPath))
            {
                Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (normal != null) material.SetTexture("_BumpMap", normal);
            }
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
        }

        private static void SetNetworkIdentityAssetId(NetworkIdentity identity, uint assetId)
        {
            var serialized = new SerializedObject(identity);
            SerializedProperty property = serialized.FindProperty("_assetId");
            if (property != null) property.uintValue = assetId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateEnvironment()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.34f, .37f, .40f);
            RenderSettings.ambientEquatorColor = new Color(.24f, .26f, .27f);
            RenderSettings.ambientGroundColor = new Color(.12f, .115f, .09f);
            Shader skyShader = Shader.Find("DuskNext/SoftSky") ?? Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                var sky = new Material(skyShader) { name = "Dusk Cinematic Sky" };
                if (sky.HasProperty("_ZenithColor")) sky.SetColor("_ZenithColor", new Color(.105f, .22f, .38f));
                if (sky.HasProperty("_HorizonColor")) sky.SetColor("_HorizonColor", new Color(.48f, .58f, .64f));
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(.10f, .13f, .11f));
                if (sky.HasProperty("_Atmosphere")) sky.SetFloat("_Atmosphere", .72f);
                if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", new Color(.72f, .46f, .34f));
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 1.15f);
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", .85f);
                if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", .035f);
                if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", 5f);
                if (sky.HasProperty("_SunBrightness")) sky.SetFloat("_SunBrightness", 1.4f);
                RenderSettings.skybox = sky;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 700f;
        }

        private static void CreateNetworkManager(GameObject playerPrefab)
        {
            var managerObject = new GameObject("Dusk Next Network Manager");
            NetworkManager manager = managerObject.AddComponent<NetworkManager>();
            KcpTransport transport = managerObject.AddComponent<KcpTransport>();
            manager.transport = transport;
            manager.playerPrefab = playerPrefab;
            manager.autoCreatePlayer = true;
            manager.maxConnections = 16;
            manager.runInBackground = true;
            manager.dontDestroyOnLoad = true;
            transport.port = 7777;
            transport.debugLog = false;
        }

        private static void CreateRuntime()
        {
            var runtimeObject = new GameObject("Dusk Next Runtime");
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = runtimeObject.AddComponent<DuskInfrastructure.Runtime.DuskNextRuntime>();
            runtime.autoStartHost = false;
            runtime.createOfflinePlayerOnStart = true;
            runtime.serverAddress = "127.0.0.1";
            runtime.serverPort = 7777;
            DuskAtmosphereDirector atmosphere = runtimeObject.AddComponent<DuskAtmosphereDirector>();
            atmosphere.runtime = runtime;
            atmosphere.minutesPerRealSecond = runtime.minutesPerRealSecond;
        }

        private static void CreatePresentation()
        {
            var environmentObject = new GameObject("Dusk Next Environment Presenter");
            DuskEnvironmentPresenter environment = environmentObject.AddComponent<DuskEnvironmentPresenter>();
            var sunObject = new GameObject("Dusk Next Weather Sun");
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .78f;
            environment.sun = sun;
            RenderSettings.sun = sun;
            var fillObject = new GameObject("Dusk Next Village Fill Light");
            Light fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 1.05f;
            fill.color = new Color(.58f, .70f, .82f);
            fill.shadows = LightShadows.None;
            environment.fill = fill;
            var rainRoot = new GameObject("Rain Root");
            ParticleSystem rain = CreateParticles(rainRoot.transform, "Rain", new Color(.55f, .7f, .85f, .65f), .08f, .7f, 32f);
            var snowRoot = new GameObject("Snow Root");
            ParticleSystem snow = CreateParticles(snowRoot.transform, "Snow", new Color(.9f, .94f, 1f, .8f), .12f, .35f, 18f);
            environment.rainRoot = rainRoot.transform;
            environment.rain = rain;
            environment.snow = snow;
            var hudObject = new GameObject("Dusk Next HUD");
            DuskNextHud hud = hudObject.AddComponent<DuskNextHud>();
            hud.runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
        }

        private static ParticleSystem CreateParticles(Transform parent, string name, Color color, float size, float speed, float lifetime)
        {
            var particleObject = new GameObject(name);
            particleObject.transform.SetParent(parent, false);
            particleObject.transform.localPosition = new Vector3(0f, 14f, 0f);
            ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.maxParticles = 6000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = color;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(70f, 1f, 70f);
            var renderer = particleObject.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .08f;
            renderer.lengthScale = 2.5f;
            return particles;
        }

        private static void CreateFallbackCamera()
        {
            var cameraObject = new GameObject("Offline Fallback Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.18f, .28f, .42f);
            camera.fieldOfView = 65f;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 1200f;
            cameraObject.transform.position = new Vector3(0f, 12f, -18f);
            cameraObject.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string folder = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder);
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(scene => scene.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}


