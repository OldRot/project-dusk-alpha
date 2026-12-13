using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class PlayerVehicleInteraction : NetworkBehaviour
{
	public float enterRange = 3f;

	private Camera cam;

	private bool showingPrompt;

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
	}

	private void Update()
	{
		if (!base.isLocalPlayer || UIState.MenuOpen)
		{
			return;
		}
		Vehicle lookedVehicle = GetLookedVehicle();
		FuelStation fuelStation = ((lookedVehicle == null) ? GetLookedStation() : null);
		if (base.transform.parent == null && lookedVehicle != null)
		{
			InteractPrompt.Show("E", "", "");
			showingPrompt = true;
		}
		else if (base.transform.parent == null && fuelStation != null)
		{
			Vehicle vehicle = fuelStation.FindVehicleInRange();
			string status = ((vehicle == null) ? "Menzilde doldurulacak araç yok" : (fuelStation.isFilling ? "Benzin dolduruluyor..." : ((!(vehicle.currentFuel >= vehicle.maxFuel)) ? "" : "Depo dolu")));
			InteractPrompt.Show("E", "", status);
			showingPrompt = true;
		}
		else if (showingPrompt)
		{
			InteractPrompt.Hide();
			showingPrompt = false;
		}
		if (!Input.GetKeyDown(KeyCode.E))
		{
			return;
		}
		if (lookedVehicle != null)
		{
			if (lookedVehicle.IsFlipped())
			{
				lookedVehicle.CmdFlipUpright();
			}
			else if (lookedVehicle.driverNetId == 0)
			{
				lookedVehicle.CmdEnter(base.netIdentity);
			}
		}
		else if (fuelStation != null)
		{
			CmdUseStation(fuelStation.netIdentity);
		}
	}

	[Command]
	private void CmdUseStation(NetworkIdentity stationId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(stationId);
		SendCommandInternal("System.Void PlayerVehicleInteraction::CmdUseStation(Mirror.NetworkIdentity)", 511038410, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private Vehicle GetLookedVehicle()
	{
		if (cam == null)
		{
			return null;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, enterRange))
		{
			return null;
		}
		return hitInfo.collider.GetComponentInParent<Vehicle>();
	}

	private FuelStation GetLookedStation()
	{
		if (cam == null)
		{
			return null;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, enterRange))
		{
			return null;
		}
		return hitInfo.collider.GetComponentInParent<FuelStation>();
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdUseStation__NetworkIdentity(NetworkIdentity stationId)
	{
		if (stationId == null)
		{
			return;
		}
		FuelStation component = stationId.GetComponent<FuelStation>();
		if (component == null)
		{
			return;
		}
		Collider[] array = Physics.OverlapSphere(component.transform.position, component.range);
		Vehicle vehicle = null;
		float num = float.MaxValue;
		Collider[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			Vehicle componentInParent = array2[i].GetComponentInParent<Vehicle>();
			if (!(componentInParent == null) && componentInParent.usesFuel && !(componentInParent.currentFuel >= componentInParent.maxFuel))
			{
				float num2 = Vector3.Distance(component.transform.position, componentInParent.transform.position);
				if (num2 < num)
				{
					num = num2;
					vehicle = componentInParent;
				}
			}
		}
		if (vehicle != null)
		{
			component.StartFilling(vehicle);
		}
	}

	protected static void InvokeUserCode_CmdUseStation__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdUseStation called on client.");
		}
		else
		{
			((PlayerVehicleInteraction)obj).UserCode_CmdUseStation__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	static PlayerVehicleInteraction()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerVehicleInteraction), "System.Void PlayerVehicleInteraction::CmdUseStation(Mirror.NetworkIdentity)", InvokeUserCode_CmdUseStation__NetworkIdentity, requiresAuthority: true);
	}
}
