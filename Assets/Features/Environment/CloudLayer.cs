using UnityEngine;

public class CloudLayer : MonoBehaviour
{
	public static CloudLayer Instance;

	[Header("Katmanlar")]
	public MeshRenderer lowerLayer;

	public MeshRenderer upperLayer;

	public MeshRenderer thirdLayer;

	[Header("Hareket")]
	public Vector2 lowerSpeed = new Vector2(0.008f, 0.004f);

	public Vector2 upperSpeed = new Vector2(0.014f, -0.006f);

	public Vector2 thirdSpeed = new Vector2(0.004f, 0.009f);

	[Header("Görünüm")]
	public Color cloudColor = new Color(0.66f, 0.67f, 0.7f);

	[Range(0f, 1f)]
	public float lowerAlpha = 0.9f;

	[Range(0f, 1f)]
	public float upperAlpha = 0.9f;

	[Range(0f, 1f)]
	public float thirdAlpha = 0.5f;

	public float fadeSpeed = 0.5f;

	[Header("Konum")]
	public float heightAboveCamera = 180f;

	public float minHeight = 250f;

	private Transform follow;

	private Material lowerMat;

	private Material upperMat;

	private Material thirdMat;

	private Vector2 lowerOffset;

	private Vector2 upperOffset;

	private Vector2 thirdOffset;

	private float shown;

	public Color CurrentTint { get; private set; }

	private void Start()
	{
		Instance = this;
		if (lowerLayer != null)
		{
			lowerMat = lowerLayer.material;
		}
		if (upperLayer != null)
		{
			upperMat = upperLayer.material;
		}
		if (thirdLayer != null)
		{
			thirdMat = thirdLayer.material;
		}
	}

	private void LateUpdate()
	{
		if (follow == null)
		{
			Camera main = Camera.main;
			if (main != null)
			{
				follow = main.transform;
			}
		}
		if (follow != null)
		{
			float y = Mathf.Max(minHeight, follow.position.y + heightAboveCamera);
			base.transform.position = new Vector3(follow.position.x, y, follow.position.z);
		}
		float target = ((RainManager.Instance != null) ? RainManager.Instance.cloudiness : 0f);
		shown = Mathf.MoveTowards(shown, target, fadeSpeed * Time.deltaTime);
		lowerOffset += lowerSpeed * Time.deltaTime;
		upperOffset += upperSpeed * Time.deltaTime;
		thirdOffset += thirdSpeed * Time.deltaTime;
		float num = Mathf.Clamp01(shown / 0.3f);
		bool flag = shown > 0.01f;
		Color color = cloudColor;
		if (RainManager.Instance != null)
		{
			color = Color.Lerp(cloudColor, new Color(0.32f, 0.55f, 0.28f), RainManager.Instance.acidBlend);
			color = Color.Lerp(color, new Color(0.55f, 0.18f, 0.15f), RainManager.Instance.redBlend);
		}
		CurrentTint = color;
		if (RainManager.Instance != null && RainManager.Instance.isAcid)
		{
			color = new Color(0.32f, 0.55f, 0.28f);
		}
		Apply(lowerMat, lowerOffset, num * lowerAlpha, color);
		Apply(upperMat, upperOffset, num * upperAlpha, color);
		Apply(thirdMat, thirdOffset, num * thirdAlpha, color);
		if (lowerLayer != null)
		{
			lowerLayer.enabled = flag;
		}
		if (upperLayer != null)
		{
			upperLayer.enabled = flag;
		}
		if (thirdLayer != null)
		{
			thirdLayer.enabled = flag;
		}
	}

	private void Apply(Material m, Vector2 offset, float alpha, Color col)
	{
		if (!(m == null))
		{
			Color color = col;
			color.a = Mathf.Clamp01(alpha);
			if (m.HasProperty("_BaseMap"))
			{
				m.SetTextureOffset("_BaseMap", offset);
			}
			else
			{
				m.mainTextureOffset = offset;
			}
			if (m.HasProperty("_BaseColor"))
			{
				m.SetColor("_BaseColor", color);
			}
			else
			{
				m.color = color;
			}
		}
	}
}
