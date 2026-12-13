using Mirror;
using UnityEngine;

public class InteractionDetector : NetworkBehaviour
{
	[Header("Algılama")]
	public float range = 4f;

	public LayerMask mask = -1;

	[Header("Parlama")]
	public Material outlineMaterial;

	[Header("Parlama")]
	public Color glowColor = new Color(0.18f, 0.15f, 0.05f);

	private Camera cam;

	private HighlightEffect currentTarget;

	private float timer;

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
	}

	private void Update()
	{
		if (!base.isLocalPlayer || cam == null)
		{
			return;
		}
		timer += Time.deltaTime;
		if (timer < 0.08f)
		{
			return;
		}
		timer = 0f;
		if (UIState.MenuOpen)
		{
			Clear();
			return;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, range, mask, QueryTriggerInteraction.Collide))
		{
			Clear();
			return;
		}
		GameObject gameObject = null;
		string key = "E";
		string label = "";
		bool flag = false;
		ConsumablePickup componentInParent = hitInfo.collider.GetComponentInParent<ConsumablePickup>();
		if (componentInParent != null && !componentInParent.isTaken)
		{
			gameObject = componentInParent.gameObject;
			flag = true;
		}
		if (!flag && hitInfo.collider.GetComponentInParent<LootContainer>() != null)
		{
			label = "Dolap";
			flag = true;
		}
		if (!flag && hitInfo.collider.GetComponentInParent<Bed>() != null)
		{
			label = "Uyu";
			flag = true;
		}
		if (!flag && hitInfo.collider.GetComponentInParent<Furnace>() != null)
		{
			key = "F";
			label = "Ocak";
			flag = true;
		}
		if (!flag)
		{
			CraftTable componentInParent2 = hitInfo.collider.GetComponentInParent<CraftTable>();
			if (componentInParent2 != null)
			{
				key = "F";
				label = StationName(componentInParent2.stationType);
				flag = true;
			}
		}
		if (!flag)
		{
			BuildSlot componentInParent3 = hitInfo.collider.GetComponentInParent<BuildSlot>();
			if (componentInParent3 != null && !componentInParent3.isBuilt)
			{
				label = componentInParent3.buildName + " inşa et";
				flag = true;
			}
		}
		if (!flag)
		{
			Door componentInParent4 = hitInfo.collider.GetComponentInParent<Door>();
			if (componentInParent4 != null)
			{
				if (componentInParent4.isBroken)
				{
					if (componentInParent4.repairCost != null && componentInParent4.repairCost.Count > 0)
					{
						label = "Tamir et";
						flag = true;
					}
				}
				else
				{
					label = (componentInParent4.isOpen ? "Kapat" : "Aç");
					flag = true;
				}
			}
		}
		if (!flag)
		{
			Clear();
			return;
		}
		if (gameObject != null)
		{
			HighlightEffect highlightEffect = gameObject.GetComponent<HighlightEffect>();
			if (highlightEffect == null)
			{
				highlightEffect = gameObject.AddComponent<HighlightEffect>();
			}
			highlightEffect.SetColor(glowColor);
			if (highlightEffect != currentTarget)
			{
				if (currentTarget != null)
				{
					currentTarget.SetHighlight(on: false);
				}
				currentTarget = highlightEffect;
				currentTarget.SetHighlight(on: true);
			}
		}
		else if (currentTarget != null)
		{
			currentTarget.SetHighlight(on: false);
			currentTarget = null;
		}
		InteractPrompt.Show(key, label);
		void Clear()
		{
			if (currentTarget != null)
			{
				currentTarget.SetHighlight(on: false);
				currentTarget = null;
			}
			InteractPrompt.Hide();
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

	public override bool Weaved()
	{
		return true;
	}
}
