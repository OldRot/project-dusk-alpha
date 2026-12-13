using System;
using System.Collections;
using DuskCore.Math;
using Mirror;
using Mirror.RemoteCalls;
using UnityEngine;

public class PlayerItemUse : NetworkBehaviour
{
	public static Action OnFired;

	public static Action OnMeleeSwing;

	public static Action<int> OnItemUsed;

	[Header("Genel")]
	public float useCooldown = 0.4f;

	private CharacterController controller;

	private float shotSpread;

	// Deterministic local spread stream (Faz 1, P1-004 authoritative-adjacent).
	private DuskRandom spreadRandom;

	private bool spreadRandomReady;

	private PlayerInventory inventory;

	private BarricadePlacer placer;

	private Camera cam;

	private PlayerMovement movement;

	private WeaponSwing swing;

	private float cooldown;

	private float lastClickTime;

	public float CurrentSpread { get; private set; }

	private void PlayEmptyClick(ItemData data)
	{
		if (!(data.emptyClickSound == null) && !(Time.time - lastClickTime < 0.3f))
		{
			lastClickTime = Time.time;
			AudioSource.PlayClipAtPoint(data.emptyClickSound, cam.transform.position, 0.6f);
		}
	}

	public override void OnStartLocalPlayer()
	{
		inventory = GetComponent<PlayerInventory>();
		placer = GetComponent<BarricadePlacer>();
		cam = GetComponentInChildren<Camera>();
		controller = GetComponent<CharacterController>();
		movement = GetComponent<PlayerMovement>();
		swing = GetComponentInChildren<WeaponSwing>(includeInactive: true);
	}

