using System;
using System.Collections.Generic;
using System.Linq;
using DuskCore.Types;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Runtime;
using DuskInfrastructure.Networking;
using DuskFeatures;
using DuskFeatures.Weather;
using DuskFeatures.Combat;
using DuskFeatures.World;
using DuskPresentation.Menus;
using DuskPresentation;
using Mirror;
using UnityEngine;

namespace DuskInfrastructure.Runtime
{
    public sealed partial class DuskNextRuntime
    {
        private System.Collections.IEnumerator CaptureMenuScreenshot()
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            LogMenuDiagnostics();
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "menu-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Menu verification screenshot: " + path);
            yield return null;
        }

        private System.Collections.IEnumerator CaptureGameplayScreenshot()
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            Debug.Log("[DuskNext GameplayShot] StartOffline=" + started);
            yield return null;
            yield return new WaitForEndOfFrame();
            LogGameplayDiagnostics();
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "gameplay-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Gameplay verification screenshot: " + path);
            yield return null;
        }

        private System.Collections.IEnumerator CaptureCampfireScreenshot()
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            EnsureSurvivalGameplay();
            DuskFeatures.Player.DuskSurvivalGameplay survival = survivalGameplay as DuskFeatures.Player.DuskSurvivalGameplay;
            survival.RestoreState(new DuskWorldSnapshot
            {
                Inventory = new DuskInventoryEntry[0], Campfires = new DuskCampfireState[0]
            });
            survival.AddResource(ResourceKind.Wood, 6);
            survival.AddResource(ResourceKind.Stone, 3);
            bool built = survival.TryBuildCampfire();
            Clock = DuskGameClock.Start(1, 1140f);
            Weather = weatherSimulation.State;
            environment ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskEnvironmentPresenter")) as MonoBehaviour;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            DuskFeatures.Player.DuskNextCameraController view = FindAnyObjectByType<DuskFeatures.Player.DuskNextCameraController>();
            view?.SetViewAngles(0f, 24f);
            (worldRenderer as IDuskWorldRenderer)?.RebuildVisibleChunks(true);
            (worldRenderer as IDuskWorldRenderer)?.CompleteStreaming();
            for (int i = 0; i < 8; i++) yield return null;
            float shelter = playerTransform != null ? (survivalGameplay as ISurvivalGameplay).GetShelterQuality(playerTransform.position) : 0f;
            bool passed = started && built && survival.CampfireCount == 1 && survival.Campfires[0].IsLit && shelter > 0f;
            Debug.Log("[DuskNext CampfireShot] RESULT started=" + started + " built=" + built + " fires=" + survival.CampfireCount
                + " lit=" + (survival.CampfireCount > 0 && survival.Campfires[0].IsLit)
                + " shelter=" + shelter.ToString("F2") + " chunks=" + (worldRenderer != null ? (worldRenderer as DuskFeatures.World.DuskWorldRenderer).StreamedChunkCount : 0));
            yield return new WaitForEndOfFrame();
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "campfire-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Campfire verification screenshot: " + path);
            yield return null;
            yield return null;
            Application.Quit(passed ? 0 : 1);
        }

        private System.Collections.IEnumerator CaptureCityScreenshot()
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            Debug.Log("[DuskNext CityShot] StartOffline=" + started);
            yield return null;
            Vector2 cityCenter = FindNearestCityCenter();
            if (playerTransform == null) { Debug.LogError("[DuskNext CityShot] Player missing"); yield break; }
            DuskCityLayout.TryGetDistrict(worldSeed, cityCenter.x, cityCenter.y, out DuskCityDistrict district);
            Vector2 streetPoint = DuskCityLayout.LocalToWorld(district, new Vector2(0f, -20f));
            playerTransform.position = new Vector3(streetPoint.x, generator.Height(streetPoint.x, streetPoint.y) + 1.2f, streetPoint.y);
            // Face the district center so buildings flank the street in frame.
            Vector2 toCenter = district.Center - streetPoint;
            float yawToCenter = Mathf.Atan2(toCenter.x, toCenter.y) * Mathf.Rad2Deg;
            playerTransform.rotation = Quaternion.Euler(0f, yawToCenter, 0f);
            // The camera controller owns yaw each frame; set it through its API too.
            DuskFeatures.Player.DuskNextCameraController cityView =
                playerTransform.GetComponent<DuskFeatures.Player.DuskNextCameraController>();
            cityView?.SetViewAngles(yawToCenter, 0f);
            // Use a repeatable 18:00 evening capture instead of a persisted world state.
            Clock = DuskGameClock.Start(1, 1020f);
            Weather = weatherSimulation.State;
            environment ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskEnvironmentPresenter")) as MonoBehaviour;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            (worldRenderer as IDuskWorldRenderer)?.RebuildVisibleChunks(true);
            (worldRenderer as IDuskWorldRenderer)?.CompleteStreaming();
            yield return null;
            yield return new WaitForEndOfFrame();
            Debug.Log("[DuskNext CityShot] center=" + cityCenter + " player=" + playerTransform.position + " urban=" + generator.IsUrban(cityCenter.x, cityCenter.y));
            int buildingRenderers = 0;
            string nearestBuilding = "<none>";
            float nearestDist = float.MaxValue;
            foreach (Renderer rend in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (rend == null || (!rend.gameObject.name.Contains("Baraka") && !rend.gameObject.name.Contains("City Buildings") && !rend.gameObject.name.Contains("Village"))) continue;
                buildingRenderers++;
                float dist = Vector3.Distance(rend.bounds.center, playerTransform.position);
                if (dist < nearestDist) { nearestDist = dist; nearestBuilding = rend.gameObject.name + " bounds=" + rend.bounds.size + " center=" + rend.bounds.center; }
            }
            Debug.Log("[DuskNext CityShot] buildingRenderers=" + buildingRenderers + " nearestDist=" + nearestDist.ToString("F1") + " nearest=" + nearestBuilding);
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "city-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] City verification screenshot: " + path);
            yield return null;
            Application.Quit(0);
        }

        private System.Collections.IEnumerator CaptureSpawnScreenshot()
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            Debug.Log("[DuskNext SpawnShot] StartOffline=" + started);
            // Verification captures the deterministic evening opening, not a persisted world state.
            bool flashlightRequested = HasCommandLineArgument("--dusk-flashlight-on");
            Clock = DuskGameClock.Start(1, flashlightRequested ? 1320f : 1080f);
            Weather = weatherSimulation.State;
            environment ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskEnvironmentPresenter")) as MonoBehaviour;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            DuskFeatures.Player.DuskNextPlayerController controller = playerTransform != null ? playerTransform.GetComponent<DuskFeatures.Player.DuskNextPlayerController>() : null;
            if (flashlightRequested && survivalGameplay != null)
            {
                DuskWorldSnapshot captureState = CreateSnapshot();
                captureState.Campfires = new DuskCampfireState[0];
                (survivalGameplay as ISurvivalGameplay).RestoreState(captureState);
            }
            controller?.Flashlight.SetOn(flashlightRequested);
            if (flashlightRequested)
            {
                DuskFeatures.Player.DuskNextCameraController view = controller.GetComponent<DuskFeatures.Player.DuskNextCameraController>();
                view?.SetViewAngles(0f, 10f);
            }
            yield return null;
            (worldRenderer as IDuskWorldRenderer)?.RebuildVisibleChunks(true);
            if (flashlightRequested) yield return new WaitForSeconds(.15f);
            yield return null;

            // Automated captures must not inherit a mouse-driven pitch from the
            // desktop session. A small downward pitch frames the terrain instead
            // of producing an all-sky verification image.
            DuskFeatures.Player.DuskNextCameraController captureView =
                controller != null ? controller.GetComponent<DuskFeatures.Player.DuskNextCameraController>() : null;
            captureView?.SetViewAngles(0f, 6f);
            yield return null;

            Camera captureCamera = Camera.main;
            Debug.Log("[DuskNext SpawnShot] player=" + (playerTransform != null ? playerTransform.position.ToString("F2") : "<null>")
                + " camera=" + (captureCamera != null ? captureCamera.transform.position.ToString("F2") : "<null>")
                + " cameraEuler=" + (captureCamera != null ? captureCamera.transform.eulerAngles.ToString("F1") : "<null>")
                + " pitch=" + (captureView != null ? captureView.ViewPitch.ToString("F1") : "<null>"));

            int protectedRenderers = 0;
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                Bounds bounds = renderer.bounds;
                float closestX = Mathf.Clamp(0f, bounds.min.x, bounds.max.x);
                float closestZ = Mathf.Clamp(0f, bounds.min.z, bounds.max.z);
                if (closestX * closestX + closestZ * closestZ > DuskSpawnProtection.ProtectedRadius * DuskSpawnProtection.ProtectedRadius) continue;
                // The origin terrain and the player/camera are not world props.
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                bool isTerrain = filter != null && filter.sharedMesh != null &&
                                 filter.sharedMesh.name.StartsWith("Terrain_", StringComparison.Ordinal);
                if (isTerrain || renderer.transform.IsChildOf(playerTransform)) continue;
                protectedRenderers++;
                Debug.Log("[DuskNext SpawnShot] protectedRenderer=" + renderer.name + " bounds=" + bounds);
            }
            bool flashlightReady = !flashlightRequested || (controller != null && controller.Flashlight != null &&
                controller.Flashlight.IsOn && controller.Flashlight.Beam.enabled && Camera.main != null &&
                Quaternion.Angle(controller.Flashlight.Rig.rotation, Camera.main.transform.rotation) < .01f);
            Debug.Log("[DuskNext SpawnShot] RESULT protectedRadius=" + DuskSpawnProtection.ProtectedRadius + " protectedRenderers=" + protectedRenderers
                + " flashlightRequested=" + flashlightRequested + " flashlightReady=" + flashlightReady);

            yield return new WaitForEndOfFrame();
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "spawn-verification.png");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Spawn verification screenshot: " + path);
            yield return null;
            Application.Quit(started && flashlightReady ? 0 : 1);
        }

        private System.Collections.IEnumerator CaptureMapScreenshot(bool localMode)
        {
            yield return null;
            DuskPresentation.Menus.DuskNextTitleScreen menu = FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>();
            if (menu != null) menu.Hide();
            bool started = StartOffline();
            Clock = DuskGameClock.Start(1, 1020f);
            Weather = weatherSimulation.State;
            environment ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskEnvironmentPresenter")) as MonoBehaviour;
            (environment as IDuskEnvironmentPresenter)?.Apply(Weather, Clock);
            (worldRenderer as IDuskWorldRenderer)?.RebuildVisibleChunks(true);
            (worldRenderer as IDuskWorldRenderer)?.CompleteStreaming();
            yield return null;

            DuskPresentation.Menus.DuskNextMapPanel map = FindAnyObjectByType<DuskPresentation.Menus.DuskNextMapPanel>();
            if (map == null)
            {
                Debug.LogError("[DuskNext MapShot] Map panel missing");
                Application.Quit(1);
                yield break;
            }
            map.SetOpen(true);
            if (localMode) map.SetMode(1);
            for (int i = 0; i < 4; i++) yield return new WaitForEndOfFrame();
            Debug.Log("[DuskNext MapShot] RESULT open=" + map.IsOpen + " mode=" + map.Mode + " player=" +
                (playerTransform != null ? playerTransform.position.ToString("F1") : "<null>"));

            string fileName = localMode ? "local-map-verification.png" : "map-verification.png";
            string path = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", fileName);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[DuskNext] Map verification screenshot: " + path);
            yield return null;
            Application.Quit(started ? 0 : 1);
        }

        private Vector2 FindNearestCityCenter()
        {
            for (int radius = 1; radius <= 8; radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius) continue;
                float wx = (x + .5f) * DuskCityLayout.AnchorSpacing;
                float wz = (z + .5f) * DuskCityLayout.AnchorSpacing;
                if (!DuskCityLayout.TryGetDistrict(worldSeed, wx, wz, out DuskCityDistrict district)) continue;
                if ((district.Center - new Vector2(wx, wz)).sqrMagnitude > 250f * 250f) continue;
                return district.Center;
            }
            for (int radius = 1; radius <= 8; radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius) continue;
                float wx = (x + .5f) * DuskCityLayout.AnchorSpacing;
                float wz = (z + .5f) * DuskCityLayout.AnchorSpacing;
                if (!DuskCityLayout.TryGetDistrict(worldSeed, wx, wz, out DuskCityDistrict district)) continue;
                if ((district.Center - new Vector2(wx, wz)).sqrMagnitude > 250f * 250f) continue;
                return district.Center;
            }
            return Vector2.zero;
        }

        private void LogGameplayDiagnostics()
        {
            Camera camera = Camera.main;
            DuskFeatures.Player.DuskNextPlayerController controller = playerTransform == null ? null : playerTransform.GetComponent<DuskFeatures.Player.DuskNextPlayerController>();
            Debug.Log("[DuskNext GameplayShot] player=" + (playerTransform == null ? "<null>" : playerTransform.position.ToString("F2"))
                + " localPlayer=" + LocalPlayer.HasValue
                + " survival=" + (FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskSurvivalGameplay")) as MonoBehaviour != null)
                + " camera=" + (camera == null ? "<null>" : camera.name)
                + " cameraEnabled=" + (camera != null && camera.enabled)
                + " cameraPosition=" + (camera == null ? "<null>" : camera.transform.position.ToString("F2"))
                + " controller=" + (controller == null ? "<null>" : controller.LocalControl.ToString()));
            if (camera == null) return;
            Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(camera);
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            System.Collections.Generic.List<string> visible = new System.Collections.Generic.List<string>();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                Bounds bounds = renderer.bounds;
                if (!GeometryUtility.TestPlanesAABB(frustum, bounds)) continue;
                float distance = Vector3.Distance(camera.transform.position, bounds.center);
                if (distance > 18f) continue;
                visible.Add(renderer.name + "@" + bounds.center.ToString("F1") + "+" + bounds.size.ToString("F1") + ":d" + distance.ToString("F1"));
            }
            visible.Sort();
            for (int i = 0; i < visible.Count; i++) Debug.Log("[DuskNext GameplayShot] nearRenderer=" + visible[i]);
        }

        /// <summary>
        /// Headless-friendly smoke test: boots directly into play, verifies the local
        /// player, survival runtime, playable area and camera, then closes the player.
        /// Enabled with the --dusk-startup-test command line argument.
        /// </summary>
        private System.Collections.IEnumerator StartupSelfTest()
        {
            const float budgetSeconds = 120f;
            const int expectedPlayableChunks = 9;
            const int expectedLiveRingChunks = 121;
            float start = Time.realtimeSinceStartup;
            float deadline = start + budgetSeconds;
            int frames = 0;
            float readySeconds = -1f;
            bool localPlayerSeen = false;
            bool survivalSeen = false;
            bool playableAreaSeen = false;
            bool cameraSeen = false;
            bool loadingCompletedSeen = false;
            bool liveRingCompletedSeen = false;
            var runtimeErrors = new List<string>();
            Application.LogCallback captureError = (condition, stackTrace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception) return;
                string detail = string.IsNullOrWhiteSpace(condition) ? "unknown error" : condition;
                if (detail.Length > 300) detail = detail.Substring(0, 300);
                runtimeErrors.Add(type + ": " + detail);
            };
            Application.logMessageReceived += captureError;
            string resultPath = System.IO.Path.Combine(Application.persistentDataPath, "dusk-next", "startup-test-result.txt");
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(resultPath));
                System.IO.File.WriteAllText(resultPath, "status=started");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[DuskNext StartupTest] Could not write start marker: " + exception.Message);
            }

            try
            {
                while (Time.realtimeSinceStartup < deadline)
                {
                    frames++;
                    localPlayerSeen |= HasLocalPlayer && playerTransform != null;
                    survivalSeen |= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskSurvivalGameplay")) as MonoBehaviour != null;
                    DuskWorldRenderer renderer = worldRenderer as DuskWorldRenderer;
                    playableAreaSeen |= renderer != null && renderer.IsPlayableAreaReady &&
                        renderer.PlayableChunkCount == expectedPlayableChunks;
                    Camera camera = Camera.main;
                    cameraSeen |= camera != null && camera.enabled;
                    loadingCompletedSeen |= !IsLoadingForSession && loadingProgress.IsComplete &&
                        loadingProgress.Percent == 100;
                    liveRingCompletedSeen |= renderer != null && renderer.StreamingComplete &&
                        renderer.PlannedChunkCount == expectedLiveRingChunks &&
                        renderer.StreamedChunkCount == expectedLiveRingChunks &&
                        renderer.ChunkCount == expectedLiveRingChunks;
                    if (readySeconds < 0f && localPlayerSeen && survivalSeen && playableAreaSeen &&
                        cameraSeen && loadingCompletedSeen && liveRingCompletedSeen)
                        readySeconds = Time.realtimeSinceStartup - start;
                    if (readySeconds >= 0f) break;
                    yield return null;
                }
            }
            finally
            {
                Application.logMessageReceived -= captureError;
            }

            DuskWorldRenderer finalRenderer = worldRenderer as DuskWorldRenderer;
            bool passed = localPlayerSeen && survivalSeen && playableAreaSeen && cameraSeen &&
                loadingCompletedSeen && liveRingCompletedSeen && runtimeErrors.Count == 0;
            string playerPosition = playerTransform == null ? "<null>" : playerTransform.position.ToString("F2");
            string result = $"localPlayer={localPlayerSeen} survival={survivalSeen} playableArea={playableAreaSeen} camera={cameraSeen} loadingComplete={loadingCompletedSeen} liveRing={liveRingCompletedSeen} runtimeErrors={runtimeErrors.Count} ready={readySeconds:F2}s frames={frames} budget={budgetSeconds}s passed={passed}";
            result += $" renderer={worldRenderer != null} playableChunks={finalRenderer?.PlayableChunkCount ?? 0}/{expectedPlayableChunks} chunks={finalRenderer?.ChunkCount ?? 0} streamed={finalRenderer?.StreamedChunkCount ?? 0}/{finalRenderer?.PlannedChunkCount ?? 0} streamingComplete={finalRenderer?.StreamingComplete ?? false} progress={loadingProgress.Percent} playerPosition={playerPosition}";
            if (runtimeErrors.Count > 0)
                result += " errors=" + string.Join(" | ", runtimeErrors.GetRange(0, Math.Min(3, runtimeErrors.Count)));
            Debug.Log("[DuskNext StartupTest] RESULT " + result);
            try
            {
                System.IO.File.WriteAllText(resultPath, "status=completed " + result);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[DuskNext StartupTest] Could not write result marker: " + exception.Message);
            }
            Application.Quit(passed ? 0 : 1);
        }

        private static void LogMenuDiagnostics()
        {
            Debug.Log("[DuskNext TMP] defaultFontAsset=" + (TMPro.TMP_Settings.defaultFontAsset == null ? "<null>" : TMPro.TMP_Settings.defaultFontAsset.name)
                + " atlas=" + (TMPro.TMP_Settings.defaultFontAsset != null && TMPro.TMP_Settings.defaultFontAsset.atlasTexture != null ? TMPro.TMP_Settings.defaultFontAsset.atlasTexture.name : "<null>"));
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
            for (int i = 0; i < canvases.Length; i++)
            {
                Debug.Log("[DuskNext Canvas] " + canvases[i].gameObject.name + " order=" + canvases[i].sortingOrder
                    + " children=" + canvases[i].transform.childCount);
            }
        }
    }
}
