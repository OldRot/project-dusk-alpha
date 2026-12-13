using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IEventSystemHandler, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
	public enum Owner
	{
		Inventory = 0,
		Container = 1,
		Hotbar = 2,
		Gear = 3
	}

	[Header("Referanslar")]
	public Image iconImage;

	public TextMeshProUGUI amountText;

	public GameObject selectionHighlight;

	private Action<int> onHoverEnter;

	private Action<int> onHoverExit;

	private Action<int> onClick;

	public static Action<InventorySlotUI, InventorySlotUI> OnDropped;

	private static InventorySlotUI dragSource;

	private static GameObject dragGhost;

	public Owner SlotOwner { get; private set; }

	public int Index { get; private set; }

	public bool IsEmpty
	{
		get
		{
			if (!(iconImage == null))
			{
				return !iconImage.enabled;
			}
			return true;
		}
	}

	public void Init(int index, Owner owner, Action<int> clickHandler, Action<int> hoverEnter = null, Action<int> hoverExit = null)
	{
		Index = index;
		SlotOwner = owner;
		onClick = clickHandler;
		onHoverEnter = hoverEnter;
		onHoverExit = hoverExit;
		Clear();
		SetSelected(selected: false);
	}

	public void SetContent(Sprite icon, int amount)
	{
		if (iconImage != null)
		{
			iconImage.sprite = icon;
			iconImage.enabled = icon != null;
		}
		if (amountText != null)
		{
			amountText.text = ((amount > 1) ? amount.ToString() : "");
		}
	}

	public void Clear()
	{
		if (iconImage != null)
		{
			iconImage.sprite = null;
			iconImage.enabled = false;
		}
		if (amountText != null)
		{
			amountText.text = "";
		}
	}

	public void SetSelected(bool selected)
	{
		if (selectionHighlight != null)
		{
			selectionHighlight.SetActive(selected);
		}
	}

	public void OnPointerClick(PointerEventData eventData)
	{
		onClick?.Invoke(Index);
	}

	public void OnBeginDrag(PointerEventData eventData)
	{
		if (!IsEmpty)
		{
			dragSource = this;
			Canvas componentInParent = GetComponentInParent<Canvas>();
			if (!(componentInParent == null))
			{
				dragGhost = new GameObject("DragGhost");
				dragGhost.transform.SetParent(componentInParent.transform, worldPositionStays: false);
				dragGhost.transform.SetAsLastSibling();
				Image image = dragGhost.AddComponent<Image>();
				image.sprite = iconImage.sprite;
				image.raycastTarget = false;
				image.color = new Color(1f, 1f, 1f, 0.75f);
				image.rectTransform.sizeDelta = new Vector2(64f, 64f);
				image.rectTransform.position = eventData.position;
			}
		}
	}

	public void OnDrag(PointerEventData eventData)
	{
		if (dragGhost != null)
		{
			dragGhost.transform.position = eventData.position;
		}
	}

	public void OnEndDrag(PointerEventData eventData)
	{
		if (dragGhost != null)
		{
			UnityEngine.Object.Destroy(dragGhost);
			dragGhost = null;
		}
		if (!(dragSource == null))
		{
			InventorySlotUI inventorySlotUI = null;
			GameObject gameObject = eventData.pointerCurrentRaycast.gameObject;
			if (gameObject != null)
			{
				inventorySlotUI = gameObject.GetComponentInParent<InventorySlotUI>();
			}
			if (inventorySlotUI != null && inventorySlotUI != dragSource)
			{
				OnDropped?.Invoke(dragSource, inventorySlotUI);
			}
			dragSource = null;
			if (inventorySlotUI != null)
			{
				inventorySlotUI.ForceHover();
			}
		}
	}

	public void OnPointerEnter(PointerEventData eventData)
	{
		onHoverEnter?.Invoke(Index);
	}

	public void OnPointerExit(PointerEventData eventData)
	{
		onHoverExit?.Invoke(Index);
	}

	private void OnDisable()
	{
		TooltipUI.Hide();
	}

	public void ForceHover()
	{
		onHoverEnter?.Invoke(Index);
	}
}
