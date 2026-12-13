using System;
using System.Collections.Generic;
using System.Linq;
using DuskCore.Types;
using DuskCore.Events;
using DuskCore.Persistence;
using DuskCore.Loading;
using DuskCore.Runtime;
using DuskFeatures.Weather;
using DuskFeatures.World;
using DuskFeatures.Vehicles;
using DuskFeatures.Environment;
using DuskInfrastructure.Networking;
using Mirror;
using UnityEngine;

namespace DuskFeatures.Player
{
    /// <summary>Quest-free survival interactions and connection-scoped carried inventories.</summary>
    [DisallowMultipleComponent]
    public sealed partial class DuskSurvivalGameplay : MonoBehaviour, ISurvivalGameplay
    {
        public const int MaximumResourceAmount = 9999;
        public IDuskGameplayRuntime runtime { get; set; }
        public float interactionRange = 3.2f;
        public event Action InventoryChanged;
        public event Action CampfiresChanged;
        private readonly Dictionary<uint, Dictionary<ResourceKind, int>> inventories =
            new Dictionary<uint, Dictionary<ResourceKind, int>>();
        private Transform player;
        private string contextHint = "Çevreni incele ve ihtiyaçlarını topla.";
        private uint survivalRequestSequence;
        private uint activeInventoryOwnerId;

        public string ContextHint => contextHint;
        public uint ActiveInventoryOwnerId
        {
            get => activeInventoryOwnerId;
            set => activeInventoryOwnerId = value;
        }
        public IReadOnlyDictionary<ResourceKind, int> Inventory => GetInventory(activeInventoryOwnerId);

        private void Awake()
        {
            runtime ??= FindObjectsByType(typeof(MonoBehaviour)).FirstOrDefault(x => (x.GetType().FullName ?? "").Contains("DuskNextRuntime")) as IDuskGameplayRuntime;
            // Inventory contents are granted by the offline/host runtime. A LAN
            // client starts with no local guess and receives the host snapshot.
        }
        private void Start() { }

        private void Update()
        {
            TickCampfires(Time.deltaTime);
            if (runtime == null || !runtime.HasLocalPlayer) return;
            if ((bool)(Type.GetType("DuskPresentation.Menus.DuskAdminWorldMenu, Presentation")?.GetProperty("IsOpen")?.GetValue(null) ?? false)) return;
            if (IsGameplayOverlayOpen()) return;
            if (player == null) player = runtime.LocalPlayerTransform;
            if (player == null) return;
            UpdateContextHint();
            if (Input.GetKeyDown(KeyCode.E))
            {
                if (!TryInteractWithCampfire()) TryEnterNearbyVehicle();
            }
            if (Input.GetKeyDown(KeyCode.F)) TryFeedNearestCampfire();
            if (Input.GetKeyDown(KeyCode.C)) DrinkWater();
            if (Input.GetKeyDown(KeyCode.G)) EatFood();
            if (Input.GetKeyDown(KeyCode.B)) BuildFire();
            if (Input.GetKeyDown(KeyCode.K)) CraftMedicine();
            if (Input.GetKeyDown(KeyCode.J)) CraftBandage();
            if (Input.GetKeyDown(KeyCode.Y)) CraftWaterFilter();
            if (Input.GetKeyDown(KeyCode.V)) RepairTools();
            if (Input.GetKeyDown(KeyCode.H)) UseMedicine();
            if (Input.GetKeyDown(KeyCode.X)) Rest();
            if (Input.anyKeyDown) contextMessageUntil = Time.time + 4f;
        }

        private static bool IsGameplayOverlayOpen() => DuskCore.Runtime.DuskOverlayState.AnyGameplayOverlayOpen;

        public bool TryEnterNearbyVehicle()
        {
            if (player == null) return false;
            DuskDrivableVehicle[] vehicles = FindObjectsByType<DuskDrivableVehicle>();
            DuskDrivableVehicle nearest = null;
            float nearestDistance = 4f;
            for (int i = 0; i < vehicles.Length; i++)
            {
                if (!vehicles[i].CanDrive || vehicles[i].HasDriver) continue;
                float distance = Vector3.Distance(player.position, vehicles[i].transform.position);
                if (distance < nearestDistance) { nearest = vehicles[i]; nearestDistance = distance; }
            }
            if (nearest == null) return false;
            if (!nearest.TryEnter(player)) return false;
            NotifyContext("Araca bindin. WASD ile sür, E ile in.");
            return true;
        }

