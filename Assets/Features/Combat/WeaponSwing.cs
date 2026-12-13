using System;
using Mirror;
using UnityEngine;

public class WeaponSwing : MonoBehaviour
{
	[Header("Faz süreleri")]
	[SerializeField]
	private float windUpTime = 0.15f;

	[SerializeField]
	private float holdTime = 0.05f;

	[SerializeField]
	private float strikeTime = 0.09f;

	[SerializeField]
	private float recoverTime = 0.28f;

	[Header("Hazırlık (omuz üstü)")]
	[SerializeField]
	private Vector3 windUpRotation = new Vector3(-55f, -30f, 50f);

	[SerializeField]
	private Vector3 strikeRotation = new Vector3(75f, 50f, 70f);

	[Header("Vuruş (çapraz aşağı)")]
	[SerializeField]
	private Vector3 windUpOffset = new Vector3(0.12f, 0.15f, -0.15f);

	[SerializeField]
	private Vector3 strikeOffset = new Vector3(-0.25f, -0.3f, 0.3f);

	[Header("Test")]
	[Tooltip("1 = normal hız, 4 = 4 kat yavaş. Ayar bitince 1 yap.")]
	[SerializeField]
	private float slowMotion = 1f;

	private Transform target;

	private Vector3 basePos;

	private Quaternion baseRot;

	private float t = -1f;

	[Header("Hasar Anı")]
	[Tooltip("Sallama başladıktan kaç saniye sonra hasar verilsin")]
	[SerializeField]
	private float hitDelay = 0.4f;

	public float HitDelay => hitDelay;

	private void Start()
	{
		NetworkIdentity componentInParent = GetComponentInParent<NetworkIdentity>();
		if (componentInParent != null && !componentInParent.isLocalPlayer)
		{
			base.enabled = false;
		}
	}

	private void OnEnable()
	{
		PlayerItemUse.OnMeleeSwing = (Action)Delegate.Combine(PlayerItemUse.OnMeleeSwing, new Action(Play));
	}

	private void OnDisable()
	{
		PlayerItemUse.OnMeleeSwing = (Action)Delegate.Remove(PlayerItemUse.OnMeleeSwing, new Action(Play));
	}

	private void Play()
	{
		if (base.transform.childCount != 0)
		{
			target = base.transform.GetChild(0);
			basePos = target.localPosition;
			baseRot = target.localRotation;
			t = 0f;
		}
	}

	private void Update()
	{
		if (t < 0f)
		{
			return;
		}
		t += Time.deltaTime / Mathf.Max(0.1f, slowMotion);
		float num = windUpTime + holdTime + strikeTime + recoverTime;
		Vector3 euler;
		Vector3 vector;
		if (t < windUpTime)
		{
			float num2 = EaseOut(t / windUpTime);
			euler = Vector3.Lerp(Vector3.zero, windUpRotation, num2);
			vector = Vector3.Lerp(Vector3.zero, windUpOffset, num2);
		}
		else if (t < windUpTime + holdTime)
		{
			euler = windUpRotation;
			vector = windUpOffset;
		}
		else if (t < windUpTime + holdTime + strikeTime)
		{
			float num3 = EaseIn((t - windUpTime - holdTime) / strikeTime);
			euler = Vector3.Lerp(windUpRotation, strikeRotation, num3);
			vector = Vector3.Lerp(windUpOffset, strikeOffset, num3);
		}
		else
		{
			if (!(t < num))
			{
				t = -1f;
				if (target != null)
				{
					target.localRotation = baseRot;
					target.localPosition = basePos;
				}
				return;
			}
			float num4 = EaseOut((t - windUpTime - holdTime - strikeTime) / recoverTime);
			euler = Vector3.Lerp(strikeRotation, Vector3.zero, num4);
			vector = Vector3.Lerp(strikeOffset, Vector3.zero, num4);
		}
		if (target == null)
		{
			t = -1f;
			return;
		}
		target.localRotation = baseRot * Quaternion.Euler(euler);
		target.localPosition = basePos + vector;
	}

	private float EaseIn(float x)
	{
		return x * x;
	}

	private float EaseOut(float x)
	{
		return 1f - (1f - x) * (1f - x);
	}
}
