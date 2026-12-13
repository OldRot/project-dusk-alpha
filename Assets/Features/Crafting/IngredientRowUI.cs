using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class IngredientRowUI : MonoBehaviour
{
	[Header("Referanslar")]
	public Image iconImage;

	public TextMeshProUGUI nameText;

	public TextMeshProUGUI countText;

	public void Setup(Sprite icon, string itemName)
	{
		if (iconImage != null)
		{
			iconImage.sprite = icon;
			iconImage.enabled = icon != null;
		}
		if (nameText != null)
		{
			nameText.text = itemName;
		}
	}

	public void SetCount(int have, int need)
	{
		if (!(countText == null))
		{
			string arg = ((have >= need) ? "#88ff88" : "#ff6666");
			countText.text = $"<color={arg}>{have}/{need}</color>";
		}
	}
}