        public int GetResource(ResourceKind kind) => GetResource(activeInventoryOwnerId, kind);

        public int GetResource(uint ownerId, ResourceKind kind)
            => GetOrCreateInventory(ownerId).TryGetValue(kind, out int value) ? value : 0;

        public bool CanAddResource(ResourceKind kind, int amount) => CanAddResource(activeInventoryOwnerId, kind, amount);

        public bool CanAddResource(uint ownerId, ResourceKind kind, int amount)
        {
            if (amount <= 0) return false;
            long total = (long)GetResource(ownerId, kind) + amount;
            return total <= MaximumResourceAmount;
        }

        public bool AddResource(ResourceKind kind, int amount) => AddResource(activeInventoryOwnerId, kind, amount);

        public bool AddResource(uint ownerId, ResourceKind kind, int amount)
        {
            if (IsRemoteClient) return false;
            if (!CanAddResource(ownerId, kind, amount)) return false;
            Dictionary<ResourceKind, int> inventory = GetOrCreateInventory(ownerId);
            inventory[kind] = GetResource(ownerId, kind) + amount;
            NotifyInventoryChanged(ownerId);
            return true;
        }

        public bool RemoveResource(ResourceKind kind, int amount) => RemoveResource(activeInventoryOwnerId, kind, amount);

        public bool RemoveResource(uint ownerId, ResourceKind kind, int amount)
        {
            if (IsRemoteClient) return false;
            if (amount <= 0) return false;
            int current = GetResource(ownerId, kind);
            if (current < amount) return false;
            int remaining = current - amount;
            Dictionary<ResourceKind, int> inventory = GetOrCreateInventory(ownerId);
            if (remaining == 0) inventory.Remove(kind);
            else inventory[kind] = remaining;
            NotifyInventoryChanged(ownerId);
            return true;
        }

        public void EnsureInventoryOwner(uint ownerId, bool grantStarterResources)
        {
            if (inventories.ContainsKey(ownerId)) return;

            var inventory = new Dictionary<ResourceKind, int>();
            if (grantStarterResources && !IsRemoteClient) GrantStarterResources(inventory);
            inventories.Add(ownerId, inventory);
            NotifyInventoryChanged(ownerId);
        }

        public void RemoveInventoryOwner(uint ownerId)
        {
            if (!inventories.Remove(ownerId)) return;
            if (ownerId == activeInventoryOwnerId) NotifyInventoryChanged(ownerId);
        }

        public void ReplaceInventory(uint ownerId, DuskInventoryEntry[] entries)
        {
            Dictionary<ResourceKind, int> inventory = GetOrCreateInventory(ownerId);
            inventory.Clear();
            int inspected = 0;
            if (entries != null)
            {
                for (int i = 0; i < entries.Length && inspected < DuskNextNetworkProtocol.MaximumInventoryEntries; i++)
                {
                    DuskInventoryEntry entry = entries[i];
                    if (!Enum.IsDefined(typeof(ResourceKind), entry.Kind)) continue;
                    int amount = Mathf.Clamp(entry.Amount, 0, MaximumResourceAmount);
                    if (amount <= 0) continue;
                    int current = inventory.TryGetValue(entry.Kind, out int existing) ? existing : 0;
                    inventory[entry.Kind] = Mathf.Clamp(current + amount, 0, MaximumResourceAmount);
                    inspected++;
                }
            }
            NotifyInventoryChanged(ownerId);
        }

        public DuskInventoryEntry[] CaptureInventory(uint ownerId)
        {
            Dictionary<ResourceKind, int> inventory = GetOrCreateInventory(ownerId);
            var entries = new List<DuskInventoryEntry>();
            foreach (ResourceKind kind in Enum.GetValues(typeof(ResourceKind)))
            {
                int amount = inventory.TryGetValue(kind, out int value) ? value : 0;
                if (amount > 0) entries.Add(new DuskInventoryEntry { Kind = kind, Amount = amount });
            }
            return entries.ToArray();
        }

