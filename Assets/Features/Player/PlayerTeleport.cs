using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class PlayerTeleport : NetworkBehaviour
{
	[Server]
	public void ServerTeleport(Vector3 pos, float rotY)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerTeleport::ServerTeleport(UnityEngine.Vector3,System.Single)' called when server was not active");
		}
		else
		{
			TargetTeleport(base.connectionToClient, pos, rotY);
		}
	}

	[TargetRpc]
	private void TargetTeleport(NetworkConnection target, Vector3 pos, float rotY)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVector3(pos);
		writer.WriteFloat(rotY);
		SendTargetRPCInternal(target, "System.Void PlayerTeleport::TargetTeleport(Mirror.NetworkConnection,UnityEngine.Vector3,System.Single)", 1064279758, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_TargetTeleport__NetworkConnection__Vector3__Single(NetworkConnection target, Vector3 pos, float rotY)
	{
		CharacterController component = GetComponent<CharacterController>();
		if (component != null)
		{
			component.enabled = false;
		}
		base.transform.position = pos;
		base.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
		if (component != null)
		{
			component.enabled = true;
		}
	}

	protected static void InvokeUserCode_TargetTeleport__NetworkConnection__Vector3__Single(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("TargetRPC TargetTeleport called on server.");
		}
		else
		{
			((PlayerTeleport)obj).UserCode_TargetTeleport__NetworkConnection__Vector3__Single(null, reader.ReadVector3(), reader.ReadFloat());
		}
	}

	static PlayerTeleport()
	{
		RemoteProcedureCalls.RegisterRpc(typeof(PlayerTeleport), "System.Void PlayerTeleport::TargetTeleport(Mirror.NetworkConnection,UnityEngine.Vector3,System.Single)", InvokeUserCode_TargetTeleport__NetworkConnection__Vector3__Single);
	}
}
