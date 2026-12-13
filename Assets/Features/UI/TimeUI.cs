using TMPro;
using UnityEngine;

public class TimeUI : MonoBehaviour
{
	public TextMeshProUGUI timeText;

	private DayNightCycle dayNight;

	private void Update()
	{
		if (dayNight == null)
		{
			dayNight = Object.FindAnyObjectByType<DayNightCycle>();
		}
		else if (!(timeText == null))
		{
			string text = (dayNight.isNight ? "Gece" : "Gunduz");
			timeText.text = "Gun " + dayNight.dayCount + " - " + text;
		}
	}
}