        public IReadOnlyDictionary<ResourceKind, int> GetInventory(uint ownerId) => GetOrCreateInventory(ownerId);

        public void CollectNearby()
        {
            contextHint = "Toplanabilir kaynak yok.";
        }

        public void DrinkWater()
        {
            if (RequestSurvivalAction(DuskSurvivalActionKind.DrinkWater)) return;
            if (!TryRemoveWater(activeInventoryOwnerId)) return;
            runtime?.Consume(0f, 28f, 0f);
            contextHint = "Su içtin.";
        }

        public void EatFood()
        {
            if (RequestSurvivalAction(DuskSurvivalActionKind.EatFood)) return;
            if (!TryRemoveFood(activeInventoryOwnerId)) return;
            runtime?.Consume(24f, 0f, 0f);
            contextHint = "Yiyecek yedin.";
        }

        public void BuildFire()
        {
            TryBuildCampfire();
        }

        public void CraftMedicine()
        {
            if (RequestSurvivalAction(DuskSurvivalActionKind.CraftMedicine)) return;
            TryCraftMedicine(activeInventoryOwnerId);
        }

        public void CraftBandage()
        {
            if (RequestSurvivalAction(DuskSurvivalActionKind.CraftBandage)) return;
            if (TryCraftRecipe(activeInventoryOwnerId, DuskSurvivalRecipes.Bandage))
                runtime?.AdjustMorale(3f);
        }

        public void CraftWaterFilter()
        {
            if (RequestSurvivalAction(DuskSurvivalActionKind.CraftWaterFilter)) return;
            if (TryCraftRecipe(activeInventoryOwnerId, DuskSurvivalRecipes.WaterFilter))
            {
                runtime?.ReduceRadiation(4f);
                runtime?.AdjustMorale(2f);
            }
        }

        public void RepairTools()
        {
            if (RequestSurvivalAction(DuskSurvivalActionKind.RepairTools)) return;
            TryRepairTools(activeInventoryOwnerId);
        }

        public void UseMedicine()
        {
            if (RequestSurvivalAction(DuskSurvivalActionKind.UseMedicine)) return;
            if (!TryRemoveMedicine(activeInventoryOwnerId)) return;
            runtime?.RestoreHealth(35f, 60f);
            contextHint = "İlacı kullandın.";
        }

        public void Rest()
        {
            TryRestAtCampfire();
        }

        /// <summary>
        /// Applies a validated host-authoritative mutation. The host supplies the
        /// authoritative position, yaw and inventory owner; the client supplies only
        /// the action kind and a strictly increasing sequence.
        /// </summary>
        public bool ApplyAuthoritativeAction(DuskSurvivalActionKind kind, Vector3 playerPosition, float yaw)
            => ApplyAuthoritativeAction(kind, playerPosition, yaw, activeInventoryOwnerId);

        public bool ApplyAuthoritativeAction(DuskSurvivalActionKind kind, Vector3 playerPosition, float yaw, uint inventoryOwnerId)
        {
            if (IsRemoteClient) return false;
            if (!IsFinite(playerPosition) || !IsFinite(yaw)) return false;
            EnsureInventoryOwner(inventoryOwnerId, false);
            switch (kind)
            {
                case DuskSurvivalActionKind.DrinkWater: return TryRemoveWater(inventoryOwnerId);
                case DuskSurvivalActionKind.EatFood: return TryRemoveFood(inventoryOwnerId);
                case DuskSurvivalActionKind.BuildCampfire: return TryBuildCampfireAt(playerPosition, yaw, inventoryOwnerId);
                case DuskSurvivalActionKind.FeedCampfire: return TryFeedNearestCampfireAt(playerPosition, inventoryOwnerId);
                case DuskSurvivalActionKind.CraftMedicine: return TryCraftMedicine(inventoryOwnerId);
                case DuskSurvivalActionKind.CraftBandage: return TryCraftRecipe(inventoryOwnerId, DuskSurvivalRecipes.Bandage);
                case DuskSurvivalActionKind.CraftWaterFilter: return TryCraftRecipe(inventoryOwnerId, DuskSurvivalRecipes.WaterFilter);
                case DuskSurvivalActionKind.RepairTools: return TryRepairTools(inventoryOwnerId);
                case DuskSurvivalActionKind.UseMedicine: return TryRemoveMedicine(inventoryOwnerId);
                case DuskSurvivalActionKind.Rest: return TryRestAtCampfireAt(playerPosition, inventoryOwnerId);
                default: return false;
            }
        }

