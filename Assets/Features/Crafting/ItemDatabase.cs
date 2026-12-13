using System.Collections.Generic;
using UnityEngine;

public class ItemDatabase : MonoBehaviour
{
	public static ItemDatabase Instance;

	[Header("Tüm Item'lar")]
	public List<ItemData> allItems = new List<ItemData>();

	private Dictionary<string, ItemData> itemLookup = new Dictionary<string, ItemData>();

	private void Awake()
	{
		Instance = this;
		BuildLookup();
	}

	private void BuildLookup()
	{
		itemLookup.Clear();
		foreach (ItemData allItem in allItems)
		{
			if (allItem != null && !string.IsNullOrEmpty(allItem.itemID))
			{
				itemLookup[allItem.itemID] = allItem;
			}
		}
	}

	public ItemData GetItem(string itemID)
	{
		if (itemLookup.TryGetValue(itemID, out var value))
		{
			return value;
		}
		return null;
	}
}
