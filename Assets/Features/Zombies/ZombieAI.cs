using DuskFeatures;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

public class ZombieAI : NetworkBehaviour
{
	private enum State
	{
		Wander = 0,
		Chase = 1,
		Search = 2
	}

	[SerializeField]
	private Animator anim;

	[Header("Algılama")]
	public float sightRange = 22f;

	[Tooltip("Görüş konisi (derece)")]
	public float sightAngle = 110f;

	[Tooltip("Bu mesafede açı fark etmez — duyar")]
	public float hearRange = 7f;

	[Tooltip("Görüşü kesen katmanlar (duvar, bina)")]
	public LayerMask obstacleMask = -1;

	[Tooltip("Açıksa duymaz, sadece görünce fark eder")]
	public bool deaf;

	[Header("Takip")]
	[Tooltip("Kaybettikten sonra kaç saniye arar")]
	public float chaseMemory = 8f;

	[Tooltip("Son bilinen konumun çevresindeki arama noktalarının yarıçapı")]
	public float searchRadius = 4f;

	[Tooltip("Arama noktaları arasında geçen süre")]
	public float searchWaypointInterval = 1.25f;

	public float chaseSpeed = 3.5f;

	[Header("Başıboş Dolaşma")]
	public float wanderSpeed = 1.2f;

	public float wanderRadius = 12f;

	public float wanderInterval = 6f;

	[Header("Baskın")]
	[Tooltip("Açıksa oyuncuyu her zaman bilir (agresif zombi)")]
	public bool alwaysKnowsPlayer;

	[Header("Bölge Bağı")]
	public Transform leashCenter;

	public float leashRadius;

	[Header("Kapı Kırma")]
	public float doorDamage = 12f;

	public float doorHitInterval = 1.2f;

	[Tooltip("Bu yarıçaptaki kapalı kapılara vurur")]
	public float doorReach = 2.5f;

	private Vector3 pushVelocity;

	private float pushTimer;

	private float doorTimer;

	private NavMeshAgent agent;

	private NetworkIdentity identity;

	private State state;

	private Vector3 lastKnownPos;

	private float memoryTimer;

	private float wanderTimer;

	private float thinkTimer;

	private float nearestDist = 100f;

	private float stunTimer;

	private readonly ZombiePerceptionState perception = new ZombiePerceptionState();

	private readonly ZombiePerceptionClock perceptionClock = new ZombiePerceptionClock();

	private ZombieWanderPlanner wanderPlanner;

	private ZombieSearchPlanner searchPlanner;

	private Transform perceivedPlayer;

	private bool perceivedAudible;

	private float perceivedDistance = 999f;

	private bool hasSearchDestination;

	private Vector3 searchDestination;

	private float searchWaypointTimer;

	public const float PerceptionUpdateIntervalSeconds = ZombiePerceptionClock.IntervalSeconds;

	public ZombieAwarenessState AwarenessState => perception.State;

	public bool ServerAuthorityActive => NetworkServer.active && identity != null && identity.isServer;

	public int AuthoritativeDecisionCount { get; private set; }

	public int AuthoritativePerceptionUpdateCount { get; private set; }

	public int SearchWaypointCount { get; private set; }

	public float Awareness => perception.Awareness;

	public bool IsMoving
	{
		get
		{
			return HasUsableAgent() && agent.velocity.sqrMagnitude > 2f;
		}
	}

	public Vector3 LastKnownPos => lastKnownPos;

	public bool IsEngaged
	{
		get
		{
			if (state != State.Chase)
			{
				return state == State.Search;
			}
			return true;
		}
	}

	private void Start()
	{
		agent = GetComponent<NavMeshAgent>();
		if (agent != null) agent.stoppingDistance = 0.8f;
		identity = GetComponent<NetworkIdentity>();
		uint seed = SeedFromPosition(base.transform.position);
		wanderPlanner = new ZombieWanderPlanner(seed);
		searchPlanner = new ZombieSearchPlanner(seed ^ 0xA341316Cu);
		perceptionClock.Reset();
		wanderTimer = 0f;
	}