        private bool TryRemoveWater(uint ownerId)
        {
            if (!RemoveResource(ownerId, ResourceKind.Water, 1)) { contextHint = "Çantanda su yok."; return false; }
            return true;
        }

        private bool TryRemoveFood(uint ownerId)
        {
            if (!RemoveResource(ownerId, ResourceKind.Food, 1)) { contextHint = "Çantanda yiyecek yok."; return false; }
            return true;
        }

        private bool TryRemoveMedicine(uint ownerId)
        {
            if (!RemoveResource(ownerId, ResourceKind.Medicine, 1)) { contextHint = "Çantanda ilaç yok."; return false; }
            return true;
        }

        private bool TryCraftMedicine(uint ownerId)
        {
            if (GetResource(ownerId, ResourceKind.Herb) < 2 || GetResource(ownerId, ResourceKind.Scrap) < 1)
            { contextHint = "İlaç için 2 ot ve 1 hurda gerekli."; return false; }
            if (!CanAddResource(ownerId, ResourceKind.Medicine, 1))
            { contextHint = "İlaç çantası dolu; önce bir ilaç kullan."; return false; }
            if (!TryConsumeResources(ownerId, ResourceKind.Herb, 2, ResourceKind.Scrap, 1)) return false;
            AddResource(ownerId, ResourceKind.Medicine, 1);
            contextHint = "İlaç hazırladın.";
            return true;
        }

        public bool TryCraftRecipe(uint ownerId, DuskSurvivalRecipe recipe)
        {
            if (recipe == null || recipe.OutputAmount <= 0 || recipe.Inputs == null || recipe.Inputs.Length == 0 ||
                !Enum.IsDefined(typeof(ResourceKind), recipe.Output))
            {
                contextHint = "Geçersiz üretim tarifi.";
                return false;
            }

            Dictionary<ResourceKind, int> inventory = GetOrCreateInventory(ownerId);
            var required = new Dictionary<ResourceKind, int>();
            for (int i = 0; i < recipe.Inputs.Length; i++)
            {
                DuskRecipeIngredient ingredient = recipe.Inputs[i];
                if (ingredient.Amount <= 0 || !Enum.IsDefined(typeof(ResourceKind), ingredient.Kind))
                {
                    contextHint = "Geçersiz üretim malzemesi.";
                    return false;
                }

                required.TryGetValue(ingredient.Kind, out int alreadyRequired);
                long total = (long)alreadyRequired + ingredient.Amount;
                if (total > MaximumResourceAmount)
                {
                    contextHint = "Geçersiz üretim malzemesi.";
                    return false;
                }
                required[ingredient.Kind] = (int)total;
            }

            foreach (KeyValuePair<ResourceKind, int> requirement in required)
            {
                int current = inventory.TryGetValue(requirement.Key, out int existing) ? existing : 0;
                if (current < requirement.Value)
                {
                    contextHint = recipe.MissingResourceMessage;
                    return false;
                }
            }

            int outputBefore = inventory.TryGetValue(recipe.Output, out int existingOutput) ? existingOutput : 0;
            int consumedOutput = required.TryGetValue(recipe.Output, out int outputCost) ? outputCost : 0;
            long projectedOutput = (long)outputBefore - consumedOutput + recipe.OutputAmount;
            if (projectedOutput < 0 || projectedOutput > MaximumResourceAmount)
            {
                contextHint = "Çanta kapasitesi dolu; önce bir kaynak kullan.";
                return false;
            }

            // Apply the complete transaction to a copy first. The authoritative
            // inventory is replaced only after every validation and mutation has
            // succeeded, so a malformed recipe can never partially consume items.
            var transaction = new Dictionary<ResourceKind, int>(inventory);
            foreach (KeyValuePair<ResourceKind, int> requirement in required)
            {
                int remaining = transaction[requirement.Key] - requirement.Value;
                if (remaining == 0) transaction.Remove(requirement.Key);
                else transaction[requirement.Key] = remaining;
            }
            transaction[recipe.Output] = (int)projectedOutput;

            inventory.Clear();
            foreach (KeyValuePair<ResourceKind, int> entry in transaction) inventory[entry.Key] = entry.Value;
            NotifyInventoryChanged(ownerId);
            contextHint = recipe.SuccessMessage;
            return true;
        }

