using System.Collections.Generic;
using UnityEngine;

public class ZombieZone : MonoBehaviour
{
	[Header("Tetikleme")]
	[Tooltip("Oyuncu bu mesafeye gelince zombiler spawn olur")]
	public float triggerRadius = 45f;

	[Tooltip("Bu mesafeden uzaklaşınca despawn olurlar")]
	public float despawnRadius = 100f;

	[Header("Zombi Sayısı")]
	public int minZombies;

	public int maxZombies = 3;

	[Header("Yerleşim")]
	[Tooltip("Zombilerin dağılacağı alan yarıçapı")]
	public float spawnRadius = 6f;

	[Tooltip("Zombiler bu yarıçapın dışına çıkmaz")]
	public float leashRadius = 14f;

	[Tooltip("Bina içi ise açık bırak — spawn noktaları daha sıkı aranır")]
	public bool indoor = true;

	[Header("Aktiflik")]
	[Tooltip("Bu günden itibaren zombi spawn eder. 2 = ilk gün boş kalır")]
	public int activeFromDay = 1;

	[HideInInspector]
	public int spawnedOnDay = -1;

	[HideInInspector]
	public readonly List<GameObject> spawned = new List<GameObject>();

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.25f);
		Gizmos.DrawSphere(base.transform.position, spawnRadius);
		Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.6f);
		Gizmos.DrawWireSphere(base.transform.position, triggerRadius);
		Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.5f);
		Gizmos.DrawWireSphere(base.transform.position, leashRadius);
	}
}
