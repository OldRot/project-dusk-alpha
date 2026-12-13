using System;
using System.Runtime.InteropServices;
using DuskCore.Math;
using Mirror;
using UnityEngine;

public class RainManager : NetworkBehaviour
{
	public static RainManager Instance;

	// Deterministic weather stream (Faz 1): sequential durations/stages/wind.
	// Acid-day rolls are pure per-day functions and do not draw from this stream.
	private DuskRandom weatherRandom;

	private bool weatherRandomReady;

	private float NextWeatherRange(float minInclusive, float maxExclusive)
	{
		if (!weatherRandomReady)
		{
			weatherRandom = new DuskRandom(DuskStreamSeed.Combine("RainManager", 1, 4242));
			weatherRandomReady = true;
		}
		return weatherRandom.Range(minInclusive, maxExclusive);
	}

	private static bool RollAcidForDay(int day, int acidChance)
	{
		return day >= 0 && new DuskRandom(DuskStreamSeed.Combine("RainManager:Acid", day, 0)).Range(0, 100) < acidChance;
	}

	[Header("Zamanlama (saniye)")]
	public float minDryTime = 300f;

	public float maxDryTime = 900f;

	public float minRainTime = 150f;

	public float maxRainTime = 420f;

	[Header("Bulutlanma")]
	[Tooltip("Yağmurdan kaç saniye önce bulutlanmaya başlasın")]
	public float buildupTime = 70f;

	[Tooltip("Yağmur bitince kaç saniyede açılsın")]
	public float clearTime = 90f;

	[Header("Kademeler")]
	[Tooltip("0=sadece bulut, 1=çiseleme, 2=normal, 3=sağanak")]
	public float[] stageStrength = new float[4] { 0f, 0.25f, 0.6f, 1f };

	[Header("Su Birikmesi")]
	[Tooltip("Yağmurda birikme hızı (saniyede)")]
	public float wetSpeed = 0.015f;

	[Tooltip("Yağmur bitince kuruma hızı")]
	public float drySpeed = 0.006f;

	[SyncVar]
	public float wetness;

	[Tooltip("Her kademenin seçilme ağırlığı")]
	public float[] stageWeight = new float[4] { 1f, 1f, 1f, 1f };

	[Tooltip("Her kademenin ortamı karartma miktarı")]
	public float[] stageDarkness = new float[4] { 0.08f, 0.12f, 0.25f, 0.8f };

	[Header("Asit Yağmuru")]
	public int acidStartDay = 30;

	[Range(0f, 100f)]
	public int acidChance = 50;

	[Tooltip("acidStartDay geldiğinde o gün mutlaka asit yağmuru yağsın")]
	public bool forceAcidOnStartDay = true;

	private int forcedDay = -1;

	[SyncVar]
	public float redBlend;

	[SyncVar]
	public float acidBlend;

	public float acidFadeSpeed = 0.12f;

	[SyncVar]
	public bool isAcid;

	[SyncVar]
	public float darkness;

	[SyncVar]
	public Vector2 windDir = Vector2.right;

	private float targetDarkness;

	[SyncVar]
	public int stage;

	[SyncVar]
	public float cloudiness;

	private float targetCloudiness;

	private bool building;

	[Tooltip("Başlama/bitme geçiş hızı (saniyede)")]
	public float fadeSpeed = 0.12f;

	[SyncVar]
	public bool isRaining;

	[SyncVar(hook = "OnIntensityChanged")]
	public float intensity;

	private float targetIntensity;

	private float timer;

	public Action<float, float> _Mirror_SyncVarHookDelegate_intensity;

	public float TimerValue => timer;

	public float Intensity => intensity;

