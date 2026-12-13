using System;
using System.Collections.Generic;
using Mirror;
using TMPro;
using UnityEngine;

public class InventoryUI : NetworkBehaviour
{
	public GameObject inventoryPanel;

	private PlayerInventory inventory;

	private bool isOpen;

	private readonly List<InventorySlotUI> slotUIs = new List<InventorySlotUI>();

	private string[] cachedIDs;

	private int[] cachedAmounts;

	private int hoveredIndex = -1;

	private TextMeshProUGUI weightText;

	public bool IsOpen => isOpen;

	public int SelectedIndex { get; private set; } = -1;

	public override void OnStartLocalPlayer()
	{
		inventory = GetComponent<PlayerInventory>();
		if (inventoryPanel == null)
		{
			Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
			if (canvas != null)
			{
				Transform transform = canvas.transform.Find("InventoryPanel");
				if (transform != null)
				{
					inventoryPanel = transform.gameObject;
				}
			}
		}
		if (inventoryPanel == null)
		{
			return;
		}
		foreach (Transform item in inventoryPanel.transform)
		{
			InventorySlotUI component = item.GetComponent<InventorySlotUI>();
			if (!(component == null))
			{
				int count = slotUIs.Count;
				component.Init(count, InventorySlotUI.Owner.Inventory, OnSlotClicked, OnSlotHoverEnter, OnSlotHoverExit);
				slotUIs.Add(component);
			}
		}
		Transform transform2 = inventoryPanel.transform.Find("WeightText");
		if (transform2 != null)
		{
			weightText = transform2.GetComponent<TextMeshProUGUI>();
		}
		cachedIDs = new string[slotUIs.Count];
		cachedAmounts = new int[slotUIs.Count];
		inventoryPanel.SetActive(value: false);
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		UIState.SetOpen(this, isOpen);
		ContainerUI component = GetComponent<ContainerUI>();
		bool flag = UIState.AnyOpenExcept(this, component);
		if (Input.GetKeyDown(KeyCode.Tab) && (isOpen || !flag))
		{
			Toggle();
		}
		if (isOpen && Input.GetKeyDown(KeyCode.Q))
		{
			DropSelected();
		}
		if (isOpen && Input.GetKeyDown(KeyCode.E))
		{
			ContainerUI component2 = GetComponent<ContainerUI>();
			if (component2 == null || !component2.IsOpen)
			{
				UseSelected();
			}
		}
		if (isOpen)
		{
			RefreshUI();
		}
	}

