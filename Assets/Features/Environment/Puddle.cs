using UnityEngine;
using UnityEngine.Rendering.Universal;

public class Puddle : MonoBehaviour
{
	private DecalProjector decal;

	private Renderer rend;

	private Material mat;

	private void Awake()
	{
		decal = GetComponent<DecalProjector>();
		rend = GetComponent<Renderer>();
		if (rend != null)
		{
			mat = rend.material;
		}
	}

	public void SetAlpha(float a)
	{
		a = Mathf.Clamp01(a);
		if (decal != null)
		{
			decal.fadeFactor = a;
		}
		if (mat != null)
		{
			Color color = (mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color);
			color.a = a;
			if (mat.HasProperty("_BaseColor"))
			{
				mat.SetColor("_BaseColor", color);
			}
			else
			{
				mat.color = color;
			}
		}
		if (rend != null)
		{
			rend.enabled = a > 0.01f;
		}
		if (decal != null)
		{
			decal.enabled = a > 0.01f;
		}
	}
}
