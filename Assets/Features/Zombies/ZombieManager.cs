using System.Collections.Generic;
using System.Runtime.InteropServices;
using DuskCore.Math;
using Mirror;
using Mirror.RemoteCalls;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

public class ZombieManager : NetworkBehaviour
{
	public static ZombieManager Instance;

	[Header("Zombi Türleri")]
	public GameObject zombieNormal;

	public GameObject zombieFast;

	public GameObject zombieTank;

	[Header("Ortam Spawn (oyuncu etrafı)")]
	[Tooltip("Bu günden itibaren oyuncu etrafında zombi spawn olur")]
	public int ambientStartDay = 2;

	public float minSpawnDistance = 60f;

	public float maxSpawnDistance = 120f;

	[Tooltip("Oyuncunun bakış açısı dışında spawn olsun (derece)")]
	public float minAngleBehind = 70f;

	[Header("Despawn")]
	public float despawnDistance = 130f;

	public float despawnDelay = 20f;

	[Header("Zombi Sayısı")]
	public int dayBaseZombies = 3;

	public int nightBaseZombies = 8;

	public float zombiesPerDay = 1.5f;

	public int zombieCap = 40;

	[Header("Spawn Hızı")]
	public float spawnInterval = 3f;

	public int maxSpawnPerTick = 2;

	[Header("Tür Şansları (0-100)")]
	public int fastChance = 25;

	public int tankChance = 10;

	[Header("Baskın")]
	[Tooltip("İlk baskın bu gün KESİN olur")]
	public int firstRaidDay = 3;

	[Range(0f, 100f)]
	public int raidChance = 30;

	public float raidMultiplier = 2f;

	[Header("Gece Dışarıda")]
	[Tooltip("Gece base dışındaki oyuncunun etrafında spawn olanlar agresif olur")]
	public bool aggressiveOutsideAtNight = true;

	[Tooltip("Gece dışarıdayken zombi sayısı çarpanı")]
	public float outsideNightMultiplier = 1.5f;

	[Header("Gece Dışarı Avı")]
	[Tooltip("Gece base dışındaki oyuncuya periyodik agresif dalga gönder")]
	public bool nightHuntEnabled = true;

	[Tooltip("Dışarı çıktıktan kaç saniye sonra ilk dalga gelir")]
	public float firstWaveDelay = 5f;

	[Tooltip("Sonraki dalgalar arası süre (saniye)")]
	public float huntInterval = 30f;

	[Tooltip("İlk dalgada kaç zombi")]
	public int huntPerWave = 8;

	[Tooltip("İlk dalgadan sonraki her dalgada kaç zombi")]
	public int huntPerWaveAfter = 20;

	[Tooltip("Her dalgada ne kadar artsın")]
	public int huntWaveIncrease = 2;

	[Tooltip("Aynı anda en fazla kaç avcı zombi olabilir")]
	public int huntCap = 24;

	[Tooltip("Kör nokta bulunamazsa önde spawn için gereken minimum mesafe")]
	public float frontMinDistance = 50f;

	[Tooltip("Görüşü kesen katmanlar (bina, ağaç, arazi) — oyuncu ve zombi katmanlarını çıkar")]
	public LayerMask occlusionMask = -1;

	[Header("Ömür")]
	[Tooltip("Görülmeyen ve saldırmayan zombi kaç saniye sonra yok olsun")]
	public float idleLifetime = 300f;

	[Tooltip("Oyuncunun görüş konisi (derece)")]
	public float visibleAngle = 75f;

	public float visibleDistance = 60f;

	[Tooltip("Görüşü kesen katmanlar")]
	public LayerMask visionMask = -1;

	[Tooltip("Baskın dalgalarındaki zombi sayıları (sırayla)")]
	public int[] raidWaveCounts = new int[4] { 8, 12, 8, 14 };

	[Tooltip("Baskın dalgaları arası süre")]
	public float raidWaveInterval = 45f;

	[Tooltip("Spawn'ların yüzde kaçı oyuncunun önünde (kör noktada) olsun")]
	[Range(0f, 1f)]
	public float frontSpawnChance = 0.5f;

	private readonly Dictionary<GameObject, float> idleTimers = new Dictionary<GameObject, float>();

