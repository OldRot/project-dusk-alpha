using System.Collections.Generic;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Runtime;
using UnityEngine;

namespace DuskFeatures.World
{
    /// <summary>Streams deterministic terrain and landmark meshes around the local player.</summary>
    public sealed class DuskWorldRenderer : MonoBehaviour, IDuskWorldRenderer
    {
        private const int ChunkSize = 128;
        private const int Resolution = 48; // 2401 verts/chunk at 2.67 m spacing: smoother silhouettes under low sun (Sons-style terrain read)
        private const int ViewDistance = 5;
        public const int PlayableChunkTotal = 9;
        private const int PlayableChunkRadius = 1;

        /// <summary>Deterministic 3x3 offsets; the center is always built first.</summary>
        public static IReadOnlyList<Vector2Int> PlayableChunkOffsets { get; } = BuildPlayableChunkOffsets();
        private readonly Dictionary<long, Transform> chunks = new Dictionary<long, Transform>();
        private readonly List<GameObject> infrastructureObjects = new List<GameObject>();
        private uint currentSeed;
        private uint infrastructureSeed;
        private bool infrastructureBuilt;
        private DuskWorldGenerator generator;
        private Transform player;
        private Material terrainMaterial;
        private Material detailMaterial;
        private Material foliageMaterial;
        private Material waterMaterial;
        private DuskApprovedAssetLibrary.ApprovedMesh approvedTree;
        private DuskApprovedAssetLibrary.ApprovedMesh approvedPine;
        private DuskApprovedAssetLibrary.ApprovedMesh approvedBuilding;
        private DuskVillageBuildingSet villageNear;
        private DuskVillageBuildingSet villageMid;
        private DuskVillageBuildingSet villageFar;
        private int currentChunkX = int.MinValue;
        private int currentChunkZ = int.MinValue;

        /// <summary>Seconds of chunk building allowed per frame; one chunk is always completed.</summary>
        public float streamFrameBudget = .016f; // 16ms ~ 60fps budget, allows more work per frame

        // Chunks are streamed nearest-first in small time-sliced steps instead of
        // all at once, so the opening area appears behind a loading screen without
        // a single long frame. The step count is fixed for a view distance, which
        // keeps the reported percentage deterministic.
        private readonly List<long> pending = new List<long>();
        private readonly List<long> obsolete = new List<long>();
        private readonly HashSet<long> playableChunkKeys = new HashSet<long>();
        private int plannedChunkCount;
        private int lastReportedStreamedChunkCount;
        private bool initialChunksReported;
        private long activeChunkKey;
        private Transform activeChunkRoot;
        private int activeChunkPhase;

        public bool StreamingComplete => pending.Count == 0;
        public int PlannedChunkCount => plannedChunkCount;
        public int StreamedChunkCount => plannedChunkCount - pending.Count;

        /// <summary>Number of the nine chunks required around the local player.</summary>
        public int PlayableChunkCount
        {
            get
            {
                int count = 0;
                foreach (long key in playableChunkKeys) if (chunks.ContainsKey(key)) count++;
                return count;
            }
        }

        /// <summary>True only after the 3x3 chunk area around the player is complete.</summary>
        public bool IsPlayableAreaReady => PlayableChunkCount >= PlayableChunkTotal;

        /// <summary>Number of live streamed chunks, including ones awaiting unload.</summary>
        public int ChunkCount => chunks.Count;

        /// <summary>Number of generated surface materials owned by this renderer.</summary>
        public int GeneratedMaterialCount
        {
            get
            {
                int count = 0;
                if (terrainMaterial != null) count++;
                if (detailMaterial != null) count++;
                if (foliageMaterial != null) count++;
                if (waterMaterial != null) count++;
                return count;
            }
        }

        /// <summary>Seed used by the currently generated world.</summary>
        public uint CurrentSeed => currentSeed;

