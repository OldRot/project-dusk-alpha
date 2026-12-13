using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;

public class BuildSlot : NetworkBehaviour
{
	[Serializable]
	public class UpgradeTier
	{
		[Tooltip("Bu seviyeden bir üste çıkmak için gereken malzemeler")]
		public List<Recipe.Ingredient> cost = new List<Recipe.Ingredient>();
	}

	[Header("İnşa Durumu")]
	[SyncVar(hook = "OnBuiltChanged")]
	public bool isBuilt;

	[SyncVar(hook = "OnLevelChanged")]
	public int level;

	[Header("Görsel")]
	public GameObject slotMarker;

	public GameObject builtObject;

	[Header("İnşa Maliyeti")]
	public List<Recipe.Ingredient> buildCost = new List<Recipe.Ingredient>();

	[Header("Yükseltme Maliyeti")]
	[Header("Yapı Adı (UI'da görünür)")]
	public string buildName = "Masa";

	[Header("Kayıt Kimliği")]
	public string slotID = "craftTable_1";

	[Tooltip("Bu yapı kaç seviyeye kadar yükseltilebilir")]
	public int maxLevel = 3;

	[Header("Yükseltme Maliyetleri")]
	[Tooltip("0. eleman: Sv.1 → Sv.2   |   1. eleman: Sv.2 → Sv.3")]
	public List<UpgradeTier> upgradeCosts = new List<UpgradeTier>();

	public Action<bool, bool> _Mirror_SyncVarHookDelegate_isBuilt;

	public Action<int, int> _Mirror_SyncVarHookDelegate_level;

	public bool NetworkisBuilt
	{
		get
		{
			return isBuilt;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isBuilt, 1uL, _Mirror_SyncVarHookDelegate_isBuilt);
		}
	}

	public int Networklevel
	{
		get
		{
			return level;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref level, 2uL, _Mirror_SyncVarHookDelegate_level);
		}
	}

	public List<Recipe.Ingredient> GetUpgradeCost()
	{
		int num = level - 1;
		if (num < 0 || num >= upgradeCosts.Count)
		{
			return null;
		}
		return upgradeCosts[num].cost;
	}

	private void Start()
	{
		UpdateVisual();
	}

	private void UpdateVisual()
	{
		if (slotMarker != null)
		{
			slotMarker.SetActive(!isBuilt);
		}
		if (builtObject != null)
		{
			builtObject.SetActive(isBuilt);
		}
	}

	private void OnBuiltChanged(bool oldValue, bool newValue)
	{
		UpdateVisual();
	}

	private void OnLevelChanged(int oldValue, int newValue)
	{
	}

	[Server]
	public void SetBuilt()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void BuildSlot::SetBuilt()' called when server was not active");
			return;
		}
		NetworkisBuilt = true;
		Networklevel = 1;
	}

	[Server]
	public void Upgrade()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void BuildSlot::Upgrade()' called when server was not active");
		}
		else if (level < maxLevel)
		{
			Networklevel = level + 1;
		}
	}

	[Server]
	public void LoadState(bool built, int lvl)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void BuildSlot::LoadState(System.Boolean,System.Int32)' called when server was not active");
			return;
		}
		NetworkisBuilt = built;
		Networklevel = lvl;
	}

	public BuildSlot()
	{
		_Mirror_SyncVarHookDelegate_isBuilt = OnBuiltChanged;
		_Mirror_SyncVarHookDelegate_level = OnLevelChanged;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteBool(isBuilt);
			writer.WriteVarInt(level);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isBuilt);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteVarInt(level);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isBuilt, _Mirror_SyncVarHookDelegate_isBuilt, reader.ReadBool());
			GeneratedSyncVarDeserialize(ref level, _Mirror_SyncVarHookDelegate_level, reader.ReadVarInt());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isBuilt, _Mirror_SyncVarHookDelegate_isBuilt, reader.ReadBool());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref level, _Mirror_SyncVarHookDelegate_level, reader.ReadVarInt());
		}
	}
}
