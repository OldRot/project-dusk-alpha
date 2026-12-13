using System.Collections.Generic;
using Mirror;
using Mirror.RemoteCalls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ContainerUI : NetworkBehaviour
{
	[Header("Prefab")]
	public GameObject slotPrefab;

	[Header("Etkileşim")]
	public float interactRange = 3f;

	private GameObject panel;

	private Transform slotContainer;

	private TextMeshProUGUI titleText;

	private PlayerInventory inventory;

	private InventoryUI inventoryUI;

	private LootContainer current;

	private readonly List<InventorySlotUI> slotUIs = new List<InventorySlotUI>();

	private string[] cachedIDs;

	private int[] cachedAmounts;

	private Button upgradeButton;

	private TextMeshProUGUI upgradeText;

	private int hoveredIndex = -1;

	public bool IsOpen { get; private set; }

	public NetworkIdentity CurrentNetId
	{
		get
		{
			if (!(current != null))
			{
				return null;
			}
			return current.netIdentity;
		}
	}

	public override void OnStartLocalPlayer()
	{
		inventory = GetComponent<PlayerInventory>();
		inventoryUI = GetComponent<InventoryUI>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("ContainerPanel");
		if (transform == null)
		{
			return;
		}
		panel = transform.gameObject;
		Transform transform2;
		if ((transform2 = FindDeep(transform, "TitleText")) != null)
		{
			titleText = transform2.GetComponent<TextMeshProUGUI>();
		}
		if ((transform2 = FindDeep(transform, "SlotContainer")) != null)
		{
			slotContainer = transform2;
		}
		Transform transform3 = FindDeep(transform, "UpgradeButton");
		if (transform3 != null)
		{
			upgradeButton = transform3.GetComponent<Button>();
			upgradeText = transform3.GetComponentInChildren<TextMeshProUGUI>();
			if (upgradeButton != null)
			{
				upgradeButton.onClick.RemoveAllListeners();
				upgradeButton.onClick.AddListener(OnUpgradeClicked);
			}
		}
		panel.SetActive(value: false);
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		UIState.SetOpen(this, IsOpen);
		if (!IsOpen)
		{
			return;
		}
		if (Input.GetKeyDown(KeyCode.Escape))
		{
			Close();
			return;
		}
		if (current != null && current.Slot != null && slotUIs.Count != current.Capacity)
		{
			BuildSlots();
		}
		if (current == null || DistanceTo(current) > interactRange + 2f)
		{
			Close();
		}
		else
		{
			Refresh();
		}
	}

	public void Open(LootContainer container)
	{
		if (!(panel == null) && !(container == null))
		{
			current = container;
			IsOpen = true;
			panel.SetActive(value: true);
			if (titleText != null)
			{
				titleText.text = (container.isStorage ? "Sandık" : "Dolap");
			}
			BuildSlots();
			ForceRefresh();
			if (inventoryUI != null)
			{
				inventoryUI.SetOpen(open: true);
			}
			Cursor.lockState = CursorLockMode.None;
		}
	}

	public void Close()
	{
		IsOpen = false;
		current = null;
		if (panel != null)
		{
			panel.SetActive(value: false);
		}
		if (inventoryUI != null)
		{
			inventoryUI.SetOpen(open: false);
		}
		Cursor.lockState = CursorLockMode.Locked;
		TooltipUI.Hide();
	}

	private void BuildSlots()
	{
		slotUIs.Clear();
		if (slotContainer == null || slotPrefab == null)
		{
			return;
		}
		for (int num = slotContainer.childCount - 1; num >= 0; num--)
		{
			Object.Destroy(slotContainer.GetChild(num).gameObject);
		}
		int num2 = ((current != null) ? current.Capacity : 12);
		for (int i = 0; i < num2; i++)
		{
			InventorySlotUI component = Object.Instantiate(slotPrefab, slotContainer).GetComponent<InventorySlotUI>();
			if (!(component == null))
			{
				int index = i;
				component.Init(index, InventorySlotUI.Owner.Container, OnContainerSlotClicked, OnHoverEnter, OnHoverExit);
				slotUIs.Add(component);
			}
		}
		cachedIDs = new string[slotUIs.Count];
		cachedAmounts = new int[slotUIs.Count];
	}

	private void ForceRefresh()
	{
		if (cachedIDs != null)
		{
			for (int i = 0; i < cachedIDs.Length; i++)
			{
				cachedIDs[i] = null;
				cachedAmounts[i] = -1;
			}
			Refresh();
		}
	}

	private void Refresh()
	{
		if (current == null || ItemDatabase.Instance == null || cachedIDs == null)
		{
			return;
		}
		for (int i = 0; i < slotUIs.Count; i++)
		{
			string text = "";
			int num = 0;
			if (i < current.contents.Count)
			{
				InventorySlot inventorySlot = current.contents[i];
				if (!inventorySlot.IsEmpty)
				{
					text = inventorySlot.itemID;
					num = inventorySlot.amount;
				}
			}
			if (!(cachedIDs[i] == text) || cachedAmounts[i] != num)
			{
				cachedIDs[i] = text;
				cachedAmounts[i] = num;
				if (string.IsNullOrEmpty(text))
				{
					slotUIs[i].Clear();
					slotUIs[i].SetSelected(selected: false);
				}
				else
				{
					ItemData item = ItemDatabase.Instance.GetItem(text);
					slotUIs[i].SetContent((item != null) ? item.icon : null, num);
				}
				if (i == hoveredIndex)
				{
					OnHoverEnter(i);
				}
			}
		}
		RefreshUpgrade();
	}

	private void OnHoverEnter(int index)
	{
		if (current == null || index < 0 || index >= slotUIs.Count)
		{
			return;
		}
		hoveredIndex = index;
		if (index >= current.contents.Count)
		{
			return;
		}
		InventorySlot slot = current.contents[index];
		if (slot.IsEmpty)
		{
			slotUIs[index].SetSelected(selected: false);
			TooltipUI.Hide();
			return;
		}
		slotUIs[index].SetSelected(selected: true);
		if (ItemDatabase.Instance != null)
		{
			TooltipUI.Show(TooltipUI.BuildItemText(ItemDatabase.Instance.GetItem(slot.itemID), slot));
		}
	}

	private void OnHoverExit(int index)
	{
		if (index >= 0 && index < slotUIs.Count)
		{
			slotUIs[index].SetSelected(selected: false);
		}
		TooltipUI.Hide();
	}

	private void OnContainerSlotClicked(int index)
	{
		if (current == null || index < 0 || index >= current.contents.Count || current.contents[index].IsEmpty)
		{
			return;
		}
		if (Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftControl))
		{
			if (inventory == null)
			{
				return;
			}
			for (int i = 0; i < inventory.hotbar.Count; i++)
			{
				if (inventory.hotbar[i].IsEmpty)
				{
					inventory.CmdMoveContainerToHotbar(current.netIdentity, index, i, all: true);
					break;
				}
			}
		}
		else
		{
			int amount = ((!Input.GetKey(KeyCode.LeftShift)) ? 1 : 9999);
			CmdTake(current.netIdentity, index, amount);
		}
	}

	public void PutFromInventory(int inventoryIndex, bool all)
	{
		if (!(current == null))
		{
			CmdPut(current.netIdentity, inventoryIndex, (!all) ? 1 : 9999);
		}
	}

	public void TakeToInventory(int containerIndex, bool all)
	{
		if (!(current == null))
		{
			CmdTake(current.netIdentity, containerIndex, (!all) ? 1 : 9999);
		}
	}

	[Command]
	private void CmdTake(NetworkIdentity containerId, int index, int amount)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(containerId);
		writer.WriteVarInt(index);
		writer.WriteVarInt(amount);
		SendCommandInternal("System.Void ContainerUI::CmdTake(Mirror.NetworkIdentity,System.Int32,System.Int32)", 610599698, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdPut(NetworkIdentity containerId, int inventoryIndex, int amount)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(containerId);
		writer.WriteVarInt(inventoryIndex);
		writer.WriteVarInt(amount);
		SendCommandInternal("System.Void ContainerUI::CmdPut(Mirror.NetworkIdentity,System.Int32,System.Int32)", 1484675714, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private void RefreshUpgrade()
	{
		if (upgradeButton == null || current == null)
		{
			return;
		}
		BuildSlot slot = current.Slot;
		if (slot == null || !current.isStorage)
		{
			upgradeButton.gameObject.SetActive(value: false);
			return;
		}
		upgradeButton.gameObject.SetActive(value: true);
		if (slot.level >= slot.maxLevel)
		{
			if (upgradeText != null)
			{
				upgradeText.text = "Maksimum seviye";
			}
			upgradeButton.interactable = false;
			return;
		}
		List<Recipe.Ingredient> upgradeCost = slot.GetUpgradeCost();
		if (upgradeCost == null || upgradeCost.Count == 0)
		{
			if (upgradeText != null)
			{
				upgradeText.text = "Yükseltme tanımsız";
			}
			upgradeButton.interactable = false;
			return;
		}
		bool interactable = true;
		string text = "";
		foreach (Recipe.Ingredient item in upgradeCost)
		{
			int num = ((inventory != null) ? inventory.CountItem(item.itemID) : 0);
			if (num < item.amount)
			{
				interactable = false;
			}
			ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(item.itemID) : null);
			string arg = ((itemData != null && !string.IsNullOrEmpty(itemData.displayName)) ? itemData.displayName : item.itemID);
			if (text.Length > 0)
			{
				text += ", ";
			}
			text += $"{arg} {num}/{item.amount}";
		}
		if (upgradeText != null)
		{
			int num2 = slot.level + 1;
			int num3 = Mathf.Clamp(num2 - 1, 0, current.capacityPerLevel.Length - 1);
			upgradeText.text = $"Sv.{num2} → {current.capacityPerLevel[num3]} slot\n<size=70%>{text}</size>";
		}
		upgradeButton.interactable = interactable;
	}

	private void OnUpgradeClicked()
	{
		if (!(current == null) && !(current.Slot == null))
		{
			CmdUpgradeStorage(current.Slot.netIdentity);
		}
	}

	[Command]
	private void CmdUpgradeStorage(NetworkIdentity slotId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(slotId);
		SendCommandInternal("System.Void ContainerUI::CmdUpgradeStorage(Mirror.NetworkIdentity)", -381459306, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private float DistanceTo(LootContainer c)
	{
		if (c == null)
		{
			return float.MaxValue;
		}
		Collider componentInChildren = c.GetComponentInChildren<Collider>();
		if (componentInChildren != null)
		{
			return Vector3.Distance(base.transform.position, componentInChildren.ClosestPoint(base.transform.position));
		}
		return Vector3.Distance(base.transform.position, c.transform.position);
	}

	public void SwapInContainer(int a, int b)
	{
		if (!(current == null))
		{
			CmdSwapContainer(current.netIdentity, a, b);
		}
	}

	public void PutAtFromInventory(int inventoryIndex, int targetIndex, bool all)
	{
		if (!(current == null))
		{
			CmdPutAt(current.netIdentity, inventoryIndex, targetIndex, (!all) ? 1 : 9999);
		}
	}

	[Command]
	private void CmdSwapContainer(NetworkIdentity containerId, int a, int b)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(containerId);
		writer.WriteVarInt(a);
		writer.WriteVarInt(b);
		SendCommandInternal("System.Void ContainerUI::CmdSwapContainer(Mirror.NetworkIdentity,System.Int32,System.Int32)", -484647067, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdPutAt(NetworkIdentity containerId, int inventoryIndex, int targetIndex, int amount)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(containerId);
		writer.WriteVarInt(inventoryIndex);
		writer.WriteVarInt(targetIndex);
		writer.WriteVarInt(amount);
		SendCommandInternal("System.Void ContainerUI::CmdPutAt(Mirror.NetworkIdentity,System.Int32,System.Int32,System.Int32)", -1573937666, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private Transform FindDeep(Transform root, string name)
	{
		if (root.name == name)
		{
			return root;
		}
		foreach (Transform item in root)
		{
			Transform transform = FindDeep(item, name);
			if (transform != null)
			{
				return transform;
			}
		}
		return null;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdTake__NetworkIdentity__Int32__Int32(NetworkIdentity containerId, int index, int amount)
	{
		if (containerId == null)
		{
			return;
		}
		LootContainer component = containerId.GetComponent<LootContainer>();
		if (!(component == null))
		{
			PlayerInventory component2 = GetComponent<PlayerInventory>();
			if (!(component2 == null) && !(DistanceTo(component) > interactRange + 3f))
			{
				component.TakeItem(index, component2, amount);
			}
		}
	}

	protected static void InvokeUserCode_CmdTake__NetworkIdentity__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdTake called on client.");
		}
		else
		{
			((ContainerUI)obj).UserCode_CmdTake__NetworkIdentity__Int32__Int32(reader.ReadNetworkIdentity(), reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdPut__NetworkIdentity__Int32__Int32(NetworkIdentity containerId, int inventoryIndex, int amount)
	{
		if (containerId == null)
		{
			return;
		}
		LootContainer component = containerId.GetComponent<LootContainer>();
		if (!(component == null))
		{
			PlayerInventory component2 = GetComponent<PlayerInventory>();
			if (!(component2 == null) && !(DistanceTo(component) > interactRange + 3f))
			{
				component.PutItem(component2, inventoryIndex, amount);
			}
		}
	}

	protected static void InvokeUserCode_CmdPut__NetworkIdentity__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdPut called on client.");
		}
		else
		{
			((ContainerUI)obj).UserCode_CmdPut__NetworkIdentity__Int32__Int32(reader.ReadNetworkIdentity(), reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdUpgradeStorage__NetworkIdentity(NetworkIdentity slotId)
	{
		if (slotId == null)
		{
			return;
		}
		BuildSlot component = slotId.GetComponent<BuildSlot>();
		if (component == null || component.level >= component.maxLevel)
		{
			return;
		}
		LootContainer component2 = component.GetComponent<LootContainer>();
		if (component2 == null || DistanceTo(component2) > interactRange + 3f)
		{
			return;
		}
		PlayerInventory component3 = GetComponent<PlayerInventory>();
		if (component3 == null)
		{
			return;
		}
		List<Recipe.Ingredient> upgradeCost = component.GetUpgradeCost();
		if (upgradeCost == null || upgradeCost.Count == 0)
		{
			return;
		}
		foreach (Recipe.Ingredient item in upgradeCost)
		{
			if (!component3.HasItem(item.itemID, item.amount))
			{
				return;
			}
		}
		foreach (Recipe.Ingredient item2 in upgradeCost)
		{
			component3.RemoveItem(item2.itemID, item2.amount);
		}
		component.Upgrade();
		component2.EnsureSize();
	}

	protected static void InvokeUserCode_CmdUpgradeStorage__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdUpgradeStorage called on client.");
		}
		else
		{
			((ContainerUI)obj).UserCode_CmdUpgradeStorage__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	protected void UserCode_CmdSwapContainer__NetworkIdentity__Int32__Int32(NetworkIdentity containerId, int a, int b)
	{
		if (!(containerId == null))
		{
			LootContainer component = containerId.GetComponent<LootContainer>();
			if (!(component == null) && !(DistanceTo(component) > interactRange + 3f))
			{
				component.SwapSlots(a, b);
			}
		}
	}

	protected static void InvokeUserCode_CmdSwapContainer__NetworkIdentity__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdSwapContainer called on client.");
		}
		else
		{
			((ContainerUI)obj).UserCode_CmdSwapContainer__NetworkIdentity__Int32__Int32(reader.ReadNetworkIdentity(), reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdPutAt__NetworkIdentity__Int32__Int32__Int32(NetworkIdentity containerId, int inventoryIndex, int targetIndex, int amount)
	{
		if (containerId == null)
		{
			return;
		}
		LootContainer component = containerId.GetComponent<LootContainer>();
		if (!(component == null) && !(DistanceTo(component) > interactRange + 3f))
		{
			PlayerInventory component2 = GetComponent<PlayerInventory>();
			if (!(component2 == null))
			{
				component.PutItemAt(component2, inventoryIndex, targetIndex, amount);
			}
		}
	}

	protected static void InvokeUserCode_CmdPutAt__NetworkIdentity__Int32__Int32__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdPutAt called on client.");
		}
		else
		{
			((ContainerUI)obj).UserCode_CmdPutAt__NetworkIdentity__Int32__Int32__Int32(reader.ReadNetworkIdentity(), reader.ReadVarInt(), reader.ReadVarInt(), reader.ReadVarInt());
		}
	}

	static ContainerUI()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(ContainerUI), "System.Void ContainerUI::CmdTake(Mirror.NetworkIdentity,System.Int32,System.Int32)", InvokeUserCode_CmdTake__NetworkIdentity__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(ContainerUI), "System.Void ContainerUI::CmdPut(Mirror.NetworkIdentity,System.Int32,System.Int32)", InvokeUserCode_CmdPut__NetworkIdentity__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(ContainerUI), "System.Void ContainerUI::CmdUpgradeStorage(Mirror.NetworkIdentity)", InvokeUserCode_CmdUpgradeStorage__NetworkIdentity, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(ContainerUI), "System.Void ContainerUI::CmdSwapContainer(Mirror.NetworkIdentity,System.Int32,System.Int32)", InvokeUserCode_CmdSwapContainer__NetworkIdentity__Int32__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(ContainerUI), "System.Void ContainerUI::CmdPutAt(Mirror.NetworkIdentity,System.Int32,System.Int32,System.Int32)", InvokeUserCode_CmdPutAt__NetworkIdentity__Int32__Int32__Int32, requiresAuthority: true);
	}
}