        /// <summary>Applies deterministic weather wetness to generated surfaces.</summary>
        public void ApplyEnvironmentWetness(float wetness)
        {
            float value = Mathf.Clamp01(wetness);
            if (terrainMaterial != null && terrainMaterial.HasProperty("_Wetness"))
                terrainMaterial.SetFloat("_Wetness", value);
            if (foliageMaterial != null && foliageMaterial.HasProperty("_Wetness"))
                foliageMaterial.SetFloat("_Wetness", value);
            DuskApprovedAssetLibrary.ApplyWetness(approvedTree, value);
            DuskApprovedAssetLibrary.ApplyWetness(approvedPine, value);
        }

        public void Initialize(uint seed, Transform localPlayer)
        {
            ResetGeneratedWorld();
            PrepareMaterials(seed);
            FinalizeWorld(localPlayer);
        }

        /// <summary>
        /// First half of startup: generator, materials and approved asset loading.
        /// Kept separate so the loading routine can spread the blocking work
        /// across frames instead of one long freeze.
        /// </summary>
        public void PrepareMaterials(uint seed)
        {
            if (generator != null && generator.Seed == seed && terrainMaterial != null &&
                detailMaterial != null && foliageMaterial != null && waterMaterial != null)
            {
                currentSeed = seed;
                return;
            }

            ResetGeneratedWorld();
            currentSeed = seed;
            generator = new DuskWorldGenerator(seed);
            terrainMaterial = CreateTerrainMaterial();
            detailMaterial = CreateBiomePropMaterial();
            foliageMaterial = CreateFoliageMaterial();
            waterMaterial = CreateMaterial(new Color(.06f, .26f, .30f, .72f), .94f);
            LoadApprovedAssets();
            if (waterMaterial.HasProperty("_Surface")) waterMaterial.SetFloat("_Surface", 1f);
            if (waterMaterial.HasProperty("_Blend")) waterMaterial.SetFloat("_Blend", 0f);
            if (waterMaterial.HasProperty("_Metallic")) waterMaterial.SetFloat("_Metallic", .02f);
            if (waterMaterial.HasProperty("_Smoothness")) waterMaterial.SetFloat("_Smoothness", .92f);
            if (waterMaterial.HasProperty("_BaseColor")) waterMaterial.SetColor("_BaseColor", new Color(.07f, .28f, .32f, .68f));
            if (waterMaterial.HasProperty("_ZWrite")) waterMaterial.SetFloat("_ZWrite", 0f);
            if (waterMaterial.HasProperty("_SrcBlend")) waterMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (waterMaterial.HasProperty("_DstBlend")) waterMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            waterMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            waterMaterial.DisableKeyword("_ALPHATEST_ON");
            waterMaterial.renderQueue = 3000;
        }

        /// <summary>
        /// Second half of startup: landmark infrastructure and the nearest-first
        /// chunk plan around the player. Requires PrepareMaterials first.
        /// </summary>
        public void FinalizeWorld(Transform localPlayer)
        {
            if (localPlayer == null) return;
            player = localPlayer;
            if (!infrastructureBuilt || infrastructureSeed != currentSeed) BuildInfrastructure();
            PlanChunks(Mathf.FloorToInt(player.position.x / ChunkSize), Mathf.FloorToInt(player.position.z / ChunkSize));
        }

        /// <summary>Streams the next slice of planned chunks. Call once per frame.</summary>
        public void RebuildVisibleChunks(bool force = false)
        {
            if (generator == null || player == null) return;
            int cx = Mathf.FloorToInt(player.position.x / ChunkSize);
            int cz = Mathf.FloorToInt(player.position.z / ChunkSize);
            if (force || cx != currentChunkX || cz != currentChunkZ) PlanChunks(cx, cz);
            Stream(force ? float.PositiveInfinity : streamFrameBudget);
        }

        /// <summary>Builds every planned chunk immediately, for tests and automated captures.</summary>
        public void CompleteStreaming()
        {
            while (pending.Count > 0 || activeChunkRoot != null) Stream(float.PositiveInfinity);
        }

