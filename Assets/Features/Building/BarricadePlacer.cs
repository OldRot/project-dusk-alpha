using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class BarricadePlacer : NetworkBehaviour
{
	[Header("Barikat")]
	public float placeRange = 8f;

	[Header("Alan Sınırı")]
	[Tooltip("Base kutusunun kaç metre çevresine barikat kurulabilir")]
	public float buildMargin = 200f;

	public float rotateSpeed = 100f;

	[Header("Araç Yerleştirme")]
	public Material previewMaterial;

	public float vehiclePlaceRange = 6f;

	[Tooltip("Zemin bu açıdan dikse yerleştirilemez")]
	public float maxSlopeAngle = 25f;

	[Header("Yan Yana Yerleştirme")]
	[Tooltip("Bu mesafedeki barikata hizalanır")]
	public float snapRange = 2f;

	[Tooltip("Barikatın genişliği (metre)")]
	public float barricadeWidth = 5f;

	[Tooltip("Barikatı zeminden bu kadar yukarı kaldır")]
	public float placeHeightOffset;

	[Tooltip("Zemin sayılan katmanlar (Terrain, Ground)")]
	public LayerMask groundMask;

	[Tooltip("Barikatlar bu kadar iç içe geçsin (metre)")]
	public float snapOverlap = 0.15f;

	private float snapAngleStep;

	private InventoryUI invUI;

	private bool placingVehicle;

	private string vehicleItemID = "";



	private GameObject vehiclePrefabToPlace;

	private string barricadeItemID = "";

	private PlayerInventory inventory;

	private GameObject previewInstance;

	private bool isPlacing;

	private float currentRotation;

	private bool lastSpotValid;

	private Camera cam;

	public LayerMask barricadeMask;

	[Tooltip("Zemin bu açıdan dikse barikat kurulamaz")]
	public float maxBarricadeSlope = 30f;

	public bool IsPlacing()
	{
		return isPlacing;
	}

	private bool IsBarricadeSpotValid(Vector3 pos, Quaternion rot, float groundY, bool snapped)
	{
		if (!IsInBuildArea(pos))
		{
			return false;
		}
		float num = CurrentWidth() * 0.5f;
		Vector3 pos2 = pos + rot * Vector3.forward * (num - 0.3f);
		Vector3 pos3 = pos - rot * Vector3.forward * (num - 0.3f);
		if (BaseArea.AnyDefined && (BaseArea.IsInside(pos2) || BaseArea.IsInside(pos3)))
		{
			return false;
		}
		if (NoBarricadeZone.Blocks(pos))
		{
			return false;
		}
		if (!Physics.Raycast(pos + Vector3.up * 1f, Vector3.down, out var hitInfo, 4f, groundMask, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		if (Vector3.Angle(hitInfo.normal, Vector3.up) > maxBarricadeSlope)
		{
			return false;
		}
		if (!snapped && groundY - hitInfo.point.y > 0.3f)
		{
			return false;
		}
		if (hitInfo.collider.GetComponentInParent<Terrain>() == null)
		{
			return false;
		}
		float num2 = CurrentWidth();
		Collider[] array = Physics.OverlapBox(halfExtents: new Vector3(num2 * 0.3f, 0.8f, 0.2f), center: pos + Vector3.up * 0.9f, orientation: rot, layerMask: -1, queryTriggerInteraction: QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			if (!(collider.transform.root == base.transform.root) && collider.GetComponentInParent<BarricadeHealth>() != null)
			{
				return false;
			}
		}
		if (Physics.Raycast(pos + Vector3.up * 0.3f, Vector3.down, out var hitInfo2, 3f, -1, QueryTriggerInteraction.Ignore) && hitInfo2.collider.GetComponentInParent<BarricadeHealth>() != null)
		{
			return false;
		}
		return true;
	}

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
		inventory = GetComponent<PlayerInventory>();
		invUI = GetComponent<InventoryUI>();
	}

	private void Update()
	{
		if (!base.isLocalPlayer || !isPlacing)
		{
			return;
		}
		if (!placingVehicle && !string.IsNullOrEmpty(barricadeItemID) && (inventory == null || !inventory.HasItem(barricadeItemID, 1)))
		{
			CancelPlacing();
			return;
		}
		if (Input.GetMouseButtonDown(1))
		{
			CancelPlacing();
			return;
		}
		if (placingVehicle)
		{
			UpdateVehiclePreview();
		}
		else
		{
			UpdatePreview();
		}
		if (invUI != null && invUI.IsOpen)
		{
			return;
		}
		if (Input.GetKeyDown(KeyCode.Q))
		{
			snapAngleStep = Mathf.Max(-135f, snapAngleStep - 45f);
		}
		if (Input.GetKeyDown(KeyCode.E))
		{
			snapAngleStep = Mathf.Min(135f, snapAngleStep + 45f);
		}
		if (Input.GetKey(KeyCode.Q))
		{
			currentRotation -= rotateSpeed * Time.deltaTime;
		}
		if (Input.GetKey(KeyCode.E))
		{
			currentRotation += rotateSpeed * Time.deltaTime;
		}
		if (Input.GetMouseButtonDown(0))
		{
			if (placingVehicle)
			{
				TryPlaceVehicle();
			}
			else
			{
				TryPlace();
			}
		}
	}

	private void DestroyPreview()
	{
		if (previewInstance != null)
		{
			Object.Destroy(previewInstance);
			previewInstance = null;
		}
	}

	private void UpdatePreview()
	{
		if (previewInstance == null || cam == null)
		{
			return;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, placeRange))
		{
			previewInstance.SetActive(value: false);
			lastSpotValid = false;
			return;
		}
		Vector3 vector = hitInfo.point;
		Quaternion quaternion = Quaternion.Euler(0f, currentRotation, 0f);
		bool flag = false;
		if (!Input.GetKey(KeyCode.LeftShift) && TrySnap(hitInfo.point, out var pos, out var rot))
		{
			vector = pos;
			quaternion = rot;
			flag = true;
		}
		float y = vector.y;
		if (!flag)
		{
			Renderer[] componentsInChildren = previewInstance.GetComponentsInChildren<Renderer>();
			if (componentsInChildren.Length != 0)
			{
				Bounds bounds = componentsInChildren[0].bounds;
				for (int i = 1; i < componentsInChildren.Length; i++)
				{
					bounds.Encapsulate(componentsInChildren[i].bounds);
				}
				vector.y += previewInstance.transform.position.y - bounds.min.y;
			}
		}
		previewInstance.transform.position = vector;
		previewInstance.transform.rotation = quaternion;
		previewInstance.SetActive(value: true);
		lastSpotValid = IsBarricadeSpotValid(vector, quaternion, y, flag);
		SetPreviewColor(lastSpotValid);
	}

	private bool TrySnap(Vector3 point, out Vector3 pos, out Quaternion rot)
	{
		pos = point;
		rot = Quaternion.identity;
		Collider[] array = Physics.OverlapSphere(point, snapRange, -1, QueryTriggerInteraction.Ignore);
		BarricadeHealth barricadeHealth = null;
		float num = float.MaxValue;
		Collider[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			BarricadeHealth componentInParent = array2[i].GetComponentInParent<BarricadeHealth>();
			if (!(componentInParent == null))
			{
				float num2 = Vector3.Distance(point, componentInParent.transform.position);
				if (num2 < num)
				{
					num = num2;
					barricadeHealth = componentInParent;
				}
			}
		}
		if (barricadeHealth == null)
		{
			return false;
		}
		Transform obj = barricadeHealth.transform;
		Quaternion quaternion = obj.rotation * Quaternion.Euler(0f, snapAngleStep, 0f);
		Vector3 forward = obj.forward;
		Vector3 vector = quaternion * Vector3.forward;
		float num3 = OtherWidth(barricadeHealth) * 0.5f;
		float num4 = CurrentWidth() * 0.5f;
		Vector3 vector2 = obj.position - forward * num3;
		Vector3 vector3 = obj.position + forward * num3;
		bool num5 = Vector3.Distance(point, vector3) < Vector3.Distance(point, vector2);
		Vector3 vector4 = (num5 ? vector3 : vector2);
		if (!num5)
		{
			_ = -forward;
		}
		float num6 = (num5 ? 1f : (-1f));
		pos = vector4 + vector * num4 * num6;
		rot = quaternion;
		return true;
	}

	private bool IsInBuildArea(Vector3 point)
	{
		if (!BaseArea.AnyDefined)
		{
			return true;
		}
		if (BaseArea.IsInside(point))
		{
			return false;
		}
		return BaseArea.DistanceToNearest(point) <= buildMargin;
	}

	private void SetPreviewColor(bool valid)
	{
		if (previewInstance == null)
		{
			return;
		}
		Color color = (valid ? Color.green : Color.red);
		color.a = 0.5f;
		Renderer[] componentsInChildren = previewInstance.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			if (renderer.material != null)
			{
				renderer.material.color = color;
			}
		}
	}

	private void TryPlace()
	{
		if (!(previewInstance == null) && previewInstance.activeSelf && !string.IsNullOrEmpty(barricadeItemID) && lastSpotValid)
		{
			Vector3 position = previewInstance.transform.position;
			Quaternion rotation = previewInstance.transform.rotation;
			CmdPlaceBarricade(position, rotation, barricadeItemID);
		}
	}

	[Command]
	private void CmdPlaceBarricade(Vector3 pos, Quaternion rot, string itemID)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVector3(pos);
		writer.WriteQuaternion(rot);
		writer.WriteString(itemID);
		SendCommandInternal("System.Void BarricadePlacer::CmdPlaceBarricade(UnityEngine.Vector3,UnityEngine.Quaternion,System.String)", 1009941621, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public bool BeginPlacing(string itemID)
	{
		if (ItemDatabase.Instance == null)
		{
			return false;
		}
		ItemData item = ItemDatabase.Instance.GetItem(itemID);
		if (item == null || item.type != ItemType.Barricade)
		{
			return false;
		}
		if (item.barricadePrefab == null)
		{
			return false;
		}
		DestroyPreview();
		barricadeItemID = itemID;
		placingVehicle = false;
		isPlacing = true;
		GameObject original = ((item.barricadePreviewPrefab != null) ? item.barricadePreviewPrefab : item.barricadePrefab);
		previewInstance = Object.Instantiate(original);
		Collider[] componentsInChildren = previewInstance.GetComponentsInChildren<Collider>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
		Rigidbody[] componentsInChildren2 = previewInstance.GetComponentsInChildren<Rigidbody>();
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].isKinematic = true;
		}
		MonoBehaviour[] componentsInChildren3 = previewInstance.GetComponentsInChildren<MonoBehaviour>();
		for (int i = 0; i < componentsInChildren3.Length; i++)
		{
			componentsInChildren3[i].enabled = false;
		}
		NetworkIdentity component = previewInstance.GetComponent<NetworkIdentity>();
		if (component != null)
		{
			Object.Destroy(component);
		}
		snapAngleStep = 0f;
		return true;
	}

	public bool BeginPlacingVehicle(string itemID)
	{
		if (ItemDatabase.Instance == null)
		{
			return false;
		}
		ItemData item = ItemDatabase.Instance.GetItem(itemID);
		if (item == null || item.type != ItemType.VehicleKit)
		{
			return false;
		}
		if (item.vehiclePrefab == null)
		{
			return false;
		}
		DestroyPreview();
		vehicleItemID = itemID;
		vehiclePrefabToPlace = item.vehiclePrefab;
		placingVehicle = true;
		isPlacing = true;
		GameObject original = ((item.vehiclePreviewPrefab != null) ? item.vehiclePreviewPrefab : item.vehiclePrefab);
		previewInstance = Object.Instantiate(original);
		Collider[] componentsInChildren = previewInstance.GetComponentsInChildren<Collider>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
		Rigidbody[] componentsInChildren2 = previewInstance.GetComponentsInChildren<Rigidbody>();
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].isKinematic = true;
		}
		MonoBehaviour[] componentsInChildren3 = previewInstance.GetComponentsInChildren<MonoBehaviour>();
		for (int i = 0; i < componentsInChildren3.Length; i++)
		{
			componentsInChildren3[i].enabled = false;
		}
		Renderer[] componentsInChildren4 = previewInstance.GetComponentsInChildren<Renderer>();
		for (int i = 0; i < componentsInChildren4.Length; i++)
		{
			componentsInChildren4[i].material = new Material(previewMaterial);
		}
		return true;
	}

	private void UpdateVehiclePreview()
	{
		if (!(previewInstance == null) && !(cam == null))
		{
			if (Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, vehiclePlaceRange))
			{
				previewInstance.transform.position = hitInfo.point;
				previewInstance.transform.rotation = Quaternion.Euler(0f, currentRotation, 0f);
				previewInstance.SetActive(value: true);
				SetPreviewColor(IsVehicleSpotValid(hitInfo.point, hitInfo.normal, previewInstance.transform.rotation));
			}
			else
			{
				previewInstance.SetActive(value: false);
			}
		}
	}

	private bool IsVehicleSpotValid(Vector3 pos, Vector3 normal, Quaternion rot)
	{
		if (BaseArea.AnyDefined && BaseArea.IsInside(pos))
		{
			return false;
		}
		if (Vector3.Angle(normal, Vector3.up) > maxSlopeAngle)
		{
			return false;
		}
		Collider[] array = Physics.OverlapBox(halfExtents: new Vector3(1.2f, 0.8f, 2.5f), center: pos + Vector3.up * 0.9f, orientation: rot, layerMask: -1, queryTriggerInteraction: QueryTriggerInteraction.Ignore);
		foreach (Collider collider in array)
		{
			if (!(collider.transform.root == base.transform.root) && !(collider.GetComponentInParent<Terrain>() != null))
			{
				return false;
			}
		}
		return true;
	}

	private void TryPlaceVehicle()
	{
		if (!(previewInstance == null) && previewInstance.activeSelf && !string.IsNullOrEmpty(vehicleItemID))
		{
			Vector3 position = previewInstance.transform.position;
			Quaternion rotation = previewInstance.transform.rotation;
			if (Physics.Raycast(cam.transform.position, cam.transform.forward, out var hitInfo, vehiclePlaceRange) && IsVehicleSpotValid(position, hitInfo.normal, rotation))
			{
				CmdPlaceVehicle(position, rotation, vehicleItemID);
				isPlacing = false;
				placingVehicle = false;
				DestroyPreview();
			}
		}
	}

	[Command]
	private void CmdPlaceVehicle(Vector3 pos, Quaternion rot, string itemID)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVector3(pos);
		writer.WriteQuaternion(rot);
		writer.WriteString(itemID);
		SendCommandInternal("System.Void BarricadePlacer::CmdPlaceVehicle(UnityEngine.Vector3,UnityEngine.Quaternion,System.String)", -1728474742, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public void CancelPlacing()
	{
		isPlacing = false;
		placingVehicle = false;
		vehicleItemID = "";
		barricadeItemID = "";
		DestroyPreview();
		snapAngleStep = 0f;
	}

	private float CurrentWidth()
	{
		ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(barricadeItemID) : null);
		if (itemData == null)
		{
			return barricadeWidth;
		}
		if (itemData.barricadeWidth > 0f)
		{
			return itemData.barricadeWidth;
		}
		return MeasureWidth(itemData.barricadePrefab);
	}

	private float OtherWidth(BarricadeHealth b)
	{
		if (b == null || ItemDatabase.Instance == null)
		{
			return barricadeWidth;
		}
		ItemData item = ItemDatabase.Instance.GetItem(b.sourceItemID);
		if (item == null)
		{
			return barricadeWidth;
		}
		if (item.barricadeWidth > 0f)
		{
			return item.barricadeWidth;
		}
		return MeasureWidth(item.barricadePrefab);
	}

	private float MeasureWidth(GameObject prefab)
	{
		if (prefab == null)
		{
			return barricadeWidth;
		}
		Renderer[] componentsInChildren = prefab.GetComponentsInChildren<Renderer>();
		if (componentsInChildren.Length == 0)
		{
			return barricadeWidth;
		}
		Bounds bounds = componentsInChildren[0].bounds;
		for (int i = 1; i < componentsInChildren.Length; i++)
		{
			bounds.Encapsulate(componentsInChildren[i].bounds);
		}
		if (!(bounds.size.z > 0.1f))
		{
			return barricadeWidth;
		}
		return bounds.size.z;
	}

	private float PivotOffset()
	{
		if (previewInstance == null)
		{
			return 0f;
		}
		Renderer[] componentsInChildren = previewInstance.GetComponentsInChildren<Renderer>();
		if (componentsInChildren.Length == 0)
		{
			return 0f;
		}
		Bounds bounds = componentsInChildren[0].bounds;
		for (int i = 1; i < componentsInChildren.Length; i++)
		{
			bounds.Encapsulate(componentsInChildren[i].bounds);
		}
		return previewInstance.transform.position.y - bounds.min.y;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdPlaceBarricade__Vector3__Quaternion__String(Vector3 pos, Quaternion rot, string itemID)
	{
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (inventory == null || ItemDatabase.Instance == null || Vector3.Distance(base.transform.position, pos) > placeRange + 3f || !IsInBuildArea(pos))
		{
			return;
		}
		ItemData item = ItemDatabase.Instance.GetItem(itemID);
		if (!(item == null) && item.type == ItemType.Barricade && !(item.barricadePrefab == null) && inventory.HasItem(itemID, 1))
		{
			inventory.RemoveItem(itemID, 1);
			GameObject obj = Object.Instantiate(item.barricadePrefab, pos, rot);
			BarricadeHealth component = obj.GetComponent<BarricadeHealth>();
			if (component != null)
			{
				component.sourceItemID = itemID;
			}
			if (component != null)
			{
				component.width = ((item.barricadeWidth > 0f) ? item.barricadeWidth : 2f);
			}
			NetworkServer.Spawn(obj);
		}
	}

	protected static void InvokeUserCode_CmdPlaceBarricade__Vector3__Quaternion__String(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdPlaceBarricade called on client.");
		}
		else
		{
			((BarricadePlacer)obj).UserCode_CmdPlaceBarricade__Vector3__Quaternion__String(reader.ReadVector3(), reader.ReadQuaternion(), reader.ReadString());
		}
	}

	protected void UserCode_CmdPlaceVehicle__Vector3__Quaternion__String(Vector3 pos, Quaternion rot, string itemID)
	{
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (inventory == null || ItemDatabase.Instance == null || (BaseArea.AnyDefined && BaseArea.IsInside(pos)) || Vector3.Distance(base.transform.position, pos) > vehiclePlaceRange + 3f)
		{
			return;
		}
		ItemData item = ItemDatabase.Instance.GetItem(itemID);
		if (!(item == null) && item.type == ItemType.VehicleKit && !(item.vehiclePrefab == null) && inventory.HasItem(itemID, 1))
		{
			inventory.RemoveItem(itemID, 1);
			GameObject obj = Object.Instantiate(item.vehiclePrefab, pos + Vector3.up * 0.5f, rot);
			Vehicle component = obj.GetComponent<Vehicle>();
			if (component != null)
			{
				component.sourceItemID = itemID;
			}
			NetworkServer.Spawn(obj);
		}
	}

	protected static void InvokeUserCode_CmdPlaceVehicle__Vector3__Quaternion__String(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdPlaceVehicle called on client.");
		}
		else
		{
			((BarricadePlacer)obj).UserCode_CmdPlaceVehicle__Vector3__Quaternion__String(reader.ReadVector3(), reader.ReadQuaternion(), reader.ReadString());
		}
	}

	static BarricadePlacer()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(BarricadePlacer), "System.Void BarricadePlacer::CmdPlaceBarricade(UnityEngine.Vector3,UnityEngine.Quaternion,System.String)", InvokeUserCode_CmdPlaceBarricade__Vector3__Quaternion__String, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(BarricadePlacer), "System.Void BarricadePlacer::CmdPlaceVehicle(UnityEngine.Vector3,UnityEngine.Quaternion,System.String)", InvokeUserCode_CmdPlaceVehicle__Vector3__Quaternion__String, requiresAuthority: true);
	}
}
