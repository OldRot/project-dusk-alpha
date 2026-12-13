using System.Runtime.InteropServices;
using Mirror;
using UnityEngine;

public class Furnace : NetworkBehaviour
{
	[Header("Yakıt")]
	public float maxFuel = 300f;

	public float fuelPerWood = 60f;

	[SyncVar]
	public float fuel;

	[SyncVar]
	public int cookingRecipeIndex = -1;

	[SyncVar]
	public float cookProgress;

	[SyncVar]
	public string outputItemID = "";

	[SyncVar]
	public int outputAmount;

	public bool IsCooking => cookingRecipeIndex >= 0;

	public bool HasOutput => outputAmount > 0;

	public float Networkfuel
	{
		get
		{
			return fuel;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref fuel, 1uL, null);
		}
	}

	public int NetworkcookingRecipeIndex
	{
		get
		{
			return cookingRecipeIndex;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref cookingRecipeIndex, 2uL, null);
		}
	}

	public float NetworkcookProgress
	{
		get
		{
			return cookProgress;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref cookProgress, 4uL, null);
		}
	}

	public string NetworkoutputItemID
	{
		get
		{
			return outputItemID;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref outputItemID, 8uL, null);
		}
	}

	public int NetworkoutputAmount
	{
		get
		{
			return outputAmount;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref outputAmount, 16uL, null);
		}
	}

	private void Awake()
	{
		syncInterval = 0.2f;
	}

	private void Update()
	{
		if (!base.isServer || cookingRecipeIndex < 0 || fuel <= 0f)
		{
			return;
		}
		Recipe recipe = ((RecipeDatabase.Instance != null) ? RecipeDatabase.Instance.GetByIndex(cookingRecipeIndex) : null);
		if (recipe == null)
		{
			NetworkcookingRecipeIndex = -1;
			return;
		}
		float num = Mathf.Max(0.1f, recipe.craftTime);
		Networkfuel = Mathf.Max(0f, fuel - Time.deltaTime);
		NetworkcookProgress = cookProgress + Time.deltaTime / num;
		if (cookProgress >= 1f)
		{
			NetworkoutputItemID = recipe.outputItemID;
			NetworkoutputAmount = outputAmount + recipe.outputAmount;
			NetworkcookProgress = 0f;
			NetworkcookingRecipeIndex = -1;
		}
	}

	[Server]
	public bool AddFuel()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean Furnace::AddFuel()' called when server was not active");
			return default;
		}
		if (fuel >= maxFuel)
		{
			return false;
		}
		Networkfuel = Mathf.Min(maxFuel, fuel + fuelPerWood);
		return true;
	}

	[Server]
	public bool StartCooking(int recipeIndex)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Boolean Furnace::StartCooking(System.Int32)' called when server was not active");
			return default;
		}
		if (IsCooking)
		{
			return false;
		}
		if (HasOutput)
		{
			return false;
		}
		NetworkcookingRecipeIndex = recipeIndex;
		NetworkcookProgress = 0f;
		return true;
	}

	[Server]
	public void ClearOutput()
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void Furnace::ClearOutput()' called when server was not active");
			return;
		}
		NetworkoutputItemID = "";
		NetworkoutputAmount = 0;
	}

	[Server]
	public void LoadState(float f, int recipeIndex, float progress, string outID, int outAmount)
	{
		if (!NetworkServer.active)
		{
			Debug.LogWarning("[Server] function 'System.Void Furnace::LoadState(System.Single,System.Int32,System.Single,System.String,System.Int32)' called when server was not active");
			return;
		}
		Networkfuel = f;
		NetworkcookingRecipeIndex = recipeIndex;
		NetworkcookProgress = progress;
		NetworkoutputItemID = outID;
		NetworkoutputAmount = outAmount;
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
			writer.WriteFloat(fuel);
			writer.WriteVarInt(cookingRecipeIndex);
			writer.WriteFloat(cookProgress);
			writer.WriteString(outputItemID);
			writer.WriteVarInt(outputAmount);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteFloat(fuel);
		}
		if ((syncVarDirtyBits & 2L) != 0L)
		{
			writer.WriteVarInt(cookingRecipeIndex);
		}
		if ((syncVarDirtyBits & 4L) != 0L)
		{
			writer.WriteFloat(cookProgress);
		}
		if ((syncVarDirtyBits & 8L) != 0L)
		{
			writer.WriteString(outputItemID);
		}
		if ((syncVarDirtyBits & 0x10L) != 0L)
		{
			writer.WriteVarInt(outputAmount);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref fuel, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref cookingRecipeIndex, null, reader.ReadVarInt());
			GeneratedSyncVarDeserialize(ref cookProgress, null, reader.ReadFloat());
			GeneratedSyncVarDeserialize(ref outputItemID, null, reader.ReadString());
			GeneratedSyncVarDeserialize(ref outputAmount, null, reader.ReadVarInt());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref fuel, null, reader.ReadFloat());
		}
		if ((num & 2L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref cookingRecipeIndex, null, reader.ReadVarInt());
		}
		if ((num & 4L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref cookProgress, null, reader.ReadFloat());
		}
		if ((num & 8L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref outputItemID, null, reader.ReadString());
		}
		if ((num & 0x10L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref outputAmount, null, reader.ReadVarInt());
		}
	}
}
