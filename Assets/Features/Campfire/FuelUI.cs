using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FuelUI : NetworkBehaviour
{
	private GameObject panel;

	private Slider fuelBar;

	private TextMeshProUGUI fuelText;

	public override void OnStartLocalPlayer()
	{
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("FuelPanel");
		if (!(transform == null))
		{
			panel = transform.gameObject;
			Transform transform2;
			if ((transform2 = transform.Find("FuelBar")) != null)
			{
				fuelBar = transform2.GetComponent<Slider>();
			}
			if ((transform2 = transform.Find("FuelText")) != null)
			{
				fuelText = transform2.GetComponent<TextMeshProUGUI>();
			}
			panel.SetActive(value: false);
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		Vehicle componentInParent = GetComponentInParent<Vehicle>();
		if (panel == null)
		{
			return;
		}
		bool flag = componentInParent != null && componentInParent.usesFuel;
		if (panel.activeSelf != flag)
		{
			panel.SetActive(flag);
		}
		if (flag)
		{
			if (fuelBar != null)
			{
				fuelBar.maxValue = componentInParent.maxFuel;
				fuelBar.value = componentInParent.currentFuel;
			}
			if (fuelText != null)
			{
				fuelText.text = Mathf.CeilToInt(componentInParent.currentFuel) + " / " + Mathf.CeilToInt(componentInParent.maxFuel);
			}
		}
	}

	private void Start()
	{
	}

	public override bool Weaved()
	{
		return true;
	}
}