	private void Update()
	{
		if (!base.isLocalPlayer || inventory == null)
		{
			return;
		}
		if (cooldown > 0f)
		{
			cooldown -= Time.deltaTime;
		}
		if (UIState.MenuOpen || IsDriving() || (movement != null && movement.IsFrozen) || (placer != null && placer.IsPlacing()))
		{
			return;
		}
		string equippedItemID = inventory.GetEquippedItemID();
		if (Input.GetKeyDown(KeyCode.R) && cooldown <= 0f)
		{
			ItemData itemData = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(equippedItemID) : null);
			if (itemData != null && itemData.ranged && itemData.magazineSize > 0)
			{
				cooldown = itemData.reloadTime;
				CmdReload(inventory.equippedIndex);
			}
		}
		if (string.IsNullOrEmpty(equippedItemID))
		{
			return;
		}
		ItemData itemData2 = ((ItemDatabase.Instance != null) ? ItemDatabase.Instance.GetItem(equippedItemID) : null);
		if (!(itemData2 == null))
		{
			UpdateSpread(itemData2);
			if (itemData2.type == ItemType.Weapon)
			{
				HandleWeapon(itemData2);
			}
			else
			{
				HandleUsable(itemData2);
			}
		}
	}

	private void HandleWeapon(ItemData data)
	{
		if (!(data.ranged ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0)) || cooldown > 0f || cam == null)
		{
			return;
		}
		cooldown = Mathf.Max(0.05f, data.attackCooldown);
		if (data.ranged)
		{
			if (data.magazineSize > 0 && inventory.GetAmmo(inventory.equippedIndex) <= 0)
			{
				PlayEmptyClick(data);
				cooldown = 0.3f;
				return;
			}
			Vector3 direction = ApplySpread(cam.transform.forward, CurrentSpread);
			if (Physics.Raycast(new Ray(cam.transform.position, direction), out var hitInfo, data.attackRange))
			{
				ZombieHealth componentInParent = hitInfo.collider.GetComponentInParent<ZombieHealth>();
				if (componentInParent != null)
				{
					CmdHitZombie(componentInParent.netIdentity, inventory.equippedIndex);
				}
			}
			shotSpread = Mathf.Min(data.spreadMax, shotSpread + data.spreadPerShot);
			OnFired?.Invoke();
			CmdConsumeAmmo(inventory.equippedIndex);
		}
		else
		{
			OnMeleeSwing?.Invoke();
			if (swing == null)
			{
				swing = GetComponentInChildren<WeaponSwing>(includeInactive: true);
			}
			float delay = ((swing != null) ? swing.HitDelay : 0.4f);
			if (data.canRepair)
			{
				StartCoroutine(DelayedRepair(delay, inventory.equippedIndex));
			}
			else
			{
				StartCoroutine(DelayedMelee(delay, inventory.equippedIndex));
			}
		}
		OnItemUsed?.Invoke(inventory.equippedIndex);
	}

	private void HandleUsable(ItemData data)
	{
		if (!Input.GetMouseButtonDown(0) || cooldown > 0f)
		{
			return;
		}
		cooldown = useCooldown;
		OnItemUsed?.Invoke(inventory.equippedIndex);
		switch (data.type)
		{
		case ItemType.Food:
		case ItemType.Medical:
			inventory.CmdUseHotbar(inventory.equippedIndex);
			break;
		case ItemType.Barricade:
			if (placer != null)
			{
				placer.BeginPlacing(data.itemID);
			}
			break;
		case ItemType.Fuel:
			TryRefuel(data);
			break;
		}
	}

	private ItemData GetEquippedData(int hotIndex)
	{
		if (inventory == null)
		{
			inventory = GetComponent<PlayerInventory>();
		}
		if (inventory == null || ItemDatabase.Instance == null)
		{
			return null;
		}
		if (hotIndex < 0 || hotIndex >= inventory.hotbar.Count)
		{
			return null;
		}
		if (inventory.equippedIndex != hotIndex)
		{
			return null;
		}
		InventorySlot inventorySlot = inventory.hotbar[hotIndex];
		if (inventorySlot.IsEmpty)
		{
			return null;
		}
		return ItemDatabase.Instance.GetItem(inventorySlot.itemID);
	}

	[Command]
	private void CmdHitZombie(NetworkIdentity zombieId, int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(zombieId);
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerItemUse::CmdHitZombie(Mirror.NetworkIdentity,System.Int32)", 589771161, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdMelee(Vector3 origin, Vector3 dir, int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVector3(origin);
		writer.WriteVector3(dir);
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerItemUse::CmdMelee(UnityEngine.Vector3,UnityEngine.Vector3,System.Int32)", 2139335175, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private void UpdateSpread(ItemData data)
	{
		if (data.type != ItemType.Weapon || !data.ranged)
		{
			shotSpread = 0f;
			CurrentSpread = 0f;
			return;
		}
		shotSpread = Mathf.MoveTowards(shotSpread, 0f, data.spreadRecover * Time.deltaTime);
		float num = 0f;
		bool flag = true;
		if (controller != null)
		{
			num = new Vector2(controller.velocity.x, controller.velocity.z).magnitude;
			flag = controller.isGrounded;
		}
		float num2 = Mathf.Clamp01(num / 6f) * data.spreadMove;
		if (num > data.sprintSpeed)
		{
			num2 *= data.sprintMultiplier;
		}
		float num3 = (flag ? 0f : data.spreadAir);
		CurrentSpread = Mathf.Min(data.spreadMax, data.spreadBase + num2 + num3 + shotSpread);
	}

	private Vector3 ApplySpread(Vector3 forward, float angleDeg)
	{
		if (angleDeg <= 0.001f || cam == null)
		{
			return forward;
		}
		if (!spreadRandomReady)
		{
			spreadRandom = new DuskRandom(DuskStreamSeed.Combine("PlayerItemUse:Spread", 1, 90210));
			spreadRandomReady = true;
		}
		Vector2Like spreadPoint = spreadRandom.NextInsideUnitCircle();
		Vector2 vector = new Vector2(spreadPoint.X, spreadPoint.Y) * Mathf.Tan(angleDeg * (MathF.PI / 180f));
		return (forward + cam.transform.right * vector.x + cam.transform.up * vector.y).normalized;
	}

	private IEnumerator DelayedMelee(float delay, int hotIndex)
	{
		yield return new WaitForSeconds(delay);
		if (!(cam == null))
		{
			CmdMelee(cam.transform.position, cam.transform.forward, hotIndex);
		}
	}

	private void TryRefuel(ItemData data)
	{
		if (!(cam == null) && Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, 3f))
		{
			Vehicle componentInParent = hitInfo.collider.GetComponentInParent<Vehicle>();
			if (!(componentInParent == null) && componentInParent.usesFuel)
			{
				CmdRefuel(componentInParent.netIdentity, inventory.equippedIndex);
			}
		}
	}

	[Command]
	private void CmdRefuel(NetworkIdentity vehicleId, int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteNetworkIdentity(vehicleId);
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerItemUse::CmdRefuel(Mirror.NetworkIdentity,System.Int32)", 178375077, writer, 0);
		NetworkWriterPool.Return(writer);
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

	[Command]
	private void CmdConsumeAmmo(int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerItemUse::CmdConsumeAmmo(System.Int32)", -359695521, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdReload(int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerItemUse::CmdReload(System.Int32)", 1178718552, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private IEnumerator DelayedRepair(float delay, int hotIndex)
	{
		yield return new WaitForSeconds(delay);
		if (!(cam == null))
		{
			CmdRepair(cam.transform.position, cam.transform.forward, hotIndex);
		}
	}

	[Command]
	private void CmdRepair(Vector3 origin, Vector3 dir, int hotIndex)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteVector3(origin);
		writer.WriteVector3(dir);
		writer.WriteVarInt(hotIndex);
		SendCommandInternal("System.Void PlayerItemUse::CmdRepair(UnityEngine.Vector3,UnityEngine.Vector3,System.Int32)", 337950404, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdHitZombie__NetworkIdentity__Int32(NetworkIdentity zombieId, int hotIndex)
	{
		if (zombieId == null)
		{
			return;
		}
		ItemData equippedData = GetEquippedData(hotIndex);
		if (equippedData == null || equippedData.type != ItemType.Weapon || !equippedData.ranged)
		{
			return;
		}
		ZombieHealth component = zombieId.GetComponent<ZombieHealth>();
		if (!(component == null) && !(Vector3.Distance(base.transform.position, component.transform.position) > equippedData.attackRange + 5f))
		{
			component.TakeDamage(equippedData.damage);
			inventory.DamageHotbar(hotIndex, 1f);
			PlayerMovement component2 = GetComponent<PlayerMovement>();
			if (component2 != null)
			{
				_ = component2.IsFrozen;
			}
		}
	}

	protected static void InvokeUserCode_CmdHitZombie__NetworkIdentity__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdHitZombie called on client.");
		}
		else
		{
			((PlayerItemUse)obj).UserCode_CmdHitZombie__NetworkIdentity__Int32(reader.ReadNetworkIdentity(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdMelee__Vector3__Vector3__Int32(Vector3 origin, Vector3 dir, int hotIndex)
	{
		PlayerMovement component = GetComponent<PlayerMovement>();
		if (component != null && component.IsFrozen)
		{
			return;
		}
		ItemData equippedData = GetEquippedData(hotIndex);
		if (equippedData == null || equippedData.type != ItemType.Weapon || equippedData.ranged || Vector3.Distance(origin, base.transform.position) > 3f)
		{
			return;
		}
		Vector3 vector = origin + dir.normalized * equippedData.attackRange;
		Collider[] array = Physics.OverlapSphere(vector, equippedData.attackRadius);
		ZombieHealth zombieHealth = null;
		float num = float.MaxValue;
		Collider[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			ZombieHealth componentInParent = array2[i].GetComponentInParent<ZombieHealth>();
			if (!(componentInParent == null))
			{
				float num2 = Vector3.Distance(vector, componentInParent.transform.position);
				if (num2 < num)
				{
					num = num2;
					zombieHealth = componentInParent;
				}
			}
		}
		if (zombieHealth == null)
		{
			return;
		}
		zombieHealth.TakeDamage(equippedData.damage);
		inventory.DamageHotbar(hotIndex, 1f);
		if (equippedData.stunDuration > 0f)
		{
			ZombieAI componentInParent2 = zombieHealth.GetComponentInParent<ZombieAI>();
			if (componentInParent2 != null)
			{
				componentInParent2.Stun(equippedData.stunDuration);
			}
		}
	}

	protected static void InvokeUserCode_CmdMelee__Vector3__Vector3__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdMelee called on client.");
		}
		else
		{
			((PlayerItemUse)obj).UserCode_CmdMelee__Vector3__Vector3__Int32(reader.ReadVector3(), reader.ReadVector3(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdRefuel__NetworkIdentity__Int32(NetworkIdentity vehicleId, int hotIndex)
	{
		if (vehicleId == null)
		{
			return;
		}
		ItemData equippedData = GetEquippedData(hotIndex);
		if (!(equippedData == null) && equippedData.type == ItemType.Fuel)
		{
			Vehicle component = vehicleId.GetComponent<Vehicle>();
			if (!(component == null) && component.usesFuel && !(Vector3.Distance(base.transform.position, component.transform.position) > 6f) && !(component.currentFuel >= component.maxFuel))
			{
				component.AddFuel(equippedData.fuelAmount);
				inventory.CmdUseHotbar(hotIndex);
			}
		}
	}

	protected static void InvokeUserCode_CmdRefuel__NetworkIdentity__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdRefuel called on client.");
		}
		else
		{
			((PlayerItemUse)obj).UserCode_CmdRefuel__NetworkIdentity__Int32(reader.ReadNetworkIdentity(), reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdConsumeAmmo__Int32(int hotIndex)
	{
		ItemData equippedData = GetEquippedData(hotIndex);
		if (!(equippedData == null) && equippedData.ranged && equippedData.magazineSize > 0)
		{
			if (inventory == null)
			{
				inventory = GetComponent<PlayerInventory>();
			}
			if (!(inventory == null))
			{
				inventory.SetAmmo(hotIndex, inventory.GetAmmo(hotIndex) - 1);
			}
		}
	}

	protected static void InvokeUserCode_CmdConsumeAmmo__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdConsumeAmmo called on client.");
		}
		else
		{
			((PlayerItemUse)obj).UserCode_CmdConsumeAmmo__Int32(reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdReload__Int32(int hotIndex)
	{
		ItemData equippedData = GetEquippedData(hotIndex);
		if (equippedData == null || !equippedData.ranged || equippedData.magazineSize <= 0 || string.IsNullOrEmpty(equippedData.ammoItemID))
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
		int ammo = inventory.GetAmmo(hotIndex);
		int num = equippedData.magazineSize - ammo;
		if (num > 0)
		{
			int b = inventory.CountItem(equippedData.ammoItemID);
			int num2 = Mathf.Min(num, b);
			if (num2 > 0)
			{
				inventory.RemoveItem(equippedData.ammoItemID, num2);
				inventory.SetAmmo(hotIndex, ammo + num2);
			}
		}
	}

	protected static void InvokeUserCode_CmdReload__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdReload called on client.");
		}
		else
		{
			((PlayerItemUse)obj).UserCode_CmdReload__Int32(reader.ReadVarInt());
		}
	}

	protected void UserCode_CmdRepair__Vector3__Vector3__Int32(Vector3 origin, Vector3 dir, int hotIndex)
	{
		ItemData equippedData = GetEquippedData(hotIndex);
		if (equippedData == null || !equippedData.canRepair || Vector3.Distance(origin, base.transform.position) > 3f || !Physics.Raycast(origin, dir, out var hitInfo, equippedData.attackRange))
		{
			return;
		}
		BarricadeHealth componentInParent = hitInfo.collider.GetComponentInParent<BarricadeHealth>();
		if (!(componentInParent == null) && componentInParent.IsDamaged)
		{
			componentInParent.Repair(componentInParent.maxHealth * equippedData.repairPercent);
			if (inventory == null)
			{
				inventory = GetComponent<PlayerInventory>();
			}
			if (inventory != null)
			{
				inventory.DamageHotbar(hotIndex, 1f);
			}
		}
	}

	protected static void InvokeUserCode_CmdRepair__Vector3__Vector3__Int32(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			Debug.LogError("Command CmdRepair called on client.");
		}
		else
		{
			((PlayerItemUse)obj).UserCode_CmdRepair__Vector3__Vector3__Int32(reader.ReadVector3(), reader.ReadVector3(), reader.ReadVarInt());
		}
	}

	static PlayerItemUse()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerItemUse), "System.Void PlayerItemUse::CmdHitZombie(Mirror.NetworkIdentity,System.Int32)", InvokeUserCode_CmdHitZombie__NetworkIdentity__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerItemUse), "System.Void PlayerItemUse::CmdMelee(UnityEngine.Vector3,UnityEngine.Vector3,System.Int32)", InvokeUserCode_CmdMelee__Vector3__Vector3__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerItemUse), "System.Void PlayerItemUse::CmdRefuel(Mirror.NetworkIdentity,System.Int32)", InvokeUserCode_CmdRefuel__NetworkIdentity__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerItemUse), "System.Void PlayerItemUse::CmdConsumeAmmo(System.Int32)", InvokeUserCode_CmdConsumeAmmo__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerItemUse), "System.Void PlayerItemUse::CmdReload(System.Int32)", InvokeUserCode_CmdReload__Int32, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerItemUse), "System.Void PlayerItemUse::CmdRepair(UnityEngine.Vector3,UnityEngine.Vector3,System.Int32)", InvokeUserCode_CmdRepair__Vector3__Vector3__Int32, requiresAuthority: true);
	}
}
