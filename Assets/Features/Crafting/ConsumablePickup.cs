using System;
using System.Globalization;
using System.Runtime.InteropServices;
using DuskCore.Math;
using Mirror;
using UnityEngine;
using UnityEngine.Serialization;

public class ConsumablePickup : NetworkBehaviour
{
	[Header("İçerik")]
	[FormerlySerializedAs("type")]
	public string itemID = "canned";

	public int amount = 1;

	[Header("Respawn")]
	public bool canRespawn = true;

	[Tooltip("Yere atılan item kaç saniye sonra yok olsun")]
	public float droppedLifetime = 300f;

	[Header("İlk Gün")]
	[Tooltip("Açıksa ilk gün kesin görünür (şans atlanır)")]
	public bool guaranteedFirstDay;

	[Range(0f, 1f)]
	[Tooltip("Oyun başında / dokunulmamışken görünme şansı")]
	public float initialSpawnChance = 0.6f;

	[Range(0f, 1f)]
	[Tooltip("Dokunulmamış item'ın gün sonu kaybolma şansı")]
	public float dailyDisappearChance = 0.25f;

	[Tooltip("Sahnedeki loot'lar için benzersiz kimlik (atılanlar boş bırakır)")]
	public string pickupID;

	[HideInInspector]
	public float durability;

	[HideInInspector]
	public int ammoInMag;

	[HideInInspector]
	public bool loadedFromSave;

	public static bool globalGuaranteed = false;

	public static bool globalNoRespawn = false;

	[Range(0f, 1f)]
	public float respawnChance = 0.5f;

	public int respawnDelayDays = 1;

	[SyncVar(hook = "OnTakenChanged")]
	public bool isTaken;

	[SyncVar]
	public bool isDropped;

	public static float globalRespawnMultiplier = 1f;

	private int takenOnDay = -1;

	// Deterministic identity for this pickup's random streams (Faz 1). Scene
	// pickups carry a unique pickupID; fall back to item + scene position.
	private string DeterministicIdentity => !string.IsNullOrEmpty(pickupID)
		? pickupID
		: itemID + "@" + transform.position.x.ToString("F2", CultureInfo.InvariantCulture) + "," + transform.position.z.ToString("F2", CultureInfo.InvariantCulture);

	private Renderer[] renderers;

	private Collider[] colliders;

	public Action<bool, bool> _Mirror_SyncVarHookDelegate_isTaken;

	public bool NetworkisTaken
	{
		get
		{
			return isTaken;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isTaken, 1uL, _Mirror_SyncVarHookDelegate_isTaken);
		}
	}

	public bool NetworkisDropped
	{
		get
		{
			return isDropped;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isDropped, 2uL, null);
		}
	}

	private void Awake()
	{
		renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
		colliders = GetComponentsInChildren<Collider>(includeInactive: true);
	}

	public override void OnStartServer()
	{
		DayNightCycle.OnNewDay += HandleNewDay;
		if (isDropped)
		{
			Invoke("DestroySelf", droppedLifetime);
			return;
		}
		int num = ((!(DayNightCycle.Instance != null)) ? 1 : DayNightCycle.Instance.dayCount);
		if ((!guaranteedFirstDay || num > 1) && !globalGuaranteed && !loadedFromSave && new DuskRandom(DuskStreamSeed.Combine(DeterministicIdentity, num, 0)).NextFloat() > initialSpawnChance)
		{
			NetworkisTaken = true;
			takenOnDay = num;
		}
	}

	public override void OnStopServer()
	{
		DayNightCycle.OnNewDay -= HandleNewDay;
	}

	public override void OnStartClient()
	{
		ApplyVisual();
	}

	[Server]
	public void Pickup(PlayerInventory inventory)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ConsumablePickup::Pickup(PlayerInventory)' called when server was not active");
			return;
		}
		Debug.Log($"[Al] id={itemID} durability={durability}");
		if (isTaken || inventory == null)
		{
			return;
		}
		int num = inventory.AddItemPartial(itemID, amount, durability, ammoInMag);
		if (num < amount)
		{
			if (num > 0)
			{
				amount = num;
				return;
			}
			if (isDropped)
			{
				NetworkServer.Destroy(base.gameObject);
				return;
			}
			NetworkisTaken = true;
			takenOnDay = ((DayNightCycle.Instance != null) ? DayNightCycle.Instance.dayCount : 0);
		}
	}

	[Server]
	private void HandleNewDay(int newDay)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ConsumablePickup::HandleNewDay(System.Int32)' called when server was not active");
		}
		else
		{
			if (!canRespawn || globalNoRespawn)
			{
				return;
			}
			if (isTaken)
			{
				if (globalGuaranteed)
				{
					NetworkisTaken = false;
				}
				else if (newDay >= takenOnDay + respawnDelayDays)
				{
					float num = Mathf.Clamp01(respawnChance * globalRespawnMultiplier);
					if (!(new DuskRandom(DuskStreamSeed.Combine(DeterministicIdentity, newDay, 101)).NextFloat() > num))
					{
						NetworkisTaken = false;
					}
				}
			}
			else if (!(new DuskRandom(DuskStreamSeed.Combine(DeterministicIdentity, newDay, 202)).NextFloat() > dailyDisappearChance))
			{
				NetworkisTaken = true;
				takenOnDay = newDay;
			}
		}
	}

	private void OnTakenChanged(bool oldValue, bool newValue)
	{
		ApplyVisual();
	}

	private void ApplyVisual()
	{
		if (renderers != null)
		{
			Renderer[] array = renderers;
			for (int i = 0; i < array.Length; i++)
			{
				array[i].enabled = !isTaken;
			}
		}
		if (colliders != null)
		{
			Collider[] array2 = colliders;
			for (int i = 0; i < array2.Length; i++)
			{
				array2[i].enabled = !isTaken;
			}
		}
	}

	[Server]
	private void DestroySelf()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ConsumablePickup::DestroySelf()' called when server was not active");
		}
		else if (base.gameObject != null)
		{
			NetworkServer.Destroy(base.gameObject);
		}
	}

	public ConsumablePickup()
	{
		_Mirror_SyncVarHookDelegate_isTaken = OnTakenChanged;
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
			writer.WriteBool(isTaken);
			writer.WriteBool(isDropped);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isTaken);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteBool(isDropped);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isTaken, _Mirror_SyncVarHookDelegate_isTaken, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref isDropped, null, reader.ReadBool());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isTaken, _Mirror_SyncVarHookDelegate_isTaken, reader.ReadBool());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isDropped, null, reader.ReadBool());
		}
	}
}
