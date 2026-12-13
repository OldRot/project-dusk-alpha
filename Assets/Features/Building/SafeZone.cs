using UnityEngine;

public class SafeZone : MonoBehaviour
{
	[Tooltip("Güvenli alan yarıçapı")]
	public float radius = 60f;

	[Tooltip("Bu günden itibaren güvenlik kalkar. 2 = sadece 1. gün güvenli")]
	public int activeUntilDay = 2;

	public bool IsActive(int currentDay)
	{
		return currentDay < activeUntilDay;
	}

	public bool Contains(Vector3 pos, int currentDay)
	{
		if (!IsActive(currentDay))
		{
			return false;
		}
		return (pos - base.transform.position).sqrMagnitude <= radius * radius;
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.25f);
		Gizmos.DrawSphere(base.transform.position, radius);
	}
}
