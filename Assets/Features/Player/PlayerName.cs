using System.Runtime.InteropServices;
using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class PlayerName : NetworkBehaviour
{
	[SyncVar]
	public string playerName = "Oyuncu";

	public string NetworkplayerName
	{
		get
		{
			return playerName;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref playerName, 1uL, null);
		}
	}

	public override void OnStartLocalPlayer()
	{
		string newName = PlayerPrefs.GetString("PlayerName", "Oyuncu");
		CmdSetName(newName);
	}

	[Command]
	private void CmdSetName(string newName)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteString(newName);
		SendCommandInternal("System.Void PlayerName::CmdSetName(System.String)", 1661542820, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdSetName__String(string newName)
	{
		if (string.IsNullOrWhiteSpace(newName))
		{
			newName = "Oyuncu";
		}
		NetworkplayerName = newName;
	}

	protected static void InvokeUserCode_CmdSetName__String(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdSetName called on client.");
		}
		else
		{
			((PlayerName)obj).UserCode_CmdSetName__String(reader.ReadString());
		}
	}

	static PlayerName()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerName), "System.Void PlayerName::CmdSetName(System.String)", InvokeUserCode_CmdSetName__String, requiresAuthority: true);
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteString(playerName);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteString(playerName);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref playerName, null, reader.ReadString());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref playerName, null, reader.ReadString());
		}
	}
}
