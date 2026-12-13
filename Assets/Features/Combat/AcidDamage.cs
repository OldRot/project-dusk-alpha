using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class AcidDamage : NetworkBehaviour
{
	[Header("Damage")]
	public float damagePerSecond = 5f;

	[Tooltip("Radiation added per second when unprotected")]
	public float radiationPerSecond = 3f;

	[Header("Roof Check")]
	public float roofCheckDistance = 40f;

	public LayerMask roofMask = -1;

	[Tooltip("Radiation factor from clouds (when not raining)")]
	[Range(0f, 1f)]
	public float cloudRadiationFactor = 0.4f;

	[Tooltip("Radiation added per second from radiation wind even when not raining")]
	public float windRadiationPerSecond = 2f;

	private PlayerHealth health;

	private PlayerRadiation rad;

	private PlayerInventory inv;

	private float timer;

	public override void OnStartServer()
	{
		health = GetComponent<PlayerHealth>();
		rad = GetComponent<PlayerRadiation>();
		inv = GetComponent<PlayerInventory>();
	}

	private void Update()
	{
		if (!base.isServer)
		{
			return;
		}
		timer += Time.deltaTime;
		if (timer < 0.5f)
		{
			return;
		}
		float num = timer;
		timer = 0f;
		if (RainManager.Instance == null)
		{
			return;
		}
		AnomalyManager instance = AnomalyManager.Instance;
		bool flag = instance != null && instance.IsActive(AnomalyManager.Anomaly.KizilGun);
		bool flag2 = instance != null && instance.IsActive(AnomalyManager.Anomaly.RadyasyonRuzgari) && !flag;
		bool isAcid = RainManager.Instance.isAcid;
		if (!isAcid && !flag2)
		{
			return;
		}
		float intensity = RainManager.Instance.Intensity;
		float cloudiness = RainManager.Instance.cloudiness;
		if ((intensity <= 0.01f && cloudiness <= 0.01f && !flag2) || Physics.Raycast(base.transform.position + Vector3.up * 1.5f, Vector3.up, roofCheckDistance, roofMask, QueryTriggerInteraction.Ignore))
		{
			return;
		}
		float num2 = intensity * (1f - GetAcidResist());
		if (health != null && num2 > 0.01f)
		{
			health.TakeDamage(damagePerSecond * num2 * num, applyArmor: false);
		}
		TargetToxicFlash(base.connectionToClient, num2);
		if (isAcid && intensity > 0.01f)
		{
			PlayerDurability component = GetComponent<PlayerDurability>();
			if (component != null)
			{
				component.AcidTick(intensity, num);
			}
		}
		float num3 = Mathf.Max(intensity, cloudiness * cloudRadiationFactor) * radiationPerSecond;
		if (flag2)
		{
			num3 = Mathf.Max(num3, windRadiationPerSecond);
		}
		float num4 = 1f - GetRadiationResist();
		if (rad != null && num3 * num4 > 0.01f)
		{
			rad.Add(num3 * num4 * num);
		}
	}

	[Server]
	private float GetAcidResist()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Single AcidDamage::GetAcidResist()' called when server was not active");
			return default;
		}
		if (inv == null || ItemDatabase.Instance == null)
		{
			return 0f;
		}
		float num = 0f;
		foreach (InventorySlot item2 in inv.gear)
		{
			if (!item2.IsEmpty)
			{
				ItemData item = ItemDatabase.Instance.GetItem(item2.itemID);
				if (item != null)
				{
					num += item.acidResist;
				}
			}
		}
		return Mathf.Clamp01(num);
	}

	[Server]
	private float GetRadiationResist()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Single AcidDamage::GetRadiationResist()' called when server was not active");
			return default;
		}
		if (inv == null || ItemDatabase.Instance == null)
		{
			return 0f;
		}
		float num = 0f;
		foreach (InventorySlot item2 in inv.gear)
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

	[TargetRpc]
	private void TargetToxicFlash(NetworkConnection conn, float strength)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteFloat(strength);
		SendTargetRPCInternal(conn, "System.Void AcidDamage::TargetToxicFlash(Mirror.NetworkConnection,System.Single)", -1314469469, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_TargetToxicFlash__NetworkConnection__Single(NetworkConnection conn, float strength)
	{
		DamageVignette.Toxic(strength);
	}

	protected static void InvokeUserCode_TargetToxicFlash__NetworkConnection__Single(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("TargetRPC TargetToxicFlash called on server.");
		}
		else
		{
			((AcidDamage)obj).UserCode_TargetToxicFlash__NetworkConnection__Single(null, reader.ReadFloat());
		}
	}

	static AcidDamage()
	{
		RemoteProcedureCalls.RegisterRpc(typeof(AcidDamage), "System.Void AcidDamage::TargetToxicFlash(Mirror.NetworkConnection,System.Single)", InvokeUserCode_TargetToxicFlash__NetworkConnection__Single);
	}
}