        /// <summary>
        /// Removes every object and material generated for the previous seed. A
        /// client that receives a new authoritative seed must never keep chunks
        /// from the old world visible.
        /// </summary>
        private void ResetGeneratedWorld()
        {
            ReleaseApprovedAssets();
            foreach (KeyValuePair<long, Transform> pair in chunks)
                DestroyChunkRoot(pair.Value);
            chunks.Clear();

            if (activeChunkRoot != null)
            {
                DestroyChunkRoot(activeChunkRoot);
                activeChunkRoot = null;
            }
            activeChunkKey = 0;
            activeChunkPhase = 0;
            pending.Clear();
            obsolete.Clear();
            playableChunkKeys.Clear();
            plannedChunkCount = 0;
            lastReportedStreamedChunkCount = 0;
            initialChunksReported = false;
            currentChunkX = int.MinValue;
            currentChunkZ = int.MinValue;

            for (int i = 0; i < infrastructureObjects.Count; i++)
                DestroyGeneratedObject(infrastructureObjects[i], false);
            infrastructureObjects.Clear();
            infrastructureBuilt = false;
            infrastructureSeed = 0u;

            DestroyGeneratedMaterial(terrainMaterial);
            DestroyGeneratedMaterial(detailMaterial);
            DestroyGeneratedMaterial(foliageMaterial);
            DestroyGeneratedMaterial(waterMaterial);
            terrainMaterial = null;
            detailMaterial = null;
            foliageMaterial = null;
            waterMaterial = null;
        }

        private void PlanChunks(int cx, int cz)
        {
            currentChunkX = cx; currentChunkZ = cz;
            initialChunksReported = false;
            lastReportedStreamedChunkCount = 0;
            if (activeChunkRoot != null)
            {
                DestroyChunkRoot(activeChunkRoot);
                activeChunkRoot = null;
                activeChunkPhase = 0;
            }
            var wanted = new HashSet<long>();
            pending.Clear(); obsolete.Clear(); playableChunkKeys.Clear();
            // The 3x3 opening area is planned first and explicitly, followed by
            // concentric outer rings. This keeps the first nine completed chunks
            // deterministic even when the player crosses a chunk boundary.
            for (int index = 0; index < PlayableChunkOffsets.Count; index++)
            {
                Vector2Int offset = PlayableChunkOffsets[index];
                long key = Key(cx + offset.x, cz + offset.y);
                wanted.Add(key);
                playableChunkKeys.Add(key);
                if (!chunks.ContainsKey(key)) pending.Add(key);
            }
            // Rings grow outward from the player so the ground under the local
            // player always exists before the distant landscape does.
            for (int ring = PlayableChunkRadius + 1; ring <= ViewDistance; ring++)
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                        long key = Key(cx + x, cz + z);
                        wanted.Add(key);
                        if (!chunks.ContainsKey(key)) pending.Add(key);
                    }
            foreach (var pair in chunks) if (!wanted.Contains(pair.Key)) obsolete.Add(pair.Key);
            // The plan covers the complete target ring, not only chunks that are
            // missing at this instant. Existing chunks remain live while a replan
            // streams its new edges in the background.
            plannedChunkCount = wanted.Count;
        }

