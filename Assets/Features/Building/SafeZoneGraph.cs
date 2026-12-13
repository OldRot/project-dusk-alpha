using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class SafeZoneGraph : MonoBehaviour
{
	public static SafeZoneGraph Instance;

	[Header("Izgara")]
	[Tooltip("Hücre boyutu (metre) — küçük = hassas ama yavaş")]
	public float cellSize = 0.4f;

	[Tooltip("Oyuncu etrafında taranacak yarıçap (metre)")]
	public float scanRadius = 30f;

	[Tooltip("Duvar sayılan katmanlar (Barrier)")]
	public LayerMask barrierMask;

	[Tooltip("Kaç saniyede bir yeniden hesaplansın")]
	public float rebuildInterval = 2f;

	[Tooltip("Güvenli sayılması için en az kaç hücre kapalı olmalı")]
	public int minSafeCells = 15;

	private static readonly List<Vector3> safeCenters = new List<Vector3>();

	private static readonly List<Vector3> wallCenters = new List<Vector3>();

	private static float safeCellSize = 1f;

	private float timer;

	private void Awake()
	{
		Instance = this;
	}

	private void Update()
	{
		timer += Time.deltaTime;
		if (timer < rebuildInterval)
		{
			return;
		}
		timer = 0f;
		safeCenters.Clear();
		wallCenters.Clear();
		safeCellSize = cellSize;
		foreach (NetworkConnectionToClient value in NetworkServer.connections.Values)
		{
			if (!(value.identity == null))
			{
				Evaluate(value.identity.transform.position);
			}
		}
	}

	private void Evaluate(Vector3 origin)
	{
		int num = Mathf.RoundToInt(scanRadius * 2f / cellSize);
		if (num < 4 || num > 300)
		{
			return;
		}
		Vector3 vector = origin - new Vector3(scanRadius, 0f, scanRadius);
		Vector3 halfExtents = Vector3.one * cellSize * 0.3f;
		bool[,] array = new bool[num, num];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num; j++)
			{
				Vector3 center = vector + new Vector3(((float)i + 0.5f) * cellSize, 1f, ((float)j + 0.5f) * cellSize);
				array[i, j] = Physics.CheckBox(center, halfExtents, Quaternion.identity, barrierMask, QueryTriggerInteraction.Ignore);
			}
		}
		int num2 = Mathf.Clamp(Mathf.FloorToInt((origin.x - vector.x) / cellSize), 0, num - 1);
		int num3 = Mathf.Clamp(Mathf.FloorToInt((origin.z - vector.z) / cellSize), 0, num - 1);
		if (array[num2, num3])
		{
			Debug.Log("[Safe] oyuncu duvar hucresinde — cevre taraniyor");
			for (int k = -3; k <= 3; k++)
			{
				for (int l = -3; l <= 3; l++)
				{
					int num4 = num2 + k;
					int num5 = num3 + l;
					if (num4 >= 0 && num5 >= 0 && num4 < num && num5 < num && !array[num4, num5] && FloodCheck(array, num, num4, num5, vector))
					{
						return;
					}
				}
			}
		}
		else
		{
			FloodCheck(array, num, num2, num3, vector);
		}
	}

	private bool FloodCheck(bool[,] wall, int n, int startX, int startZ, Vector3 corner)
	{
		bool[,] array = new bool[n, n];
		Queue<int> queue = new Queue<int>();
		queue.Enqueue(startX * n + startZ);
		array[startX, startZ] = true;
		List<int> list = new List<int>();
		int[] array2 = new int[4] { 1, -1, 0, 0 };
		int[] array3 = new int[4] { 0, 0, 1, -1 };
		while (queue.Count > 0)
		{
			int num = queue.Dequeue();
			int num2 = num / n;
			int num3 = num % n;
			list.Add(num);
			for (int i = 0; i < 4; i++)
			{
				int num4 = num2 + array2[i];
				int num5 = num3 + array3[i];
				if (num4 < 0 || num5 < 0 || num4 >= n || num5 >= n)
				{
					return false;
				}
				if (!array[num4, num5] && !wall[num4, num5])
				{
					array[num4, num5] = true;
					queue.Enqueue(num4 * n + num5);
				}
			}
		}
		if (list.Count < minSafeCells)
		{
			return false;
		}
		foreach (int item in list)
		{
			int num6 = item / n;
			int num7 = item % n;
			safeCenters.Add(corner + new Vector3(((float)num6 + 0.5f) * cellSize, 0f, ((float)num7 + 0.5f) * cellSize));
		}
		Debug.Log($"[Safe] KAPALI, {list.Count} hucre");
		return true;
	}

	public static bool IsSafe(Vector3 worldPos)
	{
		float num = safeCellSize * 2f;
		for (int i = 0; i < safeCenters.Count; i++)
		{
			float num2 = safeCenters[i].x - worldPos.x;
			float num3 = safeCenters[i].z - worldPos.z;
			if (num2 * num2 + num3 * num3 < num * num)
			{
				return true;
			}
		}
		return false;
	}

	private void OnDrawGizmos()
	{
		Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.35f);
		foreach (Vector3 wallCenter in wallCenters)
		{
			Gizmos.DrawCube(wallCenter + Vector3.up * 0.5f, new Vector3(safeCellSize, 0.1f, safeCellSize) * 0.9f);
		}
		Gizmos.color = new Color(0f, 1f, 0.3f, 0.25f);
		foreach (Vector3 safeCenter in safeCenters)
		{
			Gizmos.DrawCube(safeCenter + Vector3.up, new Vector3(safeCellSize, 0.1f, safeCellSize) * 0.9f);
		}
	}
}
