using System.Collections.Generic;
using UnityEngine;

public class NoBarricadeZone : MonoBehaviour
{
	public static readonly List<NoBarricadeZone> All = new List<NoBarricadeZone>();

	[Tooltip("Bu yarıçap içinde barikat kurulamaz")]
	public float radius = 3f;

	private void OnEnable()
	{
		if (!All.Contains(this))
		{
			All.Add(this);
		}
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	public static bool Blocks(Vector3 pos)
	{
		for (int i = 0; i < All.Count; i++)
		{
			if (!(All[i] == null) && Vector3.Distance(pos, All[i].transform.position) <= All[i].radius)
			{
				return true;
			}
		}
		return false;
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.4f);
		Gizmos.DrawWireSphere(base.transform.position, radius);
	}
}
