using UnityEngine;

public class SkyDisk : MonoBehaviour
{
	[Header("Kaynak")]
	public Transform directionSource;

	public bool isMoon;

	[Header("Görünüm")]
	public float distance = 400f;

	public float size = 45f;

	public Color normalColor = new Color(1f, 0.95f, 0.85f);

	public Color redColor = new Color(1f, 0.25f, 0.15f);

	private Renderer rend;

	private Material mat;

	private Camera cam;

	private void Awake()
	{
		rend = GetComponent<Renderer>();
		if (rend != null)
		{
			mat = rend.material;
		}
	}

	private void LateUpdate()
	{
		if (cam == null)
		{
			cam = Camera.main;
		}
		if (cam == null || directionSource == null || rend == null)
		{
			return;
		}
		Vector3 vector = -directionSource.forward;
		if (isMoon)
		{
			vector = -vector;
		}
		base.transform.position = cam.transform.position + vector * distance;
		base.transform.rotation = Quaternion.LookRotation(base.transform.position - cam.transform.position);
		base.transform.localScale = Vector3.one * size;
		bool flag = vector.y > -0.05f;
		rend.enabled = flag;
		if (flag && !(mat == null))
		{
			float t = ((RainManager.Instance != null) ? RainManager.Instance.redBlend : 0f);
			float num = ((RainManager.Instance != null) ? RainManager.Instance.acidBlend : 0f);
			Color a = Color.Lerp(normalColor, redColor, t);
			a = Color.Lerp(a, new Color(0.6f, 0.85f, 0.5f), num * 0.6f);
			a.a = Mathf.Clamp01(vector.y * 3f) * (1f - num * 0.5f);
			if (mat.HasProperty("_BaseColor"))
			{
				mat.SetColor("_BaseColor", a);
			}
			else
			{
				mat.color = a;
			}
		}
	}
}
