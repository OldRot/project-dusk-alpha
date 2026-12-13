using System.Collections.Generic;
using Mirror;
using Mirror.RemoteCalls;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class FurnaceMenuController : NetworkBehaviour
{
	[Header("Etkileşim")]
	public float interactRange = 3f;

	[Header("Prefablar")]
	public GameObject recipeItemPrefab;

	public GameObject ingredientRowPrefab;

	[Header("Yakıt")]
	public string fuelItemID = "wood";

	public int fuelPerAdd = 1;

	private GameObject panel;

	private Transform recipeList;

	private Transform ingredientList;

	private TextMeshProUGUI titleText;

	private TextMeshProUGUI detailIngredients;

	private TextMeshProUGUI statusText;

	private Slider fuelBar;

	private Slider progressBar;

	private Button cookButton;

	private TextMeshProUGUI cookButtonText;

	private Button addFuelButton;

	private Button collectButton;

	private Camera cam;

	private PlayerInventory inventory;

	private bool menuOpen;

	private Furnace current;

	private readonly List<RecipeListItemUI> listItems = new List<RecipeListItemUI>();

	private readonly List<Recipe> shownRecipes = new List<Recipe>();

	private readonly List<(Recipe.Ingredient ing, IngredientRowUI ui)> ingredientRows = new List<(Recipe.Ingredient, IngredientRowUI)>();

	private int selectedIndex = -1;

	private bool showingFuel;

	private float refreshTimer;

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
		inventory = GetComponent<PlayerInventory>();
		Canvas canvas = Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("FurnacePanel");
		if (transform == null)
		{
			return;
		}
		panel = transform.gameObject;
		Transform transform2;
		if ((transform2 = FindDeep(transform, "TitleText")) != null)
		{
			titleText = transform2.GetComponent<TextMeshProUGUI>();
		}
		if ((transform2 = FindDeep(transform, "RecipeList")) != null)
		{
			recipeList = transform2;
		}
		if ((transform2 = FindDeep(transform, "IngredientList")) != null)
		{
			ingredientList = transform2;
		}
		if ((transform2 = FindDeep(transform, "DetailIngredients")) != null)
		{
			detailIngredients = transform2.GetComponent<TextMeshProUGUI>();
		}
		if ((transform2 = FindDeep(transform, "StatusText")) != null)
		{
			statusText = transform2.GetComponent<TextMeshProUGUI>();
		}
		if ((transform2 = FindDeep(transform, "FuelBar")) != null)
		{
			fuelBar = transform2.GetComponent<Slider>();
		}
		if ((transform2 = FindDeep(transform, "ProgressBar")) != null)
		{
			progressBar = transform2.GetComponent<Slider>();
		}
		if ((transform2 = FindDeep(transform, "CookButton")) != null)
		{
			cookButton = transform2.GetComponent<Button>();
			cookButtonText = transform2.GetComponentInChildren<TextMeshProUGUI>();
			if (cookButton != null)
			{
				cookButton.onClick.RemoveAllListeners();
				cookButton.onClick.AddListener(OnCookClicked);
			}
		}
		if ((transform2 = FindDeep(transform, "AddFuelButton")) != null)
		{
			addFuelButton = transform2.GetComponent<Button>();
			if (addFuelButton != null)
			{
				addFuelButton.onClick.RemoveAllListeners();
				addFuelButton.onClick.AddListener(OnAddFuelClicked);
				UIHoverEvents uIHoverEvents = addFuelButton.gameObject.GetComponent<UIHoverEvents>();
				if (uIHoverEvents == null)
				{
					uIHoverEvents = addFuelButton.gameObject.AddComponent<UIHoverEvents>();
				}
				uIHoverEvents.onEnter = ShowFuelCost;
				uIHoverEvents.onExit = RestoreRecipeDetail;
			}
		}
		if ((transform2 = FindDeep(transform, "CollectButton")) != null)
		{
			collectButton = transform2.GetComponent<Button>();
			if (collectButton != null)
			{
				collectButton.onClick.RemoveAllListeners();
				collectButton.onClick.AddListener(OnCollectClicked);
			}
		}
		panel.SetActive(value: false);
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
			else if (LookingAtFurnace())
			{
				OpenMenu();
			}
		}
		if (!menuOpen)
		{
			return;
		}
		if (current == null || DistanceTo(current) > interactRange + 2f)
		{
			CloseMenu();
			return;
		}
		RefreshStatus();
		refreshTimer += Time.deltaTime;
		if (refreshTimer >= 0.3f)
		{
			refreshTimer = 0f;
			RefreshDetail();
		}
	}

	private bool LookingAtFurnace()
	{
		if (cam == null)
		{
			return false;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, interactRange))
		{
			return false;
		}
		Furnace componentInParent = hitInfo.collider.GetComponentInParent<Furnace>();
		if (componentInParent == null)
		{
			return false;
		}
		BuildSlot componentInParent2 = componentInParent.GetComponentInParent<BuildSlot>();
		if (componentInParent2 != null && !componentInParent2.isBuilt)
		{
			return false;
		}
		current = componentInParent;
		return true;
	}

	private void OpenMenu()
	{
		if (!(panel == null) && !(current == null))
		{
			menuOpen = true;
			panel.SetActive(value: true);
			Cursor.lockState = CursorLockMode.None;
			UIState.SetOpen(this, isOpen: true);
			if (titleText != null)
			{
				titleText.text = "Ocak";
			}
			BuildRecipeList();
			SelectRecipe((shownRecipes.Count <= 0) ? (-1) : 0);
		}
	}

	private void CloseMenu()
	{
		menuOpen = false;
		if (panel != null)
		{
			panel.SetActive(value: false);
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
			Transform child = recipeList.GetChild(num);
			child.SetParent(null);
			Object.Destroy(child.gameObject);
		}
		if (RecipeDatabase.Instance == null)
		{
			return;
		}
		foreach (Recipe recipe in RecipeDatabase.Instance.GetRecipes(CraftStationType.Cooking))
		{
			GameObject obj = Object.Instantiate(recipeItemPrefab, recipeList);
			obj.SetActive(value: true);
			RecipeListItemUI component = obj.GetComponent<RecipeListItemUI>();
			if (!(component == null))
			{
				int count = shownRecipes.Count;
				string label = $"{recipe.displayName}  <color=#aaaaaa>({recipe.craftTime:F0}sn)</color>";
				component.Init(count, GetRecipeIcon(recipe), label, SelectRecipe);
				listItems.Add(component);
				shownRecipes.Add(recipe);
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
		showingFuel = false;
		for (int i = 0; i < listItems.Count; i++)
		{
			listItems[i].SetSelected(i == index);
		}
		Recipe recipe = ((index >= 0 && index < shownRecipes.Count) ? shownRecipes[index] : null);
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
				Transform child = ingredientList.GetChild(num);
				child.SetParent(null);
				Object.Destroy(child.gameObject);
			}
		}
	}

	private void ShowFuelCost()
	{
		showingFuel = true;
		List<Recipe.Ingredient> list = new List<Recipe.Ingredient>
		{
			new Recipe.Ingredient
			{
				itemID = fuelItemID,
				amount = fuelPerAdd
			}
		};
		BuildIngredientRows(list);
		RefreshDetail();
	}

	private void RestoreRecipeDetail()
	{
		showingFuel = false;
		Recipe recipe = ((selectedIndex >= 0 && selectedIndex < shownRecipes.Count) ? shownRecipes[selectedIndex] : null);
		BuildIngredientRows((recipe != null) ? recipe.ingredients : null);
		RefreshDetail();
	}

	private void RefreshDetail()
	{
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
			detailIngredients.text = (showingFuel ? "<b>Yakıt</b>" : "<b>Gereken Malzemeler</b>");
		}
		if (cookButtonText != null)
		{
			cookButtonText.text = "Pişir";
		}
	}

	private void RefreshStatus()
	{
		if (current == null)
		{
			return;
		}
		if (fuelBar != null)
		{
			fuelBar.maxValue = current.maxFuel;
			fuelBar.value = current.fuel;
		}
		if (progressBar != null)
		{
			progressBar.value = current.cookProgress;
		}
		if (statusText != null)
		{
			if (current.HasOutput)
			{
				ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(current.outputItemID) : null);
				string arg = ((itemData != null && !string.IsNullOrEmpty(itemData.displayName)) ? itemData.displayName : current.outputItemID);
				statusText.text = $"<color=#88ff88>Hazır: {arg} x{current.outputAmount}</color>";
			}
			else if (current.IsCooking)
			{
				statusText.text = ((current.fuel <= 0f) ? "<color=#ff6666>Yakıt bitti!</color>" : "Pişiyor...");
			}
			else
			{
				statusText.text = ((current.fuel <= 0f) ? "<color=#ff6666>Yakıt yok</color>" : "");
			}
		}
		bool flag = current.IsCooking || current.HasOutput || current.fuel <= 0f;
		Recipe recipe = ((selectedIndex >= 0 && selectedIndex < shownRecipes.Count) ? shownRecipes[selectedIndex] : null);
		if (cookButton != null)
		{
			cookButton.interactable = !flag && recipe != null && CanAfford(recipe.ingredients);
		}
		if (collectButton != null)
		{
			collectButton.interactable = current.HasOutput;
		}
		if (addFuelButton != null)
		{
			addFuelButton.interactable = inventory != null && inventory.HasItem(fuelItemID, fuelPerAdd) && current.fuel < current.maxFuel;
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

	private void OnCookClicked()
	{
		if (!(current == null) && selectedIndex >= 0 && selectedIndex < shownRecipes.Count && !(RecipeDatabase.Instance == null))
		{
			int recipeIndex = RecipeDatabase.Instance.IndexOf(shownRecipes[selectedIndex]);
			CmdStartCook(current.netIdentity, recipeIndex);
		}
	}

	private void OnAddFuelClicked()
	{
		if (!(current == null))
		{
			CmdAddFuel(current.netIdentity);
		}
	}

	private void OnCollectClicked()
	{
		if (!(current == null))
		{
			CmdCollect(current.netIdentity);
		}
	}

	private float DistanceTo(Furnace f)
	{
		if (f == null)
		{
			return float.MaxValue;
		}
		Collider componentInChildren = f.GetComponentInChildren<Collider>();
		if (componentInChildren != null)
		{
			return Vector3.Distance(base.transform.position, componentInChildren.ClosestPoint(base.transform.position));
		}
		return Vector3.Distance(base.transform.position, f.transform.position);
	}

	[Command]
	private void CmdAddFuel(NetworkIdentity furnaceId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(furnaceId);
		SendCommandInternal("System.Void FurnaceMenuController::CmdAddFuel(Mirror.NetworkIdentity)", 1426318880, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdStartCook(NetworkIdentity furnaceId, int recipeIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(furnaceId);
		writer.WriteVarInt(recipeIndex);
		SendCommandInternal("System.Void FurnaceMenuController::CmdStartCook(Mirror.NetworkIdentity,System.Int32)", -1395254358, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdCollect(NetworkIdentity furnaceId)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(furnaceId);
		SendCommandInternal("System.Void FurnaceMenuController::CmdCollect(Mirror.NetworkIdentity)", 1141868921, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private bool HasFreeSlot()
	{
		if (inventory == null)
		{
			return false;
		}
		foreach (InventorySlot slot in inventory.slots)
		{
			if (slot.IsEmpty)
			{
				return true;
			}
		}
		return false;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdAddFuel__NetworkIdentity(NetworkIdentity furnaceId)
	{
		if (furnaceId == null)
		{
			return;
		}
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (!(inventory == null))
		{
			Furnace component = furnaceId.GetComponent<Furnace>();
			if (!(component == null) && !(DistanceTo(component) > interactRange + 3f) && !(component.fuel >= component.maxFuel) && inventory.RemoveItem(fuelItemID, fuelPerAdd))
			{
				component.AddFuel();
			}
		}
	}

	protected static void InvokeUserCode_CmdAddFuel__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdAddFuel called on client.");
		}
		else
		{
			((FurnaceMenuController)obj).UserCode_CmdAddFuel__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	protected void UserCode_CmdStartCook__NetworkIdentity__Int32(NetworkIdentity furnaceId, int recipeIndex)
	{
		if (furnaceId == null || RecipeDatabase.Instance == null)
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
		Furnace component = furnaceId.GetComponent<Furnace>();
		if (component == null || DistanceTo(component) > interactRange + 3f)
		{
			return;
		}
		Recipe byIndex = RecipeDatabase.Instance.GetByIndex(recipeIndex);
		if (byIndex == null || byIndex.station != CraftStationType.Cooking || component.IsCooking || component.HasOutput || component.fuel <= 0f)
		{
			return;
		}
		foreach (Recipe.Ingredient ingredient3 in byIndex.ingredients)
		{
			if (!inventory.HasItem(ingredient3.itemID, ingredient3.amount))
			{
				return;
			}
		}
		foreach (Recipe.Ingredient ingredient4 in byIndex.ingredients)
		{
			inventory.RemoveItem(ingredient4.itemID, ingredient4.amount);
		}
		component.StartCooking(recipeIndex);
	}

	protected static void InvokeUserCode_CmdStartCook__NetworkIdentity__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdStartCook called on client.");
		}
		else
		{
			((FurnaceMenuController)obj).UserCode_CmdStartCook__NetworkIdentity__Int32(reader.ReadNetworkIdentity(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdCollect__NetworkIdentity(NetworkIdentity furnaceId)
	{
		if (furnaceId == null)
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
		Furnace component = furnaceId.GetComponent<Furnace>();
		if (!(component == null) && !(DistanceTo(component) > interactRange + 3f) && component.HasOutput)
		{
			int num = inventory.AddItemPartial(component.outputItemID, component.outputAmount);
			if (num > 0)
			{
				component.NetworkoutputAmount = num;
			}
			else
			{
				component.ClearOutput();
			}
		}
	}

	protected static void InvokeUserCode_CmdCollect__NetworkIdentity(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdCollect called on client.");
		}
		else
		{
			((FurnaceMenuController)obj).UserCode_CmdCollect__NetworkIdentity(reader.ReadNetworkIdentity());
		}
	}

	static FurnaceMenuController()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(FurnaceMenuController), "System.Void FurnaceMenuController::CmdAddFuel(Mirror.NetworkIdentity)", InvokeUserCode_CmdAddFuel__NetworkIdentity, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(FurnaceMenuController), "System.Void FurnaceMenuController::CmdStartCook(Mirror.NetworkIdentity,System.Int32)", InvokeUserCode_CmdStartCook__NetworkIdentity__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(FurnaceMenuController), "System.Void FurnaceMenuController::CmdCollect(Mirror.NetworkIdentity)", InvokeUserCode_CmdCollect__NetworkIdentity, requiresAuthority: true);
	}
}
