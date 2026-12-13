using System;
using System.Collections.Generic;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskFeatures.Weather;
using DuskFeatures.Campfire;
using DuskFeatures.Vehicles;
using Mirror;
using UnityEngine;

namespace DuskFeatures.Player
{
    public sealed partial class DuskSurvivalGameplay
    {
        private readonly List<DuskCampfire> campfires = new List<DuskCampfire>();
        private readonly Dictionary<uint, float> restReadyTimes = new Dictionary<uint, float>();
        private float contextMessageUntil;
        private float nextContextRefresh;

        public int CampfireCount => campfires.Count;
        public IReadOnlyList<DuskCampfire> Campfires => campfires;

        public void NotifyContext(string message)
        {
            contextHint = message;
            contextMessageUntil = Time.time + 4f;
        }

        private void TickCampfires(float deltaSeconds)
        {
            for (int i = 0; i < campfires.Count; i++)
                if (campfires[i] != null) campfires[i].Tick(deltaSeconds, Time.time);
        }

        public bool TryBuildCampfire()
        {
            if (NetworkClient.active && !NetworkServer.active)
                return RequestSurvivalAction(DuskSurvivalActionKind.BuildCampfire);
            if (runtime?.LocalPlayerTransform == null) return false;
            float yaw = FindAnyObjectByType<DuskFeatures.Player.DuskNextCameraController>()?.ViewYaw ?? runtime.LocalPlayerTransform.eulerAngles.y;
            return TryBuildCampfireAt(runtime.LocalPlayerTransform.position, yaw);
        }

        private bool TryBuildCampfireAt(Vector3 playerPosition, float yaw)
            => TryBuildCampfireAt(playerPosition, yaw, activeInventoryOwnerId);

        private bool TryBuildCampfireAt(Vector3 playerPosition, float yaw, uint inventoryOwnerId)
        {
            if (runtime == null) return false;
            if (campfires.Count >= DuskCampfireLogic.MaximumCampfires)
            {
                NotifyContext("Bu bölgede en fazla 24 kamp ateşi olabilir."); return false;
            }
            if (GetResource(inventoryOwnerId, ResourceKind.Wood) < 5 || GetResource(inventoryOwnerId, ResourceKind.Stone) < 3)
            {
                NotifyContext("Kamp ateşi için 5 odun ve 3 taş gerekli."); return false;
            }
            if (!IsFinite(playerPosition) || !IsFinite(yaw)) return false;
            Vector3 position = playerPosition + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * DuskCampfireLogic.PlacementDistance;
            position.y = runtime.GroundHeight(position.x, position.z) + .03f;
            float maximumStep = 0f;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * .5f;
                float sample = runtime.GroundHeight(position.x + Mathf.Cos(angle) * .85f, position.z + Mathf.Sin(angle) * .85f);
                maximumStep = Mathf.Max(maximumStep, Mathf.Abs(sample - position.y));
            }
            if (maximumStep > 1.25f)
            {
                NotifyContext("Ateş için daha düz bir zemin bul."); return false;
            }
            if (FindNearestCampfire(DuskCampfireLogic.MinimumSeparation, position) != null)
            {
                NotifyContext("Başka bir ateşe çok yakınsın; biraz uzaklaş."); return false;
            }
            if (!TryConsumeResources(inventoryOwnerId, ResourceKind.Wood, 5, ResourceKind.Stone, 3)) return false;
            CreateCampfire(new DuskCampfireState
            {
                X = position.x, Y = position.y, Z = position.z, FuelSeconds = DuskCampfireLogic.InitialFuelSeconds
            });
            NotifyContext("Kamp ateşi yanıyor • 4 dakika yakıt • E/F odun ekle • X dinlen");
            runtime.Save();
            return true;
        }

        private bool TryInteractWithCampfire()
        {
            if (player == null) return false;
            if (FindNearestCampfire(DuskCampfireLogic.InteractionDistance, player.position) == null) return false;
            TryFeedNearestCampfire();
            return true;
        }

        public bool TryFeedNearestCampfire()
        {
            if (NetworkClient.active && !NetworkServer.active)
                return RequestSurvivalAction(DuskSurvivalActionKind.FeedCampfire);
            if (runtime?.LocalPlayerTransform == null) return false;
            DuskCampfire fire = FindNearestCampfire(DuskCampfireLogic.InteractionDistance, runtime.LocalPlayerTransform.position);
            if (fire == null) { NotifyContext("Odun eklemek için bir kamp ateşine yaklaş."); return false; }
            if (fire.State.FuelSeconds >= DuskCampfireLogic.MaximumFuelSeconds - .01f)
            {
                NotifyContext("Ateşin yakıtı zaten dolu."); return false;
            }
            if (GetResource(activeInventoryOwnerId, ResourceKind.Wood) < 1)
            {
                NotifyContext("Ateşi beslemek için 1 odun gerekli."); return false;
            }
            bool relit = !fire.IsLit;
            if (!TryFuelWithWood(fire, activeInventoryOwnerId)) return false;
            NotifyContext((relit ? "Ateş yeniden yakıldı" : "Ateş güçlendi") + " • Yakıt " + FuelText(fire));
            return true;
        }

