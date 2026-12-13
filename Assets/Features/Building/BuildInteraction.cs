using Mirror;
using Mirror.RemoteCalls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildInteraction : NetworkBehaviour
{
	public float interactRange = 4f;

	public float buildTime = 3f;

	private GameObject buildPanel;

	private Slider progressBar;

	private TextMeshProUGUI infoText;

	private Camera cam;

	private PlayerInventory inventory;

	private bool panelOpen;

	private bool isBuilding;

	private float buildTimer;

	private BuildSlot currentSlot;

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
		inventory = GetComponent<PlayerInventory>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("BuildPanel");
		if (transform == null)
		{
			return;
		}
		buildPanel = transform.gameObject;
		Transform transform2 = transform.Find("BuildProgressBar");
		if (transform2 != null)
		{
			progressBar = transform2.GetComponent<Slider>();
		}
		Transform transform3 = transform.Find("BuildInfoText");
		if (transform3 != null)
		{
			infoText = transform3.GetComponent<TextMeshProUGUI>();
		}
		Transform transform4 = transform.Find("BuildButton");
		if (transform4 != null)
		{
			Button component = transform4.GetComponent<Button>();
			if (component != null)
			{
				component.onClick.RemoveAllListeners();
				component.onClick.AddListener(StartBuilding);
			}
		}
		buildPanel.SetActive(value: false);
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		UIState.SetOpen(this, panelOpen);
		if (Input.GetKeyDown(KeyCode.E))
		{
			if (panelOpen)
			{
				ClosePanel();
			}
			else
			{
				BuildSlot lookedSlot = GetLookedSlot();
				if (lookedSlot != null && !lookedSlot.isBuilt)
				{
					currentSlot = lookedSlot;
					OpenPanel();
				}
			}
		}
		if (panelOpen && !isBuilding && infoText != null && currentSlot != null)
		{
			infoText.text = currentSlot.buildName + "\n" + CostText(currentSlot);
		}
		if (!isBuilding)
		{
			return;
		}
		if (currentSlot == null || DistanceToSlot(currentSlot) > interactRange + 1f)
		{
			CancelBuilding();
			return;
		}
		buildTimer += Time.deltaTime;
		if (progressBar != null)
		{
			progressBar.value = buildTimer / buildTime;
		}
		if (buildTimer >= buildTime)
		{
			FinishBuilding();
		}
	}

	private float DistanceToSlot(BuildSlot slot)
	{
		if (slot == null)
		{
			return float.MaxValue;
		}
		Collider componentInChildren = slot.GetComponentInChildren<Collider>();
		if (componentInChildren != null)
		{
			return Vector3.Distance(base.transform.position, componentInChildren.ClosestPoint(base.transform.position));
		}
		return Vector3.Distance(base.transform.position, slot.transform.position);
	}

	private BuildSlot GetLookedSlot()
	{
		if (cam == null)
		{
			return null;
		}
		if (Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, interactRange))
		{
			return hitInfo.collider.GetComponentInParent<BuildSlot>();
		}
		return null;
	}

	private void OpenPanel()
	{
		panelOpen = true;
		if (buildPanel != null)
		{
			buildPanel.SetActive(value: true);
		}
		Cursor.lockState = CursorLockMode.None;
		if (infoText != null && currentSlot != null)
		{
			infoText.text = currentSlot.buildName + "\n" + CostText(currentSlot);
		}
		UIState.SetOpen(this, isOpen: true);
	}

	private void ClosePanel()
	{
		panelOpen = false;
		if (buildPanel != null)
		{
			buildPanel.SetActive(value: false);
		}
		Cursor.lockState = CursorLockMode.Locked;
		UIState.SetOpen(this, isOpen: true);
	}

	private void StartBuilding()
	{
		if (!isBuilding && !(currentSlot == null) && !(inventory == null) && CanAfford(currentSlot))
		{
			isBuilding = true;
			buildTimer = 0f;
		}
	}

	private void CancelBuilding()
	{
		isBuilding = false;
		buildTimer = 0f;
		if (progressBar != null)
		{
			progressBar.value = 0f;
		}
		ClosePanel();
	}

	private void FinishBuilding()
	{
		isBuilding = false;
		CmdBuild(currentSlot.netIdentity);
		ClosePanel();
		if (progressBar != null)
		{
			progressBar.value = 0f;
		}
	}

	[Command]
	private void CmdBuild(NetworkIdentity slotId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(slotId);
		SendCommandInternal("System.Void BuildInteraction::CmdBuild(Mirror.NetworkIdentity)", 753308788, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private bool CanAfford(BuildSlot slot)
	{
		if (inventory == null || slot == null)
		{
			return false;
		}
		foreach (Recipe.Ingredient item in slot.buildCost)
		{
			if (!inventory.HasItem(item.itemID, item.amount))
			{
				return false;
			}
		}
		return true;
	}

	private string CostText(BuildSlot slot)
	{
		string text = "";
		foreach (Recipe.Ingredient item in slot.buildCost)
		{
			int num = ((inventory != null) ? inventory.CountItem(item.itemID) : 0);
			string text2 = ((num >= item.amount) ? "#88ff88" : "#ff6666");
			ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(item.itemID) : null);
			string text3 = ((itemData != null && !string.IsNullOrEmpty(itemData.displayName)) ? itemData.displayName : item.itemID);
			if (text.Length > 0)
			{
				text += "\n";
			}
			text += $"<color={text2}>{text3}  {num}/{item.amount}</color>";
		}
		return text;
	}

	private void OnDisable()
	{
		UIState.SetOpen(this, isOpen: false);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdBuild__NetworkIdentity(NetworkIdentity slotId)
	{
		if (slotId == null)
		{
			return;
		}
		BuildSlot component = slotId.GetComponent<BuildSlot>();
		if (component == null || component.isBuilt)
		{
			return;
		}
		PlayerInventory component2 = GetComponent<PlayerInventory>();
		if (component2 == null || DistanceToSlot(component) > interactRange + 2f || component.buildCost.Count == 0)
		{
			return;
		}
		foreach (Recipe.Ingredient item in component.buildCost)
		{
			if (!component2.HasItem(item.itemID, item.amount))
			{
				return;
			}
		}
		foreach (Recipe.Ingredient item2 in component.buildCost)
		{
			component2.RemoveItem(item2.itemID, item2.amount);
		}
		component.SetBuilt();
	}

	protected static void InvokeUserCode_CmdBuild__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdBuild called on client.");
		}
		else
		{
			((BuildInteraction)obj).UserCode_CmdBuild__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	static BuildInteraction()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(BuildInteraction), "System.Void BuildInteraction::CmdBuild(Mirror.NetworkIdentity)", InvokeUserCode_CmdBuild__NetworkIdentity, requiresAuthority: true);
	}
}