	private void Toggle()
	{
		isOpen = !isOpen;
		if (inventoryPanel != null)
		{
			inventoryPanel.SetActive(isOpen);
		}
		PlayerCamera component = GetComponent<PlayerCamera>();
		if (isOpen)
		{
			BarricadePlacer component2 = GetComponent<BarricadePlacer>();
			if (component2 != null && component2.IsPlacing())
			{
				component2.CancelPlacing();
			}
			ForceRefresh();
			Cursor.lockState = CursorLockMode.None;
			if (component != null)
			{
				component.enabled = false;
			}
			return;
		}
		TooltipUI.Hide();
		SetSelected(-1);
		ContainerUI component3 = GetComponent<ContainerUI>();
		if (component3 != null && component3.IsOpen)
		{
			component3.Close();
		}
		Cursor.lockState = CursorLockMode.Locked;
		if (component != null)
		{
			component.enabled = true;
		}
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
			RefreshUI();
		}
	}

	private void RefreshUI()
	{
		if (inventory == null || ItemDatabase.Instance == null)
		{
			return;
		}
		for (int i = 0; i < slotUIs.Count; i++)
		{
			string text = "";
			int num = 0;
			if (i < inventory.slots.Count)
			{
				InventorySlot inventorySlot = inventory.slots[i];
				if (!inventorySlot.IsEmpty)
				{
					text = inventorySlot.itemID;
					num = inventorySlot.amount;
				}
			}
			if (cachedIDs[i] == text && cachedAmounts[i] == num)
			{
				continue;
			}
			cachedIDs[i] = text;
			cachedAmounts[i] = num;
			if (string.IsNullOrEmpty(text))
			{
				slotUIs[i].Clear();
				if (SelectedIndex == i)
				{
					SetSelected(-1);
				}
			}
			else
			{
				ItemData item = ItemDatabase.Instance.GetItem(text);
				slotUIs[i].SetContent((item != null) ? item.icon : null, num);
			}
			if (i == hoveredIndex)
			{
				OnSlotHoverEnter(i);
			}
		}
		if (weightText != null)
		{
			float num2 = ((inventory.maxWeight > 0f) ? (inventory.currentWeight / inventory.maxWeight) : 0f);
			string arg = ((num2 >= 1.4f) ? "#ff6666" : ((num2 >= 1f) ? "#ffcc66" : "#dddddd"));
			weightText.text = $"<color={arg}>{inventory.currentWeight:F1} / {inventory.maxWeight:F0} kg</color>";
		}
	}

	private void DropSelected()
	{
		if (SelectedIndex < 0 || inventory == null || SelectedIndex >= inventory.slots.Count)
		{
			return;
		}
		InventorySlot inventorySlot = inventory.slots[SelectedIndex];
		if (!inventorySlot.IsEmpty)
		{
			BarricadePlacer component = GetComponent<BarricadePlacer>();
			if (component != null && component.IsPlacing())
			{
				component.CancelPlacing();
			}
			int amount = ((!Input.GetKey(KeyCode.LeftShift)) ? 1 : inventorySlot.amount);
			inventory.CmdDropItem(SelectedIndex, amount);
		}
	}

	public void OnSlotClicked(int index)
	{
		if (index >= 0 && index < inventory.slots.Count)
		{
			ContainerUI component = GetComponent<ContainerUI>();
			if (component != null && component.IsOpen)
			{
				bool key = Input.GetKey(KeyCode.LeftShift);
				component.PutFromInventory(index, key);
			}
		}
	}

	private void SetSelected(int index)
	{
		SelectedIndex = index;
		for (int i = 0; i < slotUIs.Count; i++)
		{
			slotUIs[i].SetSelected(i == index);
		}
	}

	public string GetSelectedItemID()
	{
		if (SelectedIndex < 0 || inventory == null)
		{
			return null;
		}
		if (SelectedIndex >= inventory.slots.Count)
		{
			return null;
		}
		InventorySlot inventorySlot = inventory.slots[SelectedIndex];
		if (!inventorySlot.IsEmpty)
		{
			return inventorySlot.itemID;
		}
		return null;
	}

	public void SetOpen(bool open)
	{
		if (isOpen != open)
		{
			Toggle();
		}
	}

	private void OnEnable()
	{
		InventorySlotUI.OnDropped = (Action<InventorySlotUI, InventorySlotUI>)Delegate.Combine(InventorySlotUI.OnDropped, new Action<InventorySlotUI, InventorySlotUI>(HandleDrop));
	}

	private void OnDisable()
	{
		InventorySlotUI.OnDropped = (Action<InventorySlotUI, InventorySlotUI>)Delegate.Remove(InventorySlotUI.OnDropped, new Action<InventorySlotUI, InventorySlotUI>(HandleDrop));
	}

	private void HandleDrop(InventorySlotUI from, InventorySlotUI to)
	{
		if (!base.isLocalPlayer || inventory == null)
		{
			return;
		}
		bool key = Input.GetKey(KeyCode.LeftShift);
		ContainerUI component = GetComponent<ContainerUI>();
		if (from.SlotOwner == InventorySlotUI.Owner.Inventory && to.SlotOwner == InventorySlotUI.Owner.Container)
		{
			if (component != null && component.IsOpen)
			{
				component.PutAtFromInventory(from.Index, to.Index, key);
			}
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Container && to.SlotOwner == InventorySlotUI.Owner.Inventory)
		{
			if (component != null && component.IsOpen)
			{
				component.TakeToInventory(from.Index, key);
			}
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Inventory && to.SlotOwner == InventorySlotUI.Owner.Inventory)
		{
			inventory.CmdSwapSlots(from.Index, to.Index);
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Inventory && to.SlotOwner == InventorySlotUI.Owner.Hotbar)
		{
			inventory.CmdMoveToHotbar(from.Index, to.Index);
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Hotbar && to.SlotOwner == InventorySlotUI.Owner.Inventory)
		{
			inventory.CmdMoveFromHotbar(from.Index, to.Index);
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Hotbar && to.SlotOwner == InventorySlotUI.Owner.Hotbar)
		{
			inventory.CmdSwapHotbar(from.Index, to.Index);
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Container && to.SlotOwner == InventorySlotUI.Owner.Container)
		{
			if (component != null && component.IsOpen)
			{
				component.SwapInContainer(from.Index, to.Index);
			}
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Hotbar && to.SlotOwner == InventorySlotUI.Owner.Container)
		{
			if (component != null && component.IsOpen)
			{
				inventory.CmdMoveHotbarToContainer(component.CurrentNetId, from.Index, to.Index, key);
			}
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Container && to.SlotOwner == InventorySlotUI.Owner.Hotbar)
		{
			if (component != null && component.IsOpen)
			{
				inventory.CmdMoveContainerToHotbar(component.CurrentNetId, from.Index, to.Index, key);
			}
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Inventory && to.SlotOwner == InventorySlotUI.Owner.Gear)
		{
			inventory.CmdMoveToGear(from.Index, to.Index);
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Gear && to.SlotOwner == InventorySlotUI.Owner.Inventory)
		{
			inventory.CmdMoveFromGear(from.Index, to.Index);
		}
		else if (from.SlotOwner == InventorySlotUI.Owner.Gear && to.SlotOwner == InventorySlotUI.Owner.Gear)
		{
			inventory.CmdSwapGear(from.Index, to.Index);
		}
	}

	private void OnSlotHoverEnter(int index)
	{
		if (index < 0 || inventory == null || index >= inventory.slots.Count)
		{
			return;
		}
		hoveredIndex = index;
		InventorySlot slot = inventory.slots[index];
		if (slot.IsEmpty)
		{
			SetSelected(-1);
			TooltipUI.Hide();
			return;
		}
		SetSelected(index);
		if (ItemDatabase.Instance != null)
		{
			TooltipUI.Show(TooltipUI.BuildItemText(ItemDatabase.Instance.GetItem(slot.itemID), slot));
		}
	}

	private void OnSlotHoverExit(int index)
	{
		if (hoveredIndex == index)
		{
			hoveredIndex = -1;
		}
		if (SelectedIndex == index)
		{
			SetSelected(-1);
		}
		TooltipUI.Hide();
	}

	private void UseSelected()
	{
		if (SelectedIndex < 0 || inventory == null || SelectedIndex >= inventory.slots.Count)
		{
			return;
		}
		InventorySlot inventorySlot = inventory.slots[SelectedIndex];
		if (inventorySlot.IsEmpty)
		{
			return;
		}
		ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(inventorySlot.itemID) : null);
		if (itemData != null && itemData.type == ItemType.Weapon)
		{
			inventory.CmdEquipFromInventory(SelectedIndex);
		}
		else if (itemData != null && itemData.type == ItemType.Barricade)
		{
			BarricadePlacer component = GetComponent<BarricadePlacer>();
			if (component != null && component.BeginPlacing(inventorySlot.itemID))
			{
				Toggle();
			}
		}
		else if (itemData != null && itemData.type == ItemType.VehicleKit)
		{
			BarricadePlacer component2 = GetComponent<BarricadePlacer>();
			if (component2 != null && component2.BeginPlacingVehicle(inventorySlot.itemID))
			{
				Toggle();
			}
		}
		else if (itemData != null && (itemData.type == ItemType.Tool || itemData.type == ItemType.Armor))
		{
			inventory.CmdEquipToGear(SelectedIndex);
		}
		else
		{
			PlayerSurvival component3 = GetComponent<PlayerSurvival>();
			if (component3 != null)
			{
				component3.CmdUseSlot(SelectedIndex);
			}
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