        private bool TryFeedNearestCampfireAt(Vector3 playerPosition)
            => TryFeedNearestCampfireAt(playerPosition, activeInventoryOwnerId);

        private bool TryFeedNearestCampfireAt(Vector3 playerPosition, uint inventoryOwnerId)
        {
            if (!IsFinite(playerPosition)) return false;
            DuskCampfire fire = FindNearestCampfire(DuskCampfireLogic.InteractionDistance, playerPosition);
            if (fire == null) { NotifyContext("Odun eklemek için bir kamp ateşine yaklaş."); return false; }
            if (fire.State.FuelSeconds >= DuskCampfireLogic.MaximumFuelSeconds - .01f)
            {
                NotifyContext("Ateşin yakıtı zaten dolu."); return false;
            }
            if (GetResource(inventoryOwnerId, ResourceKind.Wood) < 1)
            {
                NotifyContext("Ateşi beslemek için 1 odun gerekli."); return false;
            }
            bool relit = !fire.IsLit;
            if (!TryFuelWithWood(fire, inventoryOwnerId)) return false;
            NotifyContext((relit ? "Ateş yeniden yakıldı" : "Ateş güçlendi") + " • Yakıt " + FuelText(fire));
            return true;
        }

        public bool TryRestAtCampfire()
        {
            if (NetworkClient.active && !NetworkServer.active)
                return RequestSurvivalAction(DuskSurvivalActionKind.Rest);
            if (runtime == null || runtime.LocalPlayerTransform == null) return false;
            if (!TryRestAtCampfireAt(runtime.LocalPlayerTransform.position, activeInventoryOwnerId)) return false;
            runtime.RecoverAtCampfire();
            NotifyContext("Ateş başında dinlendin • Enerji, sağlık ve moral toparlandı");
            runtime.Save();
            return true;
        }

        private bool CanRestAtCampfire(Vector3 playerPosition)
        {
            if (!IsFinite(playerPosition)) return false;
            for (int i = 0; i < campfires.Count; i++)
                if (campfires[i] != null && campfires[i].IsLit && campfires[i].Warmth(playerPosition) > 0f) return true;
            return false;
        }

        private bool TryRestAtCampfireAt(Vector3 playerPosition, uint inventoryOwnerId)
        {
            if (!CanRestAtCampfire(playerPosition))
            {
                NotifyContext("Güvenli dinlenme ve ısınma için yanan bir ateşe yaklaş."); return false;
            }
            if (restReadyTimes.TryGetValue(inventoryOwnerId, out float readyTime) && Time.time < readyTime)
            {
                NotifyContext("Henüz dinlenmişsin; biraz hareket et."); return false;
            }
            restReadyTimes[inventoryOwnerId] = Time.time + 12f;
            return true;
        }

        public float GetShelterQuality(Vector3 position)
        {
            float warmth = 0f;
            for (int i = 0; i < campfires.Count; i++)
                if (campfires[i] != null) warmth = Mathf.Max(warmth, campfires[i].Warmth(position));
            return warmth;
        }

        private bool TryFuelWithWood(DuskCampfire fire, uint inventoryOwnerId)
        {
            if (fire == null) return false;
            if (!RemoveResource(inventoryOwnerId, ResourceKind.Wood, 1)) return false;
            if (fire.AddWood()) return true;

            // AddWood can fail at the fuel cap. Refund the consumed resource so
            // the inventory and fire state remain one atomic transaction.
            AddResource(inventoryOwnerId, ResourceKind.Wood, 1);
            return false;
        }

        private DuskCampfire FindNearestCampfire(float maximumDistance, Vector3 position)
        {
            DuskCampfire nearest = null;
            float best = maximumDistance * maximumDistance;
            for (int i = 0; i < campfires.Count; i++)
            {
                DuskCampfire fire = campfires[i];
                if (fire == null) continue;
                float distance = (fire.transform.position - position).sqrMagnitude;
                if (distance > best) continue;
                best = distance; nearest = fire;
            }
            return nearest;
        }

