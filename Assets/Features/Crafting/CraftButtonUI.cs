using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CraftButtonUI : MonoBehaviour
{
	public TextMeshProUGUI label;

	public Button button;

	public void Setup(string text, bool interactable, Action onClick)
	{
		if (label != null)
		{
			label.text = text;
		}
		if (!(button != null))
		{
			return;
		}
		button.interactable = interactable;
		button.onClick.RemoveAllListeners();
		if (onClick != null)
		{
			button.onClick.AddListener(() =>
			{
				onClick();
			});
		}
	}
}
