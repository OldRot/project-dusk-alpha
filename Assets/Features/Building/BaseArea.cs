using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class BaseArea : MonoBehaviour
{
	public static readonly List<BaseArea> All = new List<BaseArea>();

	private Collider area;

	public static bool AnyDefined => All.Count > 0;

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

	public float DistanceTo(Vector3 pos)
	{
		if (area == null)
		{
			return float.MaxValue;
		}
		return Vector3.Distance(area.ClosestPoint(pos), pos);
	}

	public static bool IsInside(Vector3 pos)
	{
		for (int i = 0; i < All.Count; i++)
		{
			if (!(All[i] == null) && All[i].Contains(pos))
			{
				return true;
			}
		}
		return false;
	}

	public static float DistanceToNearest(Vector3 pos)
	{
		float num = float.MaxValue;
		for (int i = 0; i < All.Count; i++)
		{
			if (!(All[i] == null))
			{
				float num2 = All[i].DistanceTo(pos);
				if (num2 < num)
				{
					num = num2;
				}
			}
		}
		return num;
	}

	private void OnDrawGizmos()
	{
		BoxCollider component = GetComponent<BoxCollider>();
		if (!(component == null))
		{
			Gizmos.matrix = base.transform.localToWorldMatrix;
			Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.12f);
			Gizmos.DrawCube(component.center, component.size);
			Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
			Gizmos.DrawWireCube(component.center, component.size);
		}
	}
}
