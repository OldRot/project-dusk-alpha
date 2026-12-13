using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;
using UnityEngine.UI;

public class BarricadeRemover : NetworkBehaviour
{
	[Header("Ayarlar")]
	public float range = 4f;

	public float holdTime = 2f;

	private Camera cam;

	private PlayerInventory inventory;

	private Slider bar;

	private float held;

	private BarricadeHealth target;

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
		inventory = GetComponent<PlayerInventory>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (!(canvas == null))
		{
			Transform transform = canvas.transform.Find("RemoveBar");
			if (transform != null)
			{
				bar = transform.GetComponent<Slider>();
				transform.gameObject.SetActive(value: false);
			}
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		if (UIState.MenuOpen || !Input.GetKey(KeyCode.G))
		{
			Reset();
			return;
		}
		BarricadeHealth looked = GetLooked();
		if (looked == null || looked != target)
		{
			target = looked;
			held = 0f;
		}
		if (target == null)
		{
			Reset();
			return;
		}
		held += Time.deltaTime;
		if (bar != null)
		{
			if (!bar.gameObject.activeSelf)
			{
				bar.gameObject.SetActive(value: true);
			}
			bar.value = Mathf.Clamp01(held / holdTime);
		}
		if (held >= holdTime)
		{
			CmdRemove(target.netIdentity);
			Reset();
		}
	}

	private void Reset()
	{
		held = 0f;
		target = null;
		if (bar != null && bar.gameObject.activeSelf)
		{
			bar.gameObject.SetActive(value: false);
		}
	}

	private BarricadeHealth GetLooked()
	{
		if (cam == null)
		{
			return null;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, range))
		{
			return null;
		}
		return hitInfo.collider.GetComponentInParent<BarricadeHealth>();
	}

	[Command]
	private void CmdRemove(NetworkIdentity barricadeId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(barricadeId);
		SendCommandInternal("System.Void BarricadeRemover::CmdRemove(Mirror.NetworkIdentity)", -1426504327, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdRemove__NetworkIdentity(NetworkIdentity barricadeId)
	{
		if (barricadeId == null)
		{
			return;
		}
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (inventory == null)
		{
			return;
		}
		BarricadeHealth component = barricadeId.GetComponent<BarricadeHealth>();
		if (!(component == null) && !(Vector3.Distance(base.transform.position, component.transform.position) > range + 3f))
		{
			string sourceItemID = component.sourceItemID;
			if (!string.IsNullOrEmpty(sourceItemID) && inventory.AddItemPartial(sourceItemID, 1) <= 0)
			{
				NetworkServer.Destroy(component.gameObject);
			}
		}
	}

	protected static void InvokeUserCode_CmdRemove__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdRemove called on client.");
		}
		else
		{
			((BarricadeRemover)obj).UserCode_CmdRemove__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	static BarricadeRemover()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(BarricadeRemover), "System.Void BarricadeRemover::CmdRemove(Mirror.NetworkIdentity)", InvokeUserCode_CmdRemove__NetworkIdentity, requiresAuthority: true);
	}
}
