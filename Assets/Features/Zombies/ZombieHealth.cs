using System.Collections;
using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

public class ZombieHealth : NetworkBehaviour
{
	public float maxHealth = 100f;

	[SyncVar]
	public float currentHealth;

	[SerializeField]
	private NetworkAnimator netAnim;

	[SerializeField]
	private float hitStunDuration = 0.4f;

	[SerializeField]
	private float deathDuration = 3f;

	private ZombieAI ai;

	private NavMeshAgent agent;

	private ZombieAttack atk;

	private bool isDead;

	public float NetworkcurrentHealth
	{
		get
		{
			return currentHealth;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref currentHealth, 1uL, null);
		}
	}

	private void Awake()
	{
		if (netAnim == null)
		{
			netAnim = GetComponent<NetworkAnimator>();
		}
		ai = GetComponent<ZombieAI>();
		agent = GetComponent<NavMeshAgent>();
		atk = GetComponent<ZombieAttack>();
	}

	public override void OnStartServer()
	{
		NetworkcurrentHealth = maxHealth;
	}

	[Server]
	public void TakeDamage(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ZombieHealth::TakeDamage(System.Single)' called when server was not active");
		}
		else
		{
			if (isDead)
			{
				return;
			}
			NetworkcurrentHealth = currentHealth - amount;
			if (currentHealth <= 0f)
			{
				Die();
			}
			else if (atk == null || !atk.IsAttacking)
			{
				if (netAnim != null)
				{
					netAnim.SetTrigger("hit");
				}
				if (ai != null)
				{
					ai.Stun(hitStunDuration);
				}
			}
		}
	}

	[Server]
	private void Die()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ZombieHealth::Die()' called when server was not active");
			return;
		}
		isDead = true;
		if (netAnim != null)
		{
			netAnim.SetTrigger("die");
		}
		if (atk != null)
		{
			atk.StopAllCoroutines();
			atk.enabled = false;
		}
		if (ai != null)
		{
			ai.enabled = false;
		}
		if (agent != null)
		{
			agent.isStopped = true;
			agent.enabled = false;
		}
		CapsuleCollider component = GetComponent<CapsuleCollider>();
		if (component != null)
		{
			component.enabled = false;
		}
		StartCoroutine(DespawnAfter(deathDuration + 5f));
	}

	private IEnumerator DespawnAfter(float delay)
	{
		yield return new WaitForSeconds(delay);
		NetworkServer.Destroy(base.gameObject);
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
			writer.WriteFloat(currentHealth);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteFloat(currentHealth);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref currentHealth, null, reader.ReadFloat());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref currentHealth, null, reader.ReadFloat());
		}
	}
}