	[Tooltip("Bu mesafeden uzaktaki ön spawn'lar için kör nokta aranmaz")]
	public float frontSafeDistance = 90f;

	[Tooltip("Baskın gecesi bu mesafeyi aşarsa dalga büyür")]
	public float raidFreeRoamDistance = 50f;

	[Tooltip("Baskın gece yarısı bu saatte başlar (0-1 arası, gecenin ortası)")]
	[Range(0f, 1f)]
	public float raidStartTime = 0.5f;

	[Tooltip("Baskında en az/en çok kaç dalga")]
	public int minRaidWaves = 1;

	public int maxRaidWaves = 4;

	private int currentRaidWaves;

	private bool raidTriggered;

	private bool raidActive;

	[Tooltip("Baskında toplam kaç dalga gelsin (0 = sınırsız)")]
	public int raidMaxWaves = 4;

	[SyncVar]
	public bool isRaidNight;

	private bool wasNight;

	private readonly List<GameObject> ambientZombies = new List<GameObject>();

	private readonly List<GameObject> huntZombies = new List<GameObject>();

	private readonly Dictionary<GameObject, float> despawnTimers = new Dictionary<GameObject, float>();

	private SafeZone[] safeZones;

	private ZombieZone[] zones;

	private DayNightCycle cycle;

	private int huntWaveCount;

	private int currentDay = -1;

	// Deterministic spawn stream (Faz 1): sequential DuskRandom seeded from
	// ("ZombieManager", first-use day, 777). Raid rolls are pure per-day
	// functions and do NOT draw from this stream (see RollRaid).
	private DuskRandom spawnRandom;

	private bool spawnRandomReady;

	private void EnsureSpawnRandom()
	{
		if (!spawnRandomReady)
		{
			spawnRandom = new DuskRandom(DuskStreamSeed.Combine("ZombieManager", Mathf.Max(1, currentDay), 777));
			spawnRandomReady = true;
		}
	}

	private float NextSpawnFloat()
	{
		EnsureSpawnRandom();
		return spawnRandom.NextFloat();
	}

	private int NextSpawnRange(int minInclusive, int maxExclusive)
	{
		EnsureSpawnRandom();
		return spawnRandom.Range(minInclusive, maxExclusive);
	}

	private float NextSpawnRange(float minInclusive, float maxExclusive)
	{
		EnsureSpawnRandom();
		return spawnRandom.Range(minInclusive, maxExclusive);
	}

	private Vector2 NextSpawnInsideCircle(float radius)
	{
		EnsureSpawnRandom();
		Vector2Like point = spawnRandom.NextInsideUnitCircle();
		return new Vector2(point.X, point.Y) * radius;
	}

	private float spawnTimer;

	private float maintenanceTimer;

	private float huntCooldown;

	private bool wasOutside;

