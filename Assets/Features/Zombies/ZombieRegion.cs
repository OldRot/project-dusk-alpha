using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ZombieRegion : MonoBehaviour
{
	public static readonly List<ZombieRegion> All = new List<ZombieRegion>();

	[Header("Tanım")]
	public string regionName = "Köy";

	[Header("Yoğunluk")]
	[Tooltip("Bu bölgede zombi sayısı çarpanı")]
	[Range(0f, 4f)]
	public float densityMultiplier = 1f;

	[Tooltip("Bu bölgede hızlı zombi şansına eklenir")]
	[Range(0f, 50f)]
	public int fastBonus;

	[Tooltip("Bu bölgede tank zombi şansına eklenir")]
	[Range(0f, 50f)]
	public int tankBonus;

	[Header("Aktiflik")]
	[Tooltip("Bu günden itibaren burada zombi spawn olur")]
	public int activeFromDay = 1;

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

	public static ZombieRegion GetAt(Vector3 pos)
	{
		for (int i = 0; i < All.Count; i++)
		{
			if (!(All[i] == null) && All[i].Contains(pos))
			{
				return All[i];
			}
		}
		return null;
	}

	private void OnDrawGizmosSelected()
	{
		BoxCollider component = GetComponent<BoxCollider>();
		if (!(component == null))
		{
			Gizmos.matrix = base.transform.localToWorldMatrix;
			Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.1f);
			Gizmos.DrawCube(component.center, component.size);
			Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.8f);
			Gizmos.DrawWireCube(component.center, component.size);
		}
	}
}
