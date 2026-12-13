using UnityEngine;
using UnityEngine.UI;

public class SurvivalUI : MonoBehaviour
{
	private Slider hungerBar;

	private Slider thirstBar;

	private PlayerSurvival localSurvival;

	private void Update()
	{
		if (localSurvival == null)
		{
			PlayerSurvival[] array = Object.FindObjectsByType<PlayerSurvival>();
			foreach (PlayerSurvival playerSurvival in array)
			{
				if (playerSurvival.isLocalPlayer)
				{
					localSurvival = playerSurvival;
					break;
				}
			}
			FindBars();
		}
		else
		{
			if (hungerBar != null)
			{
				hungerBar.value = localSurvival.hunger;
			}
			if (thirstBar != null)
			{
				thirstBar.value = localSurvival.thirst;
			}
		}
	}

	private void FindBars()
	{
		Slider[] array = Object.FindObjectsByType<Slider>(FindObjectsInactive.Include);
		foreach (Slider slider in array)
		{
			if (slider.gameObject.name == "HungerBar")
			{
				hungerBar = slider;
				hungerBar.maxValue = 100f;
			}
			if (slider.gameObject.name == "ThirstBar")
			{
				thirstBar = slider;
				thirstBar.maxValue = 100f;
			}
		}
	}
}