        private void Stream(float budgetSeconds)
        {
            float start = Time.realtimeSinceStartup;
            // One chunk phase is committed per call. The caller invokes Stream once
            // per frame, so even unusually expensive prop assembly cannot block the
            // loading UI for multiple frames.
            if (activeChunkRoot != null)
            {
                ContinueActiveChunk();
            }
            else if (pending.Count > 0)
            {
                activeChunkKey = pending[0];
                activeChunkPhase = 0;
                activeChunkRoot = CreateChunkRoot(activeChunkKey);
                ContinueActiveChunk();
            }

            if (Time.realtimeSinceStartup - start < budgetSeconds && activeChunkRoot == null && pending.Count > 0)
            {
                activeChunkKey = pending[0];
                activeChunkPhase = 0;
                activeChunkRoot = CreateChunkRoot(activeChunkKey);
                ContinueActiveChunk();
            }

            int streamedChunkCount = plannedChunkCount - pending.Count;
            if (streamedChunkCount >= lastReportedStreamedChunkCount + 10)
            {
                lastReportedStreamedChunkCount = streamedChunkCount;
                Debug.Log("[DuskNext Streaming] PROGRESS " + streamedChunkCount + "/" + plannedChunkCount);
            }

            if (pending.Count == 0 && activeChunkRoot == null)
            {
                // Out-of-range chunks stay until their replacements exist, so moving
                // never opens a hole at the edge of the view. Unload them before
                // reporting the completed ring to keep the live count consistent.
                if (obsolete.Count > 0)
                {
                    foreach (long key in obsolete)
                    {
                        Transform obsoleteRoot = chunks[key];
                        DestroyChunkRoot(obsoleteRoot);
                        chunks.Remove(key);
                    }
                    obsolete.Clear();
                }
                if (!initialChunksReported)
                {
                    initialChunksReported = true;
                    Debug.Log("[DuskNext Streaming] COMPLETE CHUNKS " + chunks.Count + "/" + plannedChunkCount);
                }
            }
        }

        private Transform CreateChunkRoot(long key)
        {
            int cx = (int)(key >> 32);
            int cz = (int)(key & 0xFFFFFFFFL);
            GameObject root = new GameObject($"Chunk_{cx}_{cz}");
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(cx * ChunkSize, 0f, cz * ChunkSize);
            return root.transform;
        }

        private void ContinueActiveChunk()
        {
            int cx = (int)(activeChunkKey >> 32);
            int cz = (int)(activeChunkKey & 0xFFFFFFFFL);
            if (activeChunkPhase == 0)
            {
                BuildTerrain(activeChunkRoot, cx, cz);
                activeChunkPhase = 1;
            }
            else if (activeChunkPhase == 1)
            {
                int chunkDistance = Mathf.Max(Mathf.Abs(cx - currentChunkX), Mathf.Abs(cz - currentChunkZ));
                bool useApprovedTree = chunkDistance <= 2;
                // Full-density approved vegetation is used near the player; distant chunks use lighter sampling.
                int detailSamples = chunkDistance <= 2 ? 960 : chunkDistance <= 4 ? 480 : 180;
                DuskWorldDetailBuilder.Build(activeChunkRoot, generator, cx, cz, detailMaterial, foliageMaterial,
                    approvedTree, useApprovedTree, detailSamples, approvedPine);
                activeChunkPhase = 2;
            }
            else
            {
                int chunkDistance = Mathf.Max(Mathf.Abs(cx - currentChunkX), Mathf.Abs(cz - currentChunkZ));
                // FBX village houses extract as disconnected shards (walls lost in
                // combining); procedural solid buildings are used until that path
                // is repaired (see FAZ6 design doc). Approved trees/pines unaffected.
                DuskCityBuilder.Build(activeChunkRoot, generator, cx, cz, detailMaterial, null, null);
                // The hand-built spawn village (enterable structures, roads,
                // vehicles, Blender houses) lives in the origin chunk. It was
                // previously only exercised by tests, leaving spawn as bare forest.
                if (cx == 0 && cz == 0)
                {
                    DuskSpawnCityDetails.Build(activeChunkRoot, generator);
                }
                chunks[activeChunkKey] = activeChunkRoot;
                pending.Remove(activeChunkKey);
                activeChunkRoot = null;
                activeChunkPhase = 0;
            }
        }

