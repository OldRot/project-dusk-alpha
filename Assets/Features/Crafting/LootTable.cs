using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Inventory/Loot Table")]
public class LootTable : ScriptableObject
{
	[Serializable]
	public class Entry
	{
		[Tooltip("ItemData'daki itemID ile birebir aynı olmalı (küçük harf)")]
		public string itemID;

		public int minAmount;

		public int maxAmount = 3;

		[Range(0f, 1f)]
		[Tooltip("Bu item'ın hiç çıkma şansı")]
		public float chance = 1f;
	}

	public List<Entry> entries = new List<Entry>();
}
