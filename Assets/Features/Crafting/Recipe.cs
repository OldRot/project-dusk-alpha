using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "New Recipe", menuName = "Crafting/Recipe")]
public class Recipe : ScriptableObject
{
	[Serializable]
	public class Ingredient
	{
		public string itemID;

		public int amount = 1;
	}

	[Header("Tanım")]
	public string displayName;

	public CraftStationType station;

	public int requiredLevel = 1;

	[Tooltip("Pişirme/üretim süresi (saniye). 0 = anlık.")]
	public float craftTime;

	[Header("Malzemeler")]
	public List<Ingredient> ingredients = new List<Ingredient>();

	[Header("Çıktı")]
	public string outputItemID;

	public int outputAmount = 1;
}
