using System.Collections.Generic;
using Mirror;
using Mirror.RemoteCalls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CraftMenuController : NetworkBehaviour
{
	[Header("Etkileşim")]
	public float interactRange = 3f;

	[Header("Prefab")]
	public GameObject recipeItemPrefab;

	public GameObject ingredientRowPrefab;

	private GameObject craftMenu;

	private Transform recipeList;

	private Transform ingredientList;

	private TextMeshProUGUI titleText;

	private Image detailIcon;

	private TextMeshProUGUI detailName;

	private TextMeshProUGUI detailIngredients;

	private Button craftButton;

	private TextMeshProUGUI craftButtonText;

	private Button upgradeButton;

	private Camera cam;

	private PlayerInventory inventory;

	private bool menuOpen;

	private CraftTable currentTable;

	private BuildSlot currentSlot;

	private readonly List<RecipeListItemUI> listItems = new List<RecipeListItemUI>();

	private readonly List<Recipe> shownRecipes = new List<Recipe>();

	private int selectedIndex = -1;

	private bool showingUpgrade;

	private float refreshTimer;

	private int lastLevel = -1;

	private readonly List<(Recipe.Ingredient ing, IngredientRowUI ui)> ingredientRows = new List<(Recipe.Ingredient, IngredientRowUI)>();

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
		inventory = GetComponent<PlayerInventory>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("CraftMenu");
		if (transform == null)
		{
			return;
		}
		craftMenu = transform.gameObject;
		Transform transform2;
		if ((transform2 = FindDeep(transform, "TitleText")) != null)
		{
			titleText = transform2.GetComponent<TextMeshProUGUI>();
		}
		if ((transform2 = FindDeep(transform, "RecipeList")) != null)
		{
			recipeList = transform2;
		}
		if ((transform2 = FindDeep(transform, "DetailIcon")) != null)
		{
			detailIcon = transform2.GetComponent<Image>();
		}
		if ((transform2 = FindDeep(transform, "DetailName")) != null)
		{
			detailName = transform2.GetComponent<TextMeshProUGUI>();
		}
		if ((transform2 = FindDeep(transform, "DetailIngredients")) != null)
		{
			detailIngredients = transform2.GetComponent<TextMeshProUGUI>();
		}
		if ((transform2 = FindDeep(transform, "IngredientList")) != null)
		{
			ingredientList = transform2;
		}
		if ((transform2 = FindDeep(transform, "CraftButton")) != null)
		{
			craftButton = transform2.GetComponent<Button>();
			craftButtonText = transform2.GetComponentInChildren<TextMeshProUGUI>();
			if (craftButton != null)
			{
				craftButton.onClick.RemoveAllListeners();
				craftButton.onClick.AddListener(OnCraftClicked);
			}
		}
		if ((transform2 = FindDeep(transform, "UpgradeButton")) != null)
		{
			upgradeButton = transform2.GetComponent<Button>();
			if (upgradeButton != null)
			{
				upgradeButton.onClick.RemoveAllListeners();
				upgradeButton.onClick.AddListener(OnUpgradeClicked);
				UIHoverEvents uIHoverEvents = upgradeButton.gameObject.GetComponent<UIHoverEvents>();
				if (uIHoverEvents == null)
				{
					uIHoverEvents = upgradeButton.gameObject.AddComponent<UIHoverEvents>();
				}
				uIHoverEvents.onEnter = ShowUpgradeCost;
				uIHoverEvents.onExit = RestoreRecipeDetail;
			}
		}
		craftMenu.SetActive(value: false);
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		UIState.SetOpen(this, menuOpen);
		if (Input.GetKeyDown(KeyCode.F))
		{
			if (menuOpen)
			{
				CloseMenu();
			}
			else if (LookingAtTable())
			{
				OpenMenu();
			}
		}
		if (!menuOpen)
		{
			return;
		}
		if (currentSlot == null || DistanceToSlot(currentSlot) > interactRange + 2f)
		{
			CloseMenu();
			return;
		}
		refreshTimer += Time.deltaTime;
		if (refreshTimer >= 0.3f)
		{
			refreshTimer = 0f;
			int num = ((!(currentSlot != null)) ? 1 : currentSlot.level);
			if (num != lastLevel)
			{
				lastLevel = num;
				int num2 = selectedIndex;
				BuildRecipeList();
				SelectRecipe((num2 >= 0 && num2 < shownRecipes.Count) ? num2 : ((shownRecipes.Count <= 0) ? (-1) : 0));
			}
			else
			{
				RefreshDetail();
			}
		}
	}

	private bool LookingAtTable()
	{
		if (cam == null)
		{
			return false;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, interactRange))
		{
			return false;
		}
		CraftTable componentInParent = hitInfo.collider.GetComponentInParent<CraftTable>();
		if (componentInParent == null)
		{
			return false;
		}
		currentTable = componentInParent;
		currentSlot = componentInParent.GetComponentInParent<BuildSlot>();
		return true;
	}

	private void OpenMenu()
	{
		if (!(craftMenu == null) && !(currentTable == null))
		{
			menuOpen = true;
			craftMenu.SetActive(value: true);
			Cursor.lockState = CursorLockMode.None;
			UIState.SetOpen(this, isOpen: true);
			lastLevel = ((!(currentSlot != null)) ? 1 : currentSlot.level);
			BuildRecipeList();
			SelectRecipe((shownRecipes.Count <= 0) ? (-1) : 0);
		}
	}

	private void CloseMenu()
	{
		menuOpen = false;
		if (craftMenu != null)
		{
			craftMenu.SetActive(value: false);
		}
		Cursor.lockState = CursorLockMode.Locked;
		UIState.SetOpen(this, isOpen: false);
	}

	private void BuildRecipeList()
	{
		listItems.Clear();
		shownRecipes.Clear();
		if (recipeList == null || recipeItemPrefab == null)
		{
			return;
		}
		for (int num = recipeList.childCount - 1; num >= 0; num--)
		{
			Object.Destroy(recipeList.GetChild(num).gameObject);
		}
		if (RecipeDatabase.Instance == null)
		{
			return;
		}
		int level = ((!(currentSlot != null)) ? 1 : currentSlot.level);
		if (titleText != null)
		{
			titleText.text = $"{StationName(currentTable.stationType)}  (Sv. {level})";
		}
		List<Recipe> list = new List<Recipe>(RecipeDatabase.Instance.GetRecipes(currentTable.stationType));
		list.Sort((Recipe a, Recipe b) =>
		{
			bool flag = a.requiredLevel > level;
			bool flag2 = b.requiredLevel > level;
			if (flag != flag2)
			{
				if (!flag)
				{
					return -1;
				}
				return 1;
			}
			int num2 = a.requiredLevel.CompareTo(b.requiredLevel);
			return (num2 != 0) ? num2 : string.Compare(a.displayName, b.displayName);
		});
		foreach (Recipe item in list)
		{
			RecipeListItemUI component = Object.Instantiate(recipeItemPrefab, recipeList).GetComponent<RecipeListItemUI>();
			if (!(component == null))
			{
				int count = shownRecipes.Count;
				string text = item.displayName;
				if (level < item.requiredLevel)
				{
					text += $"  <color=#ff6666>(Sv. {item.requiredLevel})</color>";
				}
				component.Init(count, GetRecipeIcon(item), text, SelectRecipe);
				listItems.Add(component);
				shownRecipes.Add(item);
			}
		}
	}

	private Sprite GetRecipeIcon(Recipe recipe)
	{
		if (ItemDatabase.Instance == null || recipe == null)
		{
			return null;
		}
		ItemData item = ItemDatabase.Instance.GetItem(recipe.outputItemID);
		if (!(item != null))
		{
			return null;
		}
		return item.icon;
	}

	private void SelectRecipe(int index)
	{
		selectedIndex = index;
		for (int i = 0; i < listItems.Count; i++)
		{
			listItems[i].SetSelected(i == index);
		}
		Recipe recipe = ((index >= 0 && index < shownRecipes.Count) ? shownRecipes[index] : null);
		showingUpgrade = false;
		BuildIngredientRows((recipe != null) ? recipe.ingredients : null);
		RefreshDetail();
	}

	private void RefreshDetail()
	{
		Recipe recipe = ((selectedIndex >= 0 && selectedIndex < shownRecipes.Count) ? shownRecipes[selectedIndex] : null);
		int num = ((!(currentSlot != null)) ? 1 : currentSlot.level);
		bool flag = currentSlot != null && num >= currentSlot.maxLevel;
		foreach (var ingredientRow in ingredientRows)
		{
			int have = ((inventory != null) ? inventory.CountItem(ingredientRow.ing.itemID) : 0);
			if (ingredientRow.ui != null)
			{
				ingredientRow.ui.SetCount(have, ingredientRow.ing.amount);
			}
		}
		if (detailIngredients != null)
		{
			if (showingUpgrade)
			{
				detailIngredients.text = (flag ? "<b>Yükseltme</b>\n<color=#ffcc66>Masa maksimum seviyede</color>" : $"<b>Yükseltme</b>  (Sv. {num} → {num + 1})");
			}
			else if (recipe != null)
			{
				string text = "<b>Gereken Malzemeler</b>";
				if (num < recipe.requiredLevel)
				{
					text += $"\n<color=#ff6666>Masa seviyesi yetersiz (Sv. {recipe.requiredLevel})</color>";
				}
				detailIngredients.text = text;
			}
			else
			{
				detailIngredients.text = "";
			}
		}
		if (craftButton != null)
		{
			bool flag2 = recipe != null && num >= recipe.requiredLevel;
			craftButton.interactable = ((recipe != null) & flag2) && CanAfford(recipe.ingredients);
		}
		if (craftButtonText != null)
		{
			craftButtonText.text = "Üret";
		}
		if (upgradeButton != null && currentSlot != null)
		{
			upgradeButton.interactable = !flag && CanAfford(currentSlot.GetUpgradeCost());
		}
	}

	private bool CanAfford(List<Recipe.Ingredient> list)
	{
		if (inventory == null || list == null || list.Count == 0)
		{
			return false;
		}
		foreach (Recipe.Ingredient item in list)
		{
			if (!inventory.HasItem(item.itemID, item.amount))
			{
				return false;
			}
		}
		return true;
	}

	private void ShowUpgradeCost()
	{
		if (!(currentSlot == null))
		{
			showingUpgrade = true;
			BuildIngredientRows(currentSlot.GetUpgradeCost());
			RefreshDetail();
		}
	}

	private void RestoreRecipeDetail()
	{
		showingUpgrade = false;
		Recipe recipe = ((selectedIndex >= 0 && selectedIndex < shownRecipes.Count) ? shownRecipes[selectedIndex] : null);
		BuildIngredientRows((recipe != null) ? recipe.ingredients : null);
		RefreshDetail();
	}

	private void BuildIngredientRows(List<Recipe.Ingredient> list)
	{
		ClearIngredientRows();
		if (list == null || ingredientList == null || ingredientRowPrefab == null)
		{
			return;
		}
		foreach (Recipe.Ingredient item in list)
		{
			GameObject obj = Object.Instantiate(ingredientRowPrefab, ingredientList);
			obj.SetActive(value: true);
			IngredientRowUI component = obj.GetComponent<IngredientRowUI>();
			if (!(component == null))
			{
				ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(item.itemID) : null);
				string itemName = ((itemData != null && !string.IsNullOrEmpty(itemData.displayName)) ? itemData.displayName : item.itemID);
				component.Setup((itemData != null) ? itemData.icon : null, itemName);
				ingredientRows.Add((item, component));
			}
		}
	}

	private void ClearIngredientRows()
	{
		ingredientRows.Clear();
		if (!(ingredientList == null))
		{
			for (int num = ingredientList.childCount - 1; num >= 0; num--)
			{
				Object.Destroy(ingredientList.GetChild(num).gameObject);
			}
		}
	}

	private string StationName(CraftStationType t)
	{
		return t switch
		{
			CraftStationType.Barricade => "Barikat Masası", 
			CraftStationType.Medical => "Sağlık Masası", 
			CraftStationType.Cooking => "Ocak", 
			_ => "Craft Masası", 
		};
	}

	private void OnCraftClicked()
	{
		if (selectedIndex >= 0 && selectedIndex < shownRecipes.Count && !(currentSlot == null) && !(RecipeDatabase.Instance == null))
		{
			Recipe r = shownRecipes[selectedIndex];
			int recipeIndex = RecipeDatabase.Instance.IndexOf(r);
			CmdCraft(recipeIndex, currentSlot.netIdentity);
			RefreshDetail();
		}
	}

	private void OnUpgradeClicked()
	{
		if (!(currentSlot == null) && currentSlot.level < currentSlot.maxLevel)
		{
			CmdUpgrade(currentSlot.netIdentity);
		}
	}

	private float DistanceToSlot(BuildSlot slot)
	{
		if (slot == null)
		{
			return float.MaxValue;
		}
		Collider componentInChildren = slot.GetComponentInChildren<Collider>();
		if (componentInChildren != null)
		{
			return Vector3.Distance(base.transform.position, componentInChildren.ClosestPoint(base.transform.position));
		}
		return Vector3.Distance(base.transform.position, slot.transform.position);
	}

	[Command]
	private void CmdCraft(int recipeIndex, NetworkIdentity slotId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(recipeIndex);
		writer.WriteNetworkIdentity(slotId);
		SendCommandInternal("System.Void CraftMenuController::CmdCraft(System.Int32,Mirror.NetworkIdentity)", 218800894, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdUpgrade(NetworkIdentity slotId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(slotId);
		SendCommandInternal("System.Void CraftMenuController::CmdUpgrade(Mirror.NetworkIdentity)", 1937659725, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private Transform FindDeep(Transform root, string name)
	{
		if (root.name == name)
		{
			return root;
		}
		foreach (Transform item in root)
		{
			Transform transform = FindDeep(item, name);
			if (transform != null)
			{
				return transform;
			}
		}
		return null;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdCraft__Int32__NetworkIdentity(int recipeIndex, NetworkIdentity slotId)
	{
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (inventory == null || RecipeDatabase.Instance == null || slotId == null)
		{
			return;
		}
		Recipe byIndex = RecipeDatabase.Instance.GetByIndex(recipeIndex);
		if (byIndex == null)
		{
			return;
		}
		BuildSlot component = slotId.GetComponent<BuildSlot>();
		if (component == null || DistanceToSlot(component) > interactRange + 3f)
		{
			return;
		}
		CraftTable componentInChildren = component.GetComponentInChildren<CraftTable>(includeInactive: true);
		if (componentInChildren == null || componentInChildren.stationType != byIndex.station || component.level < byIndex.requiredLevel)
		{
			return;
		}
		foreach (Recipe.Ingredient ingredient in byIndex.ingredients)
		{
			if (!inventory.HasItem(ingredient.itemID, ingredient.amount))
			{
				return;
			}
		}
		foreach (Recipe.Ingredient ingredient2 in byIndex.ingredients)
		{
			inventory.RemoveItem(ingredient2.itemID, ingredient2.amount);
		}
		int num = inventory.AddItemPartial(byIndex.outputItemID, byIndex.outputAmount);
		if (num <= 0)
		{
			return;
		}
		if (num < byIndex.outputAmount)
		{
			inventory.RemoveItem(byIndex.outputItemID, byIndex.outputAmount - num);
		}
		foreach (Recipe.Ingredient ingredient3 in byIndex.ingredients)
		{
			inventory.AddItem(ingredient3.itemID, ingredient3.amount);
		}
	}

	protected static void InvokeUserCode_CmdCraft__Int32__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdCraft called on client.");
		}
		else
		{
			((CraftMenuController)obj).UserCode_CmdCraft__Int32__NetworkIdentity(reader.ReadVarInt(), reader.ReadNetworkIdentity());
		}
	}

	protected void UserCode_CmdUpgrade__NetworkIdentity(NetworkIdentity slotId)
	{
		if (slotId == null)
		{
			return;
		}
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (inventory == null)
		{
			return;
		}
		BuildSlot component = slotId.GetComponent<BuildSlot>();
		if (component == null || DistanceToSlot(component) > interactRange + 3f || component.level >= component.maxLevel)
		{
			return;
		}
		List<Recipe.Ingredient> upgradeCost = component.GetUpgradeCost();
		if (upgradeCost == null || upgradeCost.Count == 0)
		{
			return;
		}
		foreach (Recipe.Ingredient item in upgradeCost)
		{
			if (!inventory.HasItem(item.itemID, item.amount))
			{
				return;
			}
		}
		foreach (Recipe.Ingredient item2 in upgradeCost)
		{
			inventory.RemoveItem(item2.itemID, item2.amount);
		}
		component.Upgrade();
	}

	protected static void InvokeUserCode_CmdUpgrade__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdUpgrade called on client.");
		}
		else
		{
			((CraftMenuController)obj).UserCode_CmdUpgrade__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	static CraftMenuController()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(CraftMenuController), "System.Void CraftMenuController::CmdCraft(System.Int32,Mirror.NetworkIdentity)", InvokeUserCode_CmdCraft__Int32__NetworkIdentity, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(CraftMenuController), "System.Void CraftMenuController::CmdUpgrade(Mirror.NetworkIdentity)", InvokeUserCode_CmdUpgrade__NetworkIdentity, requiresAuthority: true);
	}
}
