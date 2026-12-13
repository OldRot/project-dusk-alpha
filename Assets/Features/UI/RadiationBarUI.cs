using Mirror;
using UnityEngine;
using UnityEngine.UI;

public class RadiationBarUI : NetworkBehaviour
{
	[Header("Referans")]
	public Slider bar;

	public Image fill;

	[Header("Renk")]
	public Color lowColor = new Color(0.55f, 0.85f, 0.35f);

	public Color highColor = new Color(0.95f, 0.35f, 0.25f);

	[Tooltip("Bu oranın üstünde yanıp sönsün")]
	[Range(0f, 1f)]
	public float pulseFrom = 0.85f;

	private PlayerRadiation rad;

	private CanvasGroup group;

	public CanvasGroup iconGroup;

	public override void OnStartLocalPlayer()
	{
		rad = GetComponent<PlayerRadiation>();
		if (bar == null)
		{
			Slider[] array = Object.FindObjectsByType<Slider>(FindObjectsInactive.Include);
			foreach (Slider slider in array)
			{
				if (slider.name == "RadiationBar")
				{
					bar = slider;
				}
			}
		}
		if (fill == null && bar.fillRect != null)
		{
			fill = bar.fillRect.GetComponent<Image>();
		}
		group = bar.GetComponent<CanvasGroup>();
		if (group == null)
		{
			group = bar.gameObject.AddComponent<CanvasGroup>();
		}
		bar.interactable = false;
		bar.maxValue = 1f;
		bar.value = 0f;
		group.alpha = 0f;
		group.blocksRaycasts = false;
	}

	private void Update()
	{
		if (!base.isLocalPlayer || bar == null || rad == null)
		{
			return;
		}
		float num = ((rad.maxRadiation > 0f) ? (rad.radiation / rad.maxRadiation) : 0f);
		float num2 = ((num > 0.005f) ? 1f : 0f);
		if (group != null)
		{
			group.alpha = Mathf.MoveTowards(group.alpha, num2, 2f * Time.deltaTime);
		}
		if (iconGroup != null)
		{
			iconGroup.alpha = group.alpha;
		}
		if (iconGroup == null)
		{
			CanvasGroup[] array = Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Include);
			foreach (CanvasGroup canvasGroup in array)
			{
				if (canvasGroup.name == "RadiationBarIcon")
				{
					iconGroup = canvasGroup;
					break;
				}
			}
		}
		if (num2 <= 0f)
		{
			return;
		}
		bar.maxValue = 1f;
		bar.value = Mathf.MoveTowards(bar.value, num, 1.5f * Time.deltaTime);
		if (fill != null)
		{
			Color color = Color.Lerp(lowColor, highColor, num);
			if (num >= pulseFrom)
			{
				float num3 = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 5f));
				color *= num3;
				color.a = 1f;
			}
			fill.color = color;
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
