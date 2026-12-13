using System.Runtime.InteropServices;
using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class Vehicle : NetworkBehaviour
{
	[Header("Sürüş")]
	public float motorForce = 12f;

	public float maxSpeed = 20f;

	public float turnSpeed = 60f;

	public float brakeForce = 8f;

	public float downForce = 5f;

	public float sideFriction = 5f;

	public Vector3 centerOfMassOffset = new Vector3(0f, -0.6f, 0f);

	[Header("Devrilme")]
	public float flipAngle = 60f;

	public bool canFlip = true;

	[Header("Yakıt")]
	public bool usesFuel = true;

	public float maxFuel = 100f;

	public float fuelBurnRate = 0.8f;

	public float idleBurnRate = 0.15f;

	[SyncVar]
	public float currentFuel;

	[Header("Bisiklet")]
	public bool usesStamina;

	public float sprintMultiplier = 1.6f;

	public float staminaDrain = 12f;

	[Header("Binme")]
	public float enterRange = 3f;

	public Transform exitPoint;

	[SyncVar]
	public uint driverNetId;

	[Tooltip("Sahnedeki araçlar için benzersiz kimlik (craftlananlar boş bırakır)")]
	public string vehicleID;

	private GameObject driverObject;

	private Rigidbody rb;

	private float inputH;

	private float inputV;

	private bool wantsSprint;

	[HideInInspector]
	public string sourceItemID;

	[HideInInspector]
	public bool loadedFromSave;

	public float NetworkcurrentFuel
	{
		get
		{
			return currentFuel;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref currentFuel, 1uL, null);
		}
	}

	public uint NetworkdriverNetId
	{
		get
		{
			return driverNetId;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref driverNetId, 2uL, null);
		}
	}

	private void Start()
	{
		rb = GetComponent<Rigidbody>();
		if (rb != null)
		{
			rb.centerOfMass = centerOfMassOffset;
		}
		if (!loadedFromSave && currentFuel <= 0f)
		{
			NetworkcurrentFuel = maxFuel;
		}
	}

	public override void OnStartServer()
	{
		if (!loadedFromSave)
		{
			NetworkcurrentFuel = maxFuel;
		}
	}

	public bool IsFlipped()
	{
		if (!canFlip)
		{
			return false;
		}
		return Vector3.Angle(base.transform.up, Vector3.up) > flipAngle;
	}

	private void Update()
	{
		if (!(driverObject == null) && driverObject.TryGetComponent<NetworkIdentity>(out var component) && component.isLocalPlayer)
		{
			inputH = Input.GetAxis("Horizontal");
			inputV = Input.GetAxis("Vertical");
			wantsSprint = Input.GetKey(KeyCode.LeftShift);
			if (Input.GetKeyDown(KeyCode.E))
			{
				CmdExit();
			}
		}
	}

	private void FixedUpdate()
	{
		if (driverObject == null || rb == null || !driverObject.TryGetComponent<NetworkIdentity>(out var component) || !component.isLocalPlayer)
		{
			return;
		}
		PlayerMovement component2 = driverObject.GetComponent<PlayerMovement>();
		if (component2 != null && (!usesStamina || !wantsSprint || !(Mathf.Abs(inputV) > 0.1f)))
		{
			component2.TickStaminaOnly(Time.fixedDeltaTime);
		}
		if (IsFlipped())
		{
			return;
		}
		rb.AddForce(-base.transform.up * downForce, ForceMode.Acceleration);
		float f = Vector3.Dot(rb.linearVelocity, base.transform.forward);
		float magnitude = new Vector2(rb.linearVelocity.x, rb.linearVelocity.z).magnitude;
		if (usesFuel && currentFuel <= 0f)
		{
			rb.AddForce(-base.transform.up * downForce, ForceMode.Acceleration);
			if (magnitude > 0.3f)
			{
				Vector3 vector = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
				rb.AddForce(-vector.normalized * brakeForce * 1.5f, ForceMode.Acceleration);
			}
			else
			{
				rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
				rb.angularVelocity = Vector3.zero;
			}
			Vector3 vector2 = base.transform.right * Vector3.Dot(rb.linearVelocity, base.transform.right);
			rb.AddForce(-vector2 * sideFriction, ForceMode.Acceleration);
			return;
		}
		if (usesFuel && base.isServer)
		{
			float num = ((Mathf.Abs(inputV) > 0.1f) ? fuelBurnRate : idleBurnRate);
			NetworkcurrentFuel = Mathf.Max(0f, currentFuel - num * Time.fixedDeltaTime);
		}
		float num2 = 1f;
		if (usesStamina && wantsSprint && Mathf.Abs(inputV) > 0.1f)
		{
			PlayerMovement component3 = driverObject.GetComponent<PlayerMovement>();
			if (component3 != null && component3.HasStamina())
			{
				num2 = sprintMultiplier;
				component3.DrainStamina(staminaDrain * Time.fixedDeltaTime);
			}
		}
		if (Mathf.Abs(inputV) > 0.1f && Mathf.Abs(f) < maxSpeed * num2)
		{
			rb.AddForce(base.transform.forward * inputV * motorForce * num2, ForceMode.Acceleration);
		}
		else if (magnitude > 0.5f)
		{
			Vector3 vector3 = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
			rb.AddForce(-vector3.normalized * brakeForce, ForceMode.Acceleration);
		}
		else
		{
			rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
			rb.angularVelocity = Vector3.zero;
		}
		if (Mathf.Abs(f) > 0.5f)
		{
			float num3 = Mathf.Sign(f);
			float num4 = Mathf.Clamp01(Mathf.Abs(f) / 8f);
			base.transform.Rotate(Vector3.up * inputH * turnSpeed * num3 * num4 * Time.fixedDeltaTime);
		}
		Vector3 vector4 = base.transform.right * Vector3.Dot(rb.linearVelocity, base.transform.right);
		rb.AddForce(-vector4 * sideFriction, ForceMode.Acceleration);
	}

	[Server]
	public void AddFuel(float amount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void Vehicle::AddFuel(System.Single)' called when server was not active");
		}
		else
		{
			NetworkcurrentFuel = Mathf.Min(maxFuel, currentFuel + amount);
		}
	}

	[Command(requiresAuthority = false)]
	public void CmdFlipUpright()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendCommandInternal("System.Void Vehicle::CmdFlipUpright()", -1117616437, writer, 0, requiresAuthority: false);
		NetworkWriterPool.Return(writer);
	}

	[ClientRpc]
	private void RpcFlipUpright(Vector3 pos, Quaternion rot)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVector3(pos);
		writer.WriteQuaternion(rot);
		SendRPCInternal("System.Void Vehicle::RpcFlipUpright(UnityEngine.Vector3,UnityEngine.Quaternion)", -543945178, writer, 0, includeOwner: true);
		NetworkWriterPool.Return(writer);
	}

	[Command(requiresAuthority = false)]
	public void CmdEnter(NetworkIdentity playerIdentity)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(playerIdentity);
		SendCommandInternal("System.Void Vehicle::CmdEnter(Mirror.NetworkIdentity)", -1122575218, writer, 0, requiresAuthority: false);
		NetworkWriterPool.Return(writer);
	}

	[Command(requiresAuthority = false)]
	private void CmdExit()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendCommandInternal("System.Void Vehicle::CmdExit()", 1030136119, writer, 0, requiresAuthority: false);
		NetworkWriterPool.Return(writer);
	}

	[ClientRpc]
	private void RpcSetDriver(NetworkIdentity playerIdentity)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(playerIdentity);
		SendRPCInternal("System.Void Vehicle::RpcSetDriver(Mirror.NetworkIdentity)", -1098616997, writer, 0, includeOwner: true);
		NetworkWriterPool.Return(writer);
	}

	[ClientRpc]
	private void RpcClearDriver()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendRPCInternal("System.Void Vehicle::RpcClearDriver()", 557492881, writer, 0, includeOwner: true);
		NetworkWriterPool.Return(writer);
	}

	[Server]
	public void TeleportTo(Vector3 pos, Quaternion rot, float fuel)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void Vehicle::TeleportTo(UnityEngine.Vector3,UnityEngine.Quaternion,System.Single)' called when server was not active");
			return;
		}
		NetworkcurrentFuel = fuel;
		RpcTeleport(pos, rot);
	}

	[ClientRpc]
	private void RpcTeleport(Vector3 pos, Quaternion rot)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVector3(pos);
		writer.WriteQuaternion(rot);
		SendRPCInternal("System.Void Vehicle::RpcTeleport(UnityEngine.Vector3,UnityEngine.Quaternion)", -616302833, writer, 0, includeOwner: true);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdFlipUpright()
	{
		if (IsFlipped())
		{
			RpcFlipUpright(base.transform.position + Vector3.up * 1f, Quaternion.Euler(0f, base.transform.eulerAngles.y, 0f));
		}
	}

	protected static void InvokeUserCode_CmdFlipUpright(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdFlipUpright called on client.");
		}
		else
		{
			Vehicle vehicle = (Vehicle)obj;
			// Authority: only the current driver may flip the vehicle (Faz 3).
			if (senderConnection != null && senderConnection.identity != null && vehicle.driverNetId == senderConnection.identity.netId)
			{
				vehicle.UserCode_CmdFlipUpright();
			}
		}
	}

	protected void UserCode_RpcFlipUpright__Vector3__Quaternion(Vector3 pos, Quaternion rot)
	{
		base.transform.position = pos;
		base.transform.rotation = rot;
		if (rb != null)
		{
			rb.linearVelocity = Vector3.zero;
			rb.angularVelocity = Vector3.zero;
		}
	}

	protected static void InvokeUserCode_RpcFlipUpright__Vector3__Quaternion(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("RPC RpcFlipUpright called on server.");
		}
		else
		{
			((Vehicle)obj).UserCode_RpcFlipUpright__Vector3__Quaternion(reader.ReadVector3(), reader.ReadQuaternion());
		}
	}

	protected void UserCode_CmdEnter__NetworkIdentity(NetworkIdentity playerIdentity)
	{
		// Defense in depth (Faz 3 authority hardening): empty seat, sane range.
		// Sender-ownership is additionally enforced in the invoker below.
		if (playerIdentity == null || driverNetId != 0 || IsFlipped())
		{
			return;
		}
		if (Vector3.Distance(playerIdentity.transform.position, base.transform.position) > 6f)
		{
			return;
		}
		NetworkdriverNetId = playerIdentity.netId;
		RpcSetDriver(playerIdentity);
		base.netIdentity.AssignClientAuthority(playerIdentity.connectionToClient);
	}

	protected static void InvokeUserCode_CmdEnter__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdEnter called on client.");
		}
		else
		{
			NetworkIdentity playerIdentity = reader.ReadNetworkIdentity();
			Vehicle vehicle = (Vehicle)obj;
			// Authority: sender must own the player identity being seated (Faz 3).
			if (playerIdentity == null || senderConnection == null || playerIdentity.connectionToClient != senderConnection)
			{
				return;
			}
			if (Vector3.Distance(playerIdentity.transform.position, vehicle.transform.position) > 6f)
			{
				return;
			}
			vehicle.UserCode_CmdEnter__NetworkIdentity(playerIdentity);
		}
	}

	protected void UserCode_CmdExit()
	{
		NetworkdriverNetId = 0u;
		base.netIdentity.RemoveClientAuthority();
		RpcClearDriver();
	}

	protected static void InvokeUserCode_CmdExit(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdExit called on client.");
		}
		else
		{
			Vehicle vehicle = (Vehicle)obj;
			// Authority: only the current driver may exit (Faz 3).
			if (senderConnection != null && senderConnection.identity != null && vehicle.driverNetId == senderConnection.identity.netId)
			{
				vehicle.UserCode_CmdExit();
			}
		}
	}

	protected void UserCode_RpcSetDriver__NetworkIdentity(NetworkIdentity playerIdentity)
	{
		driverObject = playerIdentity.gameObject;
		driverObject.transform.SetParent(base.transform);
		driverObject.transform.localPosition = new Vector3(0f, 1f, 0f);
		driverObject.transform.localRotation = Quaternion.identity;
		if (driverObject.TryGetComponent<CharacterController>(out var component))
		{
			component.enabled = false;
		}
		if (driverObject.TryGetComponent<PlayerMovement>(out var component2))
		{
			component2.enabled = false;
		}
		Renderer componentInChildren = driverObject.GetComponentInChildren<Renderer>();
		if (componentInChildren != null)
		{
			componentInChildren.enabled = false;
		}
	}

	protected static void InvokeUserCode_RpcSetDriver__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("RPC RpcSetDriver called on server.");
		}
		else
		{
			((Vehicle)obj).UserCode_RpcSetDriver__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	protected void UserCode_RpcClearDriver()
	{
		if (driverObject != null)
		{
			driverObject.transform.SetParent(null);
			Vector3 position = ((exitPoint != null) ? exitPoint.position : (base.transform.position + base.transform.right * 2f));
			position.y += 1.5f;
			driverObject.transform.position = position;
			driverObject.transform.rotation = Quaternion.identity;
			if (driverObject.TryGetComponent<CharacterController>(out var component))
			{
				component.enabled = true;
			}
			if (driverObject.TryGetComponent<PlayerMovement>(out var component2))
			{
				component2.enabled = true;
			}
			Renderer componentInChildren = driverObject.GetComponentInChildren<Renderer>();
			if (componentInChildren != null)
			{
				componentInChildren.enabled = true;
			}
			driverObject = null;
		}
	}

	protected static void InvokeUserCode_RpcClearDriver(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("RPC RpcClearDriver called on server.");
		}
		else
		{
			((Vehicle)obj).UserCode_RpcClearDriver();
		}
	}

	protected void UserCode_RpcTeleport__Vector3__Quaternion(Vector3 pos, Quaternion rot)
	{
		if (rb == null)
		{
			rb = GetComponent<Rigidbody>();
		}
		if (rb != null)
		{
			rb.linearVelocity = Vector3.zero;
			rb.angularVelocity = Vector3.zero;
		}
		base.transform.position = pos;
		base.transform.rotation = rot;
	}

	protected static void InvokeUserCode_RpcTeleport__Vector3__Quaternion(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			Debug.LogError("RPC RpcTeleport called on server.");
		}
		else
		{
			((Vehicle)obj).UserCode_RpcTeleport__Vector3__Quaternion(reader.ReadVector3(), reader.ReadQuaternion());
		}
	}

	static Vehicle()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(Vehicle), "System.Void Vehicle::CmdFlipUpright()", InvokeUserCode_CmdFlipUpright, requiresAuthority: false);
		RemoteProcedureCalls.RegisterCommand(typeof(Vehicle), "System.Void Vehicle::CmdEnter(Mirror.NetworkIdentity)", InvokeUserCode_CmdEnter__NetworkIdentity, requiresAuthority: false);
		RemoteProcedureCalls.RegisterCommand(typeof(Vehicle), "System.Void Vehicle::CmdExit()", InvokeUserCode_CmdExit, requiresAuthority: false);
		RemoteProcedureCalls.RegisterRpc(typeof(Vehicle), "System.Void Vehicle::RpcFlipUpright(UnityEngine.Vector3,UnityEngine.Quaternion)", InvokeUserCode_RpcFlipUpright__Vector3__Quaternion);
		RemoteProcedureCalls.RegisterRpc(typeof(Vehicle), "System.Void Vehicle::RpcSetDriver(Mirror.NetworkIdentity)", InvokeUserCode_RpcSetDriver__NetworkIdentity);
		RemoteProcedureCalls.RegisterRpc(typeof(Vehicle), "System.Void Vehicle::RpcClearDriver()", InvokeUserCode_RpcClearDriver);
		RemoteProcedureCalls.RegisterRpc(typeof(Vehicle), "System.Void Vehicle::RpcTeleport(UnityEngine.Vector3,UnityEngine.Quaternion)", InvokeUserCode_RpcTeleport__Vector3__Quaternion);
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteFloat(currentFuel);
			writer.WriteVarUInt(driverNetId);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteFloat(currentFuel);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteVarUInt(driverNetId);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref currentFuel, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref driverNetId, null, reader.ReadVarUInt());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref currentFuel, null, reader.ReadFloat());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref driverNetId, null, reader.ReadVarUInt());
		}
	}
}
