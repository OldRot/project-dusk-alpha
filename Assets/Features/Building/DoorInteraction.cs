using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class DoorInteraction : NetworkBehaviour
{
	public float range = 3f;

	private Camera cam;

	private bool showingPrompt;

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		BarricadePlacer component = GetComponent<BarricadePlacer>();
		int num;
		object obj;
		if (!UIState.MenuOpen)
		{
			if (component != null)
			{
				num = (component.IsPlacing() ? 1 : 0);
				if (num != 0)
				{
					goto IL_0037;
				}
			}
			else
			{
				num = 0;
			}
			obj = GetLookedDoor();
			goto IL_0038;
		}
		num = 1;
		goto IL_0037;
		IL_0038:
		BarricadeDoor barricadeDoor = (BarricadeDoor)obj;
		if (barricadeDoor != null)
		{
			InteractPrompt.Show("E", barricadeDoor.isOpen ? "Kapat" : "Aç", "");
			showingPrompt = true;
		}
		else if (showingPrompt)
		{
			InteractPrompt.Hide();
			showingPrompt = false;
		}
		if (num == 0 && Input.GetKeyDown(KeyCode.E) && barricadeDoor != null)
		{
			CmdToggleDoor(barricadeDoor.netIdentity);
		}
		return;
		IL_0037:
		obj = null;
		goto IL_0038;
	}

	private BarricadeDoor GetLookedDoor()
	{
		if (cam == null)
		{
			return null;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, range))
		{
			return null;
		}
		return hitInfo.collider.GetComponentInParent<BarricadeDoor>();
	}

	[Command]
	private void CmdToggleDoor(NetworkIdentity doorId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(doorId);
		SendCommandInternal("System.Void DoorInteraction::CmdToggleDoor(Mirror.NetworkIdentity)", -20973272, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdToggleDoor__NetworkIdentity(NetworkIdentity doorId)
	{
		if (!(doorId == null))
		{
			BarricadeDoor component = doorId.GetComponent<BarricadeDoor>();
			if (!(component == null) && !(Vector3.Distance(base.transform.position, component.transform.position) > range + 2f))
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
			((DoorInteraction)obj).UserCode_CmdToggleDoor__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	static DoorInteraction()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(DoorInteraction), "System.Void DoorInteraction::CmdToggleDoor(Mirror.NetworkIdentity)", InvokeUserCode_CmdToggleDoor__NetworkIdentity, requiresAuthority: true);
	}
}
