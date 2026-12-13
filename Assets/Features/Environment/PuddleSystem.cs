using System.Collections.Generic;
using DuskCore.Math;
using Mirror;
using UnityEngine;

public class PuddleSystem : NetworkBehaviour
{
	// Deterministic candidate-cell stream (Faz 1).
	private DuskRandom puddleRandom;

	private bool puddleRandomReady;

	private int NextPuddleRange(int minInclusive, int maxExclusive)
	{
		if (!puddleRandomReady)
		{
			puddleRandom = new DuskRandom(DuskStreamSeed.Combine("PuddleSystem", 1, 999));
			puddleRandomReady = true;
		}
		return puddleRandom.Range(minInclusive, maxExclusive);
	}

	private class Slot
	{
		public Transform t;

		public Puddle p;

		public Vector2Int cell;

		public float rank;

		public bool placed;
	}

	[Header("Prefab")]
	public GameObject puddlePrefab;

	public int poolSize = 45;

	[Header("Yerleşim")]
	public float cellSize = 14f;

	public float radius = 65f;

	public LayerMask groundMask = -1;

	[Tooltip("Bu eğimden dik yüzeylerde birikinti olmaz")]
	public float maxSlope = 10f;

	public Vector2 sizeRange = new Vector2(1.5f, 4.5f);

	[Header("Kademeler")]
	[Tooltip("Islaklık bu değerin altındaysa birikinti yok, sadece nem")]
	public float puddleStart = 0.3f;

	[Tooltip("Bu değerde tüm birikintiler görünür")]
	public float puddleFull = 0.75f;

	private readonly List<Slot> pool = new List<Slot>();

	private float timer;

	public override void OnStartLocalPlayer()
	{
		if (puddlePrefab == null)
		{
			return;
		}
		for (int i = 0; i < poolSize; i++)
		{
			GameObject gameObject = Object.Instantiate(puddlePrefab);
			gameObject.SetActive(value: true);
			Slot slot = new Slot
			{
				t = gameObject.transform,
				p = gameObject.GetComponent<Puddle>(),
				placed = false
			};
			if (slot.p != null)
			{
				slot.p.SetAlpha(0f);
			}
			pool.Add(slot);
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer || pool.Count == 0)
		{
			return;
		}
		float value = ((RainManager.Instance != null) ? RainManager.Instance.wetness : 0f);
		timer -= Time.deltaTime;
		if (timer <= 0f)
		{
			timer = 1f;
			Reposition();
		}
		float num = Mathf.InverseLerp(puddleStart, puddleFull, value);
		foreach (Slot item in pool)
		{
			if (!(item.p == null) && item.placed)
			{
				float alpha = Mathf.Clamp01((num - item.rank) * 3f);
				item.p.SetAlpha(alpha);
			}
		}
		if (!Input.GetKeyDown(KeyCode.P))
		{
			return;
		}
		int num2 = 0;
		foreach (Slot item2 in pool)
		{
			if (item2.placed)
			{
				num2++;
			}
		}
	}

	private void Reposition()
	{
		Vector3 position = base.transform.position;
		int num = Mathf.RoundToInt(position.x / cellSize);
		int num2 = Mathf.RoundToInt(position.z / cellSize);
		int num3 = Mathf.CeilToInt(radius / cellSize);
		HashSet<Vector2Int> hashSet = new HashSet<Vector2Int>();
		foreach (Slot item in pool)
		{
			if (!item.placed)
			{
				continue;
			}
			Vector3 vector = item.t.position - position;
			vector.y = 0f;
			if (vector.magnitude > radius)
			{
				item.placed = false;
				if (item.p != null)
				{
					item.p.SetAlpha(0f);
				}
			}
			else
			{
				hashSet.Add(item.cell);
			}
		}
		foreach (Slot item2 in pool)
		{
			if (item2.placed)
			{
				continue;
			}
			for (int i = 0; i < 12; i++)
			{
				Vector2Int vector2Int = new Vector2Int(num + NextPuddleRange(-num3, num3 + 1), num2 + NextPuddleRange(-num3, num3 + 1));
				if (!hashSet.Contains(vector2Int) && TryPlace(item2, vector2Int))
				{
					hashSet.Add(vector2Int);
					break;
				}
			}
		}
	}

	private bool TryPlace(Slot s, Vector2Int cell)
	{
		float num = Hash((cell.x * 73856093) ^ (cell.y * 19349663));
		float num2 = Hash((cell.x * 83492791) ^ (cell.y * 32452843));
		float num3 = Hash((cell.x * 12345701) ^ (cell.y * 76543211));
		Vector3 vector = new Vector3(((float)cell.x + num - 0.5f) * cellSize, 0f, ((float)cell.y + num2 - 0.5f) * cellSize);
		if (!Physics.Raycast(new Vector3(vector.x, base.transform.position.y + 40f, vector.z), Vector3.down, out var hitInfo, 120f, groundMask, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		if (Vector3.Angle(hitInfo.normal, Vector3.up) > maxSlope)
		{
			return false;
		}
		float num4 = Mathf.Lerp(sizeRange.x, sizeRange.y, num3);
		s.t.position = hitInfo.point + Vector3.up * 0.03f;
		s.t.rotation = Quaternion.Euler(90f, num3 * 360f, 0f);
		s.t.localScale = new Vector3(num4, num4, 1f);
		s.cell = cell;
		s.rank = num3;
		s.placed = true;
		return true;
	}

	private static float Hash(int seed)
	{
		seed = seed ^ 0x3D ^ (seed >> 16);
		seed *= 9;
		seed ^= seed >> 4;
		seed *= 668265261;
		seed ^= seed >> 15;
		return (float)Mathf.Abs(seed % 10000) / 10000f;
	}

	private void OnDestroy()
	{
		foreach (Slot item in pool)
		{
			if (item.t != null)
			{
				Object.Destroy(item.t.gameObject);
			}
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
