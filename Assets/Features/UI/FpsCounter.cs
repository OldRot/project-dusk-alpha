using TMPro;
using UnityEngine;

public class FpsCounter : MonoBehaviour
{
	public TextMeshProUGUI text;

	public float updateInterval = 0.5f;

	private float accum;

	private int frames;

	private float timer;

	private void Update()
	{
		accum += Time.unscaledDeltaTime;
		frames++;
		timer += Time.unscaledDeltaTime;
		if (!(timer < updateInterval))
		{
			float num = (float)frames / accum;
			if (text != null)
			{
				string arg = ((num >= 55f) ? "#88ff88" : ((num >= 30f) ? "#ffcc66" : "#ff6666"));
				text.text = $"<color={arg}>{num:F0} FPS</color>";
			}
			accum = 0f;
			frames = 0;
			timer = 0f;
		}
	}
}