        private bool TryRepairTools(uint ownerId)
        {
            if (GetResource(ownerId, ResourceKind.Scrap) < 2 || GetResource(ownerId, ResourceKind.Parts) < 1)
            { contextHint = "Onarım için 2 hurda ve 1 parça gerekli."; return false; }
            if (!TryConsumeResources(ownerId, ResourceKind.Scrap, 2, ResourceKind.Parts, 1)) return false;
            contextHint = "Aletlerini onardın.";
            return true;
        }

        private bool TryConsumeResources(uint ownerId, ResourceKind firstKind, int firstAmount,
            ResourceKind secondKind, int secondAmount)
        {
            if (firstAmount <= 0 || secondAmount <= 0) return false;
            Dictionary<ResourceKind, int> inventory = GetOrCreateInventory(ownerId);
            int firstCurrent = inventory.TryGetValue(firstKind, out int firstExisting) ? firstExisting : 0;
            int secondCurrent = inventory.TryGetValue(secondKind, out int secondExisting) ? secondExisting : 0;
            if (firstCurrent < firstAmount || secondCurrent < secondAmount) return false;
            int firstRemaining = firstCurrent - firstAmount;
            int secondRemaining = secondCurrent - secondAmount;
            if (firstRemaining == 0) inventory.Remove(firstKind);
            else inventory[firstKind] = firstRemaining;
            if (secondRemaining == 0) inventory.Remove(secondKind);
            else inventory[secondKind] = secondRemaining;
            NotifyInventoryChanged(ownerId);
            return true;
        }

        private bool RequestSurvivalAction(DuskSurvivalActionKind kind)
        {
            if (!NetworkClient.active || NetworkServer.active) return false;
            if (NetworkClient.connection == null)
            {
                NotifyContext("Sunucu bağlantısı kurulana kadar istek gönderilemez.");
                return true;
            }

            survivalRequestSequence++;
            NetworkClient.connection.Send(new DuskSurvivalActionMessage
            {
                Kind = (int)kind,
                Sequence = survivalRequestSequence
            }, DuskNextNetworkProtocol.ReliableChannel);
            NotifyContext("İstek sunucuya gönderildi.");
            return true;
        }

        private Dictionary<ResourceKind, int> GetOrCreateInventory(uint ownerId)
        {
            if (!inventories.TryGetValue(ownerId, out Dictionary<ResourceKind, int> inventory))
            {
                inventory = new Dictionary<ResourceKind, int>();
                inventories.Add(ownerId, inventory);
            }
            return inventory;
        }

        private static void GrantStarterResources(Dictionary<ResourceKind, int> inventory)
        {
            inventory[ResourceKind.Water] = 2;
            inventory[ResourceKind.Food] = 2;
            inventory[ResourceKind.Medicine] = 1;
        }

        private void NotifyInventoryChanged(uint ownerId)
        {
            if (ownerId == activeInventoryOwnerId) InventoryChanged?.Invoke();
        }

        private static bool IsFinite(Vector3 value)
            => !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
               !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
               !float.IsNaN(value.z) && !float.IsInfinity(value.z);

        private static bool IsFinite(float value)
            => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsRemoteClient => NetworkClient.active && !NetworkServer.active;
    }
}
