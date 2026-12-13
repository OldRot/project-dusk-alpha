using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class RecipeDatabase : MonoBehaviour
{
	public static RecipeDatabase Instance;

	public List<Recipe> allRecipes = new List<Recipe>();

	private void Awake()
	{
		Instance = this;
	}

	public List<Recipe> GetRecipes(CraftStationType station)
	{
		List<Recipe> list = new List<Recipe>();
		foreach (Recipe allRecipe in allRecipes)
		{
			if (allRecipe != null && allRecipe.station == station)
			{
				list.Add(allRecipe);
			}
		}
		return list;
	}

	public int IndexOf(Recipe r)
	{
		return allRecipes.IndexOf(r);
	}

	public Recipe GetByIndex(int i)
	{
		if (i < 0 || i >= allRecipes.Count)
		{
			return null;
		}
		return allRecipes[i];
	}
}