        private DuskCampfire CreateCampfire(DuskCampfireState state)
        {
            var fireObject = new GameObject("Dusk Campfire " + (campfires.Count + 1));
            fireObject.transform.SetParent(transform, false);
            DuskCampfire fire = fireObject.AddComponent<DuskCampfire>();
            fire.Configure(state);
            campfires.Add(fire);
            CampfiresChanged?.Invoke();
            return fire;
        }

        public void CaptureState(ref DuskWorldSnapshot snapshot)
        {
            snapshot.Inventory = CaptureInventory(activeInventoryOwnerId);
            snapshot.Campfires = CaptureCampfireSnapshot();
        }

        public DuskCampfireState[] CaptureCampfireSnapshot()
        {
            var states = new List<DuskCampfireState>();
            for (int i = 0; i < campfires.Count; i++)
                if (campfires[i] != null) states.Add(campfires[i].State);
            return states.ToArray();
        }

        public void ApplyCampfireSnapshot(DuskCampfireState[] states)
        {
            int count = states == null ? 0 : Math.Min(states.Length, DuskCampfireLogic.MaximumCampfires);
            while (campfires.Count > count)
            {
                int index = campfires.Count - 1;
                DuskCampfire fire = campfires[index];
                campfires.RemoveAt(index);
                if (fire != null)
                {
                    fire.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(fire.gameObject);
                    else DestroyImmediate(fire.gameObject);
                }
            }
            for (int i = 0; i < count; i++)
            {
                DuskCampfireState state = states[i];
                if (!IsFinite(state.X) || !IsFinite(state.Y) || !IsFinite(state.Z) || !IsFinite(state.FuelSeconds)) continue;
                state.FuelSeconds = Mathf.Clamp(state.FuelSeconds, 0f, DuskCampfireLogic.MaximumFuelSeconds);
                if (i < campfires.Count && campfires[i] != null) campfires[i].Configure(state);
                else CreateCampfire(state);
            }
            CampfiresChanged?.Invoke();
        }

        public void RestoreState(DuskWorldSnapshot snapshot)
        {
            if (snapshot.Inventory == null)
            {
                // Schema 1/2 did not serialize inventory; preserve the old new-game grants.
                RemoveInventoryOwner(activeInventoryOwnerId);
                EnsureInventoryOwner(activeInventoryOwnerId, true);
            }
            else
            {
                ReplaceInventory(activeInventoryOwnerId, snapshot.Inventory);
            }

            for (int i = 0; i < campfires.Count; i++)
            {
                if (campfires[i] == null) continue;
                campfires[i].gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(campfires[i].gameObject);
                else DestroyImmediate(campfires[i].gameObject);
            }
            campfires.Clear();
            restReadyTimes.Clear();
            CampfiresChanged?.Invoke();
            if (snapshot.Campfires == null || runtime == null) return;
            int count = Mathf.Min(snapshot.Campfires.Length, DuskCampfireLogic.MaximumCampfires);
            for (int i = 0; i < count; i++)
            {
                DuskCampfireState state = snapshot.Campfires[i];
                if (float.IsNaN(state.X) || float.IsNaN(state.Y) || float.IsNaN(state.Z) ||
                    float.IsInfinity(state.X) || float.IsInfinity(state.Y) || float.IsInfinity(state.Z)) continue;
                state.Y = runtime.GroundHeight(state.X, state.Z) + .03f;
                state.FuelSeconds = Mathf.Clamp(state.FuelSeconds, 0f, DuskCampfireLogic.MaximumFuelSeconds);
                CreateCampfire(state);
            }
        }

        private void UpdateContextHint()
        {
            if (Time.time < contextMessageUntil || Time.time < nextContextRefresh) return;
            nextContextRefresh = Time.time + .25f;
            DuskCampfire fire = FindNearestCampfire(DuskCampfireLogic.InteractionDistance, player.position);
            if (fire != null)
            {
                contextHint = fire.IsLit
                    ? "Kamp ateşi • Yakıt " + FuelText(fire) + " • E/F odun ekle • X dinlen"
                    : "Sönmüş kamp ateşi • E/F 1 odunla yeniden yak";
                return;
            }

            DuskDrivableVehicle[] vehicles = FindObjectsByType<DuskDrivableVehicle>();
            for (int i = 0; i < vehicles.Length; i++)
                if (vehicles[i].CanDrive && !vehicles[i].HasDriver && Vector3.Distance(player.position, vehicles[i].transform.position) < 4f)
                { contextHint = "E Araca bin"; return; }
            contextHint = "Kesfet ve guvenli bir kamp atesi kur.";
        }

        private static string FuelText(DuskCampfire fire)
        {
            int seconds = Mathf.CeilToInt(fire.State.FuelSeconds);
            return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }
    }
}