        private void BuildTerrain(Transform root, int cx, int cz)
        {
            int rowSize = Resolution + 1;
            int vertices = rowSize * rowSize;
            var mesh = new Mesh { name = $"Terrain_{cx}_{cz}" };
            mesh.indexFormat = vertices > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            var points = new Vector3[vertices]; var colors = new Color[vertices]; var uvs = new Vector2[vertices];
            var normals = new Vector3[vertices]; var heights = new float[vertices];
            float spacing = ChunkSize / (float)Resolution;

            // Sample the height field once per grid vertex. Slope and normals are
            // derived from the same samples, avoiding five extra Height calls per
            // vertex while keeping neighbouring chunks' edge normals identical.
            for (int z = 0; z <= Resolution; z++)
            for (int x = 0; x <= Resolution; x++)
            {
                int index = z * rowSize + x;
                float wx = cx * ChunkSize + x * spacing;
                float wz = cz * ChunkSize + z * spacing;
                heights[index] = generator.Height(wx, wz);
            }

            for (int z = 0; z <= Resolution; z++)
            for (int x = 0; x <= Resolution; x++)
            {
                int index = z * rowSize + x;
                float wx = cx * ChunkSize + x * spacing;
                float wz = cz * ChunkSize + z * spacing;
                float y = heights[index];
                points[index] = new Vector3(x * spacing, y, z * spacing);
                uvs[index] = new Vector2(x / (float)Resolution, z / (float)Resolution);

                float left = x > 0 ? heights[index - 1] : generator.Height(wx - spacing, wz);
                float right = x < Resolution ? heights[index + 1] : generator.Height(wx + spacing, wz);
                float back = z > 0 ? heights[index - rowSize] : generator.Height(wx, wz - spacing);
                float front = z < Resolution ? heights[index + rowSize] : generator.Height(wx, wz + spacing);
                float gradientX = (right - left) / (spacing * 2f);
                float gradientZ = (front - back) / (spacing * 2f);
                float slope = Mathf.Sqrt(gradientX * gradientX + gradientZ * gradientZ);
                normals[index] = new Vector3(-gradientX, 1f, -gradientZ).normalized;
                colors[index] = BiomeColor(generator.Biome(wx, wz), generator.IsRoad(wx, wz), generator.IsNavigableTrail(wx, wz), wx, wz, y, slope);
            }
            var triangles = new int[Resolution * Resolution * 6]; int t = 0;
            for (int z = 0; z < Resolution; z++) for (int x = 0; x < Resolution; x++)
            {
                int a = z * rowSize + x, b = a + 1, c = a + rowSize, d = c + 1;
                triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
            }
            mesh.vertices = points; mesh.colors = colors; mesh.uv = uvs; mesh.normals = normals; mesh.triangles = triangles;
            mesh.RecalculateBounds();
            var filter = root.gameObject.AddComponent<MeshFilter>(); filter.sharedMesh = mesh;
            var renderer = root.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = terrainMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            var collider = root.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = mesh;
        }

        private DuskVillageBuildingSet SelectVillage(int distance)
        {
            if (distance <= 1 && villageNear != null) return villageNear;
            if (distance == 2 && villageMid != null) return villageMid;
            return villageFar ?? villageMid ?? villageNear;
        }

        private void ReleaseApprovedAssets()
        {
            DuskApprovedAssetLibrary.Release(approvedTree);
            DuskApprovedAssetLibrary.Release(approvedPine);
            DuskApprovedAssetLibrary.Release(approvedBuilding);
            villageNear?.Release();
            villageMid?.Release();
            villageFar?.Release();
            approvedTree = null;
            approvedPine = null;
            approvedBuilding = null;
            villageNear = null;
            villageMid = null;
            villageFar = null;
        }

