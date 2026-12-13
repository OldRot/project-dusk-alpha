using System.Runtime.InteropServices;
using DuskCore.Math;
using Mirror;
using UnityEngine;

public class AnomalyManager : NetworkBehaviour
{
	public enum Anomaly
	{
		SisGunu = 0,
		Firtina = 1,
		RadyasyonRuzgari = 2,
		BolLoot = 3,
		Kitlik = 4,
		OluSessizlik = 5,
		BolZombi = 6,
		KizilGun = 7,
		AvciSagir = 8,
		AvciRadyasyon = 9,
		AvciGece = 10,
		AvciCagirici = 11,
		AvciDev = 12,
		AvciPusucu = 13
	}

	public static AnomalyManager Instance;

	[Header("Grup Ağırlıkları")]
	public float wBos = 50f;

	public float wFirtina = 15f;

	public float wLoot = 15f;

	public float wZombi = 12f;

	public float wAvci = 8f;

	[Header("Çoklu")]
	[Range(0f, 1f)]
	public float ikinciGrupSansi = 0.3f;

	[Range(0f, 1f)]
	public float ikinciAvciSansi = 0.25f;

	[Header("Genel")]
	public int startDay = 3;

	public int radyasyonRuzgariMinGun = 30;

	[Header("Etkiler")]
	public float bolZombiCarpan = 2f;

	public float kizilGunZombiCarpan = 1.5f;

	public float bolLootMiktar = 1.8f;

	public float bolLootSans = 2.5f;

	[Header("Grup İçi Ağırlıklar")]
	public float wSis = 45f;

	[Header("Grup İçi Ağırlıklar")]
	public float wFirtinaIc = 40f;

	[Header("Grup İçi Ağırlıklar")]
	public float wRadRuzgar = 15f;

	public float wKitlik = 60f;

	public float wBolLoot = 40f;

	public float wBolZombi = 55f;

	public float wOluSessizlik = 20f;

	public float wKizilGun = 25f;

	[SyncVar]
	public int activeMask;

	private readonly int[] daysLeft = new int[14];

	private int lastDay = -1;

	private DayNightCycle cycle;

	public float ZombieMultiplier
	{
		get
		{
			if (IsActive(Anomaly.OluSessizlik))
			{
				return 0f;
			}
			if (IsActive(Anomaly.KizilGun))
			{
				return kizilGunZombiCarpan * (IsActive(Anomaly.BolZombi) ? bolZombiCarpan : 1f);
			}
			if (IsActive(Anomaly.BolZombi))
			{
				return bolZombiCarpan;
			}
			return 1f;
		}
	}

