using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

public class HotbarUI : NetworkBehaviour
{
	[Header("Prefab")]
	public GameObject slotPrefab;

	private InventoryUI inventoryUI;

	private ContainerUI containerUI;

	private GameObject panel;

	private Transform slotContainer;

	private PlayerInventory inventory;

	private readonly List<InventorySlotUI> slotUIs = new List<InventorySlotUI>();

	private string[] cachedIDs;

	private int[] cachedAmounts;

	private int cachedEquipped = -2;

	[Header("Kullanım Geri Bildirimi")]
	public float pressDepth = 12f;

	public float pressDuration = 0.15f;

	private int pressedIndex = -1;

	private float pressTimer;

	private Vector2[] basePositions;

	public override void OnStartLocalPlayer()
	{
		inventory = GetComponent<PlayerInventory>();
		inventoryUI = GetComponent<InventoryUI>();
		containerUI = GetComponent<ContainerUI>();
		Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
		if (!(canvas == null))
		{
			PlayerItemUse.OnItemUsed = (Action<int>)Delegate.Combine(PlayerItemUse.OnItemUsed, new Action<int>(OnUsed));
			Transform transform = canvas.transform.Find("HotbarPanel");
			if (!(transform == null))
			{
				panel = transform.gameObject;
				Transform transform2 = transform.Find("SlotContainer");
				slotContainer = ((transform2 != null) ? transform2 : transform);
				BuildSlots();
				panel.SetActive(value: true);
			}
		}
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
			UnityEngine.Object.Destroy(child.gameObject);
		}
		for (int i = 0; i < 5; i++)
		{
			GameObject obj = UnityEngine.Object.Instantiate(slotPrefab, slotContainer);
			obj.SetActive(value: true);
			InventorySlotUI component = obj.GetComponent<InventorySlotUI>();
			if (!(component == null))
			{
				int index = i;
				component.Init(index, InventorySlotUI.Owner.Hotbar, OnSlotClicked, OnHoverEnter, OnHoverExit);
				slotUIs.Add(component);
			}
		}
		basePositions = new Vector2[slotUIs.Count];
		for (int j = 0; j < slotUIs.Count; j++)
		{
			Image iconImage = slotUIs[j].iconImage;
			if (iconImage != null)
			{
				basePositions[j] = iconImage.rectTransform.anchoredPosition;
			}
		}
		cachedIDs = new string[slotUIs.Count];
		cachedAmounts = new int[slotUIs.Count];
	}

	private void Update()
	{
		if (Input.GetKeyDown(KeyCode.K) && (!base.isLocalPlayer || inventory == null))
		{
			return;
		}
		if (panel != null)
		{
			bool flag = UIState.AnyOpenExcept(inventoryUI, containerUI);
			if (panel.activeSelf == flag)
			{
				panel.SetActive(!flag);
			}
		}
		if (!UIState.MenuOpen)
		{
			for (int i = 0; i < 5; i++)
			{
				if (Input.GetKeyDown((KeyCode)(49 + i)))
				{
					inventory.CmdEquip(i);
				}
			}
		}
		BarricadePlacer component = GetComponent<BarricadePlacer>();
		bool flag2 = component != null && component.IsPlacing();
		if (!UIState.MenuOpen && !flag2)
		{
			for (int j = 0; j < 5; j++)
			{
				if (Input.GetKeyDown((KeyCode)(49 + j)))
				{
					if (j < inventory.hotbar.Count && !inventory.hotbar[j].IsEmpty)
					{
						_ = inventory.hotbar[j];
					}
					inventory.CmdEquip(j);
				}
			}
		}
		Refresh();
		UpdatePress();
	}

	private void Refresh()
	{
		if (ItemDatabase.Instance == null || cachedIDs == null)
		{
			return;
		}
		for (int i = 0; i < slotUIs.Count; i++)
		{
			string text = "";
			int num = 0;
			if (i < inventory.hotbar.Count)
			{
				InventorySlot inventorySlot = inventory.hotbar[i];
				if (!inventorySlot.IsEmpty)
				{
					text = inventorySlot.itemID;
					num = inventorySlot.amount;
				}
			}
			if (cachedIDs[i] != text || cachedAmounts[i] != num)
			{
				cachedIDs[i] = text;
				cachedAmounts[i] = num;
				if (string.IsNullOrEmpty(text))
				{
					slotUIs[i].Clear();
					continue;
				}
				ItemData item = ItemDatabase.Instance.GetItem(text);
				slotUIs[i].SetContent((item != null) ? item.icon : null, num);
			}
		}
		if (cachedEquipped != inventory.equippedIndex)
		{
			cachedEquipped = inventory.equippedIndex;
			for (int j = 0; j < slotUIs.Count; j++)
			{
				slotUIs[j].SetSelected(j == cachedEquipped);
			}
		}
	}

	private void OnSlotClicked(int index)
	{
		if (!(inventory == null) && index >= 0 && index < inventory.hotbar.Count && !inventory.hotbar[index].IsEmpty)
		{
			bool key = Input.GetKey(KeyCode.LeftShift);
			if (containerUI != null && containerUI.IsOpen && containerUI.CurrentNetId != null)
			{
				inventory.CmdMoveHotbarToContainer(containerUI.CurrentNetId, index, -1, key);
			}
			else if (inventoryUI != null && inventoryUI.IsOpen)
			{
				inventory.CmdMoveFromHotbar(index, FirstFreeInventorySlot());
			}
			else
			{
				inventory.CmdEquip(index);
			}
		}
	}

	private int FirstFreeInventorySlot()
	{
		for (int i = 0; i < inventory.slots.Count; i++)
		{
			if (inventory.slots[i].IsEmpty)
			{
				return i;
			}
		}
		return 0;
	}

	private void OnHoverEnter(int index)
	{
		if (!(inventory == null) && index < inventory.hotbar.Count)
		{
			InventorySlot slot = inventory.hotbar[index];
			if (!slot.IsEmpty && ItemDatabase.Instance != null)
			{
				TooltipUI.Show(TooltipUI.BuildItemText(ItemDatabase.Instance.GetItem(slot.itemID), slot));
			}
		}
	}

	private void OnHoverExit(int index)
	{
		TooltipUI.Hide();
	}

	private void OnDestroy()
	{
		PlayerItemUse.OnItemUsed = (Action<int>)Delegate.Remove(PlayerItemUse.OnItemUsed, new Action<int>(OnUsed));
	}

	private void OnUsed(int index)
	{
		pressedIndex = index;
		pressTimer = pressDuration;
	}

	private void UpdatePress()
	{
		if (basePositions == null || pressedIndex < 0 || pressedIndex >= slotUIs.Count)
		{
			return;
		}
		Image iconImage = slotUIs[pressedIndex].iconImage;
		if (iconImage == null)
		{
			pressedIndex = -1;
			return;
		}
		RectTransform rectTransform = iconImage.rectTransform;
		if (pressTimer > 0f)
		{
			pressTimer -= Time.deltaTime;
			float num = Mathf.Sin((1f - Mathf.Clamp01(pressTimer / pressDuration)) * MathF.PI) * pressDepth;
			rectTransform.anchoredPosition = basePositions[pressedIndex] + Vector2.down * num;
		}
		else
		{
			rectTransform.anchoredPosition = basePositions[pressedIndex];
			pressedIndex = -1;
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
