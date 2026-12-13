using Mirror;
using TMPro;
using UnityEngine;

public class AmmoHUD : NetworkBehaviour
{
	private PlayerInventory inventory;

	private TextMeshProUGUI text;

	public override void OnStartLocalPlayer()
	{
		inventory = GetComponent<PlayerInventory>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (!(canvas == null))
		{
			Transform transform = canvas.transform.Find("AmmoText");
			if (transform != null)
			{
				text = transform.GetComponent<TextMeshProUGUI>();
			}
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer || text == null || inventory == null)
		{
			return;
		}
		string equippedItemID = inventory.GetEquippedItemID();
		ItemData itemData = ((string.IsNullOrEmpty(equippedItemID) || ItemDatabase.Instance == null) ? null : ItemDatabase.Instance.GetItem(equippedItemID));
		if (itemData == null || !itemData.ranged || itemData.magazineSize <= 0)
		{
			if (text.enabled)
			{
				text.enabled = false;
			}
			return;
		}
		if (!text.enabled)
		{
			text.enabled = true;
		}
		int ammo = inventory.GetAmmo(inventory.equippedIndex);
		int num = inventory.CountItem(itemData.ammoItemID);
		string arg = ((ammo == 0) ? "#ff6666" : ((ammo <= 2) ? "#ffcc66" : "#dddddd"));
		text.text = $"Mermi <color={arg}>{ammo}</color>/{num}";
	}

	public override bool Weaved()
	{
		return true;
	}
}
