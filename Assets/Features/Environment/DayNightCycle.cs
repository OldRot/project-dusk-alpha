using System;
using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering;

public class DayNightCycle : NetworkBehaviour
{
	[Header("Süre Ayarları (saniye)")]
	public float dayLength = 300f;

	public float nightLength = 180f;

	[Header("Güneş")]
	public Light sunLight;

	public float dayIntensity = 1f;

	public float nightIntensity = 0.05f;

	[Header("Geçiş")]
	[Tooltip("Gecenin başlangıcını kaydırır. Pozitif = gece daha geç başlar")]
	[Range(-0.1f, 0.1f)]
	public float nightStartOffset;

	[Header("Ortam Işığı")]
	public Color dayAmbient = new Color(0.48f, 0.52f, 0.58f);

	public Color nightAmbient = new Color(0.16f, 0.16f, 0.16f);

	[Header("Sis")]
	public bool controlFog = true;

	public Color dayFog = new Color(0.42f, 0.47f, 0.55f);

	public Color nightFog = new Color(0.06f, 0.06f, 0.06f);

	[Header("Hava Durumu Etkisi")]
	[Tooltip("Tam bulutluyken güneş ne kadar sönsün")]
	public Color cloudFogColor = new Color(0.42f, 0.45f, 0.5f);

	[Tooltip("Kapalı havada ortam ışığı rengi")]
	public Color overcastAmbient = new Color(0.62f, 0.64f, 0.7f);

	[Header("Gökyüzü")]
	[Tooltip("Skybox'ın normal parlaklığı")]
	public float defaultSkyExposure = 1.3f;

	[Tooltip("Tam bulutluyken parlaklık çarpanı")]
	[Range(0.2f, 1f)]
	public float cloudSkyDim = 0.8f;

	[Tooltip("Güneş diskinin normal boyutu")]
	public float defaultSunSize = 0.04f;

	[Header("Gökyüzü Materyalleri")]
	public Material clearSkybox;

	[Tooltip("Gökyüzü, bulut renginin kaç katı olsun (doku ortalamasını telafi eder)")]
	[Range(0.5f, 1.2f)]
	public float skyToCloudRatio = 0.82f;

	private bool overcastActive;

	[Header("Kapalı Gökyüzü")]
	public Color defaultSkyTint = new Color(0.5f, 0.5f, 0.5f);

	public float defaultAtmosphere = 1f;

	[Tooltip("Kapalı havada gökyüzü rengi")]
	public Color overcastSkyColor = new Color(0.54f, 0.55f, 0.57f);

	[Header("Sis Günü")]
	public float sisGunuStart = 3f;

	public float sisGunuEnd = 35f;

	public float sisGunuFadeSpeed = 0.08f;

	[Tooltip("Skybox'ın normal gökyüzü rengine yakın bir ton")]
	public Color normalSkyColor = new Color(0.45f, 0.6f, 0.78f);

	[Tooltip("Uyurken zaman kaç kat hızlı aksın")]
	public float sleepTimeScale = 8f;

	[SyncVar]
	public bool anySleeping;

	private float anomalyFog;

	private Camera mainCam;

	private Material skyboxMat;

	[Tooltip("Şafak/alacakaranlık geçiş keskinliği — yüksek = daha hızlı aydınlanır")]
	[Range(1f, 12f)]
	public float dawnSharpness = 6f;

	[Tooltip("Işık eğrisi. Küçük değer = gün boyu daha aydınlık, sonda hızlı kararma")]
	[Range(0.3f, 1.5f)]
	public float lightCurve = 0.6f;

	[Header("Sis Geçişi")]
	public float fogFadeSpeed = 0.15f;

	private float fogAmount;

	private float lastNightFactor;

	private float lastDark;

	[SyncVar(hook = "OnTimeChanged")]
	public float timeOfDay;

	[SyncVar]
	public bool isNight;

	[SyncVar]
	public int dayCount = 1;

	[Tooltip("İlk gecenin süresi — oyuncu henüz yatak yapamadığı için kısa")]
	public float firstNightLength = 70f;

	public Color defaultGroundColor = new Color(0.37f, 0.35f, 0.34f);

	public Color acidTint = new Color(0.35f, 0.75f, 0.25f);

	public static DayNightCycle Instance;

	public Color acidSkyTint = new Color(0.35f, 0.62f, 0.3f);

	public Color redSkyTint = new Color(0.8f, 0.18f, 0.12f);

	private float cycleLength;

	private float dayRatio;

	public Action<float, float> _Mirror_SyncVarHookDelegate_timeOfDay;

	public float DayRatio => dayRatio;

