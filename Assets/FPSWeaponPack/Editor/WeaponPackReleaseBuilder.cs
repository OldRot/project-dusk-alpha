using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Animations.Rigging;
using Unity.AI.Navigation;

namespace FPSWeaponPack.Editor
{
    public static class WeaponPackReleaseBuilder
    {
        private const string Root = "Assets/FPSWeaponPack";
        private const string ModelPath = Root + "/Models/Hero_SCART_Pro.fbx";

        [MenuItem("FPS Weapon Pack/Build Release Assets")]
        public static void BuildReleaseAssets()
        {
            BuildAnimatorController();
            BuildExpandedAnimatorControllers();
            BuildPrefabs();
            BuildExpandedPrefabs();
            BuildVerificationScene();
            ExportPackage();
            AssetDatabase.SaveAssets();
        }

        private static void BuildAnimatorController()
        {
            string path = Root + "/Animation/Weapon_SCART.controller";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                controller.AddLayer("Base Layer");
                controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
                controller.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
                controller.AddParameter("ADS", AnimatorControllerParameterType.Bool);
            }
            var clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__") && c.length > 0.01f)
                .GroupBy(c => c.name.Replace("ACT_", ""))
                .ToDictionary(g => g.Key, g => g.First());
            var machine = controller.layers[0].stateMachine;
            var existing = machine.states.Select(s => s.state.name).ToHashSet();
            foreach (var clip in clips.Values)
            {
                string name = clip.name.Replace("ACT_", "");
                if (existing.Contains(name)) continue;
                var state = machine.AddState(name, new Vector3(300 + machine.states.Length * 180, 80));
                state.motion = clip;
                state.writeDefaultValues = true;
            }
            var idle = machine.states.FirstOrDefault(s => s.state.name.Equals("Idle", StringComparison.OrdinalIgnoreCase));
            if (idle.state != null) machine.defaultState = idle.state;
            AddAnyState(machine, "FireRecoil", "Fire");
            AddAnyState(machine, "Reload", "Reload");
            AddAnyState(machine, "ADS", "ADS");
            EditorUtility.SetDirty(controller);
        }

        private static void AddAnyState(AnimatorStateMachine machine, string stateName, string parameter)
        {
            var target = machine.states.FirstOrDefault(s => s.state.name == stateName).state;
            if (target == null) return;
            var transition = machine.anyStateTransitions.FirstOrDefault(t => t.destinationState == target && t.name == "Any_" + parameter);
            if (transition != null) return;
            transition = machine.AddAnyStateTransition(target);
            transition.name = "Any_" + parameter;
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.AddCondition(AnimatorConditionMode.If, 0f, parameter);
        }


