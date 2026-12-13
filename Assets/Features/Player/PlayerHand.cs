using System;
using Mirror;
using UnityEngine;

public class PlayerHand : NetworkBehaviour
{
	[Header("Tutma Noktası")]
	public Transform handAnchor;

	[Header("Duvar Çarpışması")]
	[Tooltip("Duvar sayılacak katmanlar — oyuncu ve zombi katmanlarını çıkar")]
	public LayerMask obstacleMask = -1;

	public float checkDistance = 1.2f;

	[Tooltip("Duvara dayanınca ne kadar geri çekilsin")]
	public float pullBack = 0.5f;

	[Tooltip("Duvara dayanınca ne kadar aşağı insin")]
	public float lowerAmount = 0.3f;

	public float smoothSpeed = 14f;

	[Header("Sallama")]
	public float swingDuration = 0.35f;

	public Vector3 swingRotation = new Vector3(-75f, 20f, 10f);

	public Vector3 swingOffset = new Vector3(0.05f, -0.12f, 0.18f);

	[Header("Kullanma")]
	public float useDipDuration = 0.25f;

	public Vector3 useDipOffset = new Vector3(0f, -0.15f, 0.05f);

	public Vector3 useDipRotation = new Vector3(25f, 0f, 0f);

	private float useTimer;

	private float swingTimer;

	private PlayerInventory inventory;

	private string shownItemID = "";

	private GameObject holder;

	private GameObject model;

	private Camera cam;

	private Vector3 currentOffset;

	private void Awake()
	{
		inventory = GetComponent<PlayerInventory>();
		cam = GetComponentInChildren<Camera>();
		PlayerItemUse.OnMeleeSwing = (Action)Delegate.Combine(PlayerItemUse.OnMeleeSwing, new Action(StartSwing));
		PlayerItemUse.OnItemUsed = (Action<int>)Delegate.Combine(PlayerItemUse.OnItemUsed, new Action<int>(OnUsed));
	}

	private void Update()
	{
		if (inventory == null)
		{
			return;
		}
		string text = inventory.GetEquippedItemID();
		if (IsDriving())
		{
			text = "";
		}
		if (text == null)
		{
			text = "";
		}
		if (text != shownItemID)
		{
			Rebuild(text);
		}
		else
		{
			if (!(holder != null) || !(ItemDatabase.Instance != null))
			{
				return;
			}
			ItemData item = ItemDatabase.Instance.GetItem(shownItemID);
			if (item != null)
			{
				Vector3 b = ComputeWallOffset();
				currentOffset = Vector3.Lerp(currentOffset, b, smoothSpeed * Time.deltaTime);
				float num = 0f;
				float num2 = 0f;
				if (useTimer > 0f)
				{
					useTimer -= Time.deltaTime;
					num2 = Mathf.Sin((1f - Mathf.Clamp01(useTimer / useDipDuration)) * MathF.PI);
				}
				if (swingTimer > 0f)
				{
					swingTimer -= Time.deltaTime;
					num = Mathf.Sin((1f - Mathf.Clamp01(swingTimer / swingDuration)) * MathF.PI);
				}
				holder.transform.localPosition = item.handPosition + currentOffset + swingOffset * num + useDipOffset * num2;
				holder.transform.localRotation = Quaternion.Euler(item.handRotation + swingRotation * num + useDipRotation * num2);
				if (model != null)
				{
					model.transform.localPosition = -item.handPivot;
				}
			}
		}
	}

	private void Rebuild(string itemID)
	{
		shownItemID = itemID;
		if (holder != null)
		{
			UnityEngine.Object.Destroy(holder);
			holder = null;
			model = null;
		}
		if (string.IsNullOrEmpty(itemID) || handAnchor == null || ItemDatabase.Instance == null)
		{
			return;
		}
		ItemData item = ItemDatabase.Instance.GetItem(itemID);
		if (item == null)
		{
			return;
		}
		GameObject gameObject = ((item.handPrefab != null) ? item.handPrefab : item.worldPrefab);
		if (!(gameObject == null))
		{
			holder = new GameObject("HeldItem");
			holder.transform.SetParent(handAnchor, worldPositionStays: false);
			holder.transform.localPosition = item.handPosition;
			holder.transform.localRotation = Quaternion.Euler(item.handRotation);
			holder.transform.localScale = Vector3.one * Mathf.Max(0.01f, item.handScale);
			model = UnityEngine.Object.Instantiate(gameObject, holder.transform);
			model.transform.localPosition = -item.handPivot;
			model.transform.localRotation = gameObject.transform.localRotation;
			model.transform.localScale = gameObject.transform.localScale;
			model.SetActive(value: true);
			Transform[] componentsInChildren = model.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].gameObject.SetActive(value: true);
			}
			MonoBehaviour[] componentsInChildren2 = model.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				componentsInChildren2[i].enabled = false;
			}
			Collider[] componentsInChildren3 = model.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren3.Length; i++)
			{
				componentsInChildren3[i].enabled = false;
			}
			Rigidbody[] componentsInChildren4 = model.GetComponentsInChildren<Rigidbody>(includeInactive: true);
			for (int i = 0; i < componentsInChildren4.Length; i++)
			{
				componentsInChildren4[i].isKinematic = true;
			}
			NetworkIdentity component = model.GetComponent<NetworkIdentity>();
			if (component != null)
			{
				UnityEngine.Object.Destroy(component);
			}
			Renderer[] componentsInChildren5 = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren5.Length; i++)
			{
				componentsInChildren5[i].enabled = true;
			}
		}
	}

	private void OnDisable()
	{
		if (holder != null)
		{
			UnityEngine.Object.Destroy(holder);
		}
	}

	private Vector3 ComputeWallOffset()
	{
		if (cam == null)
		{
			return Vector3.zero;
		}
		Vector3 position = cam.transform.position;
		Vector3 forward = cam.transform.forward;
		RaycastHit[] array = Physics.SphereCastAll(position, 0.15f, forward, checkDistance, obstacleMask, QueryTriggerInteraction.Ignore);
		float num = float.MaxValue;
		RaycastHit[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			RaycastHit raycastHit = array2[i];
			if (!(raycastHit.collider == null) && !(raycastHit.collider.transform.root == base.transform.root) && raycastHit.distance < num)
			{
				num = raycastHit.distance;
			}
		}
		if (num >= checkDistance)
		{
			return Vector3.zero;
		}
		float num2 = 1f - Mathf.Clamp01(num / checkDistance);
		return new Vector3(0f, (0f - lowerAmount) * num2, (0f - pullBack) * num2);
	}

	private void OnDestroy()
	{
		PlayerItemUse.OnMeleeSwing = (Action)Delegate.Remove(PlayerItemUse.OnMeleeSwing, new Action(StartSwing));
		PlayerItemUse.OnItemUsed = (Action<int>)Delegate.Remove(PlayerItemUse.OnItemUsed, new Action<int>(OnUsed));
	}

	private void StartSwing()
	{
		swingTimer = swingDuration;
	}

	private void OnUsed(int index)
	{
		if (!(swingTimer > 0f))
		{
			useTimer = useDipDuration;
		}
	}

	private bool IsDriving()
	{
		if (base.transform.parent == null)
		{
			return false;
		}
		Vehicle componentInParent = base.transform.parent.GetComponentInParent<Vehicle>();
		if (componentInParent == null)
		{
			return false;
		}
		NetworkIdentity component = GetComponent<NetworkIdentity>();
		if (component != null)
		{
			return componentInParent.driverNetId == component.netId;
		}
		return false;
	}

	public override bool Weaved()
	{
		return true;
	}
}
