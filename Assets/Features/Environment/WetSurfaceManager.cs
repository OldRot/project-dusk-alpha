using System;
using UnityEngine;

public class WetSurfaceManager : MonoBehaviour
{
	[Serializable]
	public class WetMaterial
	{
		public Material material;

		[Range(0f, 1f)]
		public float wetSmoothness = 0.85f;

		[Tooltip("Islakken ne kadar koyulaşsın")]
		[Range(0f, 0.8f)]
		public float darken = 0.35f;
	}

	[Header("Materyaller")]
	public WetMaterial[] materials;

	[Header("Terrain Katmanları")]
	public TerrainLayer[] terrainLayers;

	[Range(0f, 1f)]
	public float wetLayerSmoothness = 0.8f;

	[Range(0f, 0.8f)]
	public float layerDarken = 0.3f;

	private float[] baseSmoothness;

	private Color[] baseColors;

	private float[] layerSmoothness;

	private Color[] layerColors;

	private void Awake()
	{
		if (materials != null)
		{
			baseSmoothness = new float[materials.Length];
			baseColors = new Color[materials.Length];
			for (int i = 0; i < materials.Length; i++)
			{
				Material material = materials[i].material;
				if (!(material == null))
				{
					baseSmoothness[i] = (material.HasProperty("_Smoothness") ? material.GetFloat("_Smoothness") : 0f);
					baseColors[i] = (material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white);
				}
			}
		}
		if (terrainLayers == null)
		{
			return;
		}
		layerSmoothness = new float[terrainLayers.Length];
		layerColors = new Color[terrainLayers.Length];
		for (int j = 0; j < terrainLayers.Length; j++)
		{
			TerrainLayer terrainLayer = terrainLayers[j];
			if (!(terrainLayer == null))
			{
				layerSmoothness[j] = terrainLayer.smoothness;
				layerColors[j] = terrainLayer.diffuseRemapMax;
			}
		}
	}

	private void Update()
	{
		float num = ((RainManager.Instance != null) ? RainManager.Instance.wetness : 0f);
		Apply(num);
		if (!Input.GetKeyDown(KeyCode.O))
		{
			return;
		}
		string text = $"[Islaklık] wet={num:F2} | materyal={((materials != null) ? materials.Length : 0)} | " + $"katman={((terrainLayers != null) ? terrainLayers.Length : 0)}";
		if (materials != null && materials.Length != 0 && materials[0].material != null)
		{
			Material material = materials[0].material;
			text += string.Format(" | ilk={0} | _Smoothness var={1}", material.name, material.HasProperty("_Smoothness"));
			if (material.HasProperty("_Smoothness"))
			{
				text += string.Format(" | değer={0:F2}", material.GetFloat("_Smoothness"));
			}
		}
	}

	private void Apply(float wet)
	{
		if (materials != null)
		{
			for (int i = 0; i < materials.Length; i++)
			{
				Material material = materials[i].material;
				if (!(material == null))
				{
					if (material.HasProperty("_Smoothness"))
					{
						material.SetFloat("_Smoothness", Mathf.Lerp(baseSmoothness[i], materials[i].wetSmoothness, wet));
					}
					if (material.HasProperty("_BaseColor"))
					{
						Color value = baseColors[i] * Mathf.Lerp(1f, 1f - materials[i].darken, wet);
						value.a = baseColors[i].a;
						material.SetColor("_BaseColor", value);
					}
				}
			}
		}
		if (terrainLayers == null)
		{
			return;
		}
		for (int j = 0; j < terrainLayers.Length; j++)
		{
			TerrainLayer terrainLayer = terrainLayers[j];
			if (!(terrainLayer == null))
			{
				terrainLayer.smoothness = Mathf.Lerp(layerSmoothness[j], wetLayerSmoothness, wet);
				terrainLayer.diffuseRemapMax = layerColors[j] * Mathf.Lerp(1f, 1f - layerDarken, wet);
			}
		}
	}

	private void OnDisable()
	{
		Apply(0f);
	}
}
