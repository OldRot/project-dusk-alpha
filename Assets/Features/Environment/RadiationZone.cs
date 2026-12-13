using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class RadiationZone : MonoBehaviour
{
	public static readonly List<RadiationZone> All = new List<RadiationZone>();

	[Header("Şiddet")]
	[Tooltip("Saniyede eklenen radyasyon")]
	public float ratePerSecond = 6f;

	[Tooltip("Merkeze yaklaştıkça artsın (0 = her yerde aynı)")]
	[Range(0f, 1f)]
	public float centerFalloff = 0.5f;

	private Collider area;

	private void Awake()
	{
		area = GetComponent<Collider>();
		if (!All.Contains(this))
		{
			All.Add(this);
		}
	}

	private void OnDestroy()
	{
		All.Remove(this);
	}

	public bool Contains(Vector3 pos)
	{
		if (area == null)
		{
			return false;
		}
		return (area.ClosestPoint(pos) - pos).sqrMagnitude < 0.0001f;
	}

	public float RateAt(Vector3 pos)
	{
		if (!Contains(pos))
		{
			return 0f;
		}
		if (centerFalloff <= 0.001f)
		{
			return ratePerSecond;
		}
		Vector3 center = area.bounds.center;
		float magnitude = area.bounds.extents.magnitude;
		if (magnitude < 0.01f)
		{
			return ratePerSecond;
		}
		float t = 1f - Mathf.Clamp01(Vector3.Distance(pos, center) / magnitude);
		return ratePerSecond * Mathf.Lerp(1f - centerFalloff, 1f, t);
	}

	public static float TotalRateAt(Vector3 pos)
	{
		float num = 0f;
		for (int i = 0; i < All.Count; i++)
		{
			if (!(All[i] == null))
			{
				float num2 = All[i].RateAt(pos);
				if (num2 > num)
				{
					num = num2;
				}
			}
		}
		return num;
	}

	private void OnDrawGizmosSelected()
	{
		BoxCollider component = GetComponent<BoxCollider>();
		if (!(component == null))
		{
			Gizmos.matrix = base.transform.localToWorldMatrix;
			Gizmos.color = new Color(0.4f, 1f, 0.2f, 0.12f);
			Gizmos.DrawCube(component.center, component.size);
			Gizmos.color = new Color(0.4f, 1f, 0.2f, 0.8f);
			Gizmos.DrawWireCube(component.center, component.size);
		}
	}
}
