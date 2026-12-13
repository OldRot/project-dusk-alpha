using System;
using System.Runtime.InteropServices;
using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class FlashlightController : NetworkBehaviour
{
	[Header("Ayarlar")]
	public string flashlightItemID = "flashlight";

	public KeyCode toggleKey = KeyCode.F;

	[Header("Referans")]
	[Tooltip("Oyuncunun kafasındaki Spot Light")]
	public Light lightSource;

	[SyncVar(hook = "OnStateChanged")]
	private bool isOn;

	private PlayerInventory inventory;

	private Camera cam;

	public Action<bool, bool> _Mirror_SyncVarHookDelegate_isOn;

	public bool NetworkisOn
	{
		get
		{
			return isOn;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isOn, 1uL, _Mirror_SyncVarHookDelegate_isOn);
		}
	}

	private void Awake()
	{
		inventory = GetComponent<PlayerInventory>();
		cam = GetComponentInChildren<Camera>();
		if (lightSource != null)
		{
			lightSource.enabled = false;
		}
	}

	private void Update()
	{
		if (base.isLocalPlayer && inventory != null)
		{
			bool flag = inventory.HasGear(flashlightItemID);
			if (!flag && isOn)
			{
				CmdSetOn(value: false);
			}
			else if (flag && !UIState.MenuOpen && Input.GetKeyDown(toggleKey))
			{
				CmdSetOn(!isOn);
			}
		}
		if (isOn && base.isLocalPlayer && cam != null && lightSource != null)
		{
			lightSource.transform.rotation = cam.transform.rotation;
		}
	}

	[Command]
	private void CmdSetOn(bool value)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteBool(value);
		SendCommandInternal("System.Void FlashlightController::CmdSetOn(System.Boolean)", 1417724985, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private void OnStateChanged(bool oldValue, bool newValue)
	{
		if (lightSource != null)
		{
			lightSource.enabled = newValue;
		}
	}

	public FlashlightController()
	{
		_Mirror_SyncVarHookDelegate_isOn = OnStateChanged;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdSetOn__Boolean(bool value)
	{
		NetworkisOn = value;
	}

	protected static void InvokeUserCode_CmdSetOn__Boolean(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdSetOn called on client.");
		}
		else
		{
			((FlashlightController)obj).UserCode_CmdSetOn__Boolean(reader.ReadBool());
		}
	}

	static FlashlightController()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(FlashlightController), "System.Void FlashlightController::CmdSetOn(System.Boolean)", InvokeUserCode_CmdSetOn__Boolean, requiresAuthority: true);
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteBool(isOn);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isOn);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isOn, _Mirror_SyncVarHookDelegate_isOn, reader.ReadBool());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isOn, _Mirror_SyncVarHookDelegate_isOn, reader.ReadBool());
		}
	}
}
