using System.Collections.Generic;
using UnityEngine;

public static class SmoothNormals
{
	private static readonly Dictionary<Mesh, Mesh> cache = new Dictionary<Mesh, Mesh>();

	[Tooltip("0 = saf normal, 1 = saf merkezden dışarı")]
	public const float RadialBlend = 0.45f;

	public static Mesh Get(Mesh source)
	{
		if (source == null)
		{
			return null;
		}
		if (cache.TryGetValue(source, out var value) && value != null)
		{
			return value;
		}
		if (!source.isReadable)
		{
			cache[source] = source;
			return source;
		}
		value = Object.Instantiate(source);
		value.name = source.name + "_outline";
		Vector3[] vertices = value.vertices;
		Vector3[] normals = value.normals;
		Dictionary<Vector3, Vector3> dictionary = new Dictionary<Vector3, Vector3>();
		for (int i = 0; i < vertices.Length; i++)
		{
			Vector3 key = Key(vertices[i]);
			dictionary.TryGetValue(key, out var value2);
			dictionary[key] = value2 + normals[i];
		}
		Vector3 center = value.bounds.center;
		List<Vector3> list = new List<Vector3>(vertices.Length);
		for (int j = 0; j < vertices.Length; j++)
		{
			Vector3 normalized = dictionary[Key(vertices[j])].normalized;
			Vector3 vector = vertices[j] - center;
			vector = ((vector.sqrMagnitude > 1E-06f) ? vector.normalized : normalized);
			Vector3 normalized2 = Vector3.Lerp(normalized, vector, 0.45f).normalized;
			list.Add(normalized2);
		}
		value.SetUVs(3, list);
		cache[source] = value;
		return value;
	}

	private static Vector3 Key(Vector3 v)
	{
		return new Vector3(Mathf.Round(v.x * 1000f), Mathf.Round(v.y * 1000f), Mathf.Round(v.z * 1000f));
	}
}