	public float Networkwetness
	{
		get
		{
			return wetness;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref wetness, 1uL, null);
		}
	}

	public float NetworkredBlend
	{
		get
		{
			return redBlend;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref redBlend, 2uL, null);
		}
	}

	public float NetworkacidBlend
	{
		get
		{
			return acidBlend;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref acidBlend, 4uL, null);
		}
	}

	public bool NetworkisAcid
	{
		get
		{
			return isAcid;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isAcid, 8uL, null);
		}
	}

	public float Networkdarkness
	{
		get
		{
			return darkness;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref darkness, 16uL, null);
		}
	}

	public Vector2 NetworkwindDir
	{
		get
		{
			return windDir;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref windDir, 32uL, null);
		}
	}

	public int Networkstage
	{
		get
		{
			return stage;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref stage, 64uL, null);
		}
	}

	public float Networkcloudiness
	{
		get
		{
			return cloudiness;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref cloudiness, 128uL, null);
		}
	}

	public bool NetworkisRaining
	{
		get
		{
			return isRaining;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isRaining, 256uL, null);
		}
	}

	public float Networkintensity
	{
		get
		{
			return intensity;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref intensity, 512uL, _Mirror_SyncVarHookDelegate_intensity);
		}
	}

	private void Awake()
	{
		Instance = this;
		syncInterval = 0.25f;
	}

	public override void OnStartServer()
	{
		NetworkisRaining = false;
		Networkintensity = 0f;
		targetIntensity = 0f;
		timer = NextWeatherRange(minDryTime, maxDryTime);
		Networkcloudiness = 0f;
		targetCloudiness = 0f;
		building = false;
		Networkdarkness = 0f;
		targetDarkness = 0f;
		Networkwetness = 0f;
		NetworkisAcid = false;
	}

	private void Update()
	{
		if (!base.isServer)
		{
			return;
		}
		int num = ((!(DayNightCycle.Instance != null)) ? 1 : DayNightCycle.Instance.dayCount);
		AnomalyManager instance = AnomalyManager.Instance;
		bool flag = instance != null && instance.IsActive(AnomalyManager.Anomaly.RadyasyonRuzgari);
		bool flag2 = instance != null && instance.IsActive(AnomalyManager.Anomaly.KizilGun);
		bool num2 = instance != null && instance.IsActive(AnomalyManager.Anomaly.Firtina);
		if (flag2 && (!forceAcidOnStartDay || num != acidStartDay))
		{
			NetworkisAcid = false;
		}
		if (num2 && !isRaining)
		{
			StartRain();
			Networkstage = 3;
			targetIntensity = 1f;
			timer = Mathf.Max(timer, 60f);
		}
		if (forceAcidOnStartDay && num == acidStartDay && forcedDay != num)
		{
			forcedDay = num;
			if (isRaining && !isAcid)
			{
				StopRain();
			}
			StartRain();
			NetworkisAcid = true;
			Networkstage = 3;
			targetIntensity = 1f;
		}
		timer -= Time.deltaTime;
		if (!isRaining && !building && timer <= buildupTime)
		{
			building = true;
			targetCloudiness = 0.5f;
			targetDarkness = 0.1f;
			int num3 = ((!(DayNightCycle.Instance != null)) ? 1 : DayNightCycle.Instance.dayCount);
			NetworkisAcid = num3 >= acidStartDay && RollAcidForDay(num3, acidChance);
		}
		if (timer <= 0f)
		{
			if (isRaining)
			{
				StopRain();
			}
			else
			{
				StartRain();
			}
		}
		float num4 = ((isRaining || building) ? (1f / Mathf.Max(1f, buildupTime)) : (1f / Mathf.Max(1f, clearTime)));
		Networkcloudiness = Mathf.MoveTowards(cloudiness, targetCloudiness, num4 * Time.deltaTime);
		Networkdarkness = Mathf.MoveTowards(darkness, targetDarkness, num4 * Time.deltaTime);
		Networkintensity = Mathf.MoveTowards(intensity, targetIntensity, fadeSpeed * Time.deltaTime);
		float num5 = (isRaining ? intensity : 0f);
		float num6 = ((num5 > wetness) ? (wetSpeed * intensity) : drySpeed);
		Networkwetness = Mathf.MoveTowards(wetness, num5, num6 * Time.deltaTime);
		bool flag3 = isAcid || (flag && !flag2);
		NetworkacidBlend = Mathf.MoveTowards(acidBlend, flag3 ? 1f : 0f, acidFadeSpeed * Time.deltaTime);
		bool flag4 = instance != null && instance.IsActive(AnomalyManager.Anomaly.KizilGun);
		NetworkredBlend = Mathf.MoveTowards(redBlend, flag4 ? 1f : 0f, acidFadeSpeed * Time.deltaTime);
	}

	[Server]
	public void StartRain()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void RainManager::StartRain()' called when server was not active");
			return;
		}
		NetworkisRaining = true;
		building = false;
		targetCloudiness = 1f;
		Networkstage = PickStage();
		int num = Mathf.Clamp(stage, 0, stageStrength.Length - 1);
		targetIntensity = stageStrength[num];
		int num2 = Mathf.Clamp(stage, 0, stageDarkness.Length - 1);
		targetDarkness = stageDarkness[num2];
		string text = "";
		float[] array = stageStrength;
		foreach (float num3 in array)
		{
			text = text + num3.ToString("F2") + " ";
		}
		int num4 = ((!(DayNightCycle.Instance != null)) ? 1 : DayNightCycle.Instance.dayCount);
		AnomalyManager instance = AnomalyManager.Instance;
		bool flag = instance != null && instance.IsActive(AnomalyManager.Anomaly.RadyasyonRuzgari);
		bool flag2 = instance != null && instance.IsActive(AnomalyManager.Anomaly.KizilGun);
		bool flag3 = forceAcidOnStartDay && num4 == acidStartDay;
		NetworkisAcid = flag3 || (!flag2 && (flag || (num4 >= acidStartDay && RollAcidForDay(num4, acidChance))));
		timer = NextWeatherRange(minRainTime, maxRainTime);
		float num5 = NextWeatherRange(0f, 360f);
		NetworkwindDir = new Vector2(Mathf.Cos(num5 * (MathF.PI / 180f)), Mathf.Sin(num5 * (MathF.PI / 180f)));
	}

	[Server]
	private int PickStage()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Int32 RainManager::PickStage()' called when server was not active");
			return default;
		}
		if (stageWeight == null || stageWeight.Length == 0)
		{
			return 0;
		}
		float num = 0f;
		float[] array = stageWeight;
		foreach (float b in array)
		{
			num += Mathf.Max(0f, b);
		}
		if (num <= 0f)
		{
			return 0;
		}
		float num2 = NextWeatherRange(0f, num);
		float num3 = 0f;
		for (int j = 0; j < stageWeight.Length; j++)
		{
			num3 += Mathf.Max(0f, stageWeight[j]);
			if (num2 <= num3)
			{
				return j;
			}
		}
		return stageWeight.Length - 1;
	}

	[Server]
	public void StopRain()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void RainManager::StopRain()' called when server was not active");
			return;
		}
		NetworkisRaining = false;
		building = false;
		Networkstage = 0;
		targetCloudiness = 0f;
		targetDarkness = 0f;
		targetIntensity = 0f;
		timer = NextWeatherRange(minDryTime, maxDryTime);
		NetworkisAcid = false;
	}

	[Server]
	public void LoadState(bool raining, bool acid, int st, float inten, float cloud, float wet, float dark, float t)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void RainManager::LoadState(System.Boolean,System.Boolean,System.Int32,System.Single,System.Single,System.Single,System.Single,System.Single)' called when server was not active");
			return;
		}
		NetworkisRaining = raining;
		NetworkisAcid = acid;
		Networkstage = st;
		Networkintensity = inten;
		Networkcloudiness = cloud;
		Networkwetness = wet;
		Networkdarkness = dark;
		targetIntensity = inten;
		targetCloudiness = cloud;
		targetDarkness = dark;
		building = false;
		timer = t;
	}

	private void OnIntensityChanged(float oldValue, float newValue)
	{
	}

	public RainManager()
	{
		_Mirror_SyncVarHookDelegate_intensity = OnIntensityChanged;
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
			writer.WriteFloat(wetness);
			writer.WriteFloat(redBlend);
			writer.WriteFloat(acidBlend);
			writer.WriteBool(isAcid);
			writer.WriteFloat(darkness);
			writer.WriteVector2(windDir);
			writer.WriteVarInt(stage);
			writer.WriteFloat(cloudiness);
			writer.WriteBool(isRaining);
			writer.WriteFloat(intensity);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteFloat(wetness);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteFloat(redBlend);
		}
		if ((syncVarDirtyBits & 4L) != 0L)
		{
			writer.WriteFloat(acidBlend);
		}
		if ((syncVarDirtyBits & 8L) != 0L)
		{
			writer.WriteBool(isAcid);
		}
		if ((syncVarDirtyBits & 0x10L) != 0L)
		{
			writer.WriteFloat(darkness);
		}
		if ((syncVarDirtyBits & 0x20L) != 0L)
		{
			writer.WriteVector2(windDir);
		}
		if ((syncVarDirtyBits & 0x40L) != 0L)
		{
			writer.WriteVarInt(stage);
		}
		if ((syncVarDirtyBits & 0x80L) != 0L)
		{
			writer.WriteFloat(cloudiness);
		}
		if ((syncVarDirtyBits & 0x100L) != 0L)
		{
			writer.WriteBool(isRaining);
		}
		if ((syncVarDirtyBits & 0x200L) != 0L)
		{
			writer.WriteFloat(intensity);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref wetness, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref redBlend, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref acidBlend, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref isAcid, null, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref darkness, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref windDir, null, reader.ReadVector2());
			GeneratedSyncVarDeserialize(ref stage, null, reader.ReadVarInt());
			GeneratedSyncVarDeserialize(ref cloudiness, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref isRaining, null, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref intensity, _Mirror_SyncVarHookDelegate_intensity, reader.ReadFloat());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref wetness, null, reader.ReadFloat());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref redBlend, null, reader.ReadFloat());
		}
		if ((num & 4L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref acidBlend, null, reader.ReadFloat());
		}
		if ((num & 8L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isAcid, null, reader.ReadBool());
		}
		if ((num & 0x10L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref darkness, null, reader.ReadFloat());
		}
		if ((num & 0x20L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref windDir, null, reader.ReadVector2());
		}
		if ((num & 0x40L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref stage, null, reader.ReadVarInt());
		}
		if ((num & 0x80L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref cloudiness, null, reader.ReadFloat());
		}
		if ((num & 0x100L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isRaining, null, reader.ReadBool());
		}
		if ((num & 0x200L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref intensity, _Mirror_SyncVarHookDelegate_intensity, reader.ReadFloat());
		}
	}
}
