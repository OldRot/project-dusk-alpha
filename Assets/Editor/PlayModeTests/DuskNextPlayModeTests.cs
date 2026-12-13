using System.Collections;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskFeatures.Player;
using DuskFeatures.Combat;
using DuskFeatures.Campfire;
using DuskFeatures.World;
using Mirror;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DuskEditor.Debug
{
    public sealed class DuskNextPlayModeTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            NetworkManager existing = NetworkManager.singleton;
            if (existing != null) Object.Destroy(existing.gameObject);
            yield return null;
            yield return SceneManager.LoadSceneAsync("Assets/DuskNext/Scenes/DuskNext.unity", LoadSceneMode.Single);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            NetworkManager manager = NetworkManager.singleton;
            if (manager != null)
            {
                if (NetworkServer.active) manager.StopHost();
                if (NetworkClient.active) manager.StopClient();
                Object.Destroy(manager.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator OfflineMode_CreatesLocalPlayerWithNetworkIdentity()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            runtime.StartOffline();
            yield return null;
            DuskFeatures.Player.DuskNextPlayerController controller = Object.FindAnyObjectByType<DuskFeatures.Player.DuskNextPlayerController>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(controller.GetComponent<NetworkIdentity>(), Is.Not.Null);
            Assert.That(controller.GetComponent<CharacterController>(), Is.Not.Null);
            Assert.That(runtime.LocalPlayer.HasValue, Is.True);
            Assert.That(runtime.LocalPlayer.Value.Health, Is.EqualTo(100f));
            Assert.That(GameObject.Find("Dusk Spawn City"), Is.Null,
                "The opening area must be wilderness rather than an abandoned city.");
        }

        [UnityTest]
        public IEnumerator Startup_BeginsOfflineGameplayWithoutMainMenu()
        {
            // The scene boots straight into play: a loading overlay may show first,
            // but nothing may wait for a menu selection.
            float deadline = Time.realtimeSinceStartup + 60f;
            while (DuskInfrastructure.Runtime.DuskNextRuntime.IsLoading && Time.realtimeSinceStartup < deadline) yield return null;

            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            Assert.That(DuskInfrastructure.Runtime.DuskNextRuntime.IsLoading, Is.False, "Loading did not finish within the budget.");
            Assert.That(runtime.HasLocalPlayer, Is.True, "The game must start without waiting for a menu selection.");
            Assert.That(Object.FindAnyObjectByType<DuskFeatures.Player.DuskNextPlayerController>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<DuskSurvivalGameplay>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<DuskPresentation.Menus.DuskNextTitleScreen>(), Is.Null,
                "Neither the main menu nor the loading screen may remain once play has begun.");
        }

        [UnityTest]
        public IEnumerator OfflineMode_CanSwitchFromActiveHostToOfflinePlayer()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            runtime.serverPort = FindAvailableUdpPort();
            Assert.That(runtime.StartHost(), Is.True);
            Assert.That(NetworkServer.active, Is.True);

            Assert.That(runtime.StartOffline(), Is.True, "Offline mode must stop the active host and create a local session.");
            yield return null;
            Assert.That(NetworkServer.active, Is.False);
            Assert.That(NetworkClient.active, Is.False);
            Assert.That(runtime.HasLocalPlayer, Is.True);
            DuskFeatures.Player.DuskNextPlayerController controller = Object.FindAnyObjectByType<DuskFeatures.Player.DuskNextPlayerController>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(controller.LocalControl, Is.True);
            Assert.That(controller.GetComponent<DuskFeatures.Player.DuskNextCameraController>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<DuskSurvivalGameplay>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator Camera_RemainsFirstPerson()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            runtime.StartOffline();
            yield return null;
            DuskFeatures.Player.DuskNextCameraController camera = Object.FindAnyObjectByType<DuskFeatures.Player.DuskNextCameraController>();
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.PerspectiveLabel, Is.EqualTo("1. ŞAHIS"));
            Assert.That(camera.transform.Find("Camera").localPosition, Is.EqualTo(new Vector3(0f, 1.65f, 0f)));
            camera.SetViewAngles(80f, 12f);
            Assert.That(camera.ViewPitch, Is.EqualTo(12f).Within(.001f));
        }

        [UnityTest]
        public IEnumerator Camera_MouseLookRotatesTheBoundOfflinePlayer()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            runtime.StartOffline();
            yield return null;

            DuskFeatures.Player.DuskNextPlayerController player = Object.FindAnyObjectByType<DuskFeatures.Player.DuskNextPlayerController>();
            DuskFeatures.Player.DuskNextCameraController camera = player.GetComponent<DuskFeatures.Player.DuskNextCameraController>();
            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.ViewYaw, Is.EqualTo(0f).Within(.001f));

            camera.ApplyLook(10f, 0f);
            yield return null;

            Assert.That(camera.ViewYaw, Is.EqualTo(camera.DegreesPerPixel * 10f).Within(.001f));
            Assert.That(player.transform.eulerAngles.y, Is.EqualTo(camera.ViewYaw).Within(.001f));
        }

        [UnityTest]
        public IEnumerator Flashlight_TogglesAndFollowsFirstPersonCamera()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            runtime.StartOffline();
            yield return null;
            DuskFeatures.Player.DuskNextPlayerController controller = Object.FindAnyObjectByType<DuskFeatures.Player.DuskNextPlayerController>();
            DuskFeatures.Player.DuskNextCameraController camera = controller.GetComponent<DuskFeatures.Player.DuskNextCameraController>();
            DuskFlashlight flashlight = controller.Flashlight;
            Assert.That(flashlight, Is.Not.Null);
            Assert.That(flashlight.IsOn, Is.False);

            flashlight.SetOn(true);
            camera.SetViewAngles(80f, 12f);
            yield return null;
            Assert.That(flashlight.Beam.enabled, Is.True);
            Assert.That(Quaternion.Angle(flashlight.Rig.rotation, camera.transform.Find("Camera").rotation), Is.LessThan(.001f));

            camera.SetViewAngles(210f, -8f);
            yield return null;
            Assert.That(flashlight.IsOn, Is.True);
            Assert.That(Quaternion.Angle(flashlight.Rig.rotation, camera.transform.Find("Camera").rotation), Is.LessThan(.001f));
            flashlight.SetOn(false);
            Assert.That(flashlight.Beam.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator Campfire_ConsumesSuppliesProvidesShelterAndRoundTripsProgress()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            runtime.StartOffline();
            yield return null;
            DuskSurvivalGameplay gameplay = Object.FindAnyObjectByType<DuskSurvivalGameplay>();
            gameplay.RestoreState(new DuskWorldSnapshot
            {
                Inventory = new DuskInventoryEntry[0], Campfires = new DuskCampfireState[0]
            });
            gameplay.AddResource(ResourceKind.Wood, 6);
            gameplay.AddResource(ResourceKind.Stone, 3);

            Assert.That(gameplay.TryBuildCampfire(), Is.True);
            Assert.That(gameplay.CampfireCount, Is.EqualTo(1));
            Assert.That(gameplay.GetResource(ResourceKind.Wood), Is.EqualTo(1));
            Assert.That(gameplay.GetResource(ResourceKind.Stone), Is.EqualTo(0));
            DuskCampfire fire = gameplay.Campfires[0];
            Assert.That(fire.IsLit, Is.True);
            Assert.That(gameplay.GetShelterQuality(runtime.LocalPlayerTransform.position), Is.GreaterThan(0f));
            Assert.That(fire.GetComponentInChildren<Light>().enabled, Is.True);
            yield return null;
            Assert.That(fire.GetComponentsInChildren<Collider>(), Is.Empty, "Campfire decoration must not obstruct the player.");

            Assert.That(DuskPersistence.TryLoad(out DuskWorldSnapshot saved, out string error), Is.True, error);
            Assert.That(saved.SchemaVersion, Is.EqualTo(DuskPersistence.CurrentSchemaVersion));
            Assert.That(saved.Campfires.Length, Is.EqualTo(1));
            Assert.That(saved.Inventory.Length, Is.EqualTo(1), "Only the remaining wood is in this test bag.");

            float oldFuel = fire.State.FuelSeconds;
            Assert.That(gameplay.TryFeedNearestCampfire(), Is.True);
            Assert.That(fire.State.FuelSeconds, Is.GreaterThan(oldFuel));
            Assert.That(gameplay.GetResource(ResourceKind.Wood), Is.Zero);
            gameplay.AddResource(ResourceKind.Wood, 5);
            gameplay.AddResource(ResourceKind.Stone, 3);
            Assert.That(gameplay.TryBuildCampfire(), Is.False, "Stacking two fires at one point is invalid.");
            Assert.That(gameplay.GetResource(ResourceKind.Wood), Is.EqualTo(5), "Rejected placement must not consume supplies.");
            Assert.That(gameplay.GetResource(ResourceKind.Stone), Is.EqualTo(3));

            DuskWorldSnapshot snapshot = runtime.CreateSnapshot();
            fire.Tick(1000f, Time.time);
            Assert.That(fire.IsLit, Is.False);
            gameplay.RestoreState(snapshot);
            Assert.That(gameplay.CampfireCount, Is.EqualTo(1));
            Assert.That(gameplay.Campfires[0].IsLit, Is.True);
            Assert.That(gameplay.Campfires[0].State.FuelSeconds, Is.EqualTo(snapshot.Campfires[0].FuelSeconds).Within(.001f));
            Assert.That(gameplay.GetResource(ResourceKind.Wood), Is.EqualTo(5));

            var cold = new WeatherState { TemperatureC = -5f };
            runtime.LocalSimulation.Tick(4f, cold, 2f, 0f, 0f);
            float stamina = runtime.LocalSimulation.State.Stamina;
            Assert.That(gameplay.TryRestAtCampfire(), Is.True);
            Assert.That(runtime.LocalSimulation.State.Stamina, Is.GreaterThan(stamina));
        }

        [UnityTest]
        public IEnumerator HostMode_StartsServerAndSpawnsNetworkPlayer()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            runtime.serverPort = FindAvailableUdpPort();
            runtime.StartHost();
            float timeout = Time.realtimeSinceStartup + 10f;
            while (NetworkClient.localPlayer == null && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(NetworkServer.active, Is.True);
            Assert.That(NetworkClient.active, Is.True);
            Assert.That(NetworkClient.localPlayer, Is.Not.Null);
            Assert.That(NetworkClient.localPlayer.GetComponent<NetworkIdentity>(), Is.Not.Null);
            Assert.That(NetworkClient.localPlayer.GetComponent<DuskFeatures.Player.DuskNextPlayerController>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator Loading_ClosesWhenPlayableAreaIsReadyAndStreamsDistantChunksInBackground()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            float timeout = Time.realtimeSinceStartup + 120f;
            while (runtime.IsLoadingForSession && Time.realtimeSinceStartup < timeout) yield return null;
            DuskFeatures.World.DuskWorldRenderer renderer = runtime.worldRenderer as DuskWorldRenderer;
            Assert.That(renderer, Is.Not.Null);
            Assert.That(runtime.IsLoadingForSession, Is.False, "Loading did not finish within the budget.");
            Assert.That(renderer.IsPlayableAreaReady, Is.True, "The 3x3 opening area must be complete before the screen closes.");
            Assert.That(renderer.PlayableChunkCount, Is.EqualTo(DuskFeatures.World.DuskWorldRenderer.PlayableChunkTotal));
            Assert.That(runtime.LoadingProgress.Percent, Is.EqualTo(100));
            Assert.That(runtime.LoadingProgress.IsComplete, Is.True);
            Assert.That(runtime.HasLocalPlayer, Is.True);
            Assert.That(Object.FindAnyObjectByType<DuskSurvivalGameplay>(), Is.Not.Null);

            // Move far away so the next load has a full, fresh ring of chunks to stream.
            runtime.LocalPlayerTransform.position = new Vector3(3000f, 200f, 3000f);
            timeout = Time.realtimeSinceStartup + 120f;
            Assert.That(runtime.BeginOfflineLoad(), Is.Not.Null);
            Assert.That(runtime.IsLoadingForSession, Is.True);

            int previous = 0;
            bool sawPartialProgress = false;
            while (runtime.IsLoadingForSession && Time.realtimeSinceStartup < timeout)
            {
                DuskLoadingProgress progress = runtime.LoadingProgress;
                Assert.That(progress.Percent, Is.GreaterThanOrEqualTo(previous), "The percentage must never move backwards.");
                // The runtime may finish in the same frame after the loop condition
                // was evaluated. Re-read IsLoading before rejecting the final 100%.
                bool stillLoading = runtime.IsLoadingForSession;
                Assert.That(progress.Percent < 100 || !stillLoading,
                    "100% is reserved for a ready player.");
                if (progress.Percent > 0 && progress.Percent < 100) sawPartialProgress = true;
                previous = progress.Percent;
                yield return null;
            }

            Assert.That(runtime.IsLoadingForSession, Is.False, "Loading did not finish within the budget.");
            Assert.That(sawPartialProgress, Is.True, "Chunks must be streamed across frames, not in one blocking call.");
            Assert.That(runtime.LoadingProgress.Percent, Is.EqualTo(100));
            Assert.That(runtime.LoadingProgress.IsComplete, Is.True);
            Assert.That(renderer.IsPlayableAreaReady, Is.True);
            Assert.That(renderer.PlayableChunkCount, Is.EqualTo(DuskFeatures.World.DuskWorldRenderer.PlayableChunkTotal));

            // The distant ring continues after the loading screen has closed.
            while (!renderer.StreamingComplete && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(renderer.StreamingComplete, Is.True, "Background streaming must finish after gameplay begins.");
            Assert.That(renderer.StreamedChunkCount, Is.EqualTo(renderer.PlannedChunkCount));
            Assert.That(renderer.ChunkCount, Is.EqualTo(121), "Exactly one view distance ring of chunks stays live.");
        }

        [UnityTest]
        public IEnumerator AdminMenu_WeatherButtonTriggersRealisticStorm()
        {
            DuskInfrastructure.Runtime.DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            DuskPresentation.Menus.DuskAdminWorldMenu menu = runtime.GetComponent<DuskPresentation.Menus.DuskAdminWorldMenu>();
            Assert.That(menu, Is.Not.Null);

            Button[] weatherButtons = menu.GetComponentsInChildren<Button>(true);
            foreach (WeatherKind kind in System.Enum.GetValues(typeof(WeatherKind)))
            {
                Button weatherButton = System.Array.Find(weatherButtons, button => button.name == "Weather_" + kind);
                Assert.That(weatherButton, Is.Not.Null, "The admin menu must expose a trigger for " + kind + ".");
                weatherButton.onClick.Invoke();
                yield return null;
                Assert.That(runtime.Weather.Kind, Is.EqualTo(kind));
            }

            Assert.That(runtime.AdminWeatherOverride, Is.True);
            Button stormButton = System.Array.Find(weatherButtons, button => button.name == "Weather_Storm");
            stormButton.onClick.Invoke();
            yield return null;

            Assert.That(runtime.Weather.Kind, Is.EqualTo(WeatherKind.Storm));
            Assert.That(runtime.Weather.Precipitation, Is.GreaterThan(.7f));
            Assert.That(runtime.Weather.WindMps, Is.GreaterThan(12f));
            Assert.That(runtime.Weather.VisibilityMeters, Is.LessThan(500f));
            Assert.That(runtime.Weather.PressureHpa, Is.LessThan(1000f));

            runtime.SetAdminWeather(WeatherKind.Clear, .9f, .5f, 20f, 100f);
            Assert.That(runtime.Weather.Precipitation, Is.EqualTo(0f),
                "Clear weather must not be allowed to contain rain.");
            Assert.That(runtime.Weather.Cloudiness, Is.LessThanOrEqualTo(.25f));
            Assert.That(runtime.Weather.WindMps, Is.LessThanOrEqualTo(6f));
            Assert.That(runtime.Weather.VisibilityMeters, Is.GreaterThanOrEqualTo(2000f));
        }

        private static ushort FindAvailableUdpPort()
        {
            using (var socket = new System.Net.Sockets.UdpClient(0))
            {
                return (ushort)((System.Net.IPEndPoint)socket.Client.LocalEndPoint).Port;
            }
        }

    }
}



