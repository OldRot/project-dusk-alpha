using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DuskCore.Math;
using Mirror;
using Mirror.RemoteCalls;
using TMPro;
using UnityEngine;

public class PlayerInventory : NetworkBehaviour
{
	public int slotCount = 20;

	public readonly SyncList<InventorySlot> slots = new SyncList<InventorySlot>();

	public const int HotbarSize = 5;

	public readonly SyncList<InventorySlot> hotbar = new SyncList<InventorySlot>();

	[SyncVar(hook = "OnEquippedChanged")]
	public int equippedIndex = -1;

	[Header("Ağırlık")]
	public float maxWeight = 60f;

	[Tooltip("Bu katsayıyı aşınca hiçbir şey alınamaz")]
	public float hardCapMultiplier = 1.5f;

	[SyncVar]
	public float currentWeight;

	public const int GearSize = 3;

	public readonly SyncList<InventorySlot> gear = new SyncList<InventorySlot>();

	private float weightTimer;

	// Deterministic drop scatter/rotation stream (Faz 1, P1-004).
	private DuskRandom dropRandom;

	private bool dropRandomReady;

	private Vector2 NextDropInsideCircle(float radius)
	{
		if (!dropRandomReady)
		{
			dropRandom = new DuskRandom(DuskStreamSeed.Combine("PlayerInventory:Drop", 1, 31337));
			dropRandomReady = true;
		}
		Vector2Like point = dropRandom.NextInsideUnitCircle();
		return new Vector2(point.X, point.Y) * radius;
	}

	private float NextDropRange(float minInclusive, float maxExclusive)
	{
		if (!dropRandomReady)
		{
			dropRandom = new DuskRandom(DuskStreamSeed.Combine("PlayerInventory:Drop", 1, 31337));
			dropRandomReady = true;
		}
		return dropRandom.Range(minInclusive, maxExclusive);
	}

	[Header("Atma")]
	public float dropDistance = 1.5f;

	public float dropSpacing = 0.45f;

	public Action<int, int> _Mirror_SyncVarHookDelegate_equippedIndex;

	public bool IsFull => false;

	public float OverloadRatio
	{
		get
		{
			if (currentWeight <= maxWeight)
			{
				return 0f;
			}
			float num = maxWeight * hardCapMultiplier;
			return Mathf.Clamp01((currentWeight - maxWeight) / Mathf.Max(0.01f, num - maxWeight));
		}
	}

