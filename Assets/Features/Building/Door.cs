using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

public class Door : NetworkBehaviour
{
	[Header("Menteşe")]
	[Tooltip("Dönecek obje — boş bırakılırsa bu objenin kendisi")]
	public Transform pivot;

	public float openAngle = 95f;

	public float openSpeed = 240f;

	[Header("Dayanıklılık")]
	public float maxHealth = 120f;

	[Tooltip("Kırıldıktan sonra kaç saniye sonra onarılsın (0 = hiç)")]
	public float repairDelay;

	[Header("NavMesh")]
	[Tooltip("Kapalıyken zombilerin geçişini engelle")]
	public NavMeshObstacle obstacle;

	[Header("Tamir")]
	[Tooltip("Açıksa gün doğunca kendiliğinden onarılır (dünya kapıları)")]
	public bool autoRepairOnNewDay = true;

	[Tooltip("Manuel tamir maliyeti (base kapıları için)")]
	public List<Recipe.Ingredient> repairCost = new List<Recipe.Ingredient>();

	private Renderer[] doorRenderers;

	[SyncVar(hook = "OnOpenChanged")]
	public bool isOpen;

	[SyncVar(hook = "OnBrokenChanged")]
	public bool isBroken;

	[SyncVar]
	public float health;

	private Quaternion closedRot;

	private Quaternion openRot;

	private Collider[] doorColliders;

	public Action<bool, bool> _Mirror_SyncVarHookDelegate_isOpen;

	public Action<bool, bool> _Mirror_SyncVarHookDelegate_isBroken;

	public bool NetworkisOpen
	{
		get
		{
			return isOpen;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isOpen, 1uL, _Mirror_SyncVarHookDelegate_isOpen);
		}
	}

	public bool NetworkisBroken
	{
		get
		{
			return isBroken;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isBroken, 2uL, _Mirror_SyncVarHookDelegate_isBroken);
		}
	}

	public float Networkhealth
	{
		get
		{
			return health;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref health, 4uL, null);
		}
	}

	private void Awake()
	{
		if (pivot == null)
		{
			pivot = base.transform;
		}
		closedRot = pivot.localRotation;
		openRot = closedRot * Quaternion.Euler(0f, openAngle, 0f);
		doorColliders = GetComponentsInChildren<Collider>();
		doorRenderers = GetComponentsInChildren<Renderer>();
		if (obstacle == null)
		{
			obstacle = GetComponentInChildren<NavMeshObstacle>();
		}
	}

	public override void OnStartServer()
	{
		Networkhealth = maxHealth;
		DayNightCycle.OnNewDay += HandleNewDay;
	}

	public override void OnStopServer()
	{
		DayNightCycle.OnNewDay -= HandleNewDay;
	}

	[Server]
	private void HandleNewDay(int newDay)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void Door::HandleNewDay(System.Int32)' called when server was not active");
		}
		else if (autoRepairOnNewDay && isBroken)
		{
			Repair();
		}
	}

	private void Update()
	{
		if (!(pivot == null) && !isBroken)
		{
			Quaternion to = (isOpen ? openRot : closedRot);
			pivot.localRotation = Quaternion.RotateTowards(pivot.localRotation, to, openSpeed * Time.deltaTime);
		}
	}

	[Server]
	public void Toggle()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void Door::Toggle()' called when server was not active");
		}
		else if (!isBroken)
		{
			NetworkisOpen = !isOpen;
		}
	}

	[Server]
	public void TakeDamage(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void Door::TakeDamage(System.Single)' called when server was not active");
		}
		else
		{
			if (isBroken)
			{
				return;
			}
			Networkhealth = Mathf.Max(0f, health - amount);
			if (health <= 0f)
			{
				NetworkisBroken = true;
				if (repairDelay > 0f)
				{
					Invoke("Repair", repairDelay);
				}
			}
		}
	}

	[Server]
	public void Repair()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void Door::Repair()' called when server was not active");
			return;
		}
		NetworkisBroken = false;
		NetworkisOpen = false;
		Networkhealth = maxHealth;
		if (pivot != null)
		{
			pivot.localRotation = closedRot;
		}
	}

	[Server]
	public bool TryRepair(PlayerInventory inv)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean Door::TryRepair(PlayerInventory)' called when server was not active");
			return default;
		}
		if (!isBroken || inv == null)
		{
			return false;
		}
		if (repairCost == null || repairCost.Count == 0)
		{
			return false;
		}
		foreach (Recipe.Ingredient item in repairCost)
		{
			if (!inv.HasItem(item.itemID, item.amount))
			{
				return false;
			}
		}
		foreach (Recipe.Ingredient item2 in repairCost)
		{
			inv.RemoveItem(item2.itemID, item2.amount);
		}
		Repair();
		return true;
	}

	private void OnOpenChanged(bool oldValue, bool newValue)
	{
		ApplyBlocking();
	}

	private void OnBrokenChanged(bool oldValue, bool newValue)
	{
		ApplyBlocking();
	}

	private void ApplyBlocking()
	{
		Renderer[] array = doorRenderers;
		foreach (Renderer renderer in array)
		{
			if (renderer != null)
			{
				renderer.enabled = !isBroken;
			}
		}
		Collider[] array2 = doorColliders;
		foreach (Collider collider in array2)
		{
			if (!(collider == null) && !collider.isTrigger)
			{
				collider.enabled = !isBroken;
			}
		}
		bool flag = isOpen || isBroken;
		if (obstacle != null)
		{
			obstacle.enabled = !flag;
		}
	}

	public Door()
	{
		_Mirror_SyncVarHookDelegate_isOpen = OnOpenChanged;
		_Mirror_SyncVarHookDelegate_isBroken = OnBrokenChanged;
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
			writer.WriteBool(isOpen);
			writer.WriteBool(isBroken);
			writer.WriteFloat(health);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isOpen);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteBool(isBroken);
		}
		if ((syncVarDirtyBits & 4L) != 0L)
		{
			writer.WriteFloat(health);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isOpen, _Mirror_SyncVarHookDelegate_isOpen, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref isBroken, _Mirror_SyncVarHookDelegate_isBroken, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref health, null, reader.ReadFloat());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isOpen, _Mirror_SyncVarHookDelegate_isOpen, reader.ReadBool());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isBroken, _Mirror_SyncVarHookDelegate_isBroken, reader.ReadBool());
		}
		if ((num & 4L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref health, null, reader.ReadFloat());
		}
	}
}