	private void Update()
	{
		if (!NetworkServer.active || identity == null || !identity.isServer)
		{
			return;
		}
		if (anim != null)
		{
			anim.SetFloat("speed", agent != null ? agent.velocity.magnitude : 0f);
		}
		if (stunTimer > 0f)
		{
			stunTimer -= Time.deltaTime;
			if (anim != null)
			{
				anim.SetFloat("speed", 0f);
			}
			if (HasUsableAgent())
			{
				agent.isStopped = true;
				agent.velocity = Vector3.zero;
				if (pushTimer > 0f)
				{
					pushTimer -= Time.deltaTime;
					agent.Move(pushVelocity * Time.deltaTime);
				}
			}
			if (stunTimer <= 0f && HasUsableAgent())
			{
				agent.isStopped = false;
			}
			if (Input.GetKeyDown(KeyCode.F7))
			{
				Debug.Log($"[Zombi] stun={stunTimer:F1} attacking={GetComponent<ZombieAttack>()?.IsAttacking} stopped={(agent != null && agent.isStopped)} hasPath={(agent != null && agent.hasPath)} pending={(agent != null && agent.pathPending)} remaining={(agent != null ? agent.remainingDistance : 0f):F1}");
			}
		}
		else
		{
			int perceptionUpdates = perceptionClock.Advance(Time.deltaTime);
			for (int i = 0; i < perceptionUpdates; i++)
			{
				UpdatePerception(PerceptionUpdateIntervalSeconds);
			}

			thinkTimer += Time.deltaTime;
			float num = ((perceivedDistance > 50f) ? 2.5f : ((perceivedDistance > 25f) ? 1f : 0.3f));
			if (!(thinkTimer < num))
			{
				float dt = thinkTimer;
				thinkTimer = 0f;
				Think(dt);
			}
		}
	}

	private void Think(float dt)
	{
		AuthoritativeDecisionCount++;
		ZombieAttack component = GetComponent<ZombieAttack>();
		if (component != null && component.IsAttacking)
		{
			if (HasUsableAgent())
			{
				agent.isStopped = true;
			}
			return;
		}
		if (!InLeash(base.transform.position))
		{
			state = State.Wander;
			hasSearchDestination = false;
			SetAgentSpeed(wanderSpeed);
			MoveTo(ClampToLeash(base.transform.position));
			return;
		}

		ZombieAwarenessState awareness = perception.State;
		if (awareness == ZombieAwarenessState.Engaged)
		{
			if (state != State.Chase)
			{
				state = State.Chase;
				hasSearchDestination = false;
			}
			memoryTimer = chaseMemory;
		}
		else if (awareness == ZombieAwarenessState.Searching)
		{
			if (state != State.Search)
			{
				state = State.Search;
				memoryTimer = Mathf.Min(chaseMemory, ZombiePerceptionState.SearchMemorySeconds);
				hasSearchDestination = false;
				searchWaypointTimer = 0f;
			}
		}
		else if (state == State.Chase || state == State.Search)
		{
			state = State.Wander;
			hasSearchDestination = false;
			wanderTimer = 0f;
		}

		switch (state)
		{
		case State.Chase:
			SetAgentSpeed(chaseSpeed);
			MoveTo(ClampToLeash(lastKnownPos));
			break;
		case State.Search:
			SetAgentSpeed(chaseSpeed * .7f);
			memoryTimer -= dt;
			searchWaypointTimer -= dt;
			if (memoryTimer <= 0f)
			{
				state = State.Wander;
				hasSearchDestination = false;
				wanderTimer = 0f;
			}
			else if (!hasSearchDestination || searchWaypointTimer <= 0f || ReachedDestination())
			{
				PickSearchTarget();
			}
			else
			{
				MoveTo(searchDestination);
			}
			break;
		case State.Wander:
			SetAgentSpeed(wanderSpeed);
			wanderTimer -= dt;
			if (wanderTimer <= 0f || ReachedDestination())
			{
				PickWanderTarget();
			}
			break;
		}

		if (state != State.Chase && state != State.Search)
		{
			return;
		}
		doorTimer -= dt;
		Door door = FindBlockingDoor();
		if (door != null)
		{
			Vector3 forward = door.transform.position - base.transform.position;
			forward.y = 0f;
			if (forward.sqrMagnitude > 0.01f)
			{
				base.transform.rotation = Quaternion.Slerp(base.transform.rotation, Quaternion.LookRotation(forward), 8f * dt);
			}
			if (HasUsableAgent())
			{
				agent.isStopped = true;
			}
			if (doorTimer <= 0f)
			{
				door.TakeDamage(doorDamage);
				doorTimer = doorHitInterval;
			}
		}
		else if (HasUsableAgent())
		{
			agent.isStopped = false;
		}
	}

