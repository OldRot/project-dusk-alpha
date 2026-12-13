using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class PlayerLooter : NetworkBehaviour
{
	public float lootRange = 3f;

	private Camera cam;

	private PlayerInventory inventory;

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
		inventory = GetComponent<PlayerInventory>();
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		ContainerUI component = GetComponent<ContainerUI>();
		if (component != null && component.IsOpen)
		{
			if (Input.GetKeyDown(KeyCode.E))
			{
				component.Close();
			}
			return;
		}
		InventoryUI component2 = GetComponent<InventoryUI>();
		if ((!(component2 != null) || !component2.IsOpen) && Input.GetKeyDown(KeyCode.E))
		{
			TryLoot();
		}
	}

	private void TryLoot()
	{
		if (cam == null || !Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, lootRange, -1, QueryTriggerInteraction.Collide))
		{
			return;
		}
		LootContainer componentInParent = hitInfo.collider.GetComponentInParent<LootContainer>();
		if (componentInParent != null)
		{
			BuildSlot componentInParent2 = componentInParent.GetComponentInParent<BuildSlot>();
			if (componentInParent2 != null && !componentInParent2.isBuilt)
			{
				return;
			}
			ContainerUI component = GetComponent<ContainerUI>();
			if (component != null)
			{
				if (component.IsOpen)
				{
					component.Close();
				}
				else
				{
					component.Open(componentInParent);
				}
			}
			return;
		}
		Door componentInParent3 = hitInfo.collider.GetComponentInParent<Door>();
		if (componentInParent3 != null)
		{
			if (componentInParent3.isBroken)
			{
				CmdRepairDoor(componentInParent3.netIdentity);
			}
			else
			{
				CmdToggleDoor(componentInParent3.netIdentity);
			}
			return;
		}
		ConsumablePickup componentInParent4 = hitInfo.collider.GetComponentInParent<ConsumablePickup>();
		if (componentInParent4 != null)
		{
			CmdPickup(componentInParent4.netIdentity);
		}
	}

	[Command]
	private void CmdPickup(NetworkIdentity pickupId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(pickupId);
		SendCommandInternal("System.Void PlayerLooter::CmdPickup(Mirror.NetworkIdentity)", 735495244, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdToggleDoor(NetworkIdentity doorId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(doorId);
		SendCommandInternal("System.Void PlayerLooter::CmdToggleDoor(Mirror.NetworkIdentity)", 1933622868, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdRepairDoor(NetworkIdentity doorId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(doorId);
		SendCommandInternal("System.Void PlayerLooter::CmdRepairDoor(Mirror.NetworkIdentity)", -1432714255, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdPickup__NetworkIdentity(NetworkIdentity pickupId)
	{
		if (!(pickupId == null))
		{
			ConsumablePickup component = pickupId.GetComponent<ConsumablePickup>();
			PlayerInventory component2 = GetComponent<PlayerInventory>();
			if (component != null && component2 != null)
			{
				component.Pickup(component2);
			}
		}
	}

	protected static void InvokeUserCode_CmdPickup__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdPickup called on client.");
		}
		else
		{
			((PlayerLooter)obj).UserCode_CmdPickup__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	protected void UserCode_CmdToggleDoor__NetworkIdentity(NetworkIdentity doorId)
	{
		if (doorId == null)
		{
			return;
		}
		Door component = doorId.GetComponent<Door>();
		if (!(component == null))
		{
			Collider componentInChildren = component.GetComponentInChildren<Collider>();
			if (!(((componentInChildren != null) ? Vector3.Distance(base.transform.position, componentInChildren.ClosestPoint(base.transform.position)) : Vector3.Distance(base.transform.position, component.transform.position)) > lootRange + 2f))
			{
				component.Toggle();
			}
		}
	}

	protected static void InvokeUserCode_CmdToggleDoor__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdToggleDoor called on client.");
		}
		else
		{
			((PlayerLooter)obj).UserCode_CmdToggleDoor__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	protected void UserCode_CmdRepairDoor__NetworkIdentity(NetworkIdentity doorId)
	{
		if (doorId == null)
		{
			return;
		}
		Door component = doorId.GetComponent<Door>();
		if (!(component == null) && component.isBroken && !(Vector3.Distance(base.transform.position, component.transform.position) > lootRange + 3f))
		{
			PlayerInventory component2 = GetComponent<PlayerInventory>();
			if (!(component2 == null))
			{
				component.TryRepair(component2);
			}
		}
	}

	protected static void InvokeUserCode_CmdRepairDoor__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdRepairDoor called on client.");
		}
		else
		{
			((PlayerLooter)obj).UserCode_CmdRepairDoor__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	static PlayerLooter()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerLooter), "System.Void PlayerLooter::CmdPickup(Mirror.NetworkIdentity)", InvokeUserCode_CmdPickup__NetworkIdentity, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerLooter), "System.Void PlayerLooter::CmdToggleDoor(Mirror.NetworkIdentity)", InvokeUserCode_CmdToggleDoor__NetworkIdentity, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerLooter), "System.Void PlayerLooter::CmdRepairDoor(Mirror.NetworkIdentity)", InvokeUserCode_CmdRepairDoor__NetworkIdentity, requiresAuthority: true);
	}
}
