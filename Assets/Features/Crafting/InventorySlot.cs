using System;

[Serializable]
public struct InventorySlot
{
	public string itemID;

	public int amount;

	public float durability;

	public int ammoInMag;

	public bool IsEmpty
	{
		get
		{
			if (!string.IsNullOrEmpty(itemID))
			{
				return amount <= 0;
			}
			return true;
		}
	}

	public static InventorySlot Empty => new InventorySlot
	{
		itemID = "",
		amount = 0,
		durability = 0f,
		ammoInMag = 0
	};

	public static InventorySlot Create(string itemID, int amount)
	{
		return new InventorySlot
		{
			itemID = itemID,
			amount = amount,
			durability = Durability.Initial(itemID)
		};
	}

	public static InventorySlot Create(string itemID, int amount, float durability)
	{
		return new InventorySlot
		{
			itemID = itemID,
			amount = amount,
			durability = durability
		};
	}
}