	private void UpdatePerception(float deltaTime)
	{
		AuthoritativePerceptionUpdateCount++;
		Transform perceived = FindPerceivedPlayer(out bool audible);
		if (perceived != null && !InLeash(perceived.position))
		{
			perceived = null;
			audible = false;
		}

		perceivedPlayer = perceived;
		perceivedAudible = audible;
		perceivedDistance = nearestDist;
		Vector3 observationPosition = perceived != null ? perceived.position : lastKnownPos;
		bool hasObservedPosition = perceived != null || perception.HasLastKnownPosition;
		perception.Evaluate(new ZombiePerceptionObservation(perceived != null, audible,
			perceived != null ? nearestDist : 999f, observationPosition, hasObservedPosition), deltaTime);
		if (perception.HasLastKnownPosition)
		{
			lastKnownPos = perception.LastKnownPosition;
		}
	}

	private Transform FindPerceivedPlayer(out bool audible)
	{
		Transform result = null;
		audible = false;
		float closest = float.MaxValue;
		nearestDist = 100f;
		Vector3 start = base.transform.position + Vector3.up * 1.5f;

		ConsiderCandidate(NetworkClient.localPlayer != null ? NetworkClient.localPlayer.transform : null,
			start, ref closest, ref result, ref audible);
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (value.identity == null) continue;
			ConsiderCandidate(value.identity.transform, start, ref closest, ref result, ref audible);
		}
		return result;
	}

	private void ConsiderCandidate(Transform candidate, Vector3 start, ref float closest,
		ref Transform result, ref bool audible)
	{
		if (candidate == null) return;
		Vector3 to = candidate.position - base.transform.position;
		float magnitude = to.magnitude;
		if (magnitude < nearestDist) nearestDist = magnitude;
		bool visible = alwaysKnowsPlayer;
		bool heard = !deaf && magnitude <= hearRange;
		if (!visible && magnitude <= sightRange &&
			Vector3.Angle(base.transform.forward, to) <= sightAngle * 0.5f)
		{
			Vector3 end = candidate.position + Vector3.up * 1f;
			visible = !Physics.Linecast(start, end, out RaycastHit hitInfo, obstacleMask) ||
				hitInfo.transform.root == candidate.root;
		}
		if ((!visible && !heard) || magnitude >= closest) return;
		closest = magnitude;
		result = candidate;
		audible = !visible && heard;
	}

	private void MoveTo(Vector3 pos)
	{
		if (HasUsableAgent() && (!agent.hasPath || !(Vector3.Distance(agent.destination, pos) < 1.5f)))
		{
			agent.SetDestination(pos);
		}
	}

	private void PickWanderTarget()
	{
		if (wanderPlanner == null) wanderPlanner = new ZombieWanderPlanner(SeedFromPosition(base.transform.position));
		ZombieWanderDecision decision = wanderPlanner.Next(base.transform.position, wanderRadius, wanderInterval);
		wanderTimer = decision.Duration;
		if (HasUsableAgent())
		{
			Vector3 pos = ClampToLeash(decision.Target);
			if (NavMesh.SamplePosition(pos, out NavMeshHit hit, wanderRadius, -1))
			{
				agent.SetDestination(hit.position);
			}
		}
	}

	private void PickSearchTarget()
	{
		if (searchPlanner == null)
		{
			searchPlanner = new ZombieSearchPlanner(SeedFromPosition(base.transform.position) ^ 0xA341316Cu);
		}
		ZombieSearchDecision decision = searchPlanner.Next(lastKnownPos, searchRadius, searchWaypointInterval);
		searchDestination = ClampToLeash(decision.Target);
		searchWaypointTimer = decision.Duration;
		hasSearchDestination = true;
		SearchWaypointCount++;
		MoveTo(searchDestination);
	}

	private void SetAgentSpeed(float speed)
	{
		if (agent != null) agent.speed = speed;
	}

	private bool HasUsableAgent()
	{
		return agent != null && agent.enabled && agent.isOnNavMesh;
	}

	private bool ReachedDestination()
	{
		if (!HasUsableAgent() || agent.pathPending)
		{
			return false;
		}
		return agent.remainingDistance <= agent.stoppingDistance + 0.5f;
	}

	[Server]
	public void Stun(float duration)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ZombieAI::Stun(System.Single)' called when server was not active");
		}
		else
		{
			stunTimer = Mathf.Max(stunTimer, duration);
		}
	}

	public void SetLeash(Transform center, float radius)
	{
		leashCenter = center;
		leashRadius = radius;
	}

	private Vector3 MovementObjectivePosition => state == State.Search && hasSearchDestination
		? searchDestination
		: lastKnownPos;

	private bool InLeash(Vector3 pos)
	{
		if (leashCenter == null || leashRadius <= 0f)
		{
			return true;
		}
		return (pos - leashCenter.position).sqrMagnitude <= leashRadius * leashRadius;
	}

	private Vector3 ClampToLeash(Vector3 pos)
	{
		if (leashCenter == null || leashRadius <= 0f)
		{
			return pos;
		}
		Vector3 vector = pos - leashCenter.position;
		if (vector.magnitude <= leashRadius)
		{
			return pos;
		}
		return leashCenter.position + vector.normalized * leashRadius;
	}

	[Server]
	private Door FindBlockingDoor()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'Door ZombieAI::FindBlockingDoor()' called when server was not active");
			return null;
		}
		Collider[] array = Physics.OverlapSphere(base.transform.position, doorReach, -1, QueryTriggerInteraction.Ignore);
		Door result = null;
		float num = float.MaxValue;
		Vector3 vector = MovementObjectivePosition - base.transform.position;
		vector.y = 0f;
		Collider[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			Door componentInParent = array2[i].GetComponentInParent<Door>();
			if (componentInParent == null || componentInParent.isOpen || componentInParent.isBroken)
			{
				continue;
			}
			Vector3 vector2 = componentInParent.transform.position - base.transform.position;
			vector2.y = 0f;
			if (!(vector.sqrMagnitude > 0.01f) || !(Vector3.Dot(vector2.normalized, vector.normalized) < 0.2f))
			{
				float magnitude = vector2.magnitude;
				if (magnitude < num)
				{
					num = magnitude;
					result = componentInParent;
				}
			}
		}
		return result;
	}

	[Server]
	public void ApplyRedDay(float speedMult, float damageMult)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ZombieAI::ApplyRedDay(System.Single,System.Single)' called when server was not active");
			return;
		}
		chaseSpeed *= speedMult;
		wanderSpeed *= speedMult;
		sightRange *= 1.8f;
		sightAngle = Mathf.Min(360f, sightAngle * 1.4f);
		hearRange *= 2f;
		chaseMemory *= 1.5f;
		ZombieAttack component = GetComponent<ZombieAttack>();
		if (component != null)
		{
			component.attackDamage *= damageMult;
		}
	}

	[Server]
	public void PushBack(Vector3 dir, float distance, float duration)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void ZombieAI::PushBack(UnityEngine.Vector3,System.Single,System.Single)' called when server was not active");
			return;
		}
		dir.y = 0f;
		if (!(dir.sqrMagnitude < 0.01f))
		{
			pushVelocity = dir.normalized * (distance / duration);
			pushTimer = duration;
			Stun(duration);
		}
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
