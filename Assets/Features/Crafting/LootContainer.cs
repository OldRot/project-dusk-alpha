using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DuskCore.Math;
using Mirror;
using UnityEngine;

public class LootContainer : NetworkBehaviour
{
	public enum RegionType
	{
		Koy = 0,
		Sehir = 1,
		Sanayi = 2,
		Hastane = 3
	}

	[Header("Bölge")]
	public RegionType region;

	[Header("Loot Tablosu")]
	[Tooltip("Bu kap tipine özel tablo. Boş bırakılırsa bölge tablosu kullanılır.")]
	public LootTable lootTable;

	[Header("Kapasite")]
	public int capacity = 12;

	[Header("Respawn")]
	public bool canRespawn = true;

	[Range(0f, 1f)]
	public float respawnChance = 0.5f;

	public int respawnDelayDays = 1;

	[Range(0f, 1f)]
	public float dailyRerollChance = 0.3f;

	[Header("Depo Modu")]
	[Tooltip("Açıksa loot üretmez, respawn olmaz — oyuncu deposu")]
	public bool isStorage;

	[Header("İlk Gün")]
	[Tooltip("Açıksa ilk gün tüm içerik garanti gelir")]
	public bool guaranteedFirstDay;

	[Header("Kayıt Kimliği")]
	public string containerID = "locker_1";

	[Header("Görsel (opsiyonel)")]
	public Renderer visualRenderer;

	public Material fullMaterial;

	public Material lootedMaterial;

	[SyncVar(hook = "OnLootedChanged")]
	public bool isLooted;

	[Tooltip("Depo modunda seviye başına slot sayısı")]
	public int[] capacityPerLevel = new int[5] { 5, 9, 13, 16, 30 };

	public static float globalChanceMultiplier = 1f;

	private BuildSlot cachedSlot;

	public readonly SyncList<InventorySlot> contents = new SyncList<InventorySlot>();

	public static float globalRespawnMultiplier = 1f;

	public static float globalAmountMultiplier = 1f;

	private int lootedOnDay = -1;

	// Deterministic loot stream state (Faz 1): generation advances on every
	// GenerateLoot call; stream seed = (containerID, day, generation).
	private int lootGeneration;

	public Action<bool, bool> _Mirror_SyncVarHookDelegate_isLooted;

	public BuildSlot Slot
	{
		get
		{
			if (cachedSlot == null)
			{
				cachedSlot = GetComponentInParent<BuildSlot>();
			}
			return cachedSlot;
		}
	}

	public int Capacity
	{
		get
		{
			if (!isStorage || capacityPerLevel == null || capacityPerLevel.Length == 0)
			{
				return capacity;
			}
			int num = Mathf.Clamp(((!(Slot != null)) ? 1 : Slot.level) - 1, 0, capacityPerLevel.Length - 1);
			return capacityPerLevel[num];
		}
	}

