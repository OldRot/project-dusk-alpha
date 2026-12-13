using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;

public class FuelStation : NetworkBehaviour
{
	[Header("Ayarlar")]
	[Tooltip("Pompanın araca ulaşabildiği mesafe")]
	public float range = 5f;

	[Tooltip("Saniyede doldurulan yakıt")]
	public float fillRate = 15f;

	[Tooltip("İstasyonun toplam yakıt stoğu (-1 = sınırsız)")]
	public float stationFuel = -1f;

	private Vehicle target;

	[SyncVar]
	public bool isFilling;

	public bool HasFuel
	{
		get
		{
			if (!(stationFuel < 0f))
			{
				return stationFuel > 0f;
			}
			return true;
		}
	}

	public bool NetworkisFilling
	{
		get
		{
			return isFilling;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isFilling, 1uL, null);
		}
	}

	[Server]
	public void StartFilling(Vehicle v)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void FuelStation::StartFilling(Vehicle)' called when server was not active");
		}
		else if (!(v == null) && v.usesFuel && !(Vector3.Distance(base.transform.position, v.transform.position) > range))
		{
			target = v;
			NetworkisFilling = true;
		}
	}

	[Server]
	public void StopFilling()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void FuelStation::StopFilling()' called when server was not active");
			return;
		}
		target = null;
		NetworkisFilling = false;
	}

	private void Update()
	{
		if (!base.isServer || target == null)
		{
			return;
		}
		if (Vector3.Distance(base.transform.position, target.transform.position) > range || target.currentFuel >= target.maxFuel || (stationFuel >= 0f && stationFuel <= 0f))
		{
			target = null;
			NetworkisFilling = false;
			return;
		}
		float num = fillRate * Time.deltaTime;
		if (stationFuel >= 0f)
		{
			num = Mathf.Min(num, stationFuel);
			stationFuel -= num;
		}
		target.AddFuel(num);
	}

	public Vehicle FindVehicleInRange()
	{
		Collider[] array = Physics.OverlapSphere(base.transform.position, range);
		Vehicle result = null;
		float num = float.MaxValue;
		Collider[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			Vehicle componentInParent = array2[i].GetComponentInParent<Vehicle>();
			if (!(componentInParent == null) && componentInParent.usesFuel)
			{
				float num2 = Vector3.Distance(base.transform.position, componentInParent.transform.position);
				if (num2 < num)
				{
					num = num2;
					result = componentInParent;
				}
			}
		}
		return result;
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
			writer.WriteBool(isFilling);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isFilling);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isFilling, null, reader.ReadBool());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isFilling, null, reader.ReadBool());
		}
	}
}
