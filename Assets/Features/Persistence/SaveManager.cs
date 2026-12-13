using System;
using System.Collections.Generic;
using System.IO;
using Mirror;
using UnityEngine;

public class SaveManager : NetworkBehaviour
{
	[Serializable]
	public class SlotSaveData
	{
		public string slotID;

		public bool isBuilt;

		public int level;
	}

	[Serializable]
	public class ContainerSaveData
	{
		public string containerID;

		public bool isLooted;

		public bool isStorage;

		public List<InventorySlotSaveData> contents = new List<InventorySlotSaveData>();
	}

	[Serializable]
	public class InventorySlotSaveData
	{
		public string itemID;

		public int amount;

		public int slotIndex;

		public float durability;

		public int ammoInMag;
	}

	[Serializable]
	public class PlayerSaveData
	{
		public string playerName;

		public Vector3 position;

		public float rotationY;

		public float health;

		public float hunger;

		public float thirst;

		public float radiation;

		public List<InventorySlotSaveData> inventory = new List<InventorySlotSaveData>();

		public List<InventorySlotSaveData> hotbar = new List<InventorySlotSaveData>();

		public List<InventorySlotSaveData> gear = new List<InventorySlotSaveData>();
	}

	[Serializable]
	public class SaveData
	{
		public int dayCount;

		public float timeOfDay;

		public bool isRaidNight;

		public WeatherSaveData weather = new WeatherSaveData();

		public int[] anomalyDaysLeft;

		public List<SlotSaveData> slots = new List<SlotSaveData>();

		public List<ContainerSaveData> containers = new List<ContainerSaveData>();

		public List<PlayerSaveData> players = new List<PlayerSaveData>();

		public List<FurnaceSaveData> furnaces = new List<FurnaceSaveData>();

		public List<BarricadeSaveData> barricades = new List<BarricadeSaveData>();

		public List<VehicleSaveData> vehicles = new List<VehicleSaveData>();

		public List<PickupSaveData> pickups = new List<PickupSaveData>();
	}

	[Serializable]
	public class FurnaceSaveData
	{
		public string slotID;

		public float fuel;

		public int cookingRecipeIndex;

		public float cookProgress;

		public string outputItemID;

		public int outputAmount;
	}

	[Serializable]
	public class WeatherSaveData
	{
		public bool isRaining;

		public bool isAcid;

		public int stage;

		public float intensity;

		public float cloudiness;

		public float wetness;

		public float darkness;

		public float timer;
	}

	[Serializable]
	public class BarricadeSaveData
	{
		public string itemID;

		public Vector3 position;

		public Vector3 rotation;

		public float health;

		public bool doorOpen;
	}

	[Serializable]
	public class VehicleSaveData
	{
		public string itemID;

		public string vehicleID;

		public Vector3 position;

		public Vector3 rotation;

		public float fuel;
	}

	[Serializable]
	public class PickupSaveData
	{
		public string pickupID;

		public string itemID;

		public int amount;

		public bool isTaken;

		public bool isDropped;

		public Vector3 position;

		public float durability;

		public int ammoInMag;
	}

	private string SavePath => Path.Combine(Application.persistentDataPath, "savegame.json");

	private void Update()
	{
		if (base.isServer)
		{
			if (Input.GetKeyDown(KeyCode.F5))
			{
				SaveGame();
			}
			if (Input.GetKeyDown(KeyCode.F9))
			{
				LoadGame();
			}
		}
	}

