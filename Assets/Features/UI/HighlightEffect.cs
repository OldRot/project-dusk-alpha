using System.Collections.Generic;
using UnityEngine;

public class HighlightEffect : MonoBehaviour
{
	private static readonly int EmissionID = Shader.PropertyToID("_EmissionColor");

	[Tooltip("Bakıldığında verilecek parlama rengi")]
	public Color glowColor = new Color(0.45f, 0.38f, 0.12f);

	private readonly List<Material> mats = new List<Material>();

	private readonly List<Color> originals = new List<Color>();

	private bool cached;

	private bool active;

	private void Cache()
	{
		if (cached)
		{
			return;
		}
		cached = true;
		Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			Material[] materials = componentsInChildren[i].materials;
			foreach (Material material in materials)
			{
				if (!(material == null) && material.HasProperty(EmissionID))
				{
					mats.Add(material);
					originals.Add(material.GetColor(EmissionID));
				}
			}
		}
	}

	public void SetColor(Color c)
	{
		glowColor = c;
	}

	public void SetHighlight(bool on)
	{
		if (active == on)
		{
			return;
		}
		Cache();
		active = on;
		for (int i = 0; i < mats.Count; i++)
		{
			if (mats[i] == null)
			{
				continue;
			}
			if (on)
			{
				mats[i].EnableKeyword("_EMISSION");
				mats[i].globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
				mats[i].SetColor(EmissionID, glowColor);
				continue;
			}
			mats[i].SetColor(EmissionID, originals[i]);
			if (originals[i].maxColorComponent <= 0.001f)
			{
				mats[i].DisableKeyword("_EMISSION");
			}
		}
	}

	private void OnDisable()
	{
		if (active)
		{
			SetHighlight(on: false);
		}
	}
}
