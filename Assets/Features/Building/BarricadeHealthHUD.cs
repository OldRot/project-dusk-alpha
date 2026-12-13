using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BarricadeHealthHUD : NetworkBehaviour
{
	private PlayerInventory inventory;

	public float range = 4f;

	private Camera cam;

	private Slider bar;

	private TextMeshProUGUI label;

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("BarricadeHealthBar");
		if (!(transform == null))
		{
			bar = transform.GetComponent<Slider>();
			Transform transform2 = transform.Find("BarricadeHealthText");
			if (transform2 != null)
			{
				label = transform2.GetComponent<TextMeshProUGUI>();
			}
			transform.gameObject.SetActive(value: false);
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer || bar == null || cam == null)
		{
			return;
		}
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		string text = ((inventory != null) ? inventory.GetEquippedItemID() : null);
		ItemData itemData = ((string.IsNullOrEmpty(text) || ItemDatabase.Instance == null) ? null : ItemDatabase.Instance.GetItem(text));
		BarricadeHealth barricadeHealth = null;
		if (itemData != null && itemData.canRepair && !UIState.MenuOpen && Physics.Raycast(cam.transform.position, cam.transform.forward, out var hitInfo, range))
		{
			barricadeHealth = hitInfo.collider.GetComponentInParent<BarricadeHealth>();
		}
		if (barricadeHealth == null)
		{
			if (bar.gameObject.activeSelf)
			{
				bar.gameObject.SetActive(value: false);
			}
			return;
		}
		if (!bar.gameObject.activeSelf)
		{
			bar.gameObject.SetActive(value: true);
		}
		bar.maxValue = barricadeHealth.maxHealth;
		bar.value = barricadeHealth.currentHealth;
		if (label != null)
		{
			label.text = $"{barricadeHealth.currentHealth:F0} / {barricadeHealth.maxHealth:F0}";
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