	public int NetworkequippedIndex
	{
		get
		{
			return equippedIndex;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref equippedIndex, 1uL, _Mirror_SyncVarHookDelegate_equippedIndex);
		}
	}

	public float NetworkcurrentWeight
	{
		get
		{
			return currentWeight;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref currentWeight, 2uL, null);
		}
	}

	private void OnEquippedChanged(int oldValue, int newValue)
	{
	}

	public override void OnStartServer()
	{
		for (int i = 0; i < slotCount; i++)
		{
			slots.Add(InventorySlot.Empty);
		}
		for (int j = 0; j < 5; j++)
		{
			hotbar.Add(InventorySlot.Empty);
		}
		for (int k = 0; k < 3; k++)
		{
			gear.Add(InventorySlot.Empty);
		}
	}

	private ItemData GetItemData(string itemID)
	{
		return ItemDatabase.Instance.GetItem(itemID);
	}

	[Server]
	public int AddItemPartial(string itemID, int amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Int32 PlayerInventory::AddItemPartial(System.String,System.Int32)' called when server was not active");
			return default;
		}
		ItemData itemData = GetItemData(itemID);
		if (itemData == null)
		{
			return amount;
		}
		int num = amount;
		for (int i = 0; i < slots.Count; i++)
		{
			if (num <= 0)
			{
				break;
			}
			InventorySlot value = slots[i];
			if (value.itemID == itemID && value.amount < itemData.maxStack)
			{
				int num2 = Mathf.Min(itemData.maxStack - value.amount, num);
				value.amount += num2;
				num -= num2;
				slots[i] = value;
			}
		}
		for (int j = 0; j < slots.Count; j++)
		{
			if (num <= 0)
			{
				break;
			}
			if (slots[j].IsEmpty)
			{
				int num3 = Mathf.Min(itemData.maxStack, num);
				slots[j] = new InventorySlot
				{
					itemID = itemID,
					amount = num3
				};
				num -= num3;
			}
		}
		RecalcWeight();
		if (num > 0 && base.connectionToClient != null)
		{
			TargetInventoryFull(base.connectionToClient);
		}
		return num;
	}

	[Server]
	public int AddItemPartial(string itemID, int amount, float durability, int ammoInMag)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Int32 PlayerInventory::AddItemPartial(System.String,System.Int32,System.Single,System.Int32)' called when server was not active");
			return default;
		}
		ItemData itemData = GetItemData(itemID);
		if (itemData == null)
		{
			return amount;
		}
		if (Durability.Has(itemData))
		{
			for (int i = 0; i < slots.Count; i++)
			{
				if (slots[i].IsEmpty)
				{
					slots[i] = new InventorySlot
					{
						itemID = itemID,
						amount = amount,
						durability = durability,
						ammoInMag = ammoInMag
					};
					RecalcWeight();
					return 0;
				}
			}
			if (base.connectionToClient != null)
			{
				TargetInventoryFull(base.connectionToClient);
			}
			return amount;
		}
		return AddItemPartial(itemID, amount);
	}

	private void Update()
	{
		if (base.isServer)
		{
			weightTimer += Time.deltaTime;
			if (!(weightTimer < 0.25f))
			{
				weightTimer = 0f;
				NetworkcurrentWeight = CalcWeight();
			}
		}
	}

	public float CalcWeight()
	{
		if (ItemDatabase.Instance == null)
		{
			return 0f;
		}
		float num = 0f;
		foreach (InventorySlot slot in slots)
		{
			if (!slot.IsEmpty)
			{
				ItemData item = ItemDatabase.Instance.GetItem(slot.itemID);
				if (item != null)
				{
					num += item.weight * (float)slot.amount;
				}
			}
		}
		foreach (InventorySlot item4 in hotbar)
		{
			if (!item4.IsEmpty)
			{
				ItemData item2 = ItemDatabase.Instance.GetItem(item4.itemID);
				if (item2 != null)
				{
					num += item2.weight * (float)item4.amount;
				}
			}
		}
		foreach (InventorySlot item5 in gear)
		{
			if (!item5.IsEmpty)
			{
				ItemData item3 = ItemDatabase.Instance.GetItem(item5.itemID);
				if (item3 != null)
				{
					num += item3.weight * (float)item5.amount;
				}
			}
		}
		return num;
	}

	[Server]
	public bool AddItem(string itemID, int amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean PlayerInventory::AddItem(System.String,System.Int32)' called when server was not active");
			return default;
		}
		return AddItemPartial(itemID, amount) == 0;
	}

	[Server]
	public bool RemoveItem(string itemID, int amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean PlayerInventory::RemoveItem(System.String,System.Int32)' called when server was not active");
			return default;
		}
		if (CountItem(itemID) < amount)
		{
			return false;
		}
		int num = amount;
		for (int i = 0; i < slots.Count; i++)
		{
			if (num <= 0)
			{
				break;
			}
			InventorySlot inventorySlot = slots[i];
			if (!(inventorySlot.itemID != itemID))
			{
				int num2 = Mathf.Min(inventorySlot.amount, num);
				inventorySlot.amount -= num2;
				num -= num2;
				slots[i] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
			}
		}
		for (int j = 0; j < hotbar.Count; j++)
		{
			if (num <= 0)
			{
				break;
			}
			InventorySlot inventorySlot2 = hotbar[j];
			if (!(inventorySlot2.itemID != itemID))
			{
				int num3 = Mathf.Min(inventorySlot2.amount, num);
				inventorySlot2.amount -= num3;
				num -= num3;
				hotbar[j] = ((inventorySlot2.amount <= 0) ? InventorySlot.Empty : inventorySlot2);
				if (hotbar[j].IsEmpty && equippedIndex == j)
				{
					NetworkequippedIndex = -1;
				}
			}
		}
		RecalcWeight();
		return true;
	}

	public int CountItem(string itemID)
	{
		int num = 0;
		foreach (InventorySlot slot in slots)
		{
			if (slot.itemID == itemID)
			{
				num += slot.amount;
			}
		}
		foreach (InventorySlot item in hotbar)
		{
			if (item.itemID == itemID)
			{
				num += item.amount;
			}
		}
		return num;
	}

	public bool HasItem(string itemID, int amount)
	{
		return CountItem(itemID) >= amount;
	}

	[Server]
	public void LoadInventory(List<SaveManager.InventorySlotSaveData> savedSlots)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerInventory::LoadInventory(System.Collections.Generic.List`1<SaveManager/InventorySlotSaveData>)' called when server was not active");
			return;
		}
		for (int i = 0; i < slots.Count; i++)
		{
			slots[i] = InventorySlot.Empty;
		}
		if (savedSlots == null)
		{
			return;
		}
		foreach (SaveManager.InventorySlotSaveData savedSlot in savedSlots)
		{
			if (!string.IsNullOrEmpty(savedSlot.itemID) && savedSlot.amount > 0)
			{
				if (savedSlot.slotIndex >= 0 && savedSlot.slotIndex < slots.Count && slots[savedSlot.slotIndex].IsEmpty)
				{
					slots[savedSlot.slotIndex] = new InventorySlot
					{
						itemID = savedSlot.itemID,
						amount = savedSlot.amount,
						durability = savedSlot.durability,
						ammoInMag = savedSlot.ammoInMag
					};
				}
				else
				{
					AddItem(savedSlot.itemID, savedSlot.amount);
				}
			}
		}
		RecalcWeight();
	}

	[Server]
	public void LoadHotbar(List<SaveManager.InventorySlotSaveData> saved)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerInventory::LoadHotbar(System.Collections.Generic.List`1<SaveManager/InventorySlotSaveData>)' called when server was not active");
			return;
		}
		for (int i = 0; i < hotbar.Count; i++)
		{
			hotbar[i] = InventorySlot.Empty;
		}
		NetworkequippedIndex = -1;
		if (saved == null)
		{
			return;
		}
		foreach (SaveManager.InventorySlotSaveData item in saved)
		{
			if (!string.IsNullOrEmpty(item.itemID) && item.amount > 0 && item.slotIndex >= 0 && item.slotIndex < hotbar.Count)
			{
				hotbar[item.slotIndex] = new InventorySlot
				{
					itemID = item.itemID,
					amount = item.amount,
					durability = item.durability,
					ammoInMag = item.ammoInMag
				};
			}
		}
		RecalcWeight();
	}

	[Command]
	public void CmdSwapSlots(int a, int b)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(a);
		writer.WriteVarInt(b);
		SendCommandInternal("System.Void PlayerInventory::CmdSwapSlots(System.Int32,System.Int32)", 1243984212, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdDropItem(int slotIndex, int amount)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(slotIndex);
		writer.WriteVarInt(amount);
		SendCommandInternal("System.Void PlayerInventory::CmdDropItem(System.Int32,System.Int32)", 1281455388, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Server]
	private Vector3 FindDropPosition()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'UnityEngine.Vector3 PlayerInventory::FindDropPosition()' called when server was not active");
			return default;
		}
		Vector3 vector = base.transform.position + Vector3.up * 1f;
		Vector3 forward = base.transform.forward;
		float num = dropDistance;
		RaycastHit[] array = Physics.RaycastAll(vector, forward, dropDistance, -1, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit = array[i];
			if (!IsOwnCollider(raycastHit.collider) && !IsPickup(raycastHit.collider))
			{
				num = Mathf.Min(num, Mathf.Max(0.5f, raycastHit.distance - 0.35f));
			}
		}
		Vector3 vector2 = vector + forward * num;
		for (int j = 0; j < 6; j++)
		{
			Vector2 vector3 = NextDropInsideCircle(dropSpacing);
			Vector3 pos = vector2 + new Vector3(vector3.x, 0f, vector3.y);
			Vector3 vector4 = DropToGround(pos);
			if (HasLineOfSight(vector, vector4))
			{
				return vector4;
			}
		}
		return DropToGround(vector2);
	}

	[Server]
	private Vector3 DropToGround(Vector3 pos)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'UnityEngine.Vector3 PlayerInventory::DropToGround(UnityEngine.Vector3)' called when server was not active");
			return default;
		}
		RaycastHit[] array = Physics.RaycastAll(pos + Vector3.up * 1.5f, Vector3.down, 8f, -1, QueryTriggerInteraction.Ignore);
		float num = float.MaxValue;
		Vector3 result = pos;
		bool flag = false;
		RaycastHit[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			RaycastHit raycastHit = array2[i];
			if (!IsOwnCollider(raycastHit.collider) && !IsPickup(raycastHit.collider) && raycastHit.distance < num)
			{
				num = raycastHit.distance;
				result = raycastHit.point + Vector3.up * 0.05f;
				flag = true;
			}
		}
		if (!flag)
		{
			return pos;
		}
		return result;
	}

	[Server]
	private bool HasLineOfSight(Vector3 from, Vector3 to)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean PlayerInventory::HasLineOfSight(UnityEngine.Vector3,UnityEngine.Vector3)' called when server was not active");
			return default;
		}
		Vector3 vector = to + Vector3.up * 0.2f - from;
		float magnitude = vector.magnitude;
		if (magnitude < 0.05f)
		{
			return true;
		}
		RaycastHit[] array = Physics.RaycastAll(from, vector / magnitude, magnitude, -1, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit = array[i];
			if (!IsOwnCollider(raycastHit.collider) && !IsPickup(raycastHit.collider))
			{
				return false;
			}
		}
		return true;
	}

	private bool IsPickup(Collider col)
	{
		if (col != null)
		{
			return col.GetComponentInParent<ConsumablePickup>() != null;
		}
		return false;
	}

	private bool IsOwnCollider(Collider col)
	{
		if (col != null)
		{
			return col.transform.root == base.transform.root;
		}
		return false;
	}

	private bool IsHotbarAllowed(ItemData data)
	{
		if (data == null)
		{
			return false;
		}
		if (data.type != ItemType.Weapon && data.type != ItemType.Food && data.type != ItemType.Medical && data.type != ItemType.Barricade)
		{
			return data.type == ItemType.Fuel;
		}
		return true;
	}

	[Command]
	public void CmdMoveToHotbar(int invIndex, int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(invIndex);
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerInventory::CmdMoveToHotbar(System.Int32,System.Int32)", 1148816918, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdMoveFromHotbar(int hotIndex, int invIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(hotIndex);
		writer.WriteVarInt(invIndex);
		SendCommandInternal("System.Void PlayerInventory::CmdMoveFromHotbar(System.Int32,System.Int32)", -1704576675, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdSwapHotbar(int a, int b)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(a);
		writer.WriteVarInt(b);
		SendCommandInternal("System.Void PlayerInventory::CmdSwapHotbar(System.Int32,System.Int32)", -2093375697, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdEquipFromInventory(int invIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(invIndex);
		SendCommandInternal("System.Void PlayerInventory::CmdEquipFromInventory(System.Int32)", -81287261, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdEquip(int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerInventory::CmdEquip(System.Int32)", -1936596963, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdUnequip()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendCommandInternal("System.Void PlayerInventory::CmdUnequip()", -1073602019, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public string GetEquippedItemID()
	{
		if (equippedIndex < 0 || equippedIndex >= hotbar.Count)
		{
			return null;
		}
		InventorySlot inventorySlot = hotbar[equippedIndex];
		if (!inventorySlot.IsEmpty)
		{
			return inventorySlot.itemID;
		}
		return null;
	}

	[Command]
	public void CmdUseHotbar(int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerInventory::CmdUseHotbar(System.Int32)", -1283601326, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdMoveHotbarToContainer(NetworkIdentity containerId, int hotIndex, int targetIndex, bool all)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(containerId);
		writer.WriteVarInt(hotIndex);
		writer.WriteVarInt(targetIndex);
		writer.WriteBool(all);
		SendCommandInternal("System.Void PlayerInventory::CmdMoveHotbarToContainer(Mirror.NetworkIdentity,System.Int32,System.Int32,System.Boolean)", 1671988013, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdMoveContainerToHotbar(NetworkIdentity containerId, int containerIndex, int hotIndex, bool all)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(containerId);
		writer.WriteVarInt(containerIndex);
		writer.WriteVarInt(hotIndex);
		writer.WriteBool(all);
		SendCommandInternal("System.Void PlayerInventory::CmdMoveContainerToHotbar(Mirror.NetworkIdentity,System.Int32,System.Int32,System.Boolean)", -2004964693, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Server]
	public void RecalcWeight()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerInventory::RecalcWeight()' called when server was not active");
		}
		else
		{
			NetworkcurrentWeight = CalcWeight();
		}
	}

	private float DistanceToContainer(LootContainer c)
	{
		if (c == null)
		{
			return float.MaxValue;
		}
		Collider componentInChildren = c.GetComponentInChildren<Collider>();
		if (componentInChildren != null)
		{
			return Vector3.Distance(base.transform.position, componentInChildren.ClosestPoint(base.transform.position));
		}
		return Vector3.Distance(base.transform.position, c.transform.position);
	}

	[TargetRpc]
	private void TargetInventoryFull(NetworkConnectionToClient conn)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendTargetRPCInternal(conn, "System.Void PlayerInventory::TargetInventoryFull(Mirror.NetworkConnectionToClient)", 985499535, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[TargetRpc]
	private void TargetAlert(NetworkConnectionToClient conn, string message)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteString(message);
		SendTargetRPCInternal(conn, "System.Void PlayerInventory::TargetAlert(Mirror.NetworkConnectionToClient,System.String)", 1206824376, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private void HideAlert()
	{
		Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
		if (!(canvas == null))
		{
			Transform transform = canvas.transform.Find("AlertText");
			if (transform != null)
			{
				transform.gameObject.SetActive(value: false);
			}
		}
	}

	public bool CarriesItem(string itemID)
	{
		foreach (InventorySlot item in hotbar)
		{
			if (!item.IsEmpty && item.itemID == itemID)
			{
				return true;
			}
		}
		foreach (InventorySlot slot in slots)
		{
			if (!slot.IsEmpty && slot.itemID == itemID)
			{
				return true;
			}
		}
		return false;
	}

	public static bool IsGearAllowed(ItemData data)
	{
		if (data == null)
		{
			return false;
		}
		if (data.type != ItemType.Tool)
		{
			return data.type == ItemType.Armor;
		}
		return true;
	}

	public bool HasGear(string itemID)
	{
		foreach (InventorySlot item in gear)
		{
			if (!item.IsEmpty && item.itemID == itemID)
			{
				return true;
			}
		}
		return false;
	}

	[Command]
	public void CmdMoveToGear(int invIndex, int gearIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(invIndex);
		writer.WriteVarInt(gearIndex);
		SendCommandInternal("System.Void PlayerInventory::CmdMoveToGear(System.Int32,System.Int32)", -1802296305, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdMoveFromGear(int gearIndex, int invIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(gearIndex);
		writer.WriteVarInt(invIndex);
		SendCommandInternal("System.Void PlayerInventory::CmdMoveFromGear(System.Int32,System.Int32)", -969511256, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	public void CmdSwapGear(int a, int b)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(a);
		writer.WriteVarInt(b);
		SendCommandInternal("System.Void PlayerInventory::CmdSwapGear(System.Int32,System.Int32)", 1393482246, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Server]
	public void LoadGear(List<SaveManager.InventorySlotSaveData> saved)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerInventory::LoadGear(System.Collections.Generic.List`1<SaveManager/InventorySlotSaveData>)' called when server was not active");
			return;
		}
		for (int i = 0; i < gear.Count; i++)
		{
			gear[i] = InventorySlot.Empty;
		}
		if (saved == null)
		{
			return;
		}
		foreach (SaveManager.InventorySlotSaveData item in saved)
		{
			if (!string.IsNullOrEmpty(item.itemID) && item.amount > 0 && item.slotIndex >= 0 && item.slotIndex < gear.Count)
			{
				gear[item.slotIndex] = new InventorySlot
				{
					itemID = item.itemID,
					amount = item.amount,
					durability = item.durability,
					ammoInMag = item.ammoInMag
				};
			}
		}
		RecalcWeight();
	}

	[Command]
	public void CmdEquipToGear(int invIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(invIndex);
		SendCommandInternal("System.Void PlayerInventory::CmdEquipToGear(System.Int32)", 822908491, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Server]
	public bool DamageHotbar(int hotIndex, float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean PlayerInventory::DamageHotbar(System.Int32,System.Single)' called when server was not active");
			return default;
		}
		if (hotIndex < 0 || hotIndex >= hotbar.Count)
		{
			return false;
		}
		InventorySlot inventorySlot = hotbar[hotIndex];
		float num = Durability.Current(inventorySlot);
		if (num < 0f)
		{
			return false;
		}
		num -= amount;
		if (num <= 0f)
		{
			hotbar[hotIndex] = InventorySlot.Empty;
			if (equippedIndex == hotIndex)
			{
				NetworkequippedIndex = -1;
			}
			RecalcWeight();
			return true;
		}
		inventorySlot.durability = num;
		hotbar[hotIndex] = inventorySlot;
		return false;
	}

	[Server]
	public bool DamageGear(int gearIndex, float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean PlayerInventory::DamageGear(System.Int32,System.Single)' called when server was not active");
			return default;
		}
		if (gearIndex < 0 || gearIndex >= gear.Count)
		{
			return false;
		}
		InventorySlot inventorySlot = gear[gearIndex];
		float num = Durability.Current(inventorySlot);
		if (num < 0f)
		{
			return false;
		}
		num -= amount;
		if (num <= 0f)
		{
			gear[gearIndex] = InventorySlot.Empty;
			RecalcWeight();
			return true;
		}
		inventorySlot.durability = num;
		gear[gearIndex] = inventorySlot;
		return false;
	}

	public float TotalDamageReduction()
	{
		float num = 0f;
		foreach (InventorySlot item in gear)
		{
			if (!item.IsEmpty)
			{
				ItemData itemData = GetItemData(item.itemID);
				if (itemData != null && itemData.type == ItemType.Armor)
				{
					num += itemData.damageReduction;
				}
			}
		}
		return Mathf.Clamp(num, 0f, 0.5f);
	}

	private bool HasOtherArmor(int exceptIndex)
	{
		for (int i = 0; i < gear.Count; i++)
		{
			if (i != exceptIndex && !gear[i].IsEmpty)
			{
				ItemData itemData = GetItemData(gear[i].itemID);
				if (itemData != null && itemData.type == ItemType.Armor)
				{
					return true;
				}
			}
		}
		return false;
	}

	public int GetAmmo(int hotIndex)
	{
		if (hotIndex < 0 || hotIndex >= hotbar.Count)
		{
			return 0;
		}
		return hotbar[hotIndex].ammoInMag;
	}

	[Server]
	public void SetAmmo(int hotIndex, int value)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerInventory::SetAmmo(System.Int32,System.Int32)' called when server was not active");
		}
		else if (hotIndex >= 0 && hotIndex < hotbar.Count)
		{
			InventorySlot value2 = hotbar[hotIndex];
			if (!value2.IsEmpty)
			{
				value2.ammoInMag = Mathf.Max(0, value);
				hotbar[hotIndex] = value2;
			}
		}
	}

	public PlayerInventory()
	{
		InitSyncObject(slots);
		InitSyncObject(hotbar);
		InitSyncObject(gear);
		_Mirror_SyncVarHookDelegate_equippedIndex = OnEquippedChanged;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdSwapSlots__Int32__Int32(int a, int b)
	{
		if (a < 0 || a >= slots.Count || b < 0 || b >= slots.Count || a == b)
		{
			return;
		}
		InventorySlot inventorySlot = slots[a];
		InventorySlot value = slots[b];
		if (!inventorySlot.IsEmpty && !value.IsEmpty && inventorySlot.itemID == value.itemID)
		{
			ItemData itemData = GetItemData(inventorySlot.itemID);
			if (itemData != null && value.amount < itemData.maxStack)
			{
				int num = Mathf.Min(itemData.maxStack - value.amount, inventorySlot.amount);
				value.amount += num;
				inventorySlot.amount -= num;
				slots[b] = value;
				slots[a] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
				return;
			}
		}
		slots[a] = value;
		slots[b] = inventorySlot;
	}

	protected static void InvokeUserCode_CmdSwapSlots__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdSwapSlots called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdSwapSlots__Int32__Int32(reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdDropItem__Int32__Int32(int slotIndex, int amount)
	{
		if (slotIndex < 0 || slotIndex >= slots.Count)
		{
			return;
		}
		InventorySlot value = slots[slotIndex];
		if (value.IsEmpty)
		{
			return;
		}
		int num = Mathf.Clamp(amount, 1, value.amount);
		string itemID = value.itemID;
		float durability = value.durability;
		int ammoInMag = value.ammoInMag;
		ItemData itemData = GetItemData(itemID);
		if (itemData == null || itemData.worldPrefab == null)
		{
			return;
		}
		value.amount -= num;
		if (value.amount <= 0)
		{
			value = InventorySlot.Empty;
		}
		slots[slotIndex] = value;
		Vector3 position = FindDropPosition();
		Quaternion quaternion = Quaternion.Euler(0f, NextDropRange(0f, 360f), 0f);
		Quaternion quaternion2 = ((itemData.dropRotation == Vector3.zero) ? itemData.worldPrefab.transform.rotation : Quaternion.Euler(itemData.dropRotation));
		GameObject gameObject = UnityEngine.Object.Instantiate(itemData.worldPrefab, position, quaternion * quaternion2);
		Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>();
		if (componentsInChildren.Length != 0)
		{
			Bounds bounds = componentsInChildren[0].bounds;
			for (int i = 1; i < componentsInChildren.Length; i++)
			{
				bounds.Encapsulate(componentsInChildren[i].bounds);
			}
			gameObject.transform.position += Vector3.up * (position.y - bounds.min.y);
		}
		gameObject.transform.position += Vector3.up * itemData.dropHeightOffset;
		ConsumablePickup component = gameObject.GetComponent<ConsumablePickup>();
		if (component != null)
		{
			component.itemID = itemID;
			component.amount = num;
			component.NetworkisDropped = true;
			component.canRespawn = false;
			component.NetworkisTaken = false;
		}
		NetworkServer.Spawn(gameObject);
		if (component != null)
		{
			component.durability = durability;
			component.ammoInMag = ammoInMag;
		}
		RecalcWeight();
	}

	protected static void InvokeUserCode_CmdDropItem__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdDropItem called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdDropItem__Int32__Int32(reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdMoveToHotbar__Int32__Int32(int invIndex, int hotIndex)
	{
		if (invIndex < 0 || invIndex >= slots.Count || hotIndex < 0 || hotIndex >= hotbar.Count)
		{
			return;
		}
		InventorySlot inventorySlot = slots[invIndex];
		if (inventorySlot.IsEmpty)
		{
			return;
		}
		ItemData itemData = GetItemData(inventorySlot.itemID);
		if (IsHotbarAllowed(itemData))
		{
			InventorySlot value = hotbar[hotIndex];
			if (!value.IsEmpty && value.itemID == inventorySlot.itemID && value.amount < itemData.maxStack)
			{
				int num = Mathf.Min(itemData.maxStack - value.amount, inventorySlot.amount);
				value.amount += num;
				inventorySlot.amount -= num;
				hotbar[hotIndex] = value;
				slots[invIndex] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
				RecalcWeight();
			}
			else
			{
				slots[invIndex] = value;
				hotbar[hotIndex] = inventorySlot;
				RecalcWeight();
			}
		}
	}

	protected static void InvokeUserCode_CmdMoveToHotbar__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdMoveToHotbar called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdMoveToHotbar__Int32__Int32(reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdMoveFromHotbar__Int32__Int32(int hotIndex, int invIndex)
	{
		if (hotIndex < 0 || hotIndex >= hotbar.Count || invIndex < 0 || invIndex >= slots.Count)
		{
			return;
		}
		InventorySlot inventorySlot = hotbar[hotIndex];
		if (!inventorySlot.IsEmpty)
		{
			InventorySlot value = slots[invIndex];
			ItemData itemData = GetItemData(inventorySlot.itemID);
			if (itemData != null && !value.IsEmpty && value.itemID == inventorySlot.itemID && value.amount < itemData.maxStack)
			{
				int num = Mathf.Min(itemData.maxStack - value.amount, inventorySlot.amount);
				value.amount += num;
				inventorySlot.amount -= num;
				slots[invIndex] = value;
				hotbar[hotIndex] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
			}
			else
			{
				hotbar[hotIndex] = value;
				slots[invIndex] = inventorySlot;
			}
			if (equippedIndex == hotIndex && hotbar[hotIndex].IsEmpty)
			{
				NetworkequippedIndex = -1;
			}
			RecalcWeight();
		}
	}

	protected static void InvokeUserCode_CmdMoveFromHotbar__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdMoveFromHotbar called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdMoveFromHotbar__Int32__Int32(reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdSwapHotbar__Int32__Int32(int a, int b)
	{
		if (a >= 0 && a < hotbar.Count && b >= 0 && b < hotbar.Count && a != b)
		{
			InventorySlot value = hotbar[a];
			hotbar[a] = hotbar[b];
			hotbar[b] = value;
		}
	}

	protected static void InvokeUserCode_CmdSwapHotbar__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdSwapHotbar called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdSwapHotbar__Int32__Int32(reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdEquipFromInventory__Int32(int invIndex)
	{
		if (invIndex < 0 || invIndex >= slots.Count)
		{
			return;
		}
		InventorySlot value = slots[invIndex];
		if (value.IsEmpty)
		{
			return;
		}
		ItemData itemData = GetItemData(value.itemID);
		if (!IsHotbarAllowed(itemData))
		{
			return;
		}
		int num = -1;
		for (int i = 0; i < hotbar.Count; i++)
		{
			if (hotbar[i].IsEmpty)
			{
				num = i;
				break;
			}
		}
		if (num < 0)
		{
			num = ((equippedIndex >= 0) ? equippedIndex : 0);
		}
		slots[invIndex] = hotbar[num];
		hotbar[num] = value;
		NetworkequippedIndex = num;
	}

	protected static void InvokeUserCode_CmdEquipFromInventory__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdEquipFromInventory called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdEquipFromInventory__Int32(reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdEquip__Int32(int hotIndex)
	{
		if (hotIndex >= 0 && hotIndex < hotbar.Count)
		{
			NetworkequippedIndex = hotIndex;
		}
	}

	protected static void InvokeUserCode_CmdEquip__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdEquip called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdEquip__Int32(reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdUnequip()
	{
		NetworkequippedIndex = -1;
	}

	protected static void InvokeUserCode_CmdUnequip(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdUnequip called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdUnequip();
		}
	}

	protected void UserCode_CmdUseHotbar__Int32(int hotIndex)
	{
		if (hotIndex < 0 || hotIndex >= hotbar.Count)
		{
			return;
		}
		InventorySlot inventorySlot = hotbar[hotIndex];
		if (inventorySlot.IsEmpty)
		{
			return;
		}
		ItemData itemData = GetItemData(inventorySlot.itemID);
		if (itemData == null)
		{
			return;
		}
		PlayerSurvival component = GetComponent<PlayerSurvival>();
		PlayerHealth component2 = GetComponent<PlayerHealth>();
		if (itemData.type == ItemType.Food)
		{
			if (component == null || (itemData.hungerRestore <= 0f && itemData.thirstRestore <= 0f))
			{
				return;
			}
			bool num = itemData.hungerRestore > 0f && component.hunger < component.maxHunger;
			bool flag = itemData.thirstRestore > 0f && component.thirst < component.maxThirst;
			if (!num && !flag)
			{
				return;
			}
			if (itemData.hungerRestore > 0f)
			{
				component.Eat(itemData.hungerRestore);
			}
			if (itemData.thirstRestore > 0f)
			{
				component.Drink(itemData.thirstRestore);
			}
		}
		else if (itemData.type == ItemType.Medical)
		{
			PlayerRadiation component3 = GetComponent<PlayerRadiation>();
			bool flag2 = component2 != null && component2.currentHealth < component2.maxHealth && itemData.healthRestore > 0f;
			bool flag3 = component3 != null && component3.radiation > 0f && itemData.radiationCure > 0f;
			if (!flag2 && !flag3)
			{
				return;
			}
			if (flag2)
			{
				component2.Heal(itemData.healthRestore);
			}
			if (flag3)
			{
				component3.Cure(itemData.radiationCure);
			}
		}
		inventorySlot.amount--;
		hotbar[hotIndex] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
		if (hotbar[hotIndex].IsEmpty && equippedIndex == hotIndex)
		{
			NetworkequippedIndex = -1;
		}
		RecalcWeight();
	}

	protected static void InvokeUserCode_CmdUseHotbar__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdUseHotbar called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdUseHotbar__Int32(reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdMoveHotbarToContainer__NetworkIdentity__Int32__Int32__Boolean(NetworkIdentity containerId, int hotIndex, int targetIndex, bool all)
	{
		if (containerId == null || hotIndex < 0 || hotIndex >= hotbar.Count)
		{
			return;
		}
		LootContainer component = containerId.GetComponent<LootContainer>();
		if (component == null || DistanceToContainer(component) > 8f)
		{
			return;
		}
		InventorySlot inventorySlot = hotbar[hotIndex];
		if (inventorySlot.IsEmpty)
		{
			return;
		}
		int amount = ((!all) ? 1 : inventorySlot.amount);
		int num = component.PlaceFromSlot(inventorySlot.itemID, amount, targetIndex);
		if (num > 0)
		{
			inventorySlot.amount -= num;
			hotbar[hotIndex] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
			if (hotbar[hotIndex].IsEmpty && equippedIndex == hotIndex)
			{
				NetworkequippedIndex = -1;
			}
			RecalcWeight();
		}
	}

	protected static void InvokeUserCode_CmdMoveHotbarToContainer__NetworkIdentity__Int32__Int32__Boolean(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdMoveHotbarToContainer called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdMoveHotbarToContainer__NetworkIdentity__Int32__Int32__Boolean(reader.ReadNetworkIdentity(), reader.ReadVarInt(), reader.ReadVarInt(), reader.ReadBool());
		}
	}

	protected void UserCode_CmdMoveContainerToHotbar__NetworkIdentity__Int32__Int32__Boolean(NetworkIdentity containerId, int containerIndex, int hotIndex, bool all)
	{
		if (containerId == null || hotIndex < 0 || hotIndex >= hotbar.Count)
		{
			return;
		}
		LootContainer component = containerId.GetComponent<LootContainer>();
		if (component == null || DistanceToContainer(component) > 8f || containerIndex < 0 || containerIndex >= component.contents.Count)
		{
			return;
		}
		InventorySlot inventorySlot = component.contents[containerIndex];
		if (inventorySlot.IsEmpty)
		{
			return;
		}
		ItemData itemData = GetItemData(inventorySlot.itemID);
		if (!IsHotbarAllowed(itemData))
		{
			return;
		}
		InventorySlot value = hotbar[hotIndex];
		if (!value.IsEmpty && value.itemID != inventorySlot.itemID)
		{
			hotbar[hotIndex] = inventorySlot;
			component.contents[containerIndex] = value;
			return;
		}
		int a = ((!all) ? 1 : inventorySlot.amount);
		int b = (value.IsEmpty ? itemData.maxStack : (itemData.maxStack - value.amount));
		int num = Mathf.Min(a, b);
		if (num > 0)
		{
			hotbar[hotIndex] = (value.IsEmpty ? new InventorySlot
			{
				itemID = inventorySlot.itemID,
				amount = num
			} : new InventorySlot
			{
				itemID = value.itemID,
				amount = value.amount + num
			});
			inventorySlot.amount -= num;
			component.contents[containerIndex] = ((inventorySlot.amount <= 0) ? InventorySlot.Empty : inventorySlot);
			if (!(DistanceToContainer(component) > 8f))
			{
				RecalcWeight();
			}
		}
	}

	protected static void InvokeUserCode_CmdMoveContainerToHotbar__NetworkIdentity__Int32__Int32__Boolean(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdMoveContainerToHotbar called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdMoveContainerToHotbar__NetworkIdentity__Int32__Int32__Boolean(reader.ReadNetworkIdentity(), reader.ReadVarInt(), reader.ReadVarInt(), reader.ReadBool());
		}
	}

	protected void UserCode_TargetInventoryFull__NetworkConnectionToClient(NetworkConnectionToClient conn)
	{
		Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("AlertText");
		if (!(transform == null))
		{
			TextMeshProUGUI component = transform.GetComponent<TextMeshProUGUI>();
			if (!(component == null))
			{
				component.text = "<color=#ffcc66>Envanter dolu</color>";
				component.gameObject.SetActive(value: true);
				CancelInvoke("HideAlert");
				Invoke("HideAlert", 2f);
			}
		}
	}

	protected static void InvokeUserCode_TargetInventoryFull__NetworkConnectionToClient(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("TargetRPC TargetInventoryFull called on server.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_TargetInventoryFull__NetworkConnectionToClient(null);
		}
	}

	protected void UserCode_TargetAlert__NetworkConnectionToClient__String(NetworkConnectionToClient conn, string message)
	{
		Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("AlertText");
		if (!(transform == null))
		{
			TextMeshProUGUI component = transform.GetComponent<TextMeshProUGUI>();
			if (!(component == null))
			{
				component.text = "<color=#ffcc66>" + message + "</color>";
				component.gameObject.SetActive(value: true);
				CancelInvoke("HideAlert");
				Invoke("HideAlert", 2f);
			}
		}
	}

	protected static void InvokeUserCode_TargetAlert__NetworkConnectionToClient__String(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("TargetRPC TargetAlert called on server.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_TargetAlert__NetworkConnectionToClient__String(null, reader.ReadString());
		}
	}

	protected void UserCode_CmdMoveToGear__Int32__Int32(int invIndex, int gearIndex)
	{
		if (invIndex < 0 || invIndex >= slots.Count || gearIndex < 0 || gearIndex >= gear.Count)
		{
			return;
		}
		InventorySlot value = slots[invIndex];
		if (value.IsEmpty)
		{
			return;
		}
		ItemData itemData = GetItemData(value.itemID);
		if (IsGearAllowed(itemData))
		{
			if (itemData.type == ItemType.Armor && HasOtherArmor(gearIndex))
			{
				TargetAlert(base.connectionToClient, "Aynı anda tek zırh kuşanılabilir");
				return;
			}
			slots[invIndex] = gear[gearIndex];
			gear[gearIndex] = value;
			RecalcWeight();
		}
	}

	protected static void InvokeUserCode_CmdMoveToGear__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdMoveToGear called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdMoveToGear__Int32__Int32(reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdMoveFromGear__Int32__Int32(int gearIndex, int invIndex)
	{
		if (gearIndex >= 0 && gearIndex < gear.Count && invIndex >= 0 && invIndex < slots.Count)
		{
			InventorySlot value = gear[gearIndex];
			if (!value.IsEmpty)
			{
				gear[gearIndex] = slots[invIndex];
				slots[invIndex] = value;
				RecalcWeight();
			}
		}
	}

	protected static void InvokeUserCode_CmdMoveFromGear__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdMoveFromGear called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdMoveFromGear__Int32__Int32(reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdSwapGear__Int32__Int32(int a, int b)
	{
		if (a >= 0 && a < gear.Count && b >= 0 && b < gear.Count && a != b)
		{
			InventorySlot value = gear[a];
			gear[a] = gear[b];
			gear[b] = value;
		}
	}

	protected static void InvokeUserCode_CmdSwapGear__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdSwapGear called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdSwapGear__Int32__Int32(reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdEquipToGear__Int32(int invIndex)
	{
		if (invIndex < 0 || invIndex >= slots.Count)
		{
			return;
		}
		InventorySlot value = slots[invIndex];
		if (value.IsEmpty)
		{
			return;
		}
		ItemData itemData = GetItemData(value.itemID);
		if (!IsGearAllowed(itemData))
		{
			return;
		}
		if (itemData.type == ItemType.Armor && HasOtherArmor(-1))
		{
			TargetAlert(base.connectionToClient, "Aynı anda tek zırh kuşanılabilir");
			return;
		}
		int num = -1;
		for (int i = 0; i < gear.Count; i++)
		{
			if (gear[i].IsEmpty)
			{
				num = i;
				break;
			}
		}
		if (num < 0)
		{
			num = 0;
		}
		slots[invIndex] = gear[num];
		gear[num] = value;
		RecalcWeight();
	}

	protected static void InvokeUserCode_CmdEquipToGear__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdEquipToGear called on client.");
		}
		else
		{
			((PlayerInventory)obj).UserCode_CmdEquipToGear__Int32(reader.ReadVarInt());
		}
	}

	static PlayerInventory()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdSwapSlots(System.Int32,System.Int32)", InvokeUserCode_CmdSwapSlots__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdDropItem(System.Int32,System.Int32)", InvokeUserCode_CmdDropItem__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdMoveToHotbar(System.Int32,System.Int32)", InvokeUserCode_CmdMoveToHotbar__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdMoveFromHotbar(System.Int32,System.Int32)", InvokeUserCode_CmdMoveFromHotbar__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdSwapHotbar(System.Int32,System.Int32)", InvokeUserCode_CmdSwapHotbar__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdEquipFromInventory(System.Int32)", InvokeUserCode_CmdEquipFromInventory__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdEquip(System.Int32)", InvokeUserCode_CmdEquip__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdUnequip()", InvokeUserCode_CmdUnequip, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdUseHotbar(System.Int32)", InvokeUserCode_CmdUseHotbar__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdMoveHotbarToContainer(Mirror.NetworkIdentity,System.Int32,System.Int32,System.Boolean)", InvokeUserCode_CmdMoveHotbarToContainer__NetworkIdentity__Int32__Int32__Boolean, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdMoveContainerToHotbar(Mirror.NetworkIdentity,System.Int32,System.Int32,System.Boolean)", InvokeUserCode_CmdMoveContainerToHotbar__NetworkIdentity__Int32__Int32__Boolean, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdMoveToGear(System.Int32,System.Int32)", InvokeUserCode_CmdMoveToGear__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdMoveFromGear(System.Int32,System.Int32)", InvokeUserCode_CmdMoveFromGear__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdSwapGear(System.Int32,System.Int32)", InvokeUserCode_CmdSwapGear__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerInventory), "System.Void PlayerInventory::CmdEquipToGear(System.Int32)", InvokeUserCode_CmdEquipToGear__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterRpc(typeof(PlayerInventory), "System.Void PlayerInventory::TargetInventoryFull(Mirror.NetworkConnectionToClient)", InvokeUserCode_TargetInventoryFull__NetworkConnectionToClient);
		RemoteProcedureCalls.RegisterRpc(typeof(PlayerInventory), "System.Void PlayerInventory::TargetAlert(Mirror.NetworkConnectionToClient,System.String)", InvokeUserCode_TargetAlert__NetworkConnectionToClient__String);
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteVarInt(equippedIndex);
			writer.WriteFloat(currentWeight);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteVarInt(equippedIndex);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteFloat(currentWeight);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref equippedIndex, _Mirror_SyncVarHookDelegate_equippedIndex, reader.ReadVarInt());
			GeneratedSyncVarDeserialize(ref currentWeight, null, reader.ReadFloat());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref equippedIndex, _Mirror_SyncVarHookDelegate_equippedIndex, reader.ReadVarInt());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref currentWeight, null, reader.ReadFloat());
		}
	}
}