	[Server]
	private void SaveGame()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void SaveManager::SaveGame()' called when server was not active");
			return;
		}
		DayNightCycle dayNightCycle = UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
		if (dayNightCycle == null)
		{
			return;
		}
		SaveData saveData = new SaveData();
		saveData.dayCount = dayNightCycle.dayCount;
		saveData.timeOfDay = dayNightCycle.timeOfDay;
		BuildSlot[] array = UnityEngine.Object.FindObjectsByType<BuildSlot>();
		foreach (BuildSlot buildSlot in array)
		{
			SlotSaveData slotSaveData = new SlotSaveData();
			slotSaveData.slotID = buildSlot.slotID;
			slotSaveData.isBuilt = buildSlot.isBuilt;
			slotSaveData.level = buildSlot.level;
			saveData.slots.Add(slotSaveData);
		}
		LootContainer[] array2 = UnityEngine.Object.FindObjectsByType<LootContainer>();
		foreach (LootContainer lootContainer in array2)
		{
			ContainerSaveData containerSaveData = new ContainerSaveData();
			containerSaveData.containerID = lootContainer.containerID;
			containerSaveData.isLooted = lootContainer.isLooted;
			containerSaveData.isStorage = lootContainer.isStorage;
			if (lootContainer.isStorage)
			{
				for (int j = 0; j < lootContainer.contents.Count; j++)
				{
					InventorySlot inventorySlot = lootContainer.contents[j];
					if (!inventorySlot.IsEmpty)
					{
						containerSaveData.contents.Add(new InventorySlotSaveData
						{
							itemID = inventorySlot.itemID,
							amount = inventorySlot.amount,
							slotIndex = j,
							durability = inventorySlot.durability,
							ammoInMag = inventorySlot.ammoInMag
						});
					}
				}
			}
			saveData.containers.Add(containerSaveData);
		}
		Furnace[] array3 = UnityEngine.Object.FindObjectsByType<Furnace>();
		foreach (Furnace furnace in array3)
		{
			BuildSlot componentInParent = furnace.GetComponentInParent<BuildSlot>();
			if (!(componentInParent == null))
			{
				saveData.furnaces.Add(new FurnaceSaveData
				{
					slotID = componentInParent.slotID,
					fuel = furnace.fuel,
					cookingRecipeIndex = furnace.cookingRecipeIndex,
					cookProgress = furnace.cookProgress,
					outputItemID = furnace.outputItemID,
					outputAmount = furnace.outputAmount
				});
			}
		}
		if (ZombieManager.Instance != null)
		{
			saveData.isRaidNight = ZombieManager.Instance.isRaidNight;
		}
		PlayerInventory[] array4 = UnityEngine.Object.FindObjectsByType<PlayerInventory>();
		foreach (PlayerInventory playerInventory in array4)
		{
			PlayerName component = playerInventory.GetComponent<PlayerName>();
			if (component == null)
			{
				continue;
			}
			PlayerSaveData playerSaveData = new PlayerSaveData();
			playerSaveData.playerName = component.playerName;
			playerSaveData.position = playerInventory.transform.position;
			playerSaveData.rotationY = playerInventory.transform.eulerAngles.y;
			PlayerHealth component2 = playerInventory.GetComponent<PlayerHealth>();
			if (component2 != null)
			{
				playerSaveData.health = component2.currentHealth;
			}
			PlayerSurvival component3 = playerInventory.GetComponent<PlayerSurvival>();
			if (component3 != null)
			{
				playerSaveData.hunger = component3.hunger;
				playerSaveData.thirst = component3.thirst;
			}
			PlayerRadiation component4 = playerInventory.GetComponent<PlayerRadiation>();
			if (component4 != null)
			{
				playerSaveData.radiation = component4.radiation;
			}
			for (int k = 0; k < playerInventory.slots.Count; k++)
			{
				InventorySlot inventorySlot2 = playerInventory.slots[k];
				if (!inventorySlot2.IsEmpty)
				{
					playerSaveData.inventory.Add(new InventorySlotSaveData
					{
						itemID = inventorySlot2.itemID,
						amount = inventorySlot2.amount,
						durability = inventorySlot2.durability,
						ammoInMag = inventorySlot2.ammoInMag,
						slotIndex = k
					});
				}
			}
			for (int l = 0; l < playerInventory.hotbar.Count; l++)
			{
				InventorySlot inventorySlot3 = playerInventory.hotbar[l];
				if (!inventorySlot3.IsEmpty)
				{
					playerSaveData.hotbar.Add(new InventorySlotSaveData
					{
						itemID = inventorySlot3.itemID,
						amount = inventorySlot3.amount,
						durability = inventorySlot3.durability,
						ammoInMag = inventorySlot3.ammoInMag,
						slotIndex = l
					});
				}
			}
			for (int m = 0; m < playerInventory.gear.Count; m++)
			{
				InventorySlot inventorySlot4 = playerInventory.gear[m];
				if (!inventorySlot4.IsEmpty)
				{
					playerSaveData.gear.Add(new InventorySlotSaveData
					{
						itemID = inventorySlot4.itemID,
						amount = inventorySlot4.amount,
						durability = inventorySlot4.durability,
						ammoInMag = inventorySlot4.ammoInMag,
						slotIndex = m
					});
				}
			}
			saveData.players.Add(playerSaveData);
		}
		if (RainManager.Instance != null)
		{
			RainManager instance = RainManager.Instance;
			saveData.weather = new WeatherSaveData
			{
				isRaining = instance.isRaining,
				isAcid = instance.isAcid,
				stage = instance.stage,
				intensity = instance.intensity,
				cloudiness = instance.cloudiness,
				wetness = instance.wetness,
				darkness = instance.darkness,
				timer = instance.TimerValue
			};
		}
		BarricadeHealth[] array5 = UnityEngine.Object.FindObjectsByType<BarricadeHealth>();
		foreach (BarricadeHealth barricadeHealth in array5)
		{
			if (!string.IsNullOrEmpty(barricadeHealth.sourceItemID))
			{
				BarricadeDoor component5 = barricadeHealth.GetComponent<BarricadeDoor>();
				saveData.barricades.Add(new BarricadeSaveData
				{
					itemID = barricadeHealth.sourceItemID,
					position = barricadeHealth.transform.position,
					rotation = barricadeHealth.transform.eulerAngles,
					health = barricadeHealth.currentHealth,
					doorOpen = (component5 != null && component5.isOpen)
				});
			}
		}
		Vehicle[] array6 = UnityEngine.Object.FindObjectsByType<Vehicle>();
		foreach (Vehicle vehicle in array6)
		{
			bool num = !string.IsNullOrEmpty(vehicle.sourceItemID);
			bool flag = !string.IsNullOrEmpty(vehicle.vehicleID);
			if (num || flag)
			{
				saveData.vehicles.Add(new VehicleSaveData
				{
					itemID = vehicle.sourceItemID,
					vehicleID = vehicle.vehicleID,
					position = vehicle.transform.position,
					rotation = vehicle.transform.eulerAngles,
					fuel = vehicle.currentFuel
				});
			}
		}
		ConsumablePickup[] array7 = UnityEngine.Object.FindObjectsByType<ConsumablePickup>();
		foreach (ConsumablePickup consumablePickup in array7)
		{
			if (!string.IsNullOrEmpty(consumablePickup.pickupID) || consumablePickup.isDropped)
			{
				saveData.pickups.Add(new PickupSaveData
				{
					pickupID = consumablePickup.pickupID,
					itemID = consumablePickup.itemID,
					amount = consumablePickup.amount,
					isTaken = consumablePickup.isTaken,
					isDropped = consumablePickup.isDropped,
					position = consumablePickup.transform.position,
					durability = consumablePickup.durability,
					ammoInMag = consumablePickup.ammoInMag
				});
			}
		}
		if (AnomalyManager.Instance != null)
		{
			saveData.anomalyDaysLeft = (int[])AnomalyManager.Instance.GetDaysLeft().Clone();
		}
		string contents = JsonUtility.ToJson(saveData, prettyPrint: true);
		File.WriteAllText(SavePath, contents);
	}

	[Server]
	private void LoadGame()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void SaveManager::LoadGame()' called when server was not active");
		}
		else
		{
			if (!File.Exists(SavePath))
			{
				return;
			}
			SaveData saveData = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
			DayNightCycle dayNightCycle = UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
			if (dayNightCycle != null)
			{
				dayNightCycle.NetworkdayCount = saveData.dayCount;
				dayNightCycle.NetworktimeOfDay = saveData.timeOfDay;
			}
			BuildSlot[] array = UnityEngine.Object.FindObjectsByType<BuildSlot>();
			foreach (SlotSaveData slot in saveData.slots)
			{
				BuildSlot[] array2 = array;
				foreach (BuildSlot buildSlot in array2)
				{
					if (buildSlot.slotID == slot.slotID)
					{
						buildSlot.LoadState(slot.isBuilt, slot.level);
						break;
					}
				}
			}
			PlayerInventory[] array3 = UnityEngine.Object.FindObjectsByType<PlayerInventory>();
			foreach (PlayerSaveData player in saveData.players)
			{
				PlayerInventory[] array4 = array3;
				foreach (PlayerInventory playerInventory in array4)
				{
					PlayerName component = playerInventory.GetComponent<PlayerName>();
					if (component != null && component.playerName == player.playerName)
					{
						playerInventory.LoadInventory(player.inventory);
						playerInventory.LoadHotbar(player.hotbar);
						playerInventory.LoadGear(player.gear);
						playerInventory.GetComponent<PlayerTeleport>()?.ServerTeleport(player.position, player.rotationY);
						PlayerHealth component2 = playerInventory.GetComponent<PlayerHealth>();
						if (component2 != null)
						{
							component2.NetworkcurrentHealth = player.health;
						}
						PlayerSurvival component3 = playerInventory.GetComponent<PlayerSurvival>();
						if (component3 != null)
						{
							component3.Networkhunger = player.hunger;
							component3.Networkthirst = player.thirst;
						}
						PlayerRadiation component4 = playerInventory.GetComponent<PlayerRadiation>();
						if (component4 != null)
						{
							component4.Networkradiation = player.radiation;
						}
						break;
					}
				}
			}
			LootContainer[] array5 = UnityEngine.Object.FindObjectsByType<LootContainer>();
			foreach (ContainerSaveData container in saveData.containers)
			{
				LootContainer[] array6 = array5;
				foreach (LootContainer lootContainer in array6)
				{
					if (!(lootContainer.containerID != container.containerID))
					{
						if (lootContainer.isStorage)
						{
							lootContainer.LoadStorage(container.contents);
						}
						else
						{
							lootContainer.LoadState(container.isLooted);
						}
						break;
					}
				}
			}
			Furnace[] array7 = UnityEngine.Object.FindObjectsByType<Furnace>();
			foreach (FurnaceSaveData furnace2 in saveData.furnaces)
			{
				Furnace[] array8 = array7;
				foreach (Furnace furnace in array8)
				{
					BuildSlot componentInParent = furnace.GetComponentInParent<BuildSlot>();
					if (!(componentInParent == null) && !(componentInParent.slotID != furnace2.slotID))
					{
						furnace.LoadState(furnace2.fuel, furnace2.cookingRecipeIndex, furnace2.cookProgress, furnace2.outputItemID, furnace2.outputAmount);
						break;
					}
				}
			}
			if (RainManager.Instance != null && saveData.weather != null)
			{
				WeatherSaveData weather = saveData.weather;
				RainManager.Instance.LoadState(weather.isRaining, weather.isAcid, weather.stage, weather.intensity, weather.cloudiness, weather.wetness, weather.darkness, weather.timer);
			}
			if (AnomalyManager.Instance != null)
			{
				AnomalyManager.Instance.LoadState(saveData.anomalyDaysLeft, saveData.dayCount);
			}
			if (ZombieManager.Instance != null)
			{
				ZombieManager.Instance.NetworkisRaidNight = saveData.isRaidNight;
			}
			BarricadeHealth[] array9 = UnityEngine.Object.FindObjectsByType<BarricadeHealth>();
			foreach (BarricadeHealth barricadeHealth in array9)
			{
				if (!string.IsNullOrEmpty(barricadeHealth.sourceItemID))
				{
					NetworkServer.Destroy(barricadeHealth.gameObject);
				}
			}
			if (ItemDatabase.Instance != null)
			{
				foreach (BarricadeSaveData barricade in saveData.barricades)
				{
					ItemData item = ItemDatabase.Instance.GetItem(barricade.itemID);
					if (!(item == null) && !(item.barricadePrefab == null))
					{
						GameObject obj = UnityEngine.Object.Instantiate(item.barricadePrefab, barricade.position, Quaternion.Euler(barricade.rotation));
						BarricadeHealth component5 = obj.GetComponent<BarricadeHealth>();
						if (component5 != null)
						{
							component5.sourceItemID = barricade.itemID;
							component5.width = ((item.barricadeWidth > 0f) ? item.barricadeWidth : 2f);
							component5.NetworkcurrentHealth = barricade.health;
						}
						BarricadeDoor component6 = obj.GetComponent<BarricadeDoor>();
						if (component6 != null)
						{
							component6.NetworkisOpen = barricade.doorOpen;
						}
						if (component5 != null)
						{
							component5.loadedFromSave = true;
						}
						NetworkServer.Spawn(obj);
					}
				}
			}
			Vehicle[] array10 = UnityEngine.Object.FindObjectsByType<Vehicle>();
			Vehicle[] array11 = array10;
			foreach (Vehicle vehicle in array11)
			{
				if (!string.IsNullOrEmpty(vehicle.sourceItemID))
				{
					NetworkServer.Destroy(vehicle.gameObject);
				}
			}
			foreach (VehicleSaveData vehicle3 in saveData.vehicles)
			{
				if (!string.IsNullOrEmpty(vehicle3.vehicleID))
				{
					array11 = array10;
					foreach (Vehicle vehicle2 in array11)
					{
						if (!(vehicle2 == null) && !(vehicle2.vehicleID != vehicle3.vehicleID))
						{
							vehicle2.loadedFromSave = true;
							vehicle2.TeleportTo(vehicle3.position, Quaternion.Euler(vehicle3.rotation), vehicle3.fuel);
							break;
						}
					}
				}
				else
				{
					if (ItemDatabase.Instance == null)
					{
						continue;
					}
					ItemData item2 = ItemDatabase.Instance.GetItem(vehicle3.itemID);
					if (!(item2 == null) && !(item2.vehiclePrefab == null))
					{
						GameObject obj2 = UnityEngine.Object.Instantiate(item2.vehiclePrefab, vehicle3.position, Quaternion.Euler(vehicle3.rotation));
						Vehicle component7 = obj2.GetComponent<Vehicle>();
						if (component7 != null)
						{
							component7.sourceItemID = vehicle3.itemID;
							component7.loadedFromSave = true;
						}
						NetworkServer.Spawn(obj2);
						if (component7 != null)
						{
							component7.TeleportTo(vehicle3.position, Quaternion.Euler(vehicle3.rotation), vehicle3.fuel);
						}
					}
				}
			}
			ConsumablePickup[] array12 = UnityEngine.Object.FindObjectsByType<ConsumablePickup>();
			ConsumablePickup[] array13 = array12;
			foreach (ConsumablePickup consumablePickup in array13)
			{
				if (consumablePickup != null && consumablePickup.isDropped)
				{
					NetworkServer.Destroy(consumablePickup.gameObject);
				}
			}
			foreach (PickupSaveData pickup in saveData.pickups)
			{
				if (!string.IsNullOrEmpty(pickup.pickupID))
				{
					array13 = array12;
					foreach (ConsumablePickup consumablePickup2 in array13)
					{
						if (!(consumablePickup2 == null) && !(consumablePickup2.pickupID != pickup.pickupID))
						{
							consumablePickup2.loadedFromSave = true;
							consumablePickup2.NetworkisTaken = pickup.isTaken;
							break;
						}
					}
				}
				else
				{
					if (ItemDatabase.Instance == null)
					{
						continue;
					}
					ItemData item3 = ItemDatabase.Instance.GetItem(pickup.itemID);
					if (!(item3 == null) && !(item3.worldPrefab == null))
					{
						GameObject obj3 = UnityEngine.Object.Instantiate(item3.worldPrefab, pickup.position, Quaternion.identity);
						ConsumablePickup component8 = obj3.GetComponent<ConsumablePickup>();
						if (component8 != null)
						{
							component8.itemID = pickup.itemID;
							component8.amount = pickup.amount;
							component8.NetworkisDropped = true;
							component8.canRespawn = false;
							component8.NetworkisTaken = false;
							component8.loadedFromSave = true;
							component8.durability = pickup.durability;
							component8.ammoInMag = pickup.ammoInMag;
						}
						NetworkServer.Spawn(obj3);
					}
				}
			}
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
