using System.Collections;
using DuskCore.Math;
using DuskCore.Runtime;
using Mirror;
using UnityEngine;

/// <summary>Shared bounds for deterministic attack telegraph and cooldown timing.</summary>
public static class ZombieAttackTiming
{
	public const float MinimumWindUpSeconds = .35f;
	public const float MaximumWindUpSeconds = 1.5f;
	public const float MinimumCooldownSeconds = .5f;
	public const float MaximumCooldownSeconds = 10f;
	public const float MinimumDurationSeconds = 1f;
	public const float MaximumDurationSeconds = 8f;

	public static float ClampWindUp(float value)
	{
		return Mathf.Clamp(value, MinimumWindUpSeconds, MaximumWindUpSeconds);
	}

	public static float ClampCooldown(float value)
	{
		return Mathf.Clamp(value, MinimumCooldownSeconds, MaximumCooldownSeconds);
	}

	public static float ClampDuration(float value, float windUpSeconds)
	{
		float safeWindUp = ClampWindUp(windUpSeconds);
		return Mathf.Clamp(value, Mathf.Max(MinimumDurationSeconds, safeWindUp + .1f), MaximumDurationSeconds);
	}

	public static float ClampReleaseTime(float value, float windUpSeconds, float durationSeconds)
	{
		float safeWindUp = ClampWindUp(windUpSeconds);
		float safeDuration = ClampDuration(durationSeconds, safeWindUp);
		return Mathf.Clamp(value, safeWindUp, safeDuration);
	}
}

public class ZombieAttack : NetworkBehaviour
{
	public float attackRange = 2f;

	public float attackDamage = 10f;

	public float attackCooldown = 2f;

	private float timer;

	[Header("Saldırı Zamanlaması")]
	[SerializeField]
	private float biteWindUp = 1f;

	[SerializeField]
	private float biteDuration = 4.167f;

	[SerializeField]
	private float pushStunDuration = 2.3f;

	[SerializeField]
	private float pushDistance = 1.5f;

	[SerializeField]
	private float biteImmunity = 6f;

	[Tooltip("Zombinin elleriyle ittiği an — oyuncu burada serbest kalır")]
	[SerializeField]
	private float playerReleaseTime = 2.65f;

	[SerializeField]
	private LayerMask barricadeMask;

	[SerializeField]
	private float barricadeRange = 2.2f;

	[SerializeField]
	private float barricadeCooldown;

	[SerializeField]
	private float barricadeAttackDuration = 2f;

	[SerializeField]
	private float barricadeHitTime = 1f;

	[SerializeField]
	private NetworkAnimator netAnim;

	private bool isAttacking;

	private ZombieAI ai;

	private DuskRandom combatRandom;

	private int attackSequence;

	private float attackStartedAt;

	private float SafeBiteWindUp => ZombieAttackTiming.ClampWindUp(biteWindUp);

	private float SafeBiteDuration => ZombieAttackTiming.ClampDuration(biteDuration, SafeBiteWindUp);

	private float SafeAttackCooldown => ZombieAttackTiming.ClampCooldown(attackCooldown);

	private float SafePlayerReleaseTime => ZombieAttackTiming.ClampReleaseTime(
		playerReleaseTime, SafeBiteWindUp, SafeBiteDuration);

	public bool IsAttacking => isAttacking;

	public float AttackTelegraphProgress => isAttacking && attackStartedAt > 0f
		? Mathf.Clamp01((Time.time - attackStartedAt) / SafeBiteWindUp)
		: 0f;

	public bool LastAttackConnected { get; private set; }

	private void Awake()
	{
		if (netAnim == null)
		{
			netAnim = GetComponent<NetworkAnimator>();
		}
		ai = GetComponent<ZombieAI>();
		combatRandom = new DuskRandom(SeedFromPosition(base.transform.position));
	}