	public int NetworkactiveMask
	{
		get
		{
			return activeMask;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref activeMask, 1uL, null);
		}
	}

	private void Awake()
	{
		Instance = this;
	}

	public bool IsActive(Anomaly a)
	{
		return (activeMask & (1 << (int)a)) != 0;
	}

	private void Update()
	{
		if (!base.isServer)
		{
			return;
		}
		if (cycle == null)
		{
			cycle = DayNightCycle.Instance;
		}
		if (cycle == null || cycle.dayCount == lastDay || !base.isServer)
		{
			return;
		}
		if (Input.GetKeyDown(KeyCode.T))
		{
			for (int i = 0; i < daysLeft.Length; i++)
			{
				daysLeft[i] = 0;
			}
			lastDay = -1;
		}
		if (Input.GetKeyDown(KeyCode.Y))
		{
			string text = "[Anomali] aktif: ";
			for (int j = 0; j < daysLeft.Length; j++)
			{
				if (daysLeft[j] > 0)
				{
					text += $"{(Anomaly)j}({daysLeft[j]}g) ";
				}
			}
		}
		lastDay = cycle.dayCount;
		NewDay();
	}

	[Server]
	private void NewDay()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void AnomalyManager::NewDay()' called when server was not active");
			return;
		}
		bool flag = false;
		for (int i = 0; i < daysLeft.Length; i++)
		{
			if (daysLeft[i] > 0)
			{
				daysLeft[i]--;
			}
			if (daysLeft[i] > 0)
			{
				flag = true;
			}
		}
		if (!flag && lastDay >= startDay)
		{
			// One deterministic stream per day (Faz 1): all NewDay rolls draw in order.
			var rng = new DuskRandom(DuskStreamSeed.Combine("AnomalyManager", lastDay, 0));
			int num = PickGroup(ref rng);
			RollGroup(num, ref rng);
			if (rng.NextFloat() < ikinciGrupSansi)
			{
				int num2 = PickGroup(ref rng);
				if (num2 != num)
				{
					RollGroup(num2, ref rng);
				}
			}
		}
		Rebuild();
		string text = $"[Anomali] Gün {lastDay} → ";
		for (int j = 0; j < daysLeft.Length; j++)
		{
			if (daysLeft[j] > 0 && IsActive((Anomaly)j))
			{
				text += $"{(Anomaly)j}: {daysLeft[j]} gün  ";
			}
		}
	}

	[Server]
	private int PickGroup(ref DuskRandom rng)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Int32 AnomalyManager::PickGroup()' called when server was not active");
			return default;
		}
		float maxInclusive = wBos + wFirtina + wLoot + wZombi + wAvci;
		float num = rng.Range(0f, maxInclusive);
		if (num < wBos)
		{
			return 0;
		}
		num -= wBos;
		if (num < wFirtina)
		{
			return 1;
		}
		num -= wFirtina;
		if (num < wLoot)
		{
			return 2;
		}
		num -= wLoot;
		if (num < wZombi)
		{
			return 3;
		}
		return 4;
	}

	[Server]
	private void RollGroup(int g, ref DuskRandom rng)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void AnomalyManager::RollGroup(System.Int32)' called when server was not active");
			return;
		}
		switch (g)
		{
		case 1:
		{
			Anomaly anomaly3 = Weighted(new Anomaly[3]
			{
				Anomaly.SisGunu,
				Anomaly.Firtina,
				Anomaly.RadyasyonRuzgari
			}, new float[3] { wSis, wFirtinaIc, wRadRuzgar }, ref rng);
			if (anomaly3 == Anomaly.RadyasyonRuzgari && lastDay < radyasyonRuzgariMinGun)
			{
				anomaly3 = Anomaly.Firtina;
			}
			Begin(anomaly3, ref rng);
			break;
		}
		case 2:
			Begin(Weighted(new Anomaly[2]
			{
				Anomaly.Kitlik,
				Anomaly.BolLoot
			}, new float[2] { wKitlik, wBolLoot }, ref rng), ref rng);
			break;
		case 3:
			Begin(Weighted(new Anomaly[3]
			{
				Anomaly.BolZombi,
				Anomaly.OluSessizlik,
				Anomaly.KizilGun
			}, new float[3] { wBolZombi, wOluSessizlik, wKizilGun }, ref rng), ref rng);
			break;
		case 4:
		{
			Anomaly[] array = new Anomaly[6]
			{
				Anomaly.AvciSagir,
				Anomaly.AvciRadyasyon,
				Anomaly.AvciGece,
				Anomaly.AvciCagirici,
				Anomaly.AvciDev,
				Anomaly.AvciPusucu
			};
			Anomaly anomaly = array[rng.Range(0, array.Length)];
			Begin(anomaly, ref rng);
			if (rng.NextFloat() < ikinciAvciSansi)
			{
				Anomaly anomaly2 = array[rng.Range(0, array.Length)];
				if (anomaly2 != anomaly)
				{
					Begin(anomaly2, ref rng);
				}
			}
			break;
		}
		}
	}

	[Server]
	private Anomaly Weighted(Anomaly[] list, float[] weights, ref DuskRandom rng)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'AnomalyManager/Anomaly AnomalyManager::Weighted(AnomalyManager/Anomaly[],System.Single[])' called when server was not active");
			return default;
		}
		float num = 0f;
		foreach (float num2 in weights)
		{
			num += num2;
		}
		float num3 = rng.Range(0f, num);
		for (int j = 0; j < list.Length; j++)
		{
			if (num3 < weights[j])
			{
				return list[j];
			}
			num3 -= weights[j];
		}
		return list[^1];
	}

	[Server]
	private void Begin(Anomaly a, ref DuskRandom rng)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void AnomalyManager::Begin(AnomalyManager/Anomaly)' called when server was not active");
			return;
		}
		Vector2Int vector2Int = Duration(a);
		daysLeft[(int)a] = rng.Range(vector2Int.x, vector2Int.y + 1);
	}

	private Vector2Int Duration(Anomaly a)
	{
		return a switch
		{
			Anomaly.SisGunu => new Vector2Int(1, 2), 
			Anomaly.Firtina => new Vector2Int(1, 3), 
			Anomaly.RadyasyonRuzgari => new Vector2Int(1, 4), 
			Anomaly.BolLoot => new Vector2Int(1, 2), 
			Anomaly.Kitlik => new Vector2Int(1, 7), 
			Anomaly.OluSessizlik => new Vector2Int(1, 1), 
			Anomaly.BolZombi => new Vector2Int(1, 5), 
			Anomaly.KizilGun => new Vector2Int(1, 3), 
			_ => new Vector2Int(1, 2), 
		};
	}

	[Server]
	private void Rebuild()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void AnomalyManager::Rebuild()' called when server was not active");
			return;
		}
		int num = 0;
		for (int i = 0; i < daysLeft.Length; i++)
		{
			if (daysLeft[i] > 0)
			{
				num |= 1 << i;
			}
		}
		if ((num & 0x80) != 0)
		{
			num &= -5;
		}
		if ((num & 4) != 0)
		{
			num &= -3;
		}
		NetworkactiveMask = num;
		LootContainer.globalAmountMultiplier = (IsActive(Anomaly.BolLoot) ? bolLootMiktar : 1f);
		LootContainer.globalChanceMultiplier = (IsActive(Anomaly.BolLoot) ? bolLootSans : 1f);
		LootContainer.globalRespawnMultiplier = (IsActive(Anomaly.Kitlik) ? 0f : 1f);
		ConsumablePickup.globalGuaranteed = IsActive(Anomaly.BolLoot);
		ConsumablePickup.globalNoRespawn = IsActive(Anomaly.Kitlik);
		if (IsActive(Anomaly.BolLoot))
		{
			LootContainer[] array = Object.FindObjectsByType<LootContainer>();
			for (int j = 0; j < array.Length; j++)
			{
				array[j].ForceRegenerate();
			}
		}
	}

	public int[] GetDaysLeft()
	{
		return daysLeft;
	}

	[Server]
	public void LoadState(int[] saved, int day)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void AnomalyManager::LoadState(System.Int32[],System.Int32)' called when server was not active");
		}
		else if (saved != null)
		{
			for (int i = 0; i < daysLeft.Length && i < saved.Length; i++)
			{
				daysLeft[i] = saved[i];
			}
			lastDay = day;
			Rebuild();
		}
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
			writer.WriteVarInt(activeMask);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteVarInt(activeMask);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref activeMask, null, reader.ReadVarInt());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref activeMask, null, reader.ReadVarInt());
		}
	}
}
