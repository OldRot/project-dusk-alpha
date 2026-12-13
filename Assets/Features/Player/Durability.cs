using UnityEngine;

public static class Durability
{
	public static ItemData Data(string itemID)
	{
		if (string.IsNullOrEmpty(itemID) || ItemDatabase.Instance == null)
		{
			return null;
		}
		return ItemDatabase.Instance.GetItem(itemID);
	}

	public static bool Has(ItemData d)
	{
		if (d != null)
		{
			return d.maxDurability > 0f;
		}
		return false;
	}

	public static bool Has(string itemID)
	{
		return Has(Data(itemID));
	}

	public static float Current(InventorySlot slot, ItemData d)
	{
		if (slot.IsEmpty || !Has(d))
		{
			return -1f;
		}
		if (slot.durability <= 0f)
		{
			return d.maxDurability;
		}
		return Mathf.Min(slot.durability, d.maxDurability);
	}

	public static float Current(InventorySlot slot)
	{
		return Current(slot, Data(slot.itemID));
	}

	public static float Ratio(InventorySlot slot)
	{
		ItemData itemData = Data(slot.itemID);
		float num = Current(slot, itemData);
		if (num < 0f)
		{
			return -1f;
		}
		return Mathf.Clamp01(num / itemData.maxDurability);
	}

	public static float Ratio(string itemID, float durability)
	{
		ItemData itemData = Data(itemID);
		if (!Has(itemData))
		{
			return -1f;
		}
		return Mathf.Clamp01(((durability <= 0f) ? itemData.maxDurability : Mathf.Min(durability, itemData.maxDurability)) / itemData.maxDurability);
	}

	public static float Initial(ItemData d)
	{
		if (!Has(d))
		{
			return 0f;
		}
		return d.maxDurability;
	}

	public static float Initial(string itemID)
	{
		return Initial(Data(itemID));
	}

	public static bool CanStack(ItemData d)
	{
		return !Has(d);
	}
}
