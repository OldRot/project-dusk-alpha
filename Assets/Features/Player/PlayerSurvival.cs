using System.Runtime.InteropServices;
using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class PlayerSurvival : NetworkBehaviour
{
	[Header("Açlık & Susuzluk")]
	public float maxHunger = 100f;

	public float maxThirst = 100f;

	[SyncVar]
	public float hunger;

	[SyncVar]
	public float thirst;

	[Header("Azalma Hızı (saniyede)")]
	public float hungerDrain = 0.15f;

	public float thirstDrain = 0.22f;

	[Header("Ceza")]
	public float healthPenalty = 2f;

	private PlayerHealth health;

	private PlayerInventory inventory;

	public float Networkhunger
	{
		get
		{
			return hunger;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref hunger, 1uL, null);
		}
	}

	public float Networkthirst
	{
		get
		{
			return thirst;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref thirst, 2uL, null);
		}
	}

	private void Awake()
	{
		syncInterval = 0.5f;
	}

	public override void OnStartServer()
	{
		Networkhunger = maxHunger;
		Networkthirst = maxThirst;
		health = GetComponent<PlayerHealth>();
		inventory = GetComponent<PlayerInventory>();
	}

	private void Update()
	{
		if (base.isServer)
		{
			Networkhunger = Mathf.Clamp(hunger - hungerDrain * Time.deltaTime, 0f, maxHunger);
			Networkthirst = Mathf.Clamp(thirst - thirstDrain * Time.deltaTime, 0f, maxThirst);
			if ((hunger <= 0f || thirst <= 0f) && health != null)
			{
				health.TakeDamage(healthPenalty * Time.deltaTime);
			}
		}
	}

	[Server]
	public void Eat(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerSurvival::Eat(System.Single)' called when server was not active");
		}
		else
		{
			Networkhunger = Mathf.Clamp(hunger + amount, 0f, maxHunger);
		}
	}

	[Server]
	public void Drink(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerSurvival::Drink(System.Single)' called when server was not active");
		}
		else
		{
			Networkthirst = Mathf.Clamp(thirst + amount, 0f, maxThirst);
		}
	}

	[Command]
	public void CmdUseSlot(int slotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(slotIndex);
		SendCommandInternal("System.Void PlayerSurvival::CmdUseSlot(System.Int32)", -503111318, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdUseMedical()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendCommandInternal("System.Void PlayerSurvival::CmdUseMedical()", 1228935512, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdUseSlot__Int32(int slotIndex)
	{
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (health == null)
		{
			health = GetComponent<PlayerHealth>();
		}
		if (inventory == null || ItemDatabase.Instance == null || slotIndex < 0 || slotIndex >= inventory.slots.Count)
		{
			return;
		}
		InventorySlot inventorySlot = inventory.slots[slotIndex];
		if (inventorySlot.IsEmpty)
		{
			return;
		}
		ItemData item = ItemDatabase.Instance.GetItem(inventorySlot.itemID);
		if (item == null)
		{
			return;
		}
		if (item.type == ItemType.Food)
		{
			if (item.hungerRestore <= 0f && item.thirstRestore <= 0f)
			{
				return;
			}
			bool num = item.hungerRestore > 0f && hunger < maxHunger;
			bool flag = item.thirstRestore > 0f && thirst < maxThirst;
			if ((num || flag) && inventory.RemoveItem(inventorySlot.itemID, 1))
			{
				if (item.hungerRestore > 0f)
				{
					Eat(item.hungerRestore);
				}
				if (item.thirstRestore > 0f)
				{
					Drink(item.thirstRestore);
				}
			}
		}
		else if (item.type == ItemType.Medical && !(health == null) && !(health.currentHealth >= health.maxHealth) && !(item.healthRestore <= 0f) && inventory.RemoveItem(inventorySlot.itemID, 1))
		{
			health.Heal(item.healthRestore);
		}
	}

	protected static void InvokeUserCode_CmdUseSlot__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdUseSlot called on client.");
		}
		else
		{
			((PlayerSurvival)obj).UserCode_CmdUseSlot__Int32(reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdUseMedical()
	{
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (health == null)
		{
			health = GetComponent<PlayerHealth>();
		}
		if (inventory == null || health == null || ItemDatabase.Instance == null || health.currentHealth >= health.maxHealth)
		{
			return;
		}
		ItemData itemData = null;
		float num = float.MaxValue;
		foreach (InventorySlot slot in inventory.slots)
		{
			if (!slot.IsEmpty)
			{
				ItemData item = ItemDatabase.Instance.GetItem(slot.itemID);
				if (!(item == null) && item.type == ItemType.Medical && !(item.healthRestore <= 0f) && item.healthRestore < num)
				{
					num = item.healthRestore;
					itemData = item;
				}
			}
		}
		if (!(itemData == null) && inventory.RemoveItem(itemData.itemID, 1))
		{
			health.Heal(itemData.healthRestore);
		}
	}

	protected static void InvokeUserCode_CmdUseMedical(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdUseMedical called on client.");
		}
		else
		{
			((PlayerSurvival)obj).UserCode_CmdUseMedical();
		}
	}

	static PlayerSurvival()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerSurvival), "System.Void PlayerSurvival::CmdUseSlot(System.Int32)", InvokeUserCode_CmdUseSlot__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerSurvival), "System.Void PlayerSurvival::CmdUseMedical()", InvokeUserCode_CmdUseMedical, requiresAuthority: true);
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteFloat(hunger);
			writer.WriteFloat(thirst);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteFloat(hunger);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteFloat(thirst);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref hunger, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref thirst, null, reader.ReadFloat());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref hunger, null, reader.ReadFloat());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref thirst, null, reader.ReadFloat());
		}
	}
}
