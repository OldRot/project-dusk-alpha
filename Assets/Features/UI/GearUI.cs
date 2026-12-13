using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class GearUI : NetworkBehaviour
{
	[Header("Prefab")]
	public GameObject slotPrefab;

	private GameObject panel;

	private InventoryUI inventoryUI;

	private Transform slotContainer;

	private PlayerInventory inventory;

	private readonly List<InventorySlotUI> slotUIs = new List<InventorySlotUI>();

	private string[] cachedIDs;

	private int hoveredIndex = -1;

	public override void OnStartLocalPlayer()
	{
		inventory = GetComponent<PlayerInventory>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (!(canvas == null))
		{
			Transform transform = FindDeep(canvas.transform, "GearContainer");
			if (!(transform == null))
			{
				slotContainer = transform;
				panel = transform.gameObject;
				inventoryUI = GetComponent<InventoryUI>();
				BuildSlots();
			}
		}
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

	private void BuildSlots()
	{
		slotUIs.Clear();
		if (slotContainer == null || slotPrefab == null)
		{
			return;
		}
		for (int num = slotContainer.childCount - 1; num >= 0; num--)
		{
			Transform child = slotContainer.GetChild(num);
			child.SetParent(null);
			Object.Destroy(child.gameObject);
		}
		for (int i = 0; i < 3; i++)
		{
			GameObject obj = Object.Instantiate(slotPrefab, slotContainer);
			obj.SetActive(value: true);
			InventorySlotUI component = obj.GetComponent<InventorySlotUI>();
			if (!(component == null))
			{
				int index = i;
				component.Init(index, InventorySlotUI.Owner.Gear, OnSlotClicked, OnHoverEnter, OnHoverExit);
				slotUIs.Add(component);
			}
		}
		cachedIDs = new string[slotUIs.Count];
	}

	private void Update()
	{
		if (!base.isLocalPlayer || inventory == null || cachedIDs == null)
		{
			return;
		}
		if (panel != null && inventoryUI != null)
		{
			bool isOpen = inventoryUI.IsOpen;
			if (panel.activeSelf != isOpen)
			{
				panel.SetActive(isOpen);
			}
			if (!isOpen)
			{
				return;
			}
		}
		if (ItemDatabase.Instance == null)
		{
			return;
		}
		for (int i = 0; i < slotUIs.Count; i++)
		{
			string text = "";
			if (i < inventory.gear.Count && !inventory.gear[i].IsEmpty)
			{
				text = inventory.gear[i].itemID;
			}
			if (!(cachedIDs[i] == text))
			{
				cachedIDs[i] = text;
				if (string.IsNullOrEmpty(text))
				{
					slotUIs[i].Clear();
					slotUIs[i].SetSelected(selected: false);
				}
				else
				{
					ItemData item = ItemDatabase.Instance.GetItem(text);
					slotUIs[i].SetContent((item != null) ? item.icon : null, 1);
				}
				if (i == hoveredIndex)
				{
					OnHoverEnter(i);
				}
			}
		}
	}

	private void OnSlotClicked(int index)
	{
		if (inventory == null || index < 0 || index >= inventory.gear.Count || inventory.gear[index].IsEmpty)
		{
			return;
		}
		for (int i = 0; i < inventory.slots.Count; i++)
		{
			if (inventory.slots[i].IsEmpty)
			{
				inventory.CmdMoveFromGear(index, i);
				break;
			}
		}
	}

	private void OnHoverEnter(int index)
	{
		if (inventory == null)
		{
			return;
		}
		hoveredIndex = index;
		if (index >= inventory.gear.Count)
		{
			return;
		}
		InventorySlot slot = inventory.gear[index];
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
		if (hoveredIndex == index)
		{
			hoveredIndex = -1;
		}
		if (index >= 0 && index < slotUIs.Count)
		{
			slotUIs[index].SetSelected(selected: false);
		}
		TooltipUI.Hide();
	}

	public override bool Weaved()
	{
		return true;
	}
}
