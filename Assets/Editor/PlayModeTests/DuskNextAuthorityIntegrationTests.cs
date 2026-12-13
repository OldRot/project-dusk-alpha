using System.Collections;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using DuskCore.Types;
using DuskCore.Runtime;
using DuskFeatures;
using DuskFeatures.Player;
using DuskFeatures.Combat;
using DuskFeatures.World;
using DuskInfrastructure.Networking;
using DuskInfrastructure.Runtime;
using DuskPresentation;
using Mirror;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DuskEditor.Debug
{
    public sealed class DuskNextAuthorityIntegrationTests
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
        public IEnumerator LanHost_ConnectionInventoriesRemainIsolated()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            runtime.EnsureAuthoritativeInventoryOwner(41, true);
            runtime.EnsureAuthoritativeInventoryOwner(42, true);
            Assert.That(runtime.GetAuthoritativeResource(41, ResourceKind.Wood), Is.Zero);
            Assert.That(runtime.GetAuthoritativeResource(42, ResourceKind.Wood), Is.Zero);

            Assert.That(runtime.AddAuthoritativeResource(41, ResourceKind.Wood, 7), Is.True);
            Assert.That(runtime.GetAuthoritativeResource(41, ResourceKind.Wood), Is.EqualTo(7));
            Assert.That(runtime.GetAuthoritativeResource(42, ResourceKind.Wood), Is.Zero,
                "One connection's resources must never appear in another connection's bag.");
            Assert.That(runtime.GetAuthoritativeResource(41, ResourceKind.Water), Is.EqualTo(2));
            Assert.That(runtime.GetAuthoritativeResource(42, ResourceKind.Water), Is.EqualTo(2));

            runtime.RemoveAuthoritativeInventoryOwner(41);
            Assert.That(runtime.GetAuthoritativeResource(42, ResourceKind.Water), Is.EqualTo(2),
                "Disconnect cleanup must not remove another connection's inventory.");
        }

        [UnityTest]
        public IEnumerator LanHost_SurvivalRequestsRejectReplayAndActionFlood()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            runtime.EnsureAuthoritativeInventoryOwner(0, false);
            Assert.That(runtime.AddAuthoritativeResource(0, ResourceKind.Herb, 32), Is.True);
            Assert.That(runtime.AddAuthoritativeResource(0, ResourceKind.Scrap, 16), Is.True);
            int initialMedicine = runtime.GetAuthoritativeResource(0, ResourceKind.Medicine);

            Assert.That(runtime.ProcessAuthoritativeSurvivalRequest(
                0, DuskSurvivalActionKind.CraftMedicine, 1), Is.True);
            int herbAfterFirst = runtime.GetAuthoritativeResource(0, ResourceKind.Herb);
            int scrapAfterFirst = runtime.GetAuthoritativeResource(0, ResourceKind.Scrap);

            Assert.That(runtime.ProcessAuthoritativeSurvivalRequest(
                0, DuskSurvivalActionKind.CraftMedicine, 1), Is.False,
                "A replayed sequence must be rejected before state changes.");
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Herb), Is.EqualTo(herbAfterFirst));
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Scrap), Is.EqualTo(scrapAfterFirst));

            for (uint sequence = 2; sequence <= DuskNetworkRequestGuard.MaximumActionsPerWindow; sequence++)
            {
                Assert.That(runtime.ProcessAuthoritativeSurvivalRequest(
                    0, DuskSurvivalActionKind.CraftMedicine, sequence), Is.True);
            }

            int herbBeforeFlood = runtime.GetAuthoritativeResource(0, ResourceKind.Herb);
            int scrapBeforeFlood = runtime.GetAuthoritativeResource(0, ResourceKind.Scrap);
            int medicineBeforeFlood = runtime.GetAuthoritativeResource(0, ResourceKind.Medicine);
            Assert.That(runtime.ProcessAuthoritativeSurvivalRequest(
                0, DuskSurvivalActionKind.CraftMedicine,
                DuskNetworkRequestGuard.MaximumActionsPerWindow + 1), Is.False,
                "The per-connection action window must reject a request flood.");
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Herb), Is.EqualTo(herbBeforeFlood));
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Scrap), Is.EqualTo(scrapBeforeFlood));
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Medicine), Is.EqualTo(medicineBeforeFlood));
            Assert.That(medicineBeforeFlood, Is.EqualTo(initialMedicine + DuskNetworkRequestGuard.MaximumActionsPerWindow));
        }

        [UnityTest]
        public IEnumerator LanHost_ClientOwnedStateMessagesCannotMutateAuthority()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            runtime.EnsureAuthoritativeInventoryOwner(0, false);
            runtime.AddAuthoritativeResource(0, ResourceKind.Wood, 5);
            int authoritativeWood = runtime.GetAuthoritativeResource(0, ResourceKind.Wood);
            uint seed = runtime.CurrentWorldSeed;
            WeatherKind weather = runtime.CurrentAuthoritativeWeather.Kind;
            float health = runtime.GetAuthoritativePlayerState(0).Health;
            DuskSurvivalGameplay gameplay = Object.FindAnyObjectByType<DuskSurvivalGameplay>();
            Assert.That(gameplay, Is.Not.Null);
            int campfires = gameplay.CampfireCount;

            Assert.That(runtime.RejectClientWorldState(0, new DuskWorldStateMessage
            {
                Seed = seed + 1u,
                Day = 9,
                Minute = 600f,
                WeatherKind = (int)WeatherKind.RadiationStorm,
                Temperature = 12f,
                Humidity = .5f,
                Pressure = 1000f,
                Wind = 4f,
                WindDirection = 0f,
                Cloudiness = .5f,
                Precipitation = 0f,
                Visibility = 1000f,
                Wetness = 0f,
                Radiation = .9f
            }), Is.False);
            Assert.That(runtime.RejectClientPlayerState(0, new DuskPlayerStateMessage
            {
                ConnectionId = 0,
                Health = 999f,
                Hunger = 0f,
                Thirst = 0f,
                Stamina = 100f,
                Temperature = 20f,
                Radiation = 0f,
                Morale = 100f
            }), Is.False);
            Assert.That(runtime.RejectClientInventoryState(0, new DuskInventoryStateMessage
            {
                Entries = new[] { new DuskInventoryEntry { Kind = ResourceKind.Wood, Amount = 9999 } }
            }), Is.False);
            Assert.That(runtime.RejectClientCampfireState(0, new DuskCampfireStateMessage
            {
                Campfires = new[] { new DuskCampfireState { X = 1f, Y = 2f, Z = 3f, FuelSeconds = 999f } }
            }), Is.False);

            Assert.That(runtime.CurrentWorldSeed, Is.EqualTo(seed));
            Assert.That(runtime.CurrentAuthoritativeWeather.Kind, Is.EqualTo(weather));
            Assert.That(runtime.GetAuthoritativePlayerState(0).Health, Is.EqualTo(health));
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Wood), Is.EqualTo(authoritativeWood));
            Assert.That(gameplay.CampfireCount, Is.EqualTo(campfires));
        }

        [UnityTest]
        public IEnumerator LanHost_InventorySnapshotIsSentOnlyToItsOwner()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            runtime.EnsureAuthoritativeInventoryOwner(51, true);
            runtime.EnsureAuthoritativeInventoryOwner(52, true);
            runtime.AddAuthoritativeResource(51, ResourceKind.Wood, 7);
            runtime.AddAuthoritativeResource(52, ResourceKind.Wood, 3);

            var first = new NetworkConnectionToClient(51, "authority-test-1");
            var second = new NetworkConnectionToClient(52, "authority-test-2");
            NetworkServer.connections[first.connectionId] = first;
            NetworkServer.connections[second.connectionId] = second;
            try
            {
                Assert.That(runtime.SendAuthoritativeInventorySnapshot(51), Is.True);
                Assert.That(HasPendingPayload(first), Is.True,
                    "The selected owner must receive its authoritative inventory snapshot.");
                Assert.That(HasPendingPayload(second), Is.False,
                    "Inventory snapshots must never be broadcast to another connection.");
            }
            finally
            {
                NetworkServer.connections.Remove(first.connectionId);
                NetworkServer.connections.Remove(second.connectionId);
            }
        }

        [UnityTest]
        public IEnumerator Client_DoesNotRestoreLocalPersistenceBeforeAHostSnapshot()
        {
            DuskNextRuntime sceneRuntime = FindRuntime();
            Object.Destroy(sceneRuntime.gameObject);
            yield return null;

            var clientRuntimeObject = new GameObject("Dusk Next Client Authority Runtime");
            DuskNextRuntime runtime = clientRuntimeObject.AddComponent<DuskNextRuntime>();
            runtime.autoStartHost = false;
            runtime.createOfflinePlayerOnStart = false;
            try
            {
                Assert.That(runtime.PersistedStateRestored, Is.False);
                runtime.serverPort = FindAvailableUdpPort();
                Assert.That(runtime.StartClient(), Is.True);
                Assert.That(NetworkClient.active, Is.True);
                Assert.That(runtime.CanManagePersistence, Is.False);
                Assert.That(runtime.PersistedStateRestored, Is.False,
                    "A LAN client must not restore a local save before the host publishes authoritative state.");
            }
            finally
            {
                NetworkManager manager = NetworkManager.singleton;
                if (manager != null && NetworkClient.active) manager.StopClient();
                Object.Destroy(clientRuntimeObject);
            }
        }

        [UnityTest]
        public IEnumerator Client_AdminTimeAndWeatherControlsCannotMutateAuthoritativeState()
        {
            DuskNextRuntime sceneRuntime = FindRuntime();
            Object.Destroy(sceneRuntime.gameObject);
            yield return null;

            var clientRuntimeObject = new GameObject("Dusk Next Admin Authority Runtime");
            DuskNextRuntime runtime = clientRuntimeObject.AddComponent<DuskNextRuntime>();
            runtime.autoStartHost = false;
            runtime.createOfflinePlayerOnStart = false;
            try
            {
                runtime.serverPort = FindAvailableUdpPort();
                Assert.That(runtime.StartClient(), Is.True);
                Assert.That(NetworkClient.active, Is.True);
                Assert.That(runtime.CanAdministerTime, Is.False);
                Assert.That(runtime.CanAdministerWeather, Is.False);

                float originalMinute = runtime.CurrentAuthoritativeClock.MinuteOfDay;
                WeatherKind originalWeather = runtime.CurrentAuthoritativeWeather.Kind;
                bool originalOverride = runtime.AdminWeatherOverride;

                Assert.That(runtime.SetAdminFreezeTime(true), Is.False);
                runtime.SetAdminTimeOfDay(123f);
                runtime.SetAdminWeather(WeatherKind.RadiationStorm);

                Assert.That(runtime.AdminFreezeTime, Is.False);
                Assert.That(runtime.CurrentAuthoritativeClock.MinuteOfDay, Is.EqualTo(originalMinute));
                Assert.That(runtime.CurrentAuthoritativeWeather.Kind, Is.EqualTo(originalWeather));
                Assert.That(runtime.AdminWeatherOverride, Is.EqualTo(originalOverride));
            }
            finally
            {
                NetworkManager manager = NetworkManager.singleton;
                if (manager != null && NetworkClient.active) manager.StopClient();
                Object.Destroy(clientRuntimeObject);
            }
        }

        [UnityTest]
        public IEnumerator Client_AuthoritativeInventorySnapshotReplacesLocalBag()
        {
            DuskNextRuntime runtime = FindRuntime();
            Assert.That(runtime.StartOffline(), Is.True);
            yield return null;

            Assert.That(runtime.ApplyAuthoritativeInventorySnapshot(new DuskInventoryStateMessage
            {
                Entries = new[] { new DuskInventoryEntry { Kind = ResourceKind.Wood, Amount = 7 } }
            }), Is.True);
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Wood), Is.EqualTo(7));
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Water), Is.Zero);

            Assert.That(runtime.ApplyAuthoritativeInventorySnapshot(new DuskInventoryStateMessage
            {
                Entries = new[] { new DuskInventoryEntry { Kind = ResourceKind.Wood, Amount = 2 } }
            }), Is.True);
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Wood), Is.EqualTo(2),
                "An authoritative snapshot replaces the client bag instead of adding to it.");
        }

        [UnityTest]
        public IEnumerator Client_AuthoritativeSeedChangeRebuildsTheWorld()
        {
            DuskNextRuntime runtime = FindRuntime();
            Assert.That(runtime.StartOffline(), Is.True);
            yield return null;

            uint oldSeed = runtime.CurrentWorldSeed;
            uint newSeed = oldSeed == 12345u ? 54321u : oldSeed + 1u;
            DuskWorldRenderer renderer = runtime.CurrentWorldRenderer;
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.CurrentSeed, Is.EqualTo(oldSeed));
            Assert.That(renderer.ChunkCount, Is.GreaterThan(0));

            Assert.That(runtime.ApplyAuthoritativeWorldSnapshot(new DuskWorldStateMessage
            {
                Seed = newSeed,
                Day = 2,
                Minute = 720f,
                WeatherKind = (int)WeatherKind.Rain,
                Temperature = 11f,
                Humidity = .7f,
                Pressure = 995f,
                Wind = 7f,
                WindDirection = 45f,
                Cloudiness = .8f,
                Precipitation = .6f,
                Visibility = 600f,
                Wetness = .2f,
                Radiation = 0f
            }), Is.True);

            Assert.That(runtime.CurrentWorldSeed, Is.EqualTo(newSeed));
            Assert.That(renderer.CurrentSeed, Is.EqualTo(newSeed));
            Assert.That(renderer.ChunkCount, Is.Zero,
                "Chunks from the previous authoritative seed must be removed during the rebuild.");
            Assert.That(renderer.PlannedChunkCount, Is.EqualTo(121));
            Assert.That(runtime.CurrentAuthoritativeWeather.Kind, Is.EqualTo(WeatherKind.Rain));
        }

        [UnityTest]
        public IEnumerator LanHost_PlayerTransformIsServerAuthoritative()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            string prefabPath = Path.Combine(
                Directory.GetParent(Application.dataPath).FullName,
                "Assets", "DuskNext", "Prefabs", "DuskNextNetworkPlayer.prefab");
            string prefab = File.ReadAllText(prefabPath);
            const string networkTransformBlock =
                "m_EditorClassIdentifier: Mirror.Components.dll::Mirror.NetworkTransformReliable\n" +
                "  syncDirection: 0";
            Assert.That(prefab, Does.Contain(networkTransformBlock),
                "The network transform must remain server-to-client authoritative in the built player prefab.");
        }

        [UnityTest]
        public IEnumerator LanHost_RemoteSprintIntentIsGatedByAuthoritativeStamina()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            RemotePlayer remote = CreateRemotePlayer(61, new Vector3(1000f, 500f, 1000f));
            try
            {
                Assert.That(runtime.RestoreAuthoritativePlayerState(61, CreatePlayerState(4f, 0f)), Is.True);
                Assert.That(runtime.ProcessAuthoritativeMovement(61, new DuskInputMessage
                {
                    MoveX = 0f,
                    MoveZ = 1f,
                    Sprint = 1f,
                    Yaw = 0f,
                    Sequence = 1u
                }), Is.True);

                Assert.That(remote.Controller.AuthoritativeSprint, Is.Zero,
                    "A client sprint intent must be rejected when the host has insufficient stamina.");
                Assert.That(remote.Controller.AuthoritativeMovementScale, Is.LessThan(1f));

                Assert.That(runtime.RestoreAuthoritativePlayerState(61, CreatePlayerState(100f, 0f)), Is.True);
                Assert.That(runtime.ProcessAuthoritativeMovement(61, new DuskInputMessage
                {
                    MoveX = 0f,
                    MoveZ = 1f,
                    Sprint = 1f,
                    Yaw = 0f,
                    Sequence = 2u
                }), Is.True);
                Assert.That(remote.Controller.AuthoritativeSprint, Is.EqualTo(1f));
                Assert.That(remote.Controller.AuthoritativeMovementScale, Is.EqualTo(1f).Within(.0001f));

                Assert.That(runtime.ProcessAuthoritativeMovement(61, new DuskInputMessage
                {
                    MoveX = 2f,
                    MoveZ = 1f,
                    Sprint = 1f,
                    Yaw = 0f,
                    Sequence = 3u
                }), Is.False, "Malformed movement magnitude must be rejected before the controller is mutated.");
                Assert.That(remote.Controller.AuthoritativeSprint, Is.EqualTo(1f));
            }
            finally
            {
                RemoveRemoteConnection(61);
                Object.DestroyImmediate(remote.GameObject);
            }
        }

        [UnityTest]
        public IEnumerator LanHost_CombatAppliesDamageOnceAndReturnsHitResult()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            RemotePlayer remote = CreateRemotePlayer(62, new Vector3(1000f, 500f, 1000f));
            GameObject target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = "Authority Combat Target";
            target.transform.position = remote.GameObject.transform.position + Vector3.forward * 3f + Vector3.up * 1.4f;
            target.transform.localScale = new Vector3(1f, 1.2f, 1f);
            ZombieHealth health = target.AddComponent<ZombieHealth>();
            health.currentHealth = 100f;
            try
            {
                Assert.That(runtime.ProcessAuthoritativeWeaponRequest(62, new DuskWeaponRequestMessage
                {
                    Kind = (int)DuskWeaponCommandKind.Fire,
                    Sequence = 1u,
                    AimYaw = 0f,
                    AimPitch = 0f,
                    IsAiming = true
                }), Is.True);

                DuskWeaponResultMessage hit = runtime.GetLastAuthoritativeWeaponResult(62);
                Assert.That(hit.Accepted, Is.True);
                Assert.That(hit.Hit, Is.True);
                Assert.That(hit.Damage, Is.EqualTo(DuskCombatBallistics.BaseDamage).Within(.0001f));
                Assert.That(hit.Magazine, Is.EqualTo(DuskFirstPersonWeapon.MagazineCapacity - 1));
                Assert.That(health.currentHealth, Is.EqualTo(100f - DuskCombatBallistics.BaseDamage).Within(.0001f));

                Assert.That(runtime.ProcessAuthoritativeWeaponRequest(62, new DuskWeaponRequestMessage
                {
                    Kind = (int)DuskWeaponCommandKind.Fire,
                    Sequence = 2u,
                    AimYaw = 0f,
                    AimPitch = 0f,
                    IsAiming = true
                }), Is.False, "The host must enforce the frame-rate-independent fire interval.");
                DuskWeaponResultMessage rejected = runtime.GetLastAuthoritativeWeaponResult(62);
                Assert.That(rejected.Accepted, Is.False);
                Assert.That(rejected.Magazine, Is.EqualTo(DuskFirstPersonWeapon.MagazineCapacity - 1));
                Assert.That(health.currentHealth, Is.EqualTo(100f - DuskCombatBallistics.BaseDamage).Within(.0001f),
                    "A rejected shot must not apply raycast damage.");

                Assert.That(runtime.ProcessAuthoritativeWeaponRequest(62, new DuskWeaponRequestMessage
                {
                    Kind = (int)DuskWeaponCommandKind.Fire,
                    Sequence = 1u,
                    AimYaw = 0f,
                    AimPitch = 0f,
                    IsAiming = true
                }), Is.False, "A replayed weapon sequence must be rejected before damage resolution.");
                DuskWeaponResultMessage replay = runtime.GetLastAuthoritativeWeaponResult(62);
                Assert.That(replay.Accepted, Is.False);
                Assert.That(replay.Magazine, Is.EqualTo(DuskFirstPersonWeapon.MagazineCapacity - 1),
                    "A rejected request must publish authoritative ammunition for client reconciliation.");
                Assert.That(health.currentHealth, Is.EqualTo(100f - DuskCombatBallistics.BaseDamage).Within(.0001f));
            }
            finally
            {
                RemoveRemoteConnection(62);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(remote.GameObject);
            }
        }

        [UnityTest]
        public IEnumerator LanHost_MissedShotReturnsAuthoritativeMissWithoutDamage()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            RemotePlayer remote = CreateRemotePlayer(63, new Vector3(1200f, 500f, 1200f));
            try
            {
                Assert.That(runtime.ProcessAuthoritativeWeaponRequest(63, new DuskWeaponRequestMessage
                {
                    Kind = (int)DuskWeaponCommandKind.Fire,
                    Sequence = 1u,
                    AimYaw = 0f,
                    AimPitch = 0f,
                    IsAiming = true
                }), Is.True);

                DuskWeaponResultMessage miss = runtime.GetLastAuthoritativeWeaponResult(63);
                Assert.That(miss.Accepted, Is.True);
                Assert.That(miss.Hit, Is.False);
                Assert.That(miss.Damage, Is.Zero);
                Assert.That(miss.Magazine, Is.EqualTo(DuskFirstPersonWeapon.MagazineCapacity - 1));
            }
            finally
            {
                RemoveRemoteConnection(63);
                Object.DestroyImmediate(remote.GameObject);
            }
        }

        [UnityTest]
        public IEnumerator ClientWeaponPredictionReconcilesHitAndMissSnapshots()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            GameObject player = NetworkClient.localPlayer.gameObject;
            DuskFirstPersonWeapon weapon = player.GetComponent<DuskFirstPersonWeapon>();
            if (weapon == null) weapon = player.AddComponent<DuskFirstPersonWeapon>();
            weapon.ApplyAuthoritativeAmmo(DuskFirstPersonWeapon.MagazineCapacity,
                DuskFirstPersonWeapon.InitialReserveAmmunition);

            Assert.That(weapon.ApplyPredictedFire(), Is.True);
            Assert.That(weapon.Ammunition, Is.EqualTo(DuskFirstPersonWeapon.MagazineCapacity - 1),
                "The client must predict the shot immediately while the host remains authoritative.");

            weapon.ApplyAuthoritativeResult(new DuskWeaponResultMessage
            {
                Sequence = 9001u,
                Accepted = true,
                Hit = true,
                Magazine = DuskFirstPersonWeapon.MagazineCapacity - 1,
                Reserve = DuskFirstPersonWeapon.InitialReserveAmmunition,
                Damage = DuskCombatBallistics.BaseDamage,
                ReloadRemaining = 0f
            });
            Assert.That(weapon.Ammunition, Is.EqualTo(DuskFirstPersonWeapon.MagazineCapacity - 1));
            Assert.That(weapon.LastShotHit, Is.True);
            Assert.That(weapon.LastDamage, Is.EqualTo(DuskCombatBallistics.BaseDamage).Within(.0001f));
            Assert.That(weapon.HasHitMarker, Is.True);

            weapon.ApplyAuthoritativeResult(new DuskWeaponResultMessage
            {
                Sequence = 9002u,
                Accepted = true,
                Hit = false,
                Magazine = DuskFirstPersonWeapon.MagazineCapacity - 2,
                Reserve = DuskFirstPersonWeapon.InitialReserveAmmunition,
                Damage = 0f,
                ReloadRemaining = 0f
            });
            Assert.That(weapon.Ammunition, Is.EqualTo(DuskFirstPersonWeapon.MagazineCapacity - 2));
            Assert.That(weapon.LastShotHit, Is.False);
            Assert.That(weapon.LastDamage, Is.Zero);
            Assert.That(weapon.HasHitMarker, Is.False);

            weapon.ApplyAuthoritativeResult(new DuskWeaponResultMessage
            {
                Sequence = 9001u,
                Accepted = true,
                Hit = true,
                Magazine = DuskFirstPersonWeapon.MagazineCapacity - 3,
                Reserve = DuskFirstPersonWeapon.InitialReserveAmmunition,
                Damage = DuskCombatBallistics.BaseDamage,
                ReloadRemaining = 0f
            });
            Assert.That(weapon.Ammunition, Is.EqualTo(DuskFirstPersonWeapon.MagazineCapacity - 2),
                "A stale host result must not overwrite newer authoritative state.");
            Assert.That(weapon.LastShotHit, Is.False);
        }

        [UnityTest]
        public IEnumerator LanHost_StaminaSnapshotIsCapturedAndTargetedToItsOwner()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            var first = new NetworkConnectionToClient(71, "authority-stamina-1");
            var second = new NetworkConnectionToClient(72, "authority-stamina-2");
            NetworkServer.connections[first.connectionId] = first;
            NetworkServer.connections[second.connectionId] = second;
            try
            {
                Assert.That(runtime.RestoreAuthoritativePlayerState(71, CreatePlayerState(23f, 42f)), Is.True);
                DuskPlayerStateMessage snapshot = runtime.CaptureAuthoritativePlayerSnapshot(71);
                Assert.That(snapshot.ConnectionId, Is.EqualTo(71u));
                Assert.That(snapshot.Stamina, Is.EqualTo(23f).Within(.0001f));
                Assert.That(snapshot.Fatigue, Is.EqualTo(42f).Within(.0001f));

                Assert.That(runtime.SendAuthoritativePlayerSnapshot(71), Is.True);
                Assert.That(HasPendingPayload(first), Is.True);
                Assert.That(HasPendingPayload(second), Is.False,
                    "A stamina snapshot must never be sent to another connection.");
            }
            finally
            {
                NetworkServer.connections.Remove(first.connectionId);
                NetworkServer.connections.Remove(second.connectionId);
            }
        }

        [UnityTest]
        public IEnumerator Client_CannotMutateDamageInventoryThreatOrAuthoritativeVitals()
        {
            DuskNextRuntime sceneRuntime = FindRuntime();
            Object.Destroy(sceneRuntime.gameObject);
            yield return null;

            var clientRuntimeObject = new GameObject("Dusk Next Client Mutation Runtime");
            DuskNextRuntime runtime = clientRuntimeObject.AddComponent<DuskNextRuntime>();
            runtime.autoStartHost = false;
            runtime.createOfflinePlayerOnStart = false;
            try
            {
                runtime.serverPort = FindAvailableUdpPort();
                Assert.That(runtime.StartClient(), Is.True);
                Assert.That(NetworkClient.active, Is.True);
                float health = runtime.GetAuthoritativePlayerState(0).Health;
                int wood = runtime.GetAuthoritativeResource(0, ResourceKind.Wood);

                Assert.That(runtime.ApplyAuthoritativeDamage(0, 75f), Is.False);
                Assert.That(runtime.AddAuthoritativeResource(0, ResourceKind.Wood, 500), Is.False);
                Assert.That(runtime.RejectClientPlayerState(0, new DuskPlayerStateMessage
                {
                    Health = 999f,
                    Stamina = 999f,
                    Fatigue = 0f
                }), Is.False);
                Assert.That(runtime.RejectClientInventoryState(0, new DuskInventoryStateMessage
                {
                    Entries = new[] { new DuskInventoryEntry { Kind = ResourceKind.Wood, Amount = 9999 } }
                }), Is.False);
                Assert.That(runtime.RejectClientThreatState(0, new DuskThreatStateMessage
                {
                    Engaged = 64,
                    Searching = 64
                }), Is.False);

                Assert.That(runtime.GetAuthoritativePlayerState(0).Health, Is.EqualTo(health));
                Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Wood), Is.EqualTo(wood));
                Assert.That(runtime.EngagedThreatCount, Is.Zero);
                Assert.That(runtime.SearchingThreatCount, Is.Zero);

                Assert.That(runtime.ApplyAuthoritativePlayerSnapshot(new DuskPlayerStateMessage
                {
                    ConnectionId = 0,
                    Health = 80f,
                    Hunger = 90f,
                    Thirst = 85f,
                    Stamina = 23f,
                    Fatigue = 42f,
                    Temperature = 37f,
                    Radiation = 0f,
                    Morale = 70f
                }), Is.True);
                Assert.That(runtime.LocalPlayerState.Stamina, Is.EqualTo(23f).Within(.0001f));
                Assert.That(runtime.LocalPlayerState.Fatigue, Is.EqualTo(42f).Within(.0001f));

                float acceptedStamina = runtime.LocalPlayerState.Stamina;
                float acceptedFatigue = runtime.LocalPlayerState.Fatigue;
                Assert.That(runtime.ApplyAuthoritativePlayerSnapshot(new DuskPlayerStateMessage
                {
                    ConnectionId = 0,
                    Health = 80f,
                    Hunger = 90f,
                    Thirst = 85f,
                    Stamina = float.NaN,
                    Fatigue = 42f,
                    Temperature = 37f,
                    Radiation = 0f,
                    Morale = 70f
                }), Is.False, "Malformed authoritative vitals must be rejected.");
                Assert.That(runtime.LocalPlayerState.Stamina, Is.EqualTo(acceptedStamina).Within(.0001f));
                Assert.That(runtime.LocalPlayerState.Fatigue, Is.EqualTo(acceptedFatigue).Within(.0001f));
            }
            finally
            {
                NetworkManager manager = NetworkManager.singleton;
                if (manager != null && NetworkClient.active) manager.StopClient();
                Object.Destroy(clientRuntimeObject);
            }
        }

        [UnityTest]
        public IEnumerator LanHost_AtomicCraftingRequestCommitsAllInputsAndOutputTogether()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            runtime.EnsureAuthoritativeInventoryOwner(0, false);
            Assert.That(runtime.AddAuthoritativeResource(0, ResourceKind.Herb, 1), Is.True);
            Assert.That(runtime.AddAuthoritativeResource(0, ResourceKind.Fiber, 2), Is.True);
            int medicineBefore = runtime.GetAuthoritativeResource(0, ResourceKind.Medicine);

            Assert.That(runtime.ProcessAuthoritativeSurvivalRequest(
                0, DuskSurvivalActionKind.CraftBandage, 1u), Is.True);
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Herb), Is.Zero);
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Fiber), Is.Zero);
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Medicine), Is.EqualTo(medicineBefore + 1));

            int herbBefore = runtime.GetAuthoritativeResource(0, ResourceKind.Herb);
            int fiberBefore = runtime.GetAuthoritativeResource(0, ResourceKind.Fiber);
            int medicineAfter = runtime.GetAuthoritativeResource(0, ResourceKind.Medicine);
            Assert.That(runtime.ProcessAuthoritativeSurvivalRequest(
                0, DuskSurvivalActionKind.CraftBandage, 2u), Is.False);
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Herb), Is.EqualTo(herbBefore));
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Fiber), Is.EqualTo(fiberBefore));
            Assert.That(runtime.GetAuthoritativeResource(0, ResourceKind.Medicine), Is.EqualTo(medicineAfter),
                "A failed atomic recipe must not partially consume inputs or create output.");
        }

        [UnityTest]
        public IEnumerator PerformanceDiagnostics_CountsRuntimeAudioAndAiAndOnlyWarnsOnBudgetOverflow()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            var diagnosticsObject = new GameObject("AAA Performance Diagnostics");
            var diagnostics = diagnosticsObject.AddComponent<DuskPerformanceDiagnostics>();
            diagnostics.runtime = runtime;
            var audioObject = new GameObject("AAA Performance Audio");
            AudioSource audio = audioObject.AddComponent<AudioSource>();
            AudioClip clip = AudioClip.Create("AAA Performance Tone", 22050, 1, 22050, false);
            audio.clip = clip;
            audio.Play();
            var agents = new GameObject[DuskPerformanceBudget.MaximumActiveAiAgents + 1];
            try
            {
                for (int i = 0; i < agents.Length; i++)
                {
                    agents[i] = new GameObject("AAA Performance Zombie " + i);
                    agents[i].AddComponent<ZombieAI>();
                }

                DuskPlayerState before = runtime.GetAuthoritativePlayerState(0);
                LogAssert.Expect(LogType.Warning,
                    new Regex("\\[DuskNext Performance\\] Budget exceeded: ai"));
                DuskPerformanceBudgetResult result = diagnostics.CaptureNow();
                Assert.That(result.IsWithinBudget, Is.False);
                Assert.That(result.AiWithinBudget, Is.False);
                Assert.That(result.ViolationCode, Is.EqualTo("ai"));
                Assert.That(diagnostics.LastSample.ActiveAiAgents,
                    Is.GreaterThanOrEqualTo(agents.Length));
                Assert.That(diagnostics.LastSample.AudioVoices, Is.GreaterThanOrEqualTo(1));
                Assert.That(diagnostics.LastSample.PropRenderers, Is.GreaterThanOrEqualTo(0));
                Assert.That(diagnostics.WarningCount, Is.EqualTo(1));

                DuskPlayerState after = runtime.GetAuthoritativePlayerState(0);
                Assert.That(after.Health, Is.EqualTo(before.Health).Within(.0001f));
                Assert.That(after.Stamina, Is.EqualTo(before.Stamina).Within(.0001f));
                Assert.That(after.Hunger, Is.EqualTo(before.Hunger).Within(.0001f));
                Assert.That(after.Thirst, Is.EqualTo(before.Thirst).Within(.0001f));
            }
            finally
            {
                for (int i = 0; i < agents.Length; i++)
                    if (agents[i] != null) Object.DestroyImmediate(agents[i]);
                Object.DestroyImmediate(audioObject);
                Object.DestroyImmediate(clip);
                Object.DestroyImmediate(diagnosticsObject);
            }
        }

        [UnityTest]
        public IEnumerator LanHost_ZombieAiIsServerOnlyAndPublishesAuthoritativeThreat()
        {
            DuskNextRuntime runtime = FindRuntime();
            yield return EnsureHostSession(runtime);

            GameObject player = NetworkClient.localPlayer.gameObject;
            ZombieAI ai = player.AddComponent<ZombieAI>();
            try
            {
                yield return null;
                float deadline = Time.realtimeSinceStartup + 6f;
                while (runtime.EngagedThreatCount < 1 && Time.realtimeSinceStartup < deadline)
                    yield return null;

                Assert.That(ai.ServerAuthorityActive, Is.True);
                Assert.That(ai.AuthoritativeDecisionCount, Is.GreaterThan(0));
                Assert.That(ai.AuthoritativePerceptionUpdateCount, Is.GreaterThan(0));
                Assert.That(ZombieAI.PerceptionUpdateIntervalSeconds, Is.EqualTo(.1f).Within(.0001f));
                Assert.That(ai.AwarenessState, Is.EqualTo(ZombieAwarenessState.Engaged));
                Assert.That(runtime.EngagedThreatCount, Is.GreaterThan(0),
                    "The host threat snapshot must include server-side zombie engagement.");

                int engaged = runtime.EngagedThreatCount;
                int searching = runtime.SearchingThreatCount;
                Assert.That(runtime.RejectClientThreatState(81, new DuskThreatStateMessage
                {
                    Engaged = 64,
                    Searching = 64
                }), Is.False);
                Assert.That(runtime.EngagedThreatCount, Is.EqualTo(engaged));
                Assert.That(runtime.SearchingThreatCount, Is.EqualTo(searching));

                NetworkManager manager = NetworkManager.singleton;
                if (manager != null) manager.StopHost();
                yield return null;
                Assert.That(ai.ServerAuthorityActive, Is.False);
                int decisionsAtDisconnect = ai.AuthoritativeDecisionCount;
                int perceptionsAtDisconnect = ai.AuthoritativePerceptionUpdateCount;
                yield return new WaitForSeconds(.5f);
                Assert.That(ai.AuthoritativeDecisionCount, Is.EqualTo(decisionsAtDisconnect),
                    "A non-authoritative client must not advance zombie decisions.");
                Assert.That(ai.AuthoritativePerceptionUpdateCount, Is.EqualTo(perceptionsAtDisconnect),
                    "A non-authoritative client must not advance zombie perception.");
            }
            finally
            {
                Object.DestroyImmediate(ai);
            }
        }

        private static DuskNextRuntime FindRuntime()
        {
            DuskNextRuntime runtime = Object.FindAnyObjectByType<DuskNextRuntime>();
            Assert.That(runtime, Is.Not.Null);
            return runtime;
        }

        private static IEnumerator EnsureHostSession(DuskNextRuntime runtime)
        {
            if (!NetworkServer.active)
            {
                runtime.serverPort = FindAvailableUdpPort();
                Assert.That(runtime.StartHost(), Is.True);
            }

            float deadline = Time.realtimeSinceStartup + 20f;
            while ((!NetworkServer.active || NetworkClient.localPlayer == null) && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(NetworkServer.active, Is.True);
            Assert.That(NetworkClient.active, Is.True);
            Assert.That(NetworkClient.localPlayer, Is.Not.Null);
        }

        private sealed class RemotePlayer
        {
            public GameObject GameObject { get; }
            public DuskNextPlayerController Controller { get; }
            public NetworkIdentity Identity { get; }

            public RemotePlayer(GameObject gameObject, DuskNextPlayerController controller, NetworkIdentity identity)
            {
                GameObject = gameObject;
                Controller = controller;
                Identity = identity;
            }
        }

        private static RemotePlayer CreateRemotePlayer(int connectionId, Vector3 position)
        {
            var gameObject = new GameObject("Authority Remote Player " + connectionId);
            gameObject.transform.position = position;
            DuskNextPlayerController controller = gameObject.AddComponent<DuskNextPlayerController>();
            NetworkIdentity identity = gameObject.GetComponent<NetworkIdentity>();
            var connection = new NetworkConnectionToClient(connectionId, "authority-remote-" + connectionId);
            PropertyInfo identityProperty = typeof(NetworkConnection).GetProperty("identity",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(identityProperty, Is.Not.Null);
            identityProperty.SetValue(connection, identity);
            NetworkServer.connections[connectionId] = connection;
            return new RemotePlayer(gameObject, controller, identity);
        }

        private static void RemoveRemoteConnection(int connectionId)
        {
            if (NetworkServer.active) NetworkServer.connections.Remove(connectionId);
        }

        private static DuskPlayerState CreatePlayerState(float stamina, float fatigue)
        {
            return new DuskPlayerState
            {
                PlayerId = "authority-test",
                DisplayName = "Authority Test",
                Health = 100f,
                Hunger = 100f,
                Thirst = 100f,
                Stamina = stamina,
                Fatigue = fatigue,
                Temperature = 37f,
                Radiation = 0f,
                Morale = 70f
            };
        }

        private static bool HasPendingPayload(NetworkConnectionToClient connection)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            FieldInfo batchesField = typeof(NetworkConnection).GetField("batches", flags);
            Assert.That(batchesField, Is.Not.Null);
            var batches = (System.Collections.IDictionary)batchesField.GetValue(connection);
            Assert.That(batches, Is.Not.Null);
            if (!batches.Contains(DuskNextNetworkProtocol.ReliableChannel)) return false;

            object batcher = batches[DuskNextNetworkProtocol.ReliableChannel];
            Assert.That(batcher, Is.Not.Null);
            object queued = batcher.GetType().GetField("batches", flags)?.GetValue(batcher);
            int queuedCount = queued is System.Collections.ICollection collection ? collection.Count : 0;
            object activeBatch = batcher.GetType().GetField("batch", flags)?.GetValue(batcher);
            int activePosition = activeBatch is NetworkWriter writer ? writer.Position : 0;
            return queuedCount > 0 || activePosition > 0;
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
