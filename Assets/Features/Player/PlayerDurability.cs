using System.Collections.Generic;
using DuskCore.Math;
using Mirror;
using UnityEngine;

public class PlayerDurability : NetworkBehaviour
{
	private PlayerInventory inv;

	[Header("Zombi Vuruşu")]
	public int armorDamage = 4;

	public int itemDamage = 3;

	[Range(0f, 1f)]
	public float extraItemChance = 0.5f;

	[Header("Asit Yağmuru")]
	[Tooltip("Sağanakta saniyede kaç dayanıklılık gitsin")]
	public float acidWearPerSecond = 0.5f;

	private float acidAccum;

	// Deterministic hit-damage stream (Faz 1, P1-004 authoritative).
	private DuskRandom durabilityRandom;

	private bool durabilityRandomReady;

	private float NextDurabilityFloat()
	{
		if (!durabilityRandomReady)
		{
			durabilityRandom = new DuskRandom(DuskStreamSeed.Combine("PlayerDurability", 1, 555));
			durabilityRandomReady = true;
		}
		return durabilityRandom.NextFloat();
	}

	private int NextDurabilityRange(int minInclusive, int maxExclusive)
	{
		if (!durabilityRandomReady)
		{
			durabilityRandom = new DuskRandom(DuskStreamSeed.Combine("PlayerDurability", 1, 555));
			durabilityRandomReady = true;
		}
		return durabilityRandom.Range(minInclusive, maxExclusive);
	}

	private void Awake()
	{
		inv = GetComponent<PlayerInventory>();
	}

	[Server]
	public void AcidTick(float strength, float dt)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerDurability::AcidTick(System.Single,System.Single)' called when server was not active");
			return;
		}
		float amount = acidWearPerSecond * strength * dt;
		for (int num = inv.gear.Count - 1; num >= 0; num--)
		{
			inv.DamageGear(num, amount);
		}
		if (inv.equippedIndex >= 0)
		{
			inv.DamageHotbar(inv.equippedIndex, amount);
		}
	}

	public float GetDamageReduction()
	{
		return inv.TotalDamageReduction();
	}

	[Server]
	public void OnZombieHit()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void PlayerDurability::OnZombieHit()' called when server was not active");
			return;
		}
		for (int i = 0; i < inv.gear.Count; i++)
		{
			InventorySlot inventorySlot = inv.gear[i];
			if (!inventorySlot.IsEmpty)
			{
				ItemData item = ItemDatabase.Instance.GetItem(inventorySlot.itemID);
				if (item != null && item.type == ItemType.Armor)
				{
					inv.DamageGear(i, armorDamage);
				}
			}
		}
		if (NextDurabilityFloat() > extraItemChance)
		{
			return;
		}
		List<int> list = new List<int>();
		for (int j = 0; j < inv.gear.Count; j++)
		{
			InventorySlot inventorySlot2 = inv.gear[j];
			if (!inventorySlot2.IsEmpty)
			{
				ItemData item2 = ItemDatabase.Instance.GetItem(inventorySlot2.itemID);
				if (item2 != null && Durability.Has(item2) && item2.type != ItemType.Armor)
				{
					list.Add(j);
				}
			}
		}
		bool flag = false;
		int equippedIndex = inv.equippedIndex;
		if (equippedIndex >= 0 && equippedIndex < inv.hotbar.Count && !inv.hotbar[equippedIndex].IsEmpty)
		{
			flag = Durability.Has(ItemDatabase.Instance.GetItem(inv.hotbar[equippedIndex].itemID));
		}
		int num = list.Count + (flag ? 1 : 0);
		if (num != 0)
		{
			int num2 = NextDurabilityRange(0, num);
			if (flag && num2 == list.Count)
			{
				inv.DamageHotbar(equippedIndex, itemDamage);
			}
			else
			{
				inv.DamageGear(list[num2], itemDamage);
			}
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
