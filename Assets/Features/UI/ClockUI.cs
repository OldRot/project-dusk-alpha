using Mirror;
using TMPro;
using UnityEngine;

public class ClockUI : NetworkBehaviour
{
	[Header("Ayarlar")]
	public string watchItemID = "watch";

	[Tooltip("Gündoğumu bu saate denk gelir")]
	public float sunriseHour = 6f;

	[Tooltip("Gün doğumundan batımına kaç saat geçsin")]
	public float daylightHours = 12f;

	private GameObject panel;

	private TextMeshProUGUI clockText;

	private PlayerInventory inventory;

	private DayNightCycle cycle;

	public override void OnStartLocalPlayer()
	{
		inventory = GetComponent<PlayerInventory>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("ClockPanel");
		if (!(transform == null))
		{
			panel = transform.gameObject;
			Transform transform2 = transform.Find("ClockText");
			if (transform2 != null)
			{
				clockText = transform2.GetComponent<TextMeshProUGUI>();
			}
			panel.SetActive(value: false);
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer || panel == null || inventory == null)
		{
			return;
		}
		bool flag = inventory.HasGear(watchItemID);
		if (panel.activeSelf != flag)
		{
			panel.SetActive(flag);
		}
		if (!flag)
		{
			return;
		}
		if (cycle == null)
		{
			cycle = DayNightCycle.Instance;
		}
		if (!(cycle == null) && !(clockText == null))
		{
			float num = cycle.dayLength + cycle.nightLength;
			float num2 = ((num > 0.01f) ? (cycle.dayLength / num) : 0.5f);
			float num3 = Mathf.Clamp01(cycle.timeOfDay);
			float t;
			if (num3 < num2)
			{
				t = sunriseHour + num3 / Mathf.Max(0.0001f, num2) * daylightHours;
			}
			else
			{
				float num4 = (num3 - num2) / Mathf.Max(0.0001f, 1f - num2);
				t = sunriseHour + daylightHours + num4 * (24f - daylightHours);
			}
			t = Mathf.Repeat(t, 24f);
			int num5 = Mathf.FloorToInt(t);
			int num6 = Mathf.FloorToInt((t - (float)num5) * 60f);
			string arg = (cycle.isNight ? "#88aaff" : "#ffdd88");
			clockText.text = $"<color={arg}>{num5:00}:{num6:00}</color>";
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
