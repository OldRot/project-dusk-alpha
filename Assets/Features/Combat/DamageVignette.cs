using UnityEngine;
using UnityEngine.UI;

public class DamageVignette : MonoBehaviour
{
	public static DamageVignette Instance;

	[Header("Görünüm")]
	[Tooltip("Kenardan merkeze doğru ne kadar içeri girsin")]
	[Range(0.2f, 0.9f)]
	public float spread = 0.55f;

	public float maxAlpha = 0.6f;

	public float fadeSpeed = 1.5f;

	public Image image;

	private float alpha;

	private Color tint = Color.red;

	private void Awake()
	{
		Instance = this;
		image = GetComponent<Image>();
		if (image == null)
		{
			image = base.gameObject.AddComponent<Image>();
		}
		image.sprite = BuildSprite();
		image.type = Image.Type.Simple;
		image.raycastTarget = false;
		image.color = new Color(1f, 0f, 0f, 0f);
		RectTransform component = GetComponent<RectTransform>();
		component.anchorMin = Vector2.zero;
		component.anchorMax = Vector2.one;
		component.offsetMin = Vector2.zero;
		component.offsetMax = Vector2.zero;
	}

	private Sprite BuildSprite()
	{
		Texture2D texture2D = new Texture2D(128, 128, TextureFormat.RGBA32, mipChain: false);
		texture2D.wrapMode = TextureWrapMode.Clamp;
		Color[] array = new Color[16384];
		float num = 64f;
		for (int i = 0; i < 128; i++)
		{
			for (int j = 0; j < 128; j++)
			{
				float num2 = ((float)j - num) / num;
				float num3 = ((float)i - num) / num;
				float value = Mathf.Sqrt(num2 * num2 + num3 * num3) / 1.414f;
				float num4 = Mathf.InverseLerp(1f - spread, 1f, value);
				num4 *= num4;
				array[i * 128 + j] = new Color(1f, 1f, 1f, Mathf.Clamp01(num4));
			}
		}
		texture2D.SetPixels(array);
		texture2D.Apply();
		return Sprite.Create(texture2D, new Rect(0f, 0f, 128f, 128f), new Vector2(0.5f, 0.5f));
	}

	private void Update()
	{
		if (!(alpha <= 0f))
		{
			alpha = Mathf.MoveTowards(alpha, 0f, fadeSpeed * Time.deltaTime);
			image.color = new Color(tint.r, tint.g, tint.b, alpha);
		}
	}

	public static void Flash(Color color, float strength)
	{
		if (Instance == null)
		{
			Instance = Object.FindAnyObjectByType<DamageVignette>(FindObjectsInactive.Include);
		}
		if (!(Instance == null))
		{
			if (!Instance.gameObject.activeSelf)
			{
				Instance.gameObject.SetActive(value: true);
			}
			if (!(Instance.image == null))
			{
				Instance.tint = color;
				Instance.alpha = Mathf.Max(Instance.alpha, Instance.maxAlpha * Mathf.Clamp01(strength));
				Instance.image.color = new Color(color.r, color.g, color.b, Instance.alpha);
			}
		}
	}

	public static void Damage(float amount, float maxHealth)
	{
		Flash(new Color(0.9f, 0.1f, 0.1f), Mathf.Clamp01(amount / (maxHealth * 0.3f)));
	}

	public static void Toxic(float strength)
	{
		Flash(new Color(0.4f, 0.9f, 0.2f), strength);
	}
}
