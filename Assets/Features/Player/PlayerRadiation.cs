using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;

public class PlayerRadiation : NetworkBehaviour
{
	[Header("Ayarlar")]
	public float maxRadiation = 100f;

	[Tooltip("Bölge dışında saniyede ne kadar azalsın")]
	public float naturalDecay = 0.5f;

	[Tooltip("Bar dolunca saniyede verilen hasar")]
	public float damagePerSecond = 4f;

	[Tooltip("Bu orandan sonra hasar başlar (1 = sadece tam dolunca)")]
	[Range(0.5f, 1f)]
	public float damageThreshold = 0.85f;

	[SyncVar]
	public float radiation;

	private PlayerInventory inventory;

	private PlayerHealth health;

	private float checkTimer;

	private float lastExternal;

	public float Networkradiation
	{
		get
		{
			return radiation;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref radiation, 1uL, null);
		}
	}

	public override void OnStartServer()
	{
		inventory = GetComponent<PlayerInventory>();
		health = GetComponent<PlayerHealth>();
		Networkradiation = 0f;
	}

	private void Update()
	{
		if (!base.isServer)
		{
			return;
		}
		checkTimer += Time.deltaTime;
		if (!(checkTimer < 0.5f))
		{
			float num = checkTimer;
			checkTimer = 0f;
			float num2 = RadiationZone.TotalRateAt(base.transform.position);
			if (num2 > 0f)
			{
				float armorResist = GetArmorResist();
				Networkradiation = radiation + num2 * (1f - armorResist) * num;
			}
			else if (Time.time - lastExternal > 1f)
			{
				Networkradiation = radiation - naturalDecay * num;
			}
			Networkradiation = Mathf.Clamp(radiation, 0f, maxRadiation);
			if (health != null && radiation >= maxRadiation * damageThreshold)
			{
				float value = (radiation / maxRadiation - damageThreshold) / (1f - damageThreshold);
				health.TakeDamage(damagePerSecond * Mathf.Clamp01(value) * num);
			}
		}
	}

	[Server]
	private float GetArmorResist()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Single PlayerRadiation::GetArmorResist()' called when server was not active");
			return default;
		}
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (inventory == null || ItemDatabase.Instance == null)
		{
			return 0f;
		}
		float num = 0f;
		foreach (InventorySlot item2 in inventory.gear)
		{
			if (!item2.IsEmpty)
			{
				ItemData item = ItemDatabase.Instance.GetItem(item2.itemID);
				if (item != null && item.radiationResist > num)
				{
					num = item.radiationResist;
				}
			}
		}
		return Mathf.Clamp01(num);
	}

	[Server]
	public void Cure(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerRadiation::Cure(System.Single)' called when server was not active");
		}
		else
		{
			Networkradiation = Mathf.Max(0f, radiation - amount);
		}
	}

	[Server]
	public void Add(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerRadiation::Add(System.Single)' called when server was not active");
			return;
		}
		Networkradiation = Mathf.Clamp(radiation + amount, 0f, maxRadiation);
		lastExternal = Time.time;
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
			writer.WriteFloat(radiation);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteFloat(radiation);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref radiation, null, reader.ReadFloat());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref radiation, null, reader.ReadFloat());
		}
	}
}