	public bool NetworkanySleeping
	{
		get
		{
			return anySleeping;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref anySleeping, 1uL, null);
		}
	}

	public float NetworktimeOfDay
	{
		get
		{
			return timeOfDay;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref timeOfDay, 2uL, _Mirror_SyncVarHookDelegate_timeOfDay);
		}
	}

	public bool NetworkisNight
	{
		get
		{
			return isNight;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isNight, 4uL, null);
		}
	}

	public int NetworkdayCount
	{
		get
		{
			return dayCount;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref dayCount, 8uL, null);
		}
	}

	public static event Action<int> OnNewDay;

	private void Awake()
	{
		Instance = this;
		Recalculate();
		if (clearSkybox != null)
		{
			RenderSettings.skybox = clearSkybox;
		}
		skyboxMat = clearSkybox;
	}

	private void Recalculate()
	{
		float num = ((dayCount <= 1) ? firstNightLength : nightLength);
		cycleLength = Mathf.Max(1f, dayLength + num);
		dayRatio = dayLength / cycleLength;
	}

	public override void OnStartServer()
	{
		Recalculate();
		NetworktimeOfDay = 0.05f;
		NetworkdayCount = 1;
		NetworkisNight = false;
	}

	private void Update()
	{
		if (base.isServer)
		{
			float num = (anySleeping ? sleepTimeScale : 1f);
			NetworktimeOfDay = timeOfDay + Time.deltaTime * num / cycleLength;
			if (timeOfDay >= 1f)
			{
				NetworktimeOfDay = timeOfDay - 1f;
				NetworkdayCount = dayCount + 1;
				OnNewDay?.Invoke(dayCount);
			}
			NetworkisNight = timeOfDay >= dayRatio + nightStartOffset;
			Recalculate();
		}
	}

	[Server]
	public void SkipToMorning()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void DayNightCycle::SkipToMorning()' called when server was not active");
			return;
		}
		NetworkanySleeping = false;
		NetworktimeOfDay = 0f;
		NetworkisNight = false;
		NetworkdayCount = dayCount + 1;
		OnNewDay?.Invoke(dayCount);
		Recalculate();
	}

	private void OnTimeChanged(float oldTime, float newTime)
	{
		UpdateSun(newTime);
	}

	private void UpdateSun(float time)
	{
		if (sunLight == null)
		{
			return;
		}
		float x;
		float intensity;
		if (time < dayRatio)
		{
			float num = time / dayRatio;
			x = num * 180f;
			float t = Mathf.Pow(Mathf.Sin(num * MathF.PI), lightCurve);
			intensity = Mathf.Lerp(nightIntensity, dayIntensity, t);
		}
		else
		{
			float num2 = (time - dayRatio) / (1f - dayRatio);
			x = 180f + num2 * 180f;
			intensity = nightIntensity;
		}
		float num4;
		if (time < dayRatio)
		{
			float num3 = time / dayRatio;
			num4 = 1f - Mathf.Clamp01(Mathf.Sin(num3 * MathF.PI) * dawnSharpness);
		}
		else
		{
			num4 = 1f;
		}
		sunLight.transform.rotation = Quaternion.Euler(x, 170f, 0f);
		sunLight.intensity = intensity;
		RenderSettings.ambientMode = AmbientMode.Flat;
		RenderSettings.ambientLight = Color.Lerp(dayAmbient, nightAmbient, num4);
		float num5 = ((RainManager.Instance != null) ? RainManager.Instance.cloudiness : 0f);
		float num6 = ((RainManager.Instance != null) ? RainManager.Instance.darkness : 0f);
		lastNightFactor = num4;
		lastDark = num6;
		if (num5 > 0.001f)
		{
			RenderSettings.reflectionIntensity = Mathf.Lerp(1f, 0.1f, num5);
			float num7 = 1f - Mathf.Clamp01(num5 / 0.7f);
			sunLight.intensity *= num7;
			sunLight.shadowStrength = Mathf.Lerp(1f, 0f, Mathf.Clamp01(num5 / 0.5f));
			sunLight.enabled = num7 > 0.02f;
			bool flag = num5 > 0.6f;
			if (flag != overcastActive)
			{
				overcastActive = flag;
				RenderSettings.skybox = (flag ? null : clearSkybox);
				skyboxMat = (flag ? null : clearSkybox);
				DynamicGI.UpdateEnvironment();
			}
			float num8 = 1f - num4;
			RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, overcastAmbient, num5 * 0.85f * num8);
			float t2 = Mathf.Clamp01(num5 / 0.85f);
			if (skyboxMat != null)
			{
				if (skyboxMat.HasProperty("_SkyTint"))
				{
					skyboxMat.SetColor("_SkyTint", Color.Lerp(defaultSkyTint, overcastSkyColor, t2));
				}
				if (skyboxMat.HasProperty("_GroundColor"))
				{
					skyboxMat.SetColor("_GroundColor", Color.Lerp(defaultGroundColor, overcastSkyColor, t2));
				}
				if (skyboxMat.HasProperty("_Exposure"))
				{
					skyboxMat.SetFloat("_Exposure", Mathf.Lerp(defaultSkyExposure, defaultSkyExposure * cloudSkyDim, t2));
				}
			}
		}
		else
		{
			RenderSettings.reflectionIntensity = 1f;
			if (overcastActive)
			{
				overcastActive = false;
				RenderSettings.skybox = clearSkybox;
				skyboxMat = clearSkybox;
				DynamicGI.UpdateEnvironment();
				if (mainCam == null)
				{
					mainCam = Camera.main;
				}
				if (mainCam != null)
				{
					mainCam.clearFlags = CameraClearFlags.Skybox;
				}
			}
			sunLight.enabled = true;
			sunLight.shadowStrength = 1f;
			if (skyboxMat != null)
			{
				if (skyboxMat.HasProperty("_Exposure"))
				{
					skyboxMat.SetFloat("_Exposure", defaultSkyExposure);
				}
				if (skyboxMat.HasProperty("_SunSize"))
				{
					skyboxMat.SetFloat("_SunSize", defaultSunSize);
				}
				if (skyboxMat.HasProperty("_SkyTint"))
				{
					skyboxMat.SetColor("_SkyTint", defaultSkyTint);
				}
				if (skyboxMat.HasProperty("_AtmosphereThickness"))
				{
					skyboxMat.SetFloat("_AtmosphereThickness", defaultAtmosphere);
				}
				if (skyboxMat.HasProperty("_GroundColor"))
				{
					skyboxMat.SetColor("_GroundColor", defaultGroundColor);
				}
			}
		}
		if (controlFog)
		{
			float num9 = ((RainManager.Instance != null) ? RainManager.Instance.Intensity : 0f);
			float num10 = Mathf.Max(num5, num9);
			if (num10 < 0.01f)
			{
				RenderSettings.fog = false;
			}
			else
			{
				RenderSettings.fog = true;
				RenderSettings.fogMode = FogMode.Linear;
				RenderSettings.fogStartDistance = Mathf.Lerp(150f, 15f, num10);
				RenderSettings.fogEndDistance = Mathf.Lerp(1500f, Mathf.Lerp(320f, 130f, num9), num10);
				RenderSettings.fogColor = Color.Lerp(Color.Lerp(dayFog, nightFog, num4), cloudFogColor, num6 * 0.8f);
				if (RainManager.Instance != null && RainManager.Instance.isAcid)
				{
					RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, acidTint, 0.6f);
				}
			}
			if (AnomalyManager.Instance != null && AnomalyManager.Instance.IsActive(AnomalyManager.Anomaly.SisGunu))
			{
				num10 = Mathf.Max(num10, 0.9f);
			}
		}
		if (RainManager.Instance != null)
		{
			RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, acidTint, RainManager.Instance.acidBlend * 0.6f);
		}
		float num11 = ((RainManager.Instance != null) ? RainManager.Instance.acidBlend : 0f);
		float num12 = ((RainManager.Instance != null) ? RainManager.Instance.redBlend : 0f);
		if (num12 > 0.01f)
		{
			sunLight.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.3f), num12);
		}
		else
		{
			sunLight.color = Color.white;
		}
		if (mainCam == null)
		{
			mainCam = Camera.main;
		}
		if (mainCam != null && !overcastActive)
		{
			if (num11 > 0.05f || num12 > 0.05f)
			{
				Color a = Color.Lerp(normalSkyColor, acidSkyTint, num11);
				a = Color.Lerp(a, redSkyTint, num12);
				Color b = a * 0.2f;
				mainCam.clearFlags = CameraClearFlags.Color;
				mainCam.backgroundColor = Color.Lerp(a, b, lastNightFactor);
			}
			else if (mainCam.clearFlags != CameraClearFlags.Skybox)
			{
				mainCam.clearFlags = CameraClearFlags.Skybox;
			}
		}
		if (num11 > 0.01f && skyboxMat != null)
		{
			Color b2 = Color.Lerp(acidSkyTint, acidSkyTint * 0.2f, lastNightFactor);
			if (skyboxMat.HasProperty("_SkyTint"))
			{
				skyboxMat.SetColor("_SkyTint", Color.Lerp(defaultSkyTint, b2, num11));
			}
			if (skyboxMat.HasProperty("_GroundColor"))
			{
				skyboxMat.SetColor("_GroundColor", Color.Lerp(defaultGroundColor, b2, num11));
			}
			if (skyboxMat.HasProperty("_AtmosphereThickness"))
			{
				skyboxMat.SetFloat("_AtmosphereThickness", Mathf.Lerp(defaultAtmosphere, 0.3f, num11));
			}
			if (skyboxMat.HasProperty("_Exposure"))
			{
				skyboxMat.SetFloat("_Exposure", Mathf.Lerp(defaultSkyExposure, defaultSkyExposure * 2f, num11));
			}
			if (skyboxMat.HasProperty("_SunSize"))
			{
				float t3 = Mathf.Clamp01(num5 / 0.4f);
				skyboxMat.SetFloat("_SunSize", Mathf.Lerp(defaultSunSize, 0f, t3));
			}
		}
	}

	private void OnDisable()
	{
		if (!(clearSkybox == null))
		{
			if (clearSkybox.HasProperty("_Exposure"))
			{
				clearSkybox.SetFloat("_Exposure", defaultSkyExposure);
			}
			if (clearSkybox.HasProperty("_SunSize"))
			{
				clearSkybox.SetFloat("_SunSize", defaultSunSize);
			}
			if (clearSkybox.HasProperty("_SkyTint"))
			{
				clearSkybox.SetColor("_SkyTint", defaultSkyTint);
			}
			if (clearSkybox.HasProperty("_AtmosphereThickness"))
			{
				clearSkybox.SetFloat("_AtmosphereThickness", defaultAtmosphere);
			}
		}
	}

	private void LateUpdate()
	{
		if (!controlFog)
		{
			return;
		}
		float a = ((RainManager.Instance != null) ? RainManager.Instance.cloudiness : 0f);
		float num = ((RainManager.Instance != null) ? RainManager.Instance.Intensity : 0f);
		float num2 = Mathf.Max(a, num);
		if (AnomalyManager.Instance != null && AnomalyManager.Instance.IsActive(AnomalyManager.Anomaly.SisGunu))
		{
			num2 = Mathf.Max(num2, 0.95f);
		}
		fogAmount = Mathf.MoveTowards(fogAmount, num2, fogFadeSpeed * Time.deltaTime);
		bool flag = AnomalyManager.Instance != null && AnomalyManager.Instance.IsActive(AnomalyManager.Anomaly.SisGunu);
		fogAmount = Mathf.MoveTowards(fogAmount, Mathf.Max(a, num), fogFadeSpeed * Time.deltaTime);
		anomalyFog = Mathf.MoveTowards(anomalyFog, flag ? 1f : 0f, sisGunuFadeSpeed * Time.deltaTime);
		if (fogAmount < 0.01f && anomalyFog < 0.01f)
		{
			RenderSettings.fog = false;
			return;
		}
		RenderSettings.fog = true;
		RenderSettings.fogMode = FogMode.Linear;
		float a2 = Mathf.Lerp(150f, 15f, fogAmount);
		float a3 = Mathf.Lerp(1500f, Mathf.Lerp(320f, 130f, num), fogAmount);
		float b = Mathf.Lerp(150f, sisGunuStart, anomalyFog);
		float b2 = Mathf.Lerp(1500f, sisGunuEnd, anomalyFog);
		RenderSettings.fogStartDistance = Mathf.Min(a2, b);
		RenderSettings.fogEndDistance = Mathf.Min(a3, b2);
		RenderSettings.fogColor = Color.Lerp(Color.Lerp(dayFog, nightFog, lastNightFactor), cloudFogColor, lastDark * 0.8f);
		if (RainManager.Instance != null && RainManager.Instance.isAcid)
		{
			RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, acidTint, 0.6f);
		}
	}

	[Server]
	public void SkipToRaidTime()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void DayNightCycle::SkipToRaidTime()' called when server was not active");
			return;
		}
		float num = ((ZombieManager.Instance != null) ? ZombieManager.Instance.raidStartTime : 0.5f);
		NetworktimeOfDay = dayRatio + (1f - dayRatio) * num + 0.001f;
	}

	public DayNightCycle()
	{
		_Mirror_SyncVarHookDelegate_timeOfDay = OnTimeChanged;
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
			writer.WriteBool(anySleeping);
			writer.WriteFloat(timeOfDay);
			writer.WriteBool(isNight);
			writer.WriteVarInt(dayCount);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(anySleeping);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteFloat(timeOfDay);
		}
		if ((syncVarDirtyBits & 4L) != 0L)
		{
			writer.WriteBool(isNight);
		}
		if ((syncVarDirtyBits & 8L) != 0L)
		{
			writer.WriteVarInt(dayCount);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref anySleeping, null, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref timeOfDay, _Mirror_SyncVarHookDelegate_timeOfDay, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref isNight, null, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref dayCount, null, reader.ReadVarInt());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref anySleeping, null, reader.ReadBool());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref timeOfDay, _Mirror_SyncVarHookDelegate_timeOfDay, reader.ReadFloat());
		}
		if ((num & 4L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isNight, null, reader.ReadBool());
		}
		if ((num & 8L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref dayCount, null, reader.ReadVarInt());
		}
	}
}