	private void Update()
	{
		if (!base.isServer || isAttacking)
		{
			return;
		}
		timer += Time.deltaTime;
		if (timer < SafeAttackCooldown)
		{
			return;
		}
		if (NetworkClient.localPlayer != null &&
			TryStartPlayerAttack(NetworkClient.localPlayer, 0u)) return;
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (value.identity == null) continue;
			if (value.identity == NetworkClient.localPlayer) continue;
			if (TryStartPlayerAttack(value.identity, (uint)value.connectionId)) return;
		}
		if (!(ai == null) && ai.IsMoving)
		{
			return;
		}
		Vector3 vector = ((ai != null) ? (ai.LastKnownPos - base.transform.position) : base.transform.forward);
		vector.y = 0f;
		float magnitude = vector.magnitude;
		if (magnitude > 0.1f && Physics.Raycast(base.transform.position + Vector3.up * 0.25f, maxDistance: Mathf.Min(barricadeRange, magnitude), direction: vector.normalized, hitInfo: out var hitInfo, layerMask: barricadeMask, queryTriggerInteraction: QueryTriggerInteraction.Ignore))
		{
			BarricadeHealth componentInParent = hitInfo.collider.GetComponentInParent<BarricadeHealth>();
			if (componentInParent != null)
			{
				StartCoroutine(BarricadeAttackRoutine(componentInParent));
			}
		}
	}

	private bool TryStartPlayerAttack(NetworkIdentity target, uint ownerId)
	{
		if (target == null || Vector3.Distance(base.transform.position, target.transform.position) > attackRange)
			return false;
		PlayerHealth health = target.GetComponent<PlayerHealth>();
		if (health != null && !health.CanBeBitten()) return false;
		StartCoroutine(AttackRoutine(target, ownerId));
		return true;
	}

	private IEnumerator AttackRoutine(NetworkIdentity target, uint ownerId)
	{
		isAttacking = true;
		attackStartedAt = Time.time;
		LastAttackConnected = false;
		PlayerHealth health = target.GetComponent<PlayerHealth>();
		if (netAnim != null)
		{
			netAnim.SetTrigger("bite");
		}
		if (ai != null)
		{
			ai.Stun(SafeBiteWindUp);
		}
		if (health != null)
		{
			health.Freeze(SafeBiteWindUp);
		}
		yield return new WaitForSeconds(SafeBiteWindUp);
		if (target == null || Vector3.Distance(base.transform.position, target.transform.position) > attackRange + 1f)
		{
			timer = 0f;
			isAttacking = false;
			yield break;
		}
		attackSequence++;
		if (combatRandom.NextFloat() < 0.55f)
		{
			float num = Mathf.Max(.1f, SafeBiteDuration - SafeBiteWindUp);
			float duration = Mathf.Max(.1f, SafePlayerReleaseTime - SafeBiteWindUp);
			IDuskGameplayRuntime gameplayRuntime = FindGameplayRuntime();
			bool runtimeDamageApplied = gameplayRuntime != null &&
				gameplayRuntime.ApplyAuthoritativeDamage(ownerId, attackDamage);
			LastAttackConnected = runtimeDamageApplied;
			if (health != null)
			{
				PlayerDurability component = target.GetComponent<PlayerDurability>();
				if (!runtimeDamageApplied) health.TakeDamage(attackDamage);
				health.Freeze(duration);
				health.RegisterBite(biteImmunity);
				if (component != null)
				{
					component.OnZombieHit();
				}
			}
			if (ai != null)
			{
				ai.Stun(num);
			}
			yield return new WaitForSeconds(num);
		}
		else
		{
			if (netAnim != null)
			{
				netAnim.SetTrigger("pushed");
			}
			Vector3 dir = base.transform.position - target.transform.position;
			if (ai != null)
			{
				ai.PushBack(dir, pushDistance, pushStunDuration);
			}
			yield return new WaitForSeconds(pushStunDuration);
		}
		timer = 0f;
		isAttacking = false;
	}

	private IEnumerator BarricadeAttackRoutine(BarricadeHealth barricade)
	{
		isAttacking = true;
		Vector3 forward = barricade.transform.position - base.transform.position;
		forward.y = 0f;
		if (forward.sqrMagnitude > 0.01f)
		{
			base.transform.rotation = Quaternion.LookRotation(forward);
		}
		if (netAnim != null)
		{
			netAnim.SetTrigger("doorAttack");
		}
		if (ai != null)
		{
			ai.Stun(barricadeAttackDuration);
		}
		yield return new WaitForSeconds(barricadeHitTime);
		if (barricade != null && Vector3.Distance(base.transform.position, barricade.transform.position) <= barricadeRange + 1f)
		{
			barricade.TakeDamage(attackDamage);
		}
		yield return new WaitForSeconds(Mathf.Max(0.1f, barricadeAttackDuration - barricadeHitTime));
		timer = attackCooldown;
		isAttacking = false;
	}

	private static IDuskGameplayRuntime FindGameplayRuntime()
	{
		MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		for (int i = 0; i < behaviours.Length; i++)
			if (behaviours[i] is IDuskGameplayRuntime runtime) return runtime;
		return null;
	}

	private static uint SeedFromPosition(Vector3 position)
	{
		int x = Mathf.RoundToInt(position.x * 4f);
		int z = Mathf.RoundToInt(position.z * 4f);
		uint hash = 2166136261u;
		unchecked
		{
			hash = (hash ^ (uint)x) * 16777619u;
			hash = (hash ^ (uint)z) * 16777619u;
		}
		return hash == 0u ? 0x9E3779B9u : hash;
	}

	public override bool Weaved()
	{
		return true;
	}
}