        private void LoadApprovedAssets()
        {
            approvedTree = null;
            approvedBuilding = null;
            approvedPine = null;
            villageNear = null;
            villageMid = null;
            villageFar = null;
            try
            {
                if (DuskApprovedAssetLibrary.TryLoadTree(out DuskApprovedAssetLibrary.ApprovedMesh tree) && tree.IsValid)
                    approvedTree = tree;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"Approved tree asset could not be loaded; using procedural trees. {exception.Message}");
            }
            try
            {
                if (DuskApprovedAssetLibrary.TryLoadPine(out DuskApprovedAssetLibrary.ApprovedMesh pine) && pine.IsValid)
                    approvedPine = pine;
                villageNear = DuskVillageBuildingSet.Load(0);
                villageMid = DuskVillageBuildingSet.Load(1);
                villageFar = DuskVillageBuildingSet.Load(2);
                if (DuskApprovedAssetLibrary.TryLoadBuilding(out DuskApprovedAssetLibrary.ApprovedMesh building) && building.IsValid)
                    approvedBuilding = building;
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"Approved building asset could not be loaded; using procedural buildings. {exception.Message}");
            }
        }

        private void DestroyChunkRoot(Transform root)
        {
            if (root == null) return;
            var meshes = new HashSet<Mesh>();
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i] != null ? filters[i].sharedMesh : null;
                if (mesh != null && !IsPersistentAsset(mesh)) meshes.Add(mesh);
            }
            MeshCollider[] colliders = root.GetComponentsInChildren<MeshCollider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Mesh mesh = colliders[i] != null ? colliders[i].sharedMesh : null;
                if (mesh != null && !IsPersistentAsset(mesh)) meshes.Add(mesh);
            }
            DestroyGeneratedObject(root.gameObject, false);
            foreach (Mesh mesh in meshes) DestroyGeneratedAsset(mesh);
        }

        private static void DestroyGeneratedObject(GameObject target, bool destroyMesh)
        {
            if (target == null) return;
            target.SetActive(false);
            if (destroyMesh)
            {
                MeshFilter filter = target.GetComponent<MeshFilter>();
                Mesh mesh = filter != null ? filter.sharedMesh : null;
                if (mesh != null) DestroyGeneratedAsset(mesh);
            }
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        private static void DestroyGeneratedMaterial(Material material)
        {
            if (material == null) return;
            if (Application.isPlaying) Object.Destroy(material);
            else Object.DestroyImmediate(material);
        }

        // Built-in primitive meshes (Cube/Cylinder/...) and other persistent
        // assets must never be destroyed with a chunk: spawn-city props share
        // the built-in meshes, and destroying them errors in the editor and
        // corrupts every primitive in the player.
        private static bool IsPersistentAsset(Object asset)
        {
            if (asset == null) return true;
#if UNITY_EDITOR
            return UnityEditor.EditorUtility.IsPersistent(asset);
#else
            string n = asset.name;
            return n == "Cube" || n == "Cylinder" || n == "Sphere" || n == "Capsule" || n == "Plane" || n == "Quad" || n == "Cone";
#endif
        }

        private static void DestroyGeneratedAsset(Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Object.Destroy(asset);
            else Object.DestroyImmediate(asset);
        }

        private static IReadOnlyList<Vector2Int> BuildPlayableChunkOffsets()
        {
            var offsets = new List<Vector2Int>(PlayableChunkTotal) { Vector2Int.zero };
            for (int z = -PlayableChunkRadius; z <= PlayableChunkRadius; z++)
                for (int x = -PlayableChunkRadius; x <= PlayableChunkRadius; x++)
                {
                    if (x == 0 && z == 0) continue;
                    offsets.Add(new Vector2Int(x, z));
                }
            return offsets;
        }

        private void BuildInfrastructure()
        {
            infrastructureBuilt = true;
            infrastructureSeed = currentSeed;
            // Water is generated per chunk only below genuine wetland samples. A global plane used to
            // cover the entire map and was the main source of the flat green screenshot.
            for (int i = 0; i < 44; i++)
            {
                float angle = i / 44f * Mathf.PI * 2f;
                float radius = 260f + (i % 8) * 145f;
                float x = Mathf.Cos(angle) * radius + Mathf.Sin(i * 2.17f) * 170f;
                float z = Mathf.Sin(angle) * radius + Mathf.Cos(i * 1.73f) * 170f;
                if (DuskSpawnProtection.IsProtected(x, z)) continue;
                bool wetland = generator.IsWetland(x, z);
                if (!wetland && !generator.IsSettlement(x, z) && !generator.IsRoad(x, z)) continue;
                if (wetland)
                {
                    // A terrain-conforming surface disc replaces the old scaled
                    // cylinder. Cylinders exposed a vertical wall around every
                    // pool and could float above or cut through the shoreline.
                    float poolRadiusX = 13f + (i % 5) * 1.5f;
                    float poolRadiusZ = 9f + (i % 4) * 1.5f;
                    GameObject pool = new GameObject("WetlandPool");
                    pool.transform.SetParent(transform, false);
                    pool.transform.position = new Vector3(x, generator.Height(x, z) + .12f, z);
                    Mesh poolMesh = CreateWetlandPoolMesh(poolRadiusX, poolRadiusZ);
                    pool.AddComponent<MeshFilter>().sharedMesh = poolMesh;
                    MeshRenderer poolRenderer = pool.AddComponent<MeshRenderer>();
                    poolRenderer.sharedMaterial = waterMaterial;
                    poolRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    infrastructureObjects.Add(pool);
                }
                // The protected spawn reservation intentionally has no
                // settlement-scale landmarks or generic infrastructure.
            }
        }

        private static Mesh CreateWetlandPoolMesh(float radiusX, float radiusZ)
        {
            const int segments = 28;
            var vertices = new Vector3[segments + 1];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            for (int i = 0; i < segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radiusX, 0f, Mathf.Sin(angle) * radiusZ);
            }
            for (int i = 0; i < segments; i++)
            {
                int current = i + 1;
                int next = (i + 1) % segments + 1;
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = next;
                triangles[i * 3 + 2] = current;
            }
            var mesh = new Mesh { name = "Wetland Pool Surface" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Color BiomeColor(BiomeKind biome, bool road, bool trail, float x, float z, float height, float slope = 0f)
        {
            float broadVariation = Mathf.PerlinNoise(x * .012f + 7.3f, z * .012f - 4.1f);
            float fineVariation = Mathf.PerlinNoise(x * .085f - 2.7f, z * .085f + 8.6f);
            float variation = Mathf.Lerp(.82f, 1.18f, broadVariation) * Mathf.Lerp(.94f, 1.06f, fineVariation);
            if (road) return new Color(.16f * variation, .17f * variation, .175f * variation, 1f);
            if (trail) return new Color(.23f * variation, .19f * variation, .125f * variation, 1f);
            Color color = biome switch
            {
                BiomeKind.Forest => new Color(.115f, .19f, .085f),
                BiomeKind.Wetland => new Color(.085f, .17f, .13f),
                BiomeKind.Scrub => new Color(.19f, .20f, .105f),
                BiomeKind.Meadow => new Color(.18f, .235f, .105f),
                BiomeKind.Ruins => new Color(.205f, .19f, .15f),
                BiomeKind.Industrial => new Color(.17f, .175f, .16f),
                BiomeKind.Ashland => new Color(.135f, .125f, .115f),
                BiomeKind.Highlands => new Color(.16f, .205f, .12f),
                _ => new Color(.15f, .20f, .11f)
            };
            float exposedRock = Mathf.Max(
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(130f, 290f, height)) * .45f,
                Mathf.SmoothStep(.45f, 1.15f, slope) * .6f);
            color = Color.Lerp(color, new Color(.34f, .33f, .29f), exposedRock);
            return new Color(Mathf.Clamp01(color.r * variation * 1.08f), Mathf.Clamp01(color.g * variation * 1.05f), Mathf.Clamp01(color.b * variation * 1.02f), 1f);
        }

        private static Material CreateMaterial(Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { color = color };
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static Material CreateBiomePropMaterial()
        {
            Shader shader = Shader.Find("DuskNext/TerrainLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = "Dusk Biome Props" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(.55f, .5f, .42f));
            if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(.55f, .5f, .42f));
            Material realismStone = Resources.Load<Material>("DuskRealism/Stone");
            Texture2D detailTexture = realismStone != null && realismStone.HasProperty("_BaseMap")
                ? realismStone.GetTexture("_BaseMap") as Texture2D : null;
            if (detailTexture == null) detailTexture = Texture2D.whiteTexture;
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", detailTexture);
                material.SetTextureScale("_BaseMap", new Vector2(3f, 3f));
            }
            if (material.HasProperty("_DetailStrength")) material.SetFloat("_DetailStrength", .32f);
            if (material.HasProperty("_DetailScale")) material.SetFloat("_DetailScale", .24f);
            if (material.HasProperty("_HeightContrast")) material.SetFloat("_HeightContrast", .45f);
            if (material.HasProperty("_AmbientBoost")) material.SetFloat("_AmbientBoost", .85f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .28f);
            return material;
        }

        private static Material CreateFoliageMaterial()
        {
            Shader shader = Shader.Find("DuskNext/FoliageWind");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = "Dusk Wind Foliage" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            Material realismFoliage = Resources.Load<Material>("DuskRealism/Foliage");
            Texture2D foliageTexture = realismFoliage != null && realismFoliage.HasProperty("_BaseMap")
                ? realismFoliage.GetTexture("_BaseMap") as Texture2D : null;
            if (foliageTexture != null && material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", foliageTexture);
                material.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            }
            if (material.HasProperty("_WindStrength")) material.SetFloat("_WindStrength", .26f);
            if (material.HasProperty("_WindSpeed")) material.SetFloat("_WindSpeed", 1.35f);
            return material;
        }

        private static Material CreateTerrainMaterial()
        {
            Shader shader = Shader.Find("DuskNext/TerrainLit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = "Dusk Terrain Surface" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(.92f, .90f, .84f, 1f));
            if (material.HasProperty("_Color")) material.SetColor("_Color", new Color(.92f, .90f, .84f, 1f));
            Material realismGround = Resources.Load<Material>("DuskRealism/Ground");
            Texture2D groundTexture = realismGround != null && realismGround.HasProperty("_BaseMap")
                ? realismGround.GetTexture("_BaseMap") as Texture2D : null;
            if (groundTexture == null) groundTexture = MakeGroundTexture(256, 256);
            if (groundTexture != null && material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", groundTexture);
                material.SetTextureScale("_BaseMap", new Vector2(10f, 10f));
            }
            if (material.HasProperty("_DetailStrength")) material.SetFloat("_DetailStrength", .28f);
            if (material.HasProperty("_DetailScale")) material.SetFloat("_DetailScale", .14f);
            if (material.HasProperty("_HeightContrast")) material.SetFloat("_HeightContrast", .85f);
            if (material.HasProperty("_PuddleStrength")) material.SetFloat("_PuddleStrength", .72f);
            if (material.HasProperty("_AmbientBoost")) material.SetFloat("_AmbientBoost", 1.0f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .03f);
            return material;
        }

        private static Texture2D MakeGroundTexture(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = "Dusk Procedural Ground";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = x / (float)width;
                    float ny = y / (float)height;
                    float n1 = Mathf.PerlinNoise(nx * 18f, ny * 18f);
                    float n2 = Mathf.PerlinNoise(nx * 46f + 7.3f, ny * 46f + 2.1f);
                    float n3 = Mathf.PerlinNoise(nx * 6f + 3.7f, ny * 6f + 9.2f);
                    float dirt = Mathf.Lerp(.26f, .50f, n1) * .72f + n2 * .16f + n3 * .12f;
                    float grassMask = Mathf.Clamp01(n3 * 1.1f - n2 * 0.25f);
                    float r = Mathf.Lerp(dirt, dirt * .72f, grassMask * .55f);
                    float g = Mathf.Lerp(dirt * 0.92f, dirt * 1.05f, grassMask * .65f);
                    float b = Mathf.Lerp(dirt * 0.68f, dirt * 0.55f, grassMask * .55f);
                    float pebble = Mathf.PerlinNoise(nx * 90f, ny * 90f);
                    if (pebble > 0.80f) { float p = (pebble - 0.80f) * 1.4f; r += p * .07f; g += p * .07f; b += p * .06f; }
                    pixels[y * width + x] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private void OnDestroy()
        {
            ResetGeneratedWorld();
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    }
}