	public bool NetworkisRaidNight
	{
		get
		{
			return isRaidNight;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isRaidNight, 1uL, null);
		}
	}

	private void Awake()
	{
		Instance = this;
	}

	public override void OnStartServer()
	{
		safeZones = Object.FindObjectsByType<SafeZone>();
		zones = Object.FindObjectsByType<ZombieZone>();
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
		if (cycle == null)
		{
			return;
		}
		if (cycle.dayCount != currentDay)
		{
			bool num = currentDay < 0;
			currentDay = cycle.dayCount;
			RollRaid();
			if (!num)
			{
				ResetForNewDay();
			}
		}
		raidActive = false;
		if (isRaidNight && cycle.isNight)
		{
			float dayRatio = cycle.DayRatio;
			float num2 = (cycle.timeOfDay - dayRatio) / Mathf.Max(0.01f, 1f - dayRatio);
			raidActive = num2 >= raidStartTime;
			if (raidActive && !raidTriggered)
			{
				raidTriggered = true;
				WakeAllPlayers();
				RpcRaidStarted();
			}
		}
		else
		{
			raidTriggered = false;
		}
		wasNight = cycle.isNight;
		maintenanceTimer += Time.deltaTime;
		if (maintenanceTimer >= 1f)
		{
			if (AnomalyManager.Instance != null && AnomalyManager.Instance.IsActive(AnomalyManager.Anomaly.OluSessizlik))
			{
				ClearList(ambientZombies);
				ClearList(huntZombies);
				ZombieZone[] array = zones;
				foreach (ZombieZone zombieZone in array)
				{
					if (zombieZone != null)
					{
						DespawnZone(zombieZone);
					}
				}
			}
			maintenanceTimer = 0f;
			MaintainList(ambientZombies);
			MaintainList(huntZombies);
			MaintainZones();
		}
		bool flag = nightHuntEnabled && cycle.isNight && (AnyPlayerOutside() || raidActive);
		if (flag)
		{
			if (!wasOutside)
			{
				huntCooldown = firstWaveDelay;
			}
			huntCooldown -= Time.deltaTime;
			if (huntCooldown <= 0f && (!raidActive || huntWaveCount < currentRaidWaves))
			{
				SendHuntWave();
				huntCooldown = (raidActive ? raidWaveInterval : huntInterval);
			}
		}
		else
		{
			huntCooldown = firstWaveDelay;
			huntWaveCount = 0;
		}
		wasOutside = flag;
		if (raidActive || currentDay < ambientStartDay)
		{
			return;
		}
		spawnTimer += Time.deltaTime;
		if (spawnTimer < spawnInterval)
		{
			return;
		}
		spawnTimer = 0f;
		int num3 = GetAmbientTarget() - ambientZombies.Count;
		if (num3 > 0 && TotalZombies() < zombieCap)
		{
			int num4 = Mathf.Min(num3, maxSpawnPerTick);
			for (int j = 0; j < num4; j++)
			{
				TrySpawnAmbient();
			}
		}
	}

	[Server]
	private void SendHuntWave()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ZombieManager::SendHuntWave()' called when server was not active");
			return;
		}
		for (int num = huntZombies.Count - 1; num >= 0; num--)
		{
			if (huntZombies[num] == null)
			{
				huntZombies.RemoveAt(num);
			}
		}
		if (huntZombies.Count >= huntCap || TotalZombies() >= zombieCap)
		{
			return;
		}
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (value.identity == null)
			{
				continue;
			}
			Transform transform = value.identity.transform;
			float num2 = 1f;
			if (raidActive)
			{
				if (BaseArea.AnyDefined && BaseArea.DistanceToNearest(transform.position) > raidFreeRoamDistance)
				{
					num2 = 1.5f;
				}
			}
			else if (IsNearBase(transform.position))
			{
				continue;
			}
			int num3 = ((!raidActive || raidWaveCounts == null || raidWaveCounts.Length == 0) ? ((huntWaveCount == 0) ? huntPerWave : huntPerWaveAfter) : raidWaveCounts[Mathf.Min(huntWaveCount, raidWaveCounts.Length - 1)]);
			num3 = Mathf.RoundToInt((float)num3 * num2 * NextSpawnRange(0.8f, 1.3f));
			for (int i = 0; i < num3; i++)
			{
				if (huntZombies.Count >= huntCap || TotalZombies() >= zombieCap)
				{
					return;
				}
				GameObject gameObject = SpawnNear(transform, aggressive: true, anyDirection: true);
				if (gameObject != null)
				{
					huntZombies.Add(gameObject);
				}
			}
		}
		huntWaveCount++;
	}

	private void RollRaid()
	{
		if (currentDay < firstRaidDay)
		{
			NetworkisRaidNight = false;
		}
		else if (currentDay == firstRaidDay)
		{
			NetworkisRaidNight = true;
		}
		else
		{
			// Pure per-day roll: reloading on the same day reproduces the same raid night.
			NetworkisRaidNight = new DuskRandom(DuskStreamSeed.Combine("ZombieManager:Raid", currentDay, 0)).Range(0, 100) < raidChance;
		}
		currentRaidWaves = new DuskRandom(DuskStreamSeed.Combine("ZombieManager:RaidWaves", currentDay, 0)).Range(minRaidWaves, maxRaidWaves + 1);
	}

	private int GetAmbientTarget()
	{
		int num = (cycle.isNight ? nightBaseZombies : dayBaseZombies) + Mathf.RoundToInt(zombiesPerDay * (float)(currentDay - 1));
		if (cycle.isNight && isRaidNight)
		{
			num = Mathf.RoundToInt((float)num * raidMultiplier);
		}
		if (cycle.isNight && AnyPlayerOutside())
		{
			num = Mathf.RoundToInt((float)num * outsideNightMultiplier);
		}
		float num2 = 1f;
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (!(value.identity == null))
			{
				ZombieRegion at = ZombieRegion.GetAt(value.identity.transform.position);
				if (at != null && at.densityMultiplier > num2)
				{
					num2 = at.densityMultiplier;
				}
			}
		}
		num = Mathf.RoundToInt((float)num * num2);
		if (AnomalyManager.Instance != null)
		{
			num = Mathf.RoundToInt((float)num * AnomalyManager.Instance.ZombieMultiplier);
		}
		return Mathf.Min(num, zombieCap);
	}

	private bool AnyPlayerOutside()
	{
		if (!BaseArea.AnyDefined)
		{
			return false;
		}
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (!(value.identity == null) && !IsNearBase(value.identity.transform.position))
			{
				return true;
			}
		}
		return false;
	}

	private int TotalZombies()
	{
		int num = ambientZombies.Count + huntZombies.Count;
		ZombieZone[] array = zones;
		foreach (ZombieZone zombieZone in array)
		{
			if (zombieZone != null)
			{
				num += zombieZone.spawned.Count;
			}
		}
		return num;
	}

	private void ResetForNewDay()
	{
		ClearList(ambientZombies);
		ClearList(huntZombies);
		ZombieZone[] array = zones;
		foreach (ZombieZone zombieZone in array)
		{
			if (!(zombieZone == null))
			{
				DespawnZone(zombieZone);
				zombieZone.spawnedOnDay = -1;
			}
		}
	}

	private void MaintainZones()
	{
		bool flag = AnomalyManager.Instance != null && AnomalyManager.Instance.IsActive(AnomalyManager.Anomaly.OluSessizlik);
		if (zones == null)
		{
			return;
		}
		ZombieZone[] array = zones;
		foreach (ZombieZone zombieZone in array)
		{
			if (zombieZone == null)
			{
				continue;
			}
			for (int num = zombieZone.spawned.Count - 1; num >= 0; num--)
			{
				if (zombieZone.spawned[num] == null)
				{
					zombieZone.spawned.RemoveAt(num);
				}
			}
			if (currentDay < zombieZone.activeFromDay)
			{
				if (zombieZone.spawned.Count > 0)
				{
					DespawnZone(zombieZone);
				}
				continue;
			}
			if (DistanceToNearestPlayer(zombieZone.transform.position) <= zombieZone.triggerRadius && zombieZone.spawnedOnDay != currentDay && TotalZombies() < zombieCap)
			{
				SpawnZone(zombieZone);
				if (zombieZone.spawned.Count > 0)
				{
					zombieZone.spawnedOnDay = currentDay;
				}
			}
			if (zombieZone.spawnedOnDay != currentDay && TotalZombies() < zombieCap && !flag)
			{
				MaintainList(zombieZone.spawned);
			}
		}
	}

	private void SpawnZone(ZombieZone zone)
	{
		int num = NextSpawnRange(zone.minZombies, zone.maxZombies + 1);
		if (num <= 0 || IsInSafeZone(zone.transform.position) || BaseArea.IsInside(zone.transform.position) || SafeZoneGraph.IsSafe(zone.transform.position))
		{
			return;
		}
		float maxDistance = (zone.indoor ? 3f : 8f);
		for (int i = 0; i < num; i++)
		{
			if (TotalZombies() >= zombieCap)
			{
				break;
			}
			for (int j = 0; j < 10; j++)
			{
				Vector2 vector = NextSpawnInsideCircle(zone.spawnRadius);
				if (!NavMesh.SamplePosition(zone.transform.position + new Vector3(vector.x, 0f, vector.y), out var hit, maxDistance, -1) || IsVisibleToAnyPlayer(hit.position))
				{
					continue;
				}
				GameObject gameObject = SpawnAt(hit.position, forceAggressive: false, ZombieRegion.GetAt(hit.position));
				if (gameObject != null)
				{
					zone.spawned.Add(gameObject);
					ZombieAI componentInChildren = gameObject.GetComponentInChildren<ZombieAI>();
					if (componentInChildren != null)
					{
						componentInChildren.deaf = true;
					}
				}
				break;
			}
		}
	}

	private void DespawnZone(ZombieZone zone)
	{
		for (int num = zone.spawned.Count - 1; num >= 0; num--)
		{
			GameObject gameObject = zone.spawned[num];
			if (gameObject == null)
			{
				zone.spawned.RemoveAt(num);
			}
			else if (IsProtected(gameObject))
			{
				zone.spawned.RemoveAt(num);
				ambientZombies.Add(gameObject);
			}
			else
			{
				zone.spawned.RemoveAt(num);
				NetworkServer.Destroy(gameObject);
			}
		}
	}

	private void TrySpawnAmbient()
	{
		List<Transform> list = new List<Transform>();
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (value.identity != null)
			{
				list.Add(value.identity.transform);
			}
		}
		if (list.Count != 0)
		{
			Transform transform = list[NextSpawnRange(0, list.Count)];
			bool aggressive = aggressiveOutsideAtNight && cycle.isNight && !IsNearBase(transform.position);
			GameObject gameObject = SpawnNear(transform, aggressive, anyDirection: true);
			if (gameObject != null)
			{
				ambientZombies.Add(gameObject);
			}
		}
	}

	private GameObject SpawnNear(Transform player, bool aggressive, bool anyDirection = false)
	{
		Vector3 eye = player.position + Vector3.up * 1.6f;
		bool flag = anyDirection && NextSpawnFloat() < frontSpawnChance;
		for (int i = 0; i < 2; i++)
		{
			bool flag2 = flag && i == 0;
			for (int j = 0; j < 12; j++)
			{
				float y = ((!flag2) ? NextSpawnRange(minAngleBehind, 360f - minAngleBehind) : NextSpawnRange(0f - minAngleBehind, minAngleBehind));
				Vector3 vector = Quaternion.Euler(0f, y, 0f) * player.forward;
				float num = (flag2 ? NextSpawnRange(frontMinDistance, maxSpawnDistance) : NextSpawnRange(minSpawnDistance, maxSpawnDistance));
				if (!NavMesh.SamplePosition(player.position + vector * num, out var hit, 8f, -1))
				{
					continue;
				}
				Vector3 position = hit.position;
				if (!IsInSafeZone(position) && !BaseArea.IsInside(position) && !SafeZoneGraph.IsSafe(position) && !(DistanceToNearestPlayer(position) < minSpawnDistance))
				{
					ZombieRegion at = ZombieRegion.GetAt(position);
					if ((!(at != null) || currentDay >= at.activeFromDay) && (!flag2 || !(num < frontSafeDistance) || IsHiddenFrom(eye, position)))
					{
						return SpawnAt(position, aggressive, at);
					}
				}
			}
		}
		return null;
	}

	private bool IsHiddenFrom(Vector3 eye, Vector3 pos)
	{
		Vector3 vector = pos + Vector3.up * 1f - eye;
		float magnitude = vector.magnitude;
		if (magnitude < 0.1f)
		{
			return false;
		}
		return Physics.Raycast(eye, vector / magnitude, magnitude, occlusionMask, QueryTriggerInteraction.Ignore);
	}

	private void MaintainList(List<GameObject> list)
	{
		for (int num = list.Count - 1; num >= 0; num--)
		{
			GameObject gameObject = list[num];
			if (gameObject == null)
			{
				list.RemoveAt(num);
			}
			else if (IsProtected(gameObject))
			{
				idleTimers.Remove(gameObject);
				despawnTimers.Remove(gameObject);
			}
			else if (DistanceToNearestPlayer(gameObject.transform.position) > despawnDistance)
			{
				despawnTimers.TryGetValue(gameObject, out var value);
				value++;
				if (value >= despawnDelay)
				{
					RemoveZombie(list, num, gameObject);
				}
				else
				{
					despawnTimers[gameObject] = value;
				}
			}
			else
			{
				despawnTimers.Remove(gameObject);
				idleTimers.TryGetValue(gameObject, out var value2);
				value2++;
				if (value2 >= idleLifetime)
				{
					RemoveZombie(list, num, gameObject);
				}
				else
				{
					idleTimers[gameObject] = value2;
				}
			}
		}
	}

	private void RemoveZombie(List<GameObject> list, int index, GameObject z)
	{
		despawnTimers.Remove(z);
		idleTimers.Remove(z);
		list.RemoveAt(index);
		NetworkServer.Destroy(z);
	}

	private bool IsProtected(GameObject z)
	{
		if (z == null)
		{
			return false;
		}
		ZombieAI componentInChildren = z.GetComponentInChildren<ZombieAI>();
		if (componentInChildren != null && componentInChildren.IsEngaged)
		{
			return true;
		}
		return IsVisibleToAnyPlayer(z.transform.position);
	}

	private bool IsVisibleToAnyPlayer(Vector3 pos)
	{
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (value.identity == null)
			{
				continue;
			}
			Transform transform = value.identity.transform;
			Vector3 to = pos - transform.position;
			if (!(to.magnitude > visibleDistance) && !(Vector3.Angle(transform.forward, to) > visibleAngle * 0.5f))
			{
				Vector3 start = transform.position + Vector3.up * 1.6f;
				Vector3 end = pos + Vector3.up * 1f;
				if (!Physics.Linecast(start, end, out var hitInfo, visionMask, QueryTriggerInteraction.Ignore) || !(hitInfo.collider.GetComponentInParent<ZombieAI>() == null))
				{
					return true;
				}
			}
		}
		return false;
	}

	private void ClearList(List<GameObject> list)
	{
		for (int num = list.Count - 1; num >= 0; num--)
		{
			GameObject gameObject = list[num];
			if (gameObject == null)
			{
				list.RemoveAt(num);
			}
			else if (!IsProtected(gameObject))
			{
				despawnTimers.Remove(gameObject);
				idleTimers.Remove(gameObject);
				list.RemoveAt(num);
				NetworkServer.Destroy(gameObject);
			}
		}
	}

	private GameObject SpawnAt(Vector3 pos, bool forceAggressive = false, ZombieRegion region = null)
	{
		GameObject gameObject = ChooseType(region);
		if (gameObject == null)
		{
			return null;
		}
		GameObject gameObject2 = Object.Instantiate(gameObject, pos, Quaternion.Euler(0f, NextSpawnRange(0f, 360f), 0f));
		bool flag = AnomalyManager.Instance != null && AnomalyManager.Instance.IsActive(AnomalyManager.Anomaly.KizilGun);
		if (forceAggressive | flag)
		{
			SetAggressive(gameObject2);
		}
		if (flag)
		{
			ZombieAI componentInChildren = gameObject2.GetComponentInChildren<ZombieAI>();
			if (componentInChildren != null)
			{
				componentInChildren.ApplyRedDay(1.35f, 1.5f);
			}
			ZombieHealth componentInChildren2 = gameObject2.GetComponentInChildren<ZombieHealth>();
			if (componentInChildren2 != null)
			{
				componentInChildren2.maxHealth *= 1.6f;
				componentInChildren2.NetworkcurrentHealth = componentInChildren2.maxHealth;
			}
		}
		NetworkServer.Spawn(gameObject2);
		return gameObject2;
	}

	private GameObject ChooseType(ZombieRegion region = null)
	{
		int num = ((region != null) ? region.fastBonus : 0);
		int num2 = ((region != null) ? region.tankBonus : 0);
		int num3 = Mathf.Min(fastChance + currentDay + num, 60);
		int num4 = Mathf.Min(tankChance + currentDay / 2 + num2, 45);
		int num5 = NextSpawnRange(0, 100);
		if (num5 < num4)
		{
			return zombieTank;
		}
		if (num5 < num4 + num3)
		{
			return zombieFast;
		}
		return zombieNormal;
	}

	private bool SetAggressive(GameObject z)
	{
		if (z == null)
		{
			return false;
		}
		ZombieAI componentInChildren = z.GetComponentInChildren<ZombieAI>();
		if (componentInChildren == null)
		{
			return false;
		}
		componentInChildren.alwaysKnowsPlayer = true;
		return true;
	}

	[Server]
	private void MakeAllAggressive()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ZombieManager::MakeAllAggressive()' called when server was not active");
			return;
		}
		foreach (GameObject ambientZombie in ambientZombies)
		{
			SetAggressive(ambientZombie);
		}
		foreach (GameObject huntZombie in huntZombies)
		{
			SetAggressive(huntZombie);
		}
		ZombieZone[] array = zones;
		foreach (ZombieZone zombieZone in array)
		{
			if (zombieZone == null)
			{
				continue;
			}
			foreach (GameObject item in zombieZone.spawned)
			{
				SetAggressive(item);
			}
		}
	}

	private bool IsInSafeZone(Vector3 pos)
	{
		if (safeZones == null)
		{
			return false;
		}
		SafeZone[] array = safeZones;
		foreach (SafeZone safeZone in array)
		{
			if (!(safeZone == null) && safeZone.Contains(pos, currentDay))
			{
				return true;
			}
		}
		return false;
	}

	private bool IsNearBase(Vector3 pos)
	{
		if (SafeZoneGraph.IsSafe(pos))
		{
			return true;
		}
		if (!BaseArea.AnyDefined)
		{
			return true;
		}
		return BaseArea.IsInside(pos);
	}

	private float DistanceToNearestPlayer(Vector3 pos)
	{
		float num = float.MaxValue;
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (!(value.identity == null))
			{
				float num2 = Vector3.Distance(pos, value.identity.transform.position);
				if (num2 < num)
				{
					num = num2;
				}
			}
		}
		return num;
	}

	[ClientRpc]
	private void RpcRaidWarning()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendRPCInternal("System.Void ZombieManager::RpcRaidWarning()", 316756935, writer, 0, includeOwner: true);
		NetworkWriterPool.Return(writer);
	}

	[ClientRpc]
	private void RpcRaidStarted()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendRPCInternal("System.Void ZombieManager::RpcRaidStarted()", 1331056122, writer, 0, includeOwner: true);
		NetworkWriterPool.Return(writer);
	}

	private void HideAlert()
	{
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (!(canvas == null))
		{
			Transform transform = canvas.transform.Find("AlertText");
			if (transform != null)
			{
				transform.gameObject.SetActive(value: false);
			}
		}
	}

	[Server]
	private void WakeAllPlayers()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ZombieManager::WakeAllPlayers()' called when server was not active");
			return;
		}
		PlayerSleep[] array = Object.FindObjectsByType<PlayerSleep>();
		foreach (PlayerSleep playerSleep in array)
		{
			if (playerSleep != null)
			{
				playerSleep.ForceWake();
			}
		}
	}

	public bool IsRaidActive()
	{
		return raidActive;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_RpcRaidWarning()
	{
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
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
				component.text = "<color=#ff4444>BASKIN GECESİ</color>\nBu gece hepsi gelecek.";
				component.gameObject.SetActive(value: true);
				CancelInvoke("HideAlert");
				Invoke("HideAlert", 6f);
			}
		}
	}

	protected static void InvokeUserCode_RpcRaidWarning(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("RPC RpcRaidWarning called on server.");
		}
		else
		{
			((ZombieManager)obj).UserCode_RpcRaidWarning();
		}
	}

	protected void UserCode_RpcRaidStarted()
	{
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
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
				component.text = "<color=#ff4444>GELİYORLAR</color>";
				component.gameObject.SetActive(value: true);
				CancelInvoke("HideAlert");
				Invoke("HideAlert", 5f);
			}
		}
	}

	protected static void InvokeUserCode_RpcRaidStarted(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("RPC RpcRaidStarted called on server.");
		}
		else
		{
			((ZombieManager)obj).UserCode_RpcRaidStarted();
		}
	}

	static ZombieManager()
	{
		RemoteProcedureCalls.RegisterRpc(typeof(ZombieManager), "System.Void ZombieManager::RpcRaidWarning()", InvokeUserCode_RpcRaidWarning);
		RemoteProcedureCalls.RegisterRpc(typeof(ZombieManager), "System.Void ZombieManager::RpcRaidStarted()", InvokeUserCode_RpcRaidStarted);
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteBool(isRaidNight);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isRaidNight);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isRaidNight, null, reader.ReadBool());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isRaidNight, null, reader.ReadBool());
		}
	}
}