	public bool NetworkisLooted
	{
		get
		{
			return isLooted;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isLooted, 1uL, _Mirror_SyncVarHookDelegate_isLooted);
		}
	}

	private void Awake()
	{
		syncInterval = 0.1f;
	}

	public override void OnStartServer()
	{
		if (isStorage)
		{
			contents.Clear();
			EnsureSize();
			NetworkisLooted = false;
		}
		else
		{
			GenerateLoot();
			DayNightCycle.OnNewDay += HandleNewDay;
		}
	}

	public override void OnStopServer()
	{
		if (!isStorage)
		{
			DayNightCycle.OnNewDay -= HandleNewDay;
		}
	}

	public override void OnStartClient()
	{
		ApplyVisual(isLooted);
	}

	[Server]
	private void GenerateLoot()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::GenerateLoot()' called when server was not active");
		}
		else
		{
			if (isStorage)
			{
				return;
			}
			contents.Clear();
			EnsureSize();
			LootTable table = lootTable;
			if (table == null && LootTableRegistry.Instance != null)
			{
				table = LootTableRegistry.Instance.GetTable(region);
			}
			if (table == null)
			{
				return;
			}
			float num = ((LootTableRegistry.Instance != null) ? LootTableRegistry.Instance.GetRegionMultiplier(region) : 1f);
			int num2 = ((!(DayNightCycle.Instance != null)) ? 1 : DayNightCycle.Instance.dayCount);
			bool flag = guaranteedFirstDay && num2 <= 1;
			var rng = new DuskRandom(DuskStreamSeed.Combine(containerID, num2, lootGeneration));
			lootGeneration++;
			foreach (LootTable.Entry entry in table.entries)
			{
				if (string.IsNullOrEmpty(entry.itemID) || (!flag && rng.NextFloat() > entry.chance * globalChanceMultiplier))
				{
					continue;
				}
				int num3 = (flag ? entry.maxAmount : rng.Range(entry.minAmount, entry.maxAmount + 1));
				num3 = Mathf.RoundToInt((float)num3 * globalAmountMultiplier * num);
				if (num3 > 0)
				{
					int num4 = FirstEmpty();
					if (num4 < 0)
					{
						break;
					}
					contents[num4] = new InventorySlot
					{
						itemID = entry.itemID,
						amount = num3
					};
				}
			}
			UpdateLootedState();
		}
	}

	[Server]
	public void TakeItem(int index, PlayerInventory inv, int amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::TakeItem(System.Int32,PlayerInventory,System.Int32)' called when server was not active");
		}
		else
		{
			if (inv == null || index < 0 || index >= contents.Count)
			{
				return;
			}
			InventorySlot inventorySlot = contents[index];
			if (!inventorySlot.IsEmpty)
			{
				int num = Mathf.Clamp(amount, 1, inventorySlot.amount);
				int num2 = inv.AddItemPartial(inventorySlot.itemID, num);
				int num3 = num - num2;
				if (num3 > 0)
				{
					inventorySlot.amount -= num3;
					contents[index] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
					UpdateLootedState();
				}
			}
		}
	}

	[Server]
	public void PutItem(PlayerInventory inv, int inventoryIndex, int amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::PutItem(PlayerInventory,System.Int32,System.Int32)' called when server was not active");
		}
		else
		{
			PutItemAt(inv, inventoryIndex, -1, amount);
		}
	}

	[Server]
	public void PutItemAt(PlayerInventory inv, int inventoryIndex, int targetIndex, int amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::PutItemAt(PlayerInventory,System.Int32,System.Int32,System.Int32)' called when server was not active");
		}
		else
		{
			if (inv == null || inventoryIndex < 0 || inventoryIndex >= inv.slots.Count)
			{
				return;
			}
			InventorySlot inventorySlot = inv.slots[inventoryIndex];
			if (inventorySlot.IsEmpty)
			{
				return;
			}
			ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(inventorySlot.itemID) : null);
			if (itemData == null)
			{
				return;
			}
			EnsureSize();
			int num = Mathf.Clamp(amount, 1, inventorySlot.amount);
			int i = 0;
			if (targetIndex >= 0 && targetIndex < contents.Count)
			{
				InventorySlot value = contents[targetIndex];
				if (value.IsEmpty)
				{
					int num2 = Mathf.Min(itemData.maxStack, num);
					contents[targetIndex] = new InventorySlot
					{
						itemID = inventorySlot.itemID,
						amount = num2
					};
					i += num2;
				}
				else if (value.itemID == inventorySlot.itemID && value.amount < itemData.maxStack)
				{
					int num3 = Mathf.Min(itemData.maxStack - value.amount, num);
					value.amount += num3;
					contents[targetIndex] = value;
					i += num3;
				}
			}
			for (int j = 0; j < contents.Count; j++)
			{
				if (i >= num)
				{
					break;
				}
				InventorySlot value2 = contents[j];
				if (!value2.IsEmpty && !(value2.itemID != inventorySlot.itemID) && value2.amount < itemData.maxStack)
				{
					int num4 = Mathf.Min(itemData.maxStack - value2.amount, num - i);
					value2.amount += num4;
					i += num4;
					contents[j] = value2;
				}
			}
			int num6;
			for (; i < num; i += num6)
			{
				int num5 = FirstEmpty();
				if (num5 < 0)
				{
					break;
				}
				num6 = Mathf.Min(itemData.maxStack, num - i);
				contents[num5] = new InventorySlot
				{
					itemID = inventorySlot.itemID,
					amount = num6
				};
			}
			if (i > 0)
			{
				inv.RemoveItem(inventorySlot.itemID, i);
				UpdateLootedState();
			}
		}
	}

	[Server]
	public void SwapSlots(int a, int b)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::SwapSlots(System.Int32,System.Int32)' called when server was not active");
		}
		else
		{
			if (a < 0 || a >= contents.Count || b < 0 || b >= contents.Count || a == b)
			{
				return;
			}
			InventorySlot inventorySlot = contents[a];
			InventorySlot value = contents[b];
			if (!inventorySlot.IsEmpty && !value.IsEmpty && inventorySlot.itemID == value.itemID)
			{
				ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(inventorySlot.itemID) : null);
				if (itemData != null && value.amount < itemData.maxStack)
				{
					int num = Mathf.Min(itemData.maxStack - value.amount, inventorySlot.amount);
					value.amount += num;
					inventorySlot.amount -= num;
					contents[b] = value;
					contents[a] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
					return;
				}
			}
			contents[a] = value;
			contents[b] = inventorySlot;
		}
	}

	[Server]
	private void UpdateLootedState()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::UpdateLootedState()' called when server was not active");
		}
		else
		{
			if (isStorage)
			{
				return;
			}
			bool flag = true;
			foreach (InventorySlot content in contents)
			{
				if (!content.IsEmpty)
				{
					flag = false;
					break;
				}
			}
			if (flag && !isLooted)
			{
				NetworkisLooted = true;
				lootedOnDay = ((DayNightCycle.Instance != null) ? DayNightCycle.Instance.dayCount : 0);
			}
			else if (!flag && isLooted)
			{
				NetworkisLooted = false;
			}
		}
	}

	[Server]
	private void HandleNewDay(int newDay)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::HandleNewDay(System.Int32)' called when server was not active");
		}
		else
		{
			if (globalRespawnMultiplier <= 0f || !canRespawn)
			{
				return;
			}
			if (isLooted)
			{
				var respawnRng = new DuskRandom(DuskStreamSeed.Combine(containerID, newDay, lootGeneration ^ 0x52E5));
				if (newDay >= lootedOnDay + respawnDelayDays && !(respawnRng.NextFloat() > Mathf.Clamp01(respawnChance * globalRespawnMultiplier)))
				{
					GenerateLoot();
				}
			}
			else if (!(new DuskRandom(DuskStreamSeed.Combine(containerID, newDay, lootGeneration ^ 0x1234)).NextFloat() > dailyRerollChance))
			{
				GenerateLoot();
				if (isLooted)
				{
					lootedOnDay = newDay;
				}
			}
		}
	}

	[Server]
	public void LoadState(bool looted)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::LoadState(System.Boolean)' called when server was not active");
		}
		else if (!isStorage)
		{
			if (looted)
			{
				contents.Clear();
				EnsureSize();
				NetworkisLooted = true;
				lootedOnDay = ((DayNightCycle.Instance != null) ? DayNightCycle.Instance.dayCount : 0);
			}
			else
			{
				GenerateLoot();
			}
		}
	}

	private void OnLootedChanged(bool oldValue, bool newValue)
	{
		ApplyVisual(newValue);
	}

	private void ApplyVisual(bool looted)
	{
		if (!(visualRenderer == null))
		{
			Material material = (looted ? lootedMaterial : fullMaterial);
			if (material != null)
			{
				visualRenderer.sharedMaterial = material;
			}
		}
	}

	[Server]
	public void EnsureSize()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::EnsureSize()' called when server was not active");
			return;
		}
		int num = Capacity;
		while (contents.Count < num)
		{
			contents.Add(InventorySlot.Empty);
		}
		for (int num2 = contents.Count - 1; num2 >= num; num2--)
		{
			if (contents[num2].IsEmpty)
			{
				contents.RemoveAt(num2);
			}
		}
	}

	[Server]
	private int FirstEmpty()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Int32 LootContainer::FirstEmpty()' called when server was not active");
			return default;
		}
		for (int i = 0; i < contents.Count; i++)
		{
			if (contents[i].IsEmpty)
			{
				return i;
			}
		}
		return -1;
	}

	[Server]
	public int PlaceFromSlot(string itemID, int amount, int targetIndex)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Int32 LootContainer::PlaceFromSlot(System.String,System.Int32,System.Int32)' called when server was not active");
			return default;
		}
		if (string.IsNullOrEmpty(itemID) || amount <= 0)
		{
			return 0;
		}
		ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(itemID) : null);
		if (itemData == null)
		{
			return 0;
		}
		EnsureSize();
		int i = 0;
		if (targetIndex >= 0 && targetIndex < contents.Count)
		{
			InventorySlot value = contents[targetIndex];
			if (value.IsEmpty)
			{
				int num = Mathf.Min(itemData.maxStack, amount);
				contents[targetIndex] = new InventorySlot
				{
					itemID = itemID,
					amount = num
				};
				i += num;
			}
			else if (value.itemID == itemID && value.amount < itemData.maxStack)
			{
				int num2 = Mathf.Min(itemData.maxStack - value.amount, amount);
				value.amount += num2;
				contents[targetIndex] = value;
				i += num2;
			}
		}
		for (int j = 0; j < contents.Count; j++)
		{
			if (i >= amount)
			{
				break;
			}
			InventorySlot value2 = contents[j];
			if (!value2.IsEmpty && !(value2.itemID != itemID) && value2.amount < itemData.maxStack)
			{
				int num3 = Mathf.Min(itemData.maxStack - value2.amount, amount - i);
				value2.amount += num3;
				i += num3;
				contents[j] = value2;
			}
		}
		int num5;
		for (; i < amount; i += num5)
		{
			int num4 = FirstEmpty();
			if (num4 < 0)
			{
				break;
			}
			num5 = Mathf.Min(itemData.maxStack, amount - i);
			contents[num4] = new InventorySlot
			{
				itemID = itemID,
				amount = num5
			};
		}
		if (i > 0)
		{
			UpdateLootedState();
		}
		return i;
	}

	[Server]
	public void LoadStorage(List<SaveManager.InventorySlotSaveData> saved)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::LoadStorage(System.Collections.Generic.List`1<SaveManager/InventorySlotSaveData>)' called when server was not active");
			return;
		}
		contents.Clear();
		EnsureSize();
		if (saved == null)
		{
			return;
		}
		foreach (SaveManager.InventorySlotSaveData item in saved)
		{
			if (!string.IsNullOrEmpty(item.itemID) && item.amount > 0)
			{
				if (item.slotIndex >= 0 && item.slotIndex < contents.Count && contents[item.slotIndex].IsEmpty)
				{
					contents[item.slotIndex] = new InventorySlot
					{
						itemID = item.itemID,
						amount = item.amount,
						durability = item.durability,
						ammoInMag = item.ammoInMag
					};
				}
				else
				{
					PlaceFromSlot(item.itemID, item.amount, -1);
				}
			}
		}
	}

	[Server]
	public void ForceRegenerate()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void LootContainer::ForceRegenerate()' called when server was not active");
		}
		else if (!isStorage)
		{
			GenerateLoot();
		}
	}

	public LootContainer()
	{
		InitSyncObject(contents);
		_Mirror_SyncVarHookDelegate_isLooted = OnLootedChanged;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteBool(isLooted);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isLooted);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isLooted, _Mirror_SyncVarHookDelegate_isLooted, reader.ReadBool());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isLooted, _Mirror_SyncVarHookDelegate_isLooted, reader.ReadBool());
		}
	}
}
