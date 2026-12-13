using Mirror;
using UnityEngine;

public class PlayerRain : NetworkBehaviour
{
	[Header("Parçacık")]
	[Tooltip("Yağmur parçacık PREFAB'ı")]
	public GameObject rainPrefab;

	private ParticleSystem rainParticles;

	public float heightAbovePlayer = 12f;

	public float maxEmission = 1200f;

	[Header("Çatı Kontrolü")]
	public float roofCheckDistance = 40f;

	public float roofCheckRadius = 0.4f;

	[Tooltip("Çatı sayılacak katmanlar — oyuncu ve zombi katmanlarını çıkar")]
	public LayerMask roofMask = -1;

	[Header("Ses")]
	public AudioSource outdoorAudio;

	public AudioSource indoorAudio;

	public float maxOutdoorVolume = 0.8f;

	public float maxIndoorVolume = 0.35f;

	public float audioFadeSpeed = 2f;

	private bool indoors;

	private float checkTimer;

	public override void OnStartLocalPlayer()
	{
		if (rainPrefab != null)
		{
			GameObject gameObject = Object.Instantiate(rainPrefab);
			rainParticles = gameObject.GetComponent<ParticleSystem>();
			if (rainParticles == null)
			{
				rainParticles = gameObject.GetComponentInChildren<ParticleSystem>();
			}
		}
		if (rainParticles != null)
		{
			rainParticles.Play();
		}
		if (outdoorAudio != null)
		{
			outdoorAudio.loop = true;
			outdoorAudio.volume = 0f;
			outdoorAudio.Play();
		}
		if (indoorAudio != null)
		{
			indoorAudio.loop = true;
			indoorAudio.volume = 0f;
			indoorAudio.Play();
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		float num = ((RainManager.Instance != null) ? RainManager.Instance.Intensity : 0f);
		checkTimer -= Time.deltaTime;
		if (checkTimer <= 0f)
		{
			checkTimer = 0.2f;
			indoors = IsUnderRoof();
		}
		if (!(rainParticles != null))
		{
			return;
		}
		rainParticles.transform.position = base.transform.position + Vector3.up * heightAbovePlayer;
		rainParticles.transform.rotation = Quaternion.identity;
		float particleQuality = GameSettings.ParticleQuality;
		float num2 = Mathf.Pow(num, 2.2f);
		float num3 = ((num <= 0.01f) ? 0f : (maxEmission * num2 * Mathf.Lerp(0.25f, 1f, particleQuality)));
		ParticleSystem.EmissionModule emission = rainParticles.emission;
		emission.rateOverTime = num3;
		if (!(num > 0.01f))
		{
			return;
		}
		ParticleSystem.MainModule main = rainParticles.main;
		main.startSpeed = Mathf.Lerp(9f, 22f, num);
		main.startSizeYMultiplier = Mathf.Lerp(0.22f, 1.3f, num);
		float t = ((RainManager.Instance != null) ? RainManager.Instance.acidBlend : 0f);
		Color a = Color.Lerp(new Color(0.75f, 0.82f, 0.95f), new Color(0.45f, 0.95f, 0.35f), t);
		float t2 = ((RainManager.Instance != null) ? RainManager.Instance.redBlend : 0f);
		a = Color.Lerp(a, new Color(0.9f, 0.3f, 0.25f), t2);
		a.a = Mathf.Lerp(0.35f, 1f, num);
		main.startColor = a;
		ParticleSystem.SubEmittersModule subEmitters = rainParticles.subEmitters;
		if (subEmitters.subEmittersCount > 0)
		{
			subEmitters.SetSubEmitterEmitProbability(0, Mathf.Lerp(0.04f, 0.3f, num) * Mathf.Lerp(0.3f, 1f, particleQuality));
			ParticleSystem subEmitterSystem = subEmitters.GetSubEmitterSystem(0);
			if (subEmitterSystem != null)
			{
				ParticleSystem.MainModule main2 = subEmitterSystem.main;
				Color color = a;
				color.a = 1f;
				main2.startColor = color;
			}
		}
	}

	private bool IsUnderRoof()
	{
		RaycastHit[] array = Physics.SphereCastAll(base.transform.position + Vector3.up * 1.5f, roofCheckRadius, Vector3.up, roofCheckDistance, roofMask, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit = array[i];
			if (!(raycastHit.collider == null) && !(raycastHit.collider.transform.root == base.transform.root))
			{
				return true;
			}
		}
		return false;
	}

	private void OnDestroy()
	{
		if (rainParticles != null)
		{
			Object.Destroy(rainParticles.gameObject);
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
