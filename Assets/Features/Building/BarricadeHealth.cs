using System;
using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;

public class BarricadeHealth : NetworkBehaviour
{
	[HideInInspector]
	public float width = 2f;

	[HideInInspector]
	public string sourceItemID;

	public float maxHealth = 100f;

	[SyncVar(hook = "OnHealthChanged")]
	public float currentHealth;

	[HideInInspector]
	public bool loadedFromSave;

	public Action<float, float> _Mirror_SyncVarHookDelegate_currentHealth;

	public Vector3 EndA => base.transform.position - base.transform.forward * width * 0.5f;

	public Vector3 EndB => base.transform.position + base.transform.forward * width * 0.5f;

	public bool IsDamaged => currentHealth < maxHealth;

	public float NetworkcurrentHealth
	{
		get
		{
			return currentHealth;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref currentHealth, 1uL, _Mirror_SyncVarHookDelegate_currentHealth);
		}
	}

	public override void OnStartServer()
	{
		if (!loadedFromSave)
		{
			NetworkcurrentHealth = maxHealth;
		}
	}

	[Server]
	public void TakeDamage(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void BarricadeHealth::TakeDamage(System.Single)' called when server was not active");
			return;
		}
		NetworkcurrentHealth = currentHealth - amount;
		if (currentHealth <= 0f)
		{
			NetworkcurrentHealth = 0f;
			NetworkServer.Destroy(base.gameObject);
		}
	}

	private void OnHealthChanged(float oldValue, float newValue)
	{
	}

	[Server]
	public void Repair(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void BarricadeHealth::Repair(System.Single)' called when server was not active");
		}
		else
		{
			NetworkcurrentHealth = Mathf.Min(maxHealth, currentHealth + amount);
		}
	}

	public BarricadeHealth()
	{
		_Mirror_SyncVarHookDelegate_currentHealth = OnHealthChanged;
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
			writer.WriteFloat(currentHealth);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteFloat(currentHealth);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref currentHealth, _Mirror_SyncVarHookDelegate_currentHealth, reader.ReadFloat());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref currentHealth, _Mirror_SyncVarHookDelegate_currentHealth, reader.ReadFloat());
		}
	}
}
