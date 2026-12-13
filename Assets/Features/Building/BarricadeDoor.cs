using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

public class BarricadeDoor : NetworkBehaviour
{
	[Header("Menteşeler")]
	[Tooltip("Varsayılan menteşe (tek kapı ve sağ kanat)")]
	public Transform hingeRight;

	[Tooltip("Eşleşince sol kanadın kullanacağı menteşe")]
	public Transform hingeLeft;

	[Header("Açılma")]
	public float openAngle = 90f;

	public float speed = 200f;

	[Tooltip("Bu mesafede kapı varsa çift kanat olur")]
	public float pairRange = 3.5f;

	private NavMeshObstacle obstacle;

	[SyncVar]
	public bool isOpen;

	[SyncVar]
	public bool flipped;

	private float current;

	private float target;

	private BarricadeDoor partner;

	public bool NetworkisOpen
	{
		get
		{
			return isOpen;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isOpen, 1uL, null);
		}
	}

	public bool Networkflipped
	{
		get
		{
			return flipped;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref flipped, 2uL, null);
		}
	}

	public override void OnStartServer()
	{
		Invoke("FindPartner", 0.2f);
	}

	[Server]
	private void FindPartner()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void BarricadeDoor::FindPartner()' called when server was not active");
			return;
		}
		Collider[] array = Physics.OverlapSphere(base.transform.position, pairRange);
		for (int i = 0; i < array.Length; i++)
		{
			BarricadeDoor componentInParent = array[i].GetComponentInParent<BarricadeDoor>();
			if (!(componentInParent == null) && !(componentInParent == this) && !(componentInParent.partner != null) && !(Vector3.Angle(base.transform.forward, componentInParent.transform.forward) > 20f))
			{
				partner = componentInParent;
				componentInParent.partner = this;
				Vector3 normalized = (base.transform.forward + componentInParent.transform.forward).normalized;
				bool flag = (Networkflipped = Vector3.Dot(componentInParent.transform.position - base.transform.position, normalized) > 0f);
				componentInParent.Networkflipped = !flag;
				break;
			}
		}
	}

	private void Update()
	{
		Transform transform = (flipped ? hingeLeft : hingeRight);
		Transform transform2 = (flipped ? hingeRight : hingeLeft);
		if (transform == null)
		{
			return;
		}
		if (!transform.gameObject.activeSelf)
		{
			transform.gameObject.SetActive(value: true);
		}
		if (transform2 != null && transform2.gameObject.activeSelf)
		{
			transform2.gameObject.SetActive(value: false);
		}
		target = ((!isOpen) ? 0f : (flipped ? (0f - openAngle) : openAngle));
		current = Mathf.MoveTowards(current, target, speed * Time.deltaTime);
		transform.localRotation = Quaternion.Euler(0f, current, 0f);
		if (obstacle != null && obstacle.enabled == isOpen)
		{
			obstacle.enabled = !isOpen;
		}
		int num = (isOpen ? LayerMask.NameToLayer("Default") : LayerMask.NameToLayer("Barrier"));
		if (base.gameObject.layer != num)
		{
			base.gameObject.layer = num;
			Transform[] componentsInChildren = GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].gameObject.layer = num;
			}
		}
	}

	[Server]
	public void Toggle()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void BarricadeDoor::Toggle()' called when server was not active");
			return;
		}
		NetworkisOpen = !isOpen;
		if (partner != null)
		{
			partner.NetworkisOpen = isOpen;
		}
	}

	public override void OnStopServer()
	{
		if (partner != null)
		{
			partner.partner = null;
			partner = null;
		}
	}

	private void Awake()
	{
		obstacle = GetComponent<NavMeshObstacle>();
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
			writer.WriteBool(isOpen);
			writer.WriteBool(flipped);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isOpen);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteBool(flipped);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isOpen, null, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref flipped, null, reader.ReadBool());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isOpen, null, reader.ReadBool());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref flipped, null, reader.ReadBool());
		}
	}
}
