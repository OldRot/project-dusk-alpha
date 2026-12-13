using System;
using System.Runtime.InteropServices;
using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : NetworkBehaviour
{
	public float maxHealth = 100f;

	public Slider healthBar;

	[SyncVar(hook = "OnHealthChanged")]
	public float currentHealth;

	private float nextBiteAllowed;

	private PlayerDurability durability;

	public Action<float, float> _Mirror_SyncVarHookDelegate_currentHealth;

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

	private void Awake()
	{
		durability = GetComponent<PlayerDurability>();
	}

	[Server]
	public bool CanBeBitten()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean PlayerHealth::CanBeBitten()' called when server was not active");
			return default;
		}
		return Time.time >= nextBiteAllowed;
	}

	[Server]
	public void RegisterBite(float immunity)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerHealth::RegisterBite(System.Single)' called when server was not active");
		}
		else
		{
			nextBiteAllowed = Time.time + immunity;
		}
	}

	public override void OnStartServer()
	{
		NetworkcurrentHealth = maxHealth;
	}

	public override void OnStartLocalPlayer()
	{
		Slider[] array = UnityEngine.Object.FindObjectsByType<Slider>(FindObjectsInactive.Include);
		foreach (Slider slider in array)
		{
			if (slider.gameObject.name == "HealthBar")
			{
				healthBar = slider;
				break;
			}
		}
		if (healthBar != null)
		{
			healthBar.maxValue = maxHealth;
			healthBar.value = currentHealth;
		}
	}

	[Server]
	public void TakeDamage(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerHealth::TakeDamage(System.Single)' called when server was not active");
		}
		else
		{
			TakeDamage(amount, applyArmor: true);
		}
	}

	[Server]
	public void TakeDamage(float amount, bool applyArmor)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerHealth::TakeDamage(System.Single,System.Boolean)' called when server was not active");
			return;
		}
		if (applyArmor && durability != null)
		{
			amount *= 1f - durability.GetDamageReduction();
		}
		if (!(amount <= 0f))
		{
			NetworkcurrentHealth = currentHealth - amount;
			if (applyArmor)
			{
				TargetDamageFlash(base.connectionToClient, amount);
			}
			if (currentHealth <= 0f)
			{
				NetworkcurrentHealth = 0f;
				Die();
			}
		}
	}

	[Server]
	public void Heal(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerHealth::Heal(System.Single)' called when server was not active");
		}
		else
		{
			NetworkcurrentHealth = Mathf.Clamp(currentHealth + amount, 0f, maxHealth);
		}
	}

	[TargetRpc]
	private void TargetDamageFlash(NetworkConnection conn, float amount)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteFloat(amount);
		SendTargetRPCInternal(conn, "System.Void PlayerHealth::TargetDamageFlash(Mirror.NetworkConnection,System.Single)", -2025416266, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Server]
	private void Die()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerHealth::Die()' called when server was not active");
			return;
		}
		NetworkcurrentHealth = maxHealth;
		base.transform.position = new Vector3(0f, 1f, 0f);
		RpcOnDeath();
	}

	[ClientRpc]
	private void RpcOnDeath()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendRPCInternal("System.Void PlayerHealth::RpcOnDeath()", 346879468, writer, 0, includeOwner: true);
		NetworkWriterPool.Return(writer);
	}

	private void OnHealthChanged(float oldValue, float newValue)
	{
		if (healthBar != null)
		{
			healthBar.value = newValue;
		}
	}

	[Server]
	public void Freeze(float duration)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerHealth::Freeze(System.Single)' called when server was not active");
		}
		else
		{
			TargetFreeze(base.connectionToClient, duration);
		}
	}

	[TargetRpc]
	private void TargetFreeze(NetworkConnection target, float duration)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteFloat(duration);
		SendTargetRPCInternal(target, "System.Void PlayerHealth::TargetFreeze(Mirror.NetworkConnection,System.Single)", 1939752292, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public PlayerHealth()
	{
		_Mirror_SyncVarHookDelegate_currentHealth = OnHealthChanged;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_TargetDamageFlash__NetworkConnection__Single(NetworkConnection conn, float amount)
	{
		DamageVignette.Damage(amount, maxHealth);
	}

	protected static void InvokeUserCode_TargetDamageFlash__NetworkConnection__Single(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("TargetRPC TargetDamageFlash called on server.");
		}
		else
		{
			((PlayerHealth)obj).UserCode_TargetDamageFlash__NetworkConnection__Single(null, reader.ReadFloat());
		}
	}

	protected void UserCode_RpcOnDeath()
	{
	}

	protected static void InvokeUserCode_RpcOnDeath(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("RPC RpcOnDeath called on server.");
		}
		else
		{
			((PlayerHealth)obj).UserCode_RpcOnDeath();
		}
	}

	protected void UserCode_TargetFreeze__NetworkConnection__Single(NetworkConnection target, float duration)
	{
		PlayerMovement component = GetComponent<PlayerMovement>();
		if (component != null)
		{
			component.Freeze(duration);
		}
	}

	protected static void InvokeUserCode_TargetFreeze__NetworkConnection__Single(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("TargetRPC TargetFreeze called on server.");
		}
		else
		{
			((PlayerHealth)obj).UserCode_TargetFreeze__NetworkConnection__Single(null, reader.ReadFloat());
		}
	}

	static PlayerHealth()
	{
		RemoteProcedureCalls.RegisterRpc(typeof(PlayerHealth), "System.Void PlayerHealth::RpcOnDeath()", InvokeUserCode_RpcOnDeath);
		RemoteProcedureCalls.RegisterRpc(typeof(PlayerHealth), "System.Void PlayerHealth::TargetDamageFlash(Mirror.NetworkConnection,System.Single)", InvokeUserCode_TargetDamageFlash__NetworkConnection__Single);
		RemoteProcedureCalls.RegisterRpc(typeof(PlayerHealth), "System.Void PlayerHealth::TargetFreeze(Mirror.NetworkConnection,System.Single)", InvokeUserCode_TargetFreeze__NetworkConnection__Single);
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
