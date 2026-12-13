using System;
using Mirror;
using UnityEngine;
using UnityEngine.UI;

public class CrosshairUI : NetworkBehaviour
{
	[Header("Görünüm")]
	public float baseGap = 8f;

	public float maxGap = 42f;

	public float recoilKick = 14f;

	public float moveSpread = 12f;

	public float recoverSpeed = 8f;

	[Header("Renk")]
	public Color normalColor = new Color(1f, 1f, 1f, 0.75f);

	public Color enemyColor = new Color(1f, 0.35f, 0.3f, 0.95f);

	[Tooltip("1 derece dağılma kaç piksel açıklık")]
	public float pixelsPerDegree = 4.5f;

	private PlayerItemUse itemUse;

	private GameObject panel;

	private RectTransform top;

	private RectTransform bottom;

	private RectTransform left;

	private RectTransform right;

	private Image[] parts;

	private PlayerInventory inventory;

	private CharacterController controller;

	private Camera cam;

	private float gap;

	private float recoil;

	public override void OnStartLocalPlayer()
	{
		inventory = GetComponent<PlayerInventory>();
		controller = GetComponent<CharacterController>();
		cam = GetComponentInChildren<Camera>();
		itemUse = GetComponent<PlayerItemUse>();
		Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("Crosshair");
		if (!(transform == null))
		{
			panel = transform.gameObject;
			Transform transform2;
			if ((transform2 = transform.Find("Top")) != null)
			{
				top = transform2 as RectTransform;
			}
			if ((transform2 = transform.Find("Bottom")) != null)
			{
				bottom = transform2 as RectTransform;
			}
			if ((transform2 = transform.Find("Left")) != null)
			{
				left = transform2 as RectTransform;
			}
			if ((transform2 = transform.Find("Right")) != null)
			{
				right = transform2 as RectTransform;
			}
			parts = transform.GetComponentsInChildren<Image>(includeInactive: true);
			gap = baseGap;
			PlayerItemUse.OnFired = (Action)Delegate.Combine(PlayerItemUse.OnFired, new Action(AddRecoil));
		}
	}

	private void OnDestroy()
	{
		PlayerItemUse.OnFired = (Action)Delegate.Remove(PlayerItemUse.OnFired, new Action(AddRecoil));
	}

	private void AddRecoil()
	{
		recoil += recoilKick;
	}

	private void Update()
	{
		if (base.isLocalPlayer && !(panel == null) && !(inventory == null))
		{
			ItemData equippedWeapon = GetEquippedWeapon();
			bool flag = ShouldShow(equippedWeapon);
			if (panel.activeSelf != flag)
			{
				panel.SetActive(flag);
			}
			if (flag)
			{
				recoil = Mathf.MoveTowards(recoil, 0f, recoverSpeed * 6f * Time.deltaTime);
				float num = ((itemUse != null) ? (itemUse.CurrentSpread * pixelsPerDegree) : 0f);
				float b = Mathf.Min(maxGap, baseGap + num);
				gap = Mathf.Lerp(gap, b, 12f * Time.deltaTime);
				Apply();
				UpdateColor(equippedWeapon);
			}
		}
	}

	private bool ShouldShow(ItemData weapon)
	{
		if (UIState.MenuOpen)
		{
			return false;
		}
		BarricadePlacer component = GetComponent<BarricadePlacer>();
		if (component != null && component.IsPlacing())
		{
			return false;
		}
		return weapon != null;
	}

	private void Apply()
	{
		if (top != null)
		{
			top.anchoredPosition = new Vector2(0f, gap);
		}
		if (bottom != null)
		{
			bottom.anchoredPosition = new Vector2(0f, 0f - gap);
		}
		if (left != null)
		{
			left.anchoredPosition = new Vector2(0f - gap, 0f);
		}
		if (right != null)
		{
			right.anchoredPosition = new Vector2(gap, 0f);
		}
	}

	private void UpdateColor(ItemData weapon)
	{
		if (parts == null || cam == null || weapon == null)
		{
			return;
		}
		bool flag = false;
		if (weapon.ranged)
		{
			if (Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, weapon.attackRange, -1, QueryTriggerInteraction.Ignore))
			{
				flag = hitInfo.collider.GetComponentInParent<ZombieHealth>() != null;
			}
		}
		else
		{
			Collider[] array = Physics.OverlapSphere(cam.transform.position + cam.transform.forward * weapon.attackRange, weapon.attackRadius, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].GetComponentInParent<ZombieHealth>() != null)
				{
					flag = true;
					break;
				}
			}
		}
		Color color = (flag ? enemyColor : normalColor);
		Image[] array2 = parts;
		foreach (Image image in array2)
		{
			if (image != null)
			{
				image.color = color;
			}
		}
	}

	private ItemData GetEquippedWeapon()
	{
		if (inventory == null || ItemDatabase.Instance == null)
		{
			return null;
		}
		string equippedItemID = inventory.GetEquippedItemID();
		if (string.IsNullOrEmpty(equippedItemID))
		{
			return null;
		}
		ItemData item = ItemDatabase.Instance.GetItem(equippedItemID);
		if (!(item != null) || item.type != ItemType.Weapon)
		{
			return null;
		}
		return item;
	}

	public override bool Weaved()
	{
		return true;
	}
}
