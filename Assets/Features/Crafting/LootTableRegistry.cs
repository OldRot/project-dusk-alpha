using System;
using System.Collections.Generic;
using UnityEngine;

public class LootTableRegistry : MonoBehaviour
{
	[Serializable]
	public class RegionEntry
	{
		public LootContainer.RegionType region;

		public LootTable table;
	}

	[Serializable]
	public class RegionMultiplier
	{
		public LootContainer.RegionType region;

		[Range(0.1f, 3f)]
		public float amountMultiplier = 1f;
	}

	public static LootTableRegistry Instance;

	[Header("Bölge Tabloları")]
	public List<RegionEntry> tables = new List<RegionEntry>();

	[Header("Bölge Miktar Çarpanları")]
	public List<RegionMultiplier> regionMultipliers = new List<RegionMultiplier>();

	private Dictionary<LootContainer.RegionType, LootTable> lookup;

	private Dictionary<LootContainer.RegionType, float> multLookup;

	private void Awake()
	{
		Instance = this;
		lookup = new Dictionary<LootContainer.RegionType, LootTable>();
		foreach (RegionEntry table in tables)
		{
			if (table.table != null)
			{
				lookup[table.region] = table.table;
			}
		}
		multLookup = new Dictionary<LootContainer.RegionType, float>();
		foreach (RegionMultiplier regionMultiplier in regionMultipliers)
		{
			multLookup[regionMultiplier.region] = regionMultiplier.amountMultiplier;
		}
	}

	public LootTable GetTable(LootContainer.RegionType region)
	{
		if (lookup != null && lookup.TryGetValue(region, out var value))
		{
			return value;
		}
		return null;
	}

	public float GetRegionMultiplier(LootContainer.RegionType region)
	{
		if (multLookup != null && multLookup.TryGetValue(region, out var value))
		{
			return value;
		}
		return 1f;
	}
}