        private static void BuildExpandedAnimatorControllers()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models/Weapons" }))
            {
                string modelPath = AssetDatabase.GUIDToAssetPath(guid);
                string weaponName = Path.GetFileNameWithoutExtension(modelPath);
                var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__") && c.length > .01f).ToList();
                if (clips.Count == 0) continue;
                string path = Root + "/Animation/" + weaponName + ".controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (controller == null)
                {
                    controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                    controller.AddLayer("Base Layer");
                    controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
                    controller.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
                    controller.AddParameter("ADS", AnimatorControllerParameterType.Bool);
                }
                var machine = controller.layers[0].stateMachine;
                foreach (var clip in clips)
                {
                    string stateName = ExtractActionName(clip.name);
                    if (machine.states.Any(s => s.state.name == stateName)) continue;
                    var state = machine.AddState(stateName, new Vector3(300 + machine.states.Length * 180, 80));
                    state.motion = clip;
                    state.writeDefaultValues = true;
                }
                var idle = machine.states.FirstOrDefault(s => s.state.name == "Idle").state;
                if (idle != null) machine.defaultState = idle;
                AddAnyState(machine, "FireRecoil", "Fire");
                AddAnyState(machine, "Reload", "Reload");
                AddAnyState(machine, "ADS", "ADS");
                EditorUtility.SetDirty(controller);
            }
        }

        private static string ExtractActionName(string clipName)
        {
            int marker = clipName.IndexOf("ACT_", StringComparison.Ordinal);
            return marker >= 0 ? clipName.Substring(marker + 4) : clipName;
        }

        private static void BuildExpandedPrefabs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models" }))
            {
                string modelPath = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(modelPath);
                if (name == "Hero_SCART_Pro" || name == "Hero_SCART_Accessories" || name == "FPS_Hand_R" || name == "FPS_Hand_L") continue;
                string category = modelPath.Split('/')[3];
                string prefabCategory = modelPath.Contains("/Buildings/Apocalyptic/") ? "Buildings/Apocalyptic" : category;
                CreatePrefab(name, modelPath, name.StartsWith("WPN_", StringComparison.Ordinal), prefabCategory);
            }
        }

        private static void BuildPrefabs()
        {
            CreatePrefab("Hero_SCART_Pro", ModelPath, true);
            CreatePrefab("Hero_SCART_Accessories", Root + "/Models/Hero_SCART_Accessories.fbx", false);
            CreatePrefab("FPS_Hand_R", Root + "/Models/FPS_Hand_R.fbx", false);
            CreatePrefab("FPS_Hand_L", Root + "/Models/FPS_Hand_L.fbx", false);
        }

        private static void CreatePrefab(string name, string modelPath, bool installRig, string category = "")
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) { Debug.LogWarning("Missing model for prefab: " + modelPath); return; }
            string prefabFolder = Root + "/Prefabs" + (string.IsNullOrEmpty(category) ? "" : "/" + category.Replace("/", "/"));
            Directory.CreateDirectory(prefabFolder);
            string path = prefabFolder + "/" + name + ".prefab";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                instance.name = name;
                if (installRig) InstallRig(instance);
                if (name.StartsWith("BLD_APOC_", StringComparison.Ordinal)) InstallBuildingAI(instance);
                PrefabUtility.SaveAsPrefabAsset(instance, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        private static void InstallBuildingAI(GameObject root)
        {
            var metadata = root.AddComponent<FPSWeaponPack.ApocalypticBuildingMetadata>();
            var surfaces = new System.Collections.Generic.List<Transform>();
            var entrances = new System.Collections.Generic.List<Transform>();
            Transform bounds = null;
            var boundsRenderer = root.GetComponentInChildren<Renderer>();
            if (boundsRenderer != null)
            {
                Bounds b = boundsRenderer.bounds;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                    b.Encapsulate(renderer.bounds);
                metadata.Configure("apocalypse", b.size, null);
            }
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (renderer.name.Contains("NAV_") || renderer.name.Contains("GroundFloor"))
                    surfaces.Add(renderer.transform);
            }
            // Blender exports AI marker empties with these names. Fall back to
            // procedural markers when a source file lacks them.
            foreach (var marker in root.GetComponentsInChildren<Transform>(true))
            {
                if (marker.name.StartsWith("AI_Entrance_", StringComparison.Ordinal)) entrances.Add(marker);
                if (marker.name == "AI_InteriorBounds") bounds = marker;
            }
            float width = metadata.buildingSizeMeters.x;
            float depth = metadata.buildingSizeMeters.z;
            if (entrances.Count == 0)
            {
                for (int i = 0; i < 2; i++)
                {
                    var marker = new GameObject("AI_Entrance_" + i);
                    marker.transform.SetParent(root.transform, false);
                    marker.transform.localPosition = new Vector3(i == 0 ? -width * .22f : width * .22f, .05f, -depth * .5f - .4f);
                    entrances.Add(marker.transform);
                }
            }
            if (bounds == null)
            {
                var boundsMarker = new GameObject("AI_InteriorBounds");
                boundsMarker.transform.SetParent(root.transform, false);
                boundsMarker.transform.localScale = new Vector3(metadata.buildingSizeMeters.x * .9f,
                    metadata.buildingSizeMeters.y * .85f, metadata.buildingSizeMeters.z * .9f);
                boundsMarker.transform.localPosition = new Vector3(0, metadata.buildingSizeMeters.y * .42f, 0);
                bounds = boundsMarker.transform;
            }
            metadata.navigationSurfaces = surfaces;
            metadata.entrances = entrances;
            metadata.interiorBounds = bounds;
            var navSurface = root.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.layerMask = ~0;
            navSurface.defaultArea = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);
                if (renderer.name.Contains("Wall") || renderer.name.Contains("Column") || renderer.name.Contains("Beam") ||
                    renderer.name.Contains("Desk") || renderer.name.Contains("Bed") || renderer.name.Contains("Shelf") ||
                    renderer.name.Contains("Machine") || renderer.name.Contains("Pew") || renderer.name.Contains("Altar") ||
                    renderer.name.Contains("Floor") || renderer.name.Contains("FacadePanels"))
                {
                    var meshFilter = renderer.GetComponent<MeshFilter>();
                    if (meshFilter != null && meshFilter.sharedMesh != null)
                    {
                        var collider = renderer.gameObject.AddComponent<MeshCollider>();
                        collider.sharedMesh = meshFilter.sharedMesh;
                        collider.convex = false;
                    }
                }
            }
            EditorUtility.SetDirty(navSurface);
            EditorUtility.SetDirty(metadata);
        }

        private static void InstallRig(GameObject root)
        {
            var receiver = FindDeep(root, "Receiver");
            var barrel = FindDeep(root, "Barrel");
            var magazine = FindDeep(root, "Magazine");
            var trigger = FindDeep(root, "Trigger");
            var safety = FindDeep(root, "Safety");
            var stock = FindDeep(root, "Stock");
            if (receiver == null) { Debug.LogWarning("Receiver bone not found; rig skipped."); return; }

            var rigBuilder = root.AddComponent<RigBuilder>();
            var forward = new GameObject("ForwardAimTarget");
            forward.transform.SetParent(root.transform, false);
            forward.transform.localPosition = new Vector3(.5f, 0f, .08f);
            var aimRigObject = new GameObject("WeaponAimRig");
            aimRigObject.transform.SetParent(root.transform, false);
            var aimRig = aimRigObject.AddComponent<Rig>();
            var aim = aimRigObject.AddComponent<MultiAimConstraint>();
            aim.data.constrainedObject = receiver;
            aim.data.sourceObjects.Add(new WeightedTransform(forward.transform, 1f));
            aim.data.aimAxis = MultiAimConstraintData.Axis.X;
            aim.data.upAxis = MultiAimConstraintData.Axis.Y;
            aim.weight = 1f;
            aim.enabled = false;
            rigBuilder.layers.Add(new RigLayer(aimRig));

            var rightTarget = CreateGripTarget(root, "RightGripTarget", new Vector3(-.105f, -.035f, -.045f));
            var leftTarget = CreateGripTarget(root, "LeftGripTarget", new Vector3(.205f, 0f, .055f));
            var rightIK = AddHandIK(root, rigBuilder, "RightHandIK", rightTarget);
            var leftIK = AddHandIK(root, rigBuilder, "LeftHandIK", leftTarget);
            rightIK.enabled = false; leftIK.enabled = false;

            var driver = root.AddComponent<FPSWeaponPack.WeaponRigDriver>();
            driver.rightHandIK = rightIK;
            driver.leftHandIK = leftIK;
            driver.weaponAim = aim;
            root.AddComponent<FPSWeaponPack.WeaponRigMetadata>().Configure(receiver, barrel, magazine, trigger, safety, stock, forward.transform, rightTarget, leftTarget);
        }

        private static Transform CreateGripTarget(GameObject root, string name, Vector3 position)
        {
            var target = new GameObject(name);
            target.transform.SetParent(root.transform, false);
            target.transform.localPosition = position;
            return target.transform;
        }

        private static TwoBoneIKConstraint AddHandIK(GameObject root, RigBuilder builder, string name, Transform target)
        {
            var chain = new GameObject(name + "_Proxy");
            chain.transform.SetParent(root.transform, false);
            var rig = chain.AddComponent<Rig>();
            var upper = new GameObject("Upper").transform;
            upper.SetParent(chain.transform, false); upper.localPosition = new Vector3(0f, 0f, .28f);
            var lower = new GameObject("Lower").transform;
            lower.SetParent(upper, false); lower.localPosition = new Vector3(0f, 0f, .26f);
            var tip = new GameObject("Tip").transform;
            tip.SetParent(lower, false); tip.localPosition = new Vector3(0f, 0f, .08f);
            var ik = chain.AddComponent<TwoBoneIKConstraint>();
            ik.data.root = upper; ik.data.mid = lower; ik.data.tip = tip; ik.data.target = target;
            ik.data.targetPositionWeight = 1f; ik.data.targetRotationWeight = 1f;
            builder.layers.Add(new RigLayer(rig));
            return ik;
        }

        private static Transform FindDeep(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        public static void BuildVerificationScene() => WeaponPackImporter.CreateVerificationScene();

        private static void CopyPackageDocumentation()
        {
            string packRoot = Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, ".."));
            string destination = Root + "/Documentation";
            Directory.CreateDirectory(destination);
            string[] files = { "LICENSE.txt", "README.md" };
            foreach (string file in files)
            {
                string source = Path.Combine(packRoot, file);
                if (File.Exists(source)) File.Copy(source, Path.Combine(destination, file), true);
            }
            string docsSource = Path.Combine(packRoot, "04_Documentation");
            foreach (string file in new[] { "ImportGuide.md", "AnimationGuide.md", "TechnicalSpecification.md", "Provenance.md" })
            {
                string source = Path.Combine(docsSource, file);
                if (File.Exists(source)) File.Copy(source, Path.Combine(destination, file), true);
            }
        }

        private static void ExportPackage()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string output = Path.GetFullPath(Path.Combine(project, "..", "02_Exports", "FPS_Weapon_Pack.unitypackage"));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            CopyPackageDocumentation();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
#pragma warning disable CS0618
            AssetDatabase.ExportPackage(Root, output, ExportPackageOptions.Recurse);
#pragma warning restore CS0618
            Debug.Log("UNITY_PACKAGE_EXPORTED " + output);
        }
    }
}
