using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class RecipeListItemUI : MonoBehaviour, IPointerClickHandler, IEventSystemHandler
{
	[Header("Referanslar")]
	public Image iconImage;

	public TextMeshProUGUI nameText;

	public GameObject selectionHighlight;

	private Action<int> onClick;

	private int recipeIndex;

	public void Init(int index, Sprite icon, string label, Action<int> clickHandler)
	{
		recipeIndex = index;
		onClick = clickHandler;
		if (iconImage != null)
		{
			iconImage.sprite = icon;
			iconImage.enabled = icon != null;
		}
		if (nameText != null)
		{
			nameText.text = label;
		}
		SetSelected(selected: false);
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
		onClick?.Invoke(recipeIndex);
	}
}
