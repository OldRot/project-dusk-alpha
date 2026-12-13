using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Mirror;
using Mirror.RemoteCalls;
using TMPro;
using UnityEngine;

public class PlayerSleep : NetworkBehaviour
{
	[CompilerGenerated]
	private sealed class _003CRaidSleepTransition_003Ed__30 : IEnumerator<object>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private object _003C_003E2__current;

		public PlayerSleep _003C_003E4__this;

		object IEnumerator<object>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CRaidSleepTransition_003Ed__30(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
		}

		private bool MoveNext()
		{
			int num = _003C_003E1__state;
			PlayerSleep playerSleep = _003C_003E4__this;
			switch (num)
			{
			default:
				return false;
			case 0:
				_003C_003E1__state = -1;
				transitionRunning = true;
				_003C_003E2__current = new WaitForSeconds(playerSleep.sleepTransitionTime);
				_003C_003E1__state = 1;
				return true;
			case 1:
				_003C_003E1__state = -1;
				if (DayNightCycle.Instance != null)
				{
					DayNightCycle.Instance.SkipToRaidTime();
				}
				transitionRunning = false;
				return false;
			}
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}
	}

	[CompilerGenerated]
	private sealed class _003CSleepTransition_003Ed__24 : IEnumerator<object>, IEnumerator, IDisposable
	{
		private int _003C_003E1__state;

		private object _003C_003E2__current;

		public PlayerSleep _003C_003E4__this;

		public PlayerSleep[] all;

		object IEnumerator<object>.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		object IEnumerator.Current
		{
			[DebuggerHidden]
			get
			{
				return _003C_003E2__current;
			}
		}

		[DebuggerHidden]
		public _003CSleepTransition_003Ed__24(int _003C_003E1__state)
		{
			this._003C_003E1__state = _003C_003E1__state;
		}

		[DebuggerHidden]
		void IDisposable.Dispose()
		{
		}

		private bool MoveNext()
		{
			int num = _003C_003E1__state;
			PlayerSleep playerSleep = _003C_003E4__this;
			switch (num)
			{
			default:
				return false;
			case 0:
				_003C_003E1__state = -1;
				transitionRunning = true;
				_003C_003E2__current = new WaitForSeconds(playerSleep.sleepTransitionTime);
				_003C_003E1__state = 1;
				return true;
			case 1:
			{
				_003C_003E1__state = -1;
				if (DayNightCycle.Instance != null)
				{
					DayNightCycle.Instance.SkipToMorning();
				}
				PlayerSleep[] array = all;
				foreach (PlayerSleep playerSleep2 in array)
				{
					if (playerSleep2 != null)
					{
						playerSleep2.ApplySleepEffects();
					}
				}
				transitionRunning = false;
				return false;
			}
			}
		}

		bool IEnumerator.MoveNext()
		{
			//ILSpy generated this explicit interface implementation from .override directive in MoveNext
			return this.MoveNext();
		}

		[DebuggerHidden]
		void IEnumerator.Reset()
		{
			throw new NotSupportedException();
		}
	}

	[Header("Etkileşim")]
	public float interactRange = 3f;

	[Header("Geçiş")]
	public float sleepTransitionTime = 2f;

	private static bool transitionRunning;

	[Header("Uyku Etkileri")]
	public float healthRestore = 30f;

	public float hungerCost = 25f;

	public float thirstCost = 30f;

	[SyncVar(hook = "OnSleepChanged")]
	public bool isSleeping;

	private Camera cam;

	private PlayerHealth health;

	private PlayerSurvival survival;

	private TextMeshProUGUI sleepText;

	[Header("Uyku Efekti")]
	public float fadeSpeed = 1.5f;

	public float overlayAlpha = 0.92f;

	private CanvasGroup sleepOverlay;

	private TextMeshProUGUI zzzText;

	private float targetAlpha;

	public Action<bool, bool> _Mirror_SyncVarHookDelegate_isSleeping;

	public bool NetworkisSleeping
	{
		get
		{
			return isSleeping;
		}
		[param: In]
		set
		{
			GeneratedSyncVarSetter(value, ref isSleeping, 1uL, _Mirror_SyncVarHookDelegate_isSleeping);
		}
	}

	public override void OnStartServer()
	{
		transitionRunning = false;
		health = GetComponent<PlayerHealth>();
		survival = GetComponent<PlayerSurvival>();
	}

	public override void OnStartLocalPlayer()
	{
		cam = GetComponentInChildren<Camera>();
		Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
		if (canvas == null)
		{
			return;
		}
		Transform transform = canvas.transform.Find("SleepText");
		if (transform != null)
		{
			sleepText = transform.GetComponent<TextMeshProUGUI>();
			sleepText.gameObject.SetActive(value: false);
		}
		Transform transform2 = canvas.transform.Find("SleepOverlay");
		if (!(transform2 == null))
		{
			sleepOverlay = transform2.GetComponent<CanvasGroup>();
			if (sleepOverlay == null)
			{
				sleepOverlay = transform2.gameObject.AddComponent<CanvasGroup>();
			}
			sleepOverlay.alpha = 0f;
			sleepOverlay.blocksRaycasts = false;
			sleepOverlay.interactable = false;
			Transform transform3 = transform2.Find("ZzzText");
			if (transform3 != null)
			{
				zzzText = transform3.GetComponent<TextMeshProUGUI>();
			}
			transform2.gameObject.SetActive(value: false);
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer)
		{
			return;
		}
		if (sleepOverlay != null)
		{
			if (targetAlpha > 0f && !sleepOverlay.gameObject.activeSelf)
			{
				sleepOverlay.gameObject.SetActive(value: true);
			}
			sleepOverlay.alpha = Mathf.MoveTowards(sleepOverlay.alpha, targetAlpha, fadeSpeed * Time.deltaTime);
			if (sleepOverlay.alpha <= 0.001f && sleepOverlay.gameObject.activeSelf)
			{
				sleepOverlay.gameObject.SetActive(value: false);
			}
		}
		if (zzzText != null && isSleeping)
		{
			zzzText.alpha = 0.45f + 0.55f * Mathf.Sin(Time.time * 1.8f);
		}
		if (Input.GetKeyDown(KeyCode.E) && !isSleeping && LookingAtBed())
		{
			CmdTrySleep();
		}
	}

	private bool LookingAtBed()
	{
		if (cam == null)
		{
			return false;
		}
		if (!Physics.Raycast(new Ray(cam.transform.position, cam.transform.forward), out var hitInfo, interactRange))
		{
			return false;
		}
		return hitInfo.collider.GetComponentInParent<Bed>() != null;
	}

	[Command]
	private void CmdTrySleep()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendCommandInternal("System.Void PlayerSleep::CmdTrySleep()", -211152757, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Command]
	private void CmdWake()
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		SendCommandInternal("System.Void PlayerSleep::CmdWake()", 1938108991, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	[Server]
	private bool IsRaidActive()
	{
		if (!NetworkServer.active)
		{
			UnityEngine.Debug.LogWarning("[Server] function 'System.Boolean PlayerSleep::IsRaidActive()' called when server was not active");
			return default;
		}
		if (ZombieManager.Instance != null)
		{
			return ZombieManager.Instance.IsRaidActive();
		}
		return false;
	}

	[Server]
	private void CheckAllAsleep()
	{
		if (!NetworkServer.active)
		{
			UnityEngine.Debug.LogWarning("[Server] function 'System.Void PlayerSleep::CheckAllAsleep()' called when server was not active");
		}
		else
		{
			if (transitionRunning)
			{
				return;
			}
			PlayerSleep[] array = UnityEngine.Object.FindObjectsByType<PlayerSleep>();
			if (array.Length == 0)
			{
				return;
			}
			PlayerSleep[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				if (!array2[i].isSleeping)
				{
					return;
				}
			}
			if (ZombieManager.Instance != null && ZombieManager.Instance.isRaidNight)
			{
				if (DayNightCycle.Instance != null)
				{
					DayNightCycle.Instance.NetworkanySleeping = true;
				}
			}
			else
			{
				StartCoroutine(SleepTransition(array));
			}
		}
	}

	[IteratorStateMachine(typeof(_003CSleepTransition_003Ed__24))]
	[Server]
	private IEnumerator SleepTransition(PlayerSleep[] all)
	{
		if (!NetworkServer.active)
		{
			UnityEngine.Debug.LogWarning("[Server] function 'System.Collections.IEnumerator PlayerSleep::SleepTransition(PlayerSleep[])' called when server was not active");
			return null;
		}
		return new _003CSleepTransition_003Ed__24(0)
		{
			_003C_003E4__this = this,
			all = all
		};
	}

	[Server]
	private void ApplySleepEffects()
	{
		if (!NetworkServer.active)
		{
			UnityEngine.Debug.LogWarning("[Server] function 'System.Void PlayerSleep::ApplySleepEffects()' called when server was not active");
			return;
		}
		NetworkisSleeping = false;
		if (health != null)
		{
			health.Heal(healthRestore);
		}
		if (survival != null)
		{
			survival.Networkhunger = Mathf.Max(0f, survival.hunger - hungerCost);
			survival.Networkthirst = Mathf.Max(0f, survival.thirst - thirstCost);
		}
		TargetMessage(base.connectionToClient, "Yeni bir gün...");
	}

	[TargetRpc]
	private void TargetMessage(NetworkConnection target, string msg)
	{
		NetworkWriterPooled writer = NetworkWriterPool.Get();
		writer.WriteString(msg);
		SendTargetRPCInternal(target, "System.Void PlayerSleep::TargetMessage(Mirror.NetworkConnection,System.String)", -1892852158, writer, 0);
		NetworkWriterPool.Return(writer);
	}

	private void HideText()
	{
		if (sleepText != null)
		{
			sleepText.gameObject.SetActive(value: false);
		}
	}

	private void OnSleepChanged(bool oldValue, bool newValue)
	{
		if (base.isLocalPlayer)
		{
			targetAlpha = (newValue ? overlayAlpha : 0f);
			PlayerCamera component = GetComponent<PlayerCamera>();
			if (component != null)
			{
				component.enabled = !newValue;
			}
			PlayerMovement component2 = GetComponent<PlayerMovement>();
			if (component2 != null)
			{
				component2.enabled = !newValue;
			}
		}
		if (!base.isLocalPlayer || sleepText == null)
		{
			return;
		}
		if (newValue)
		{
			int num = UnityEngine.Object.FindObjectsByType<PlayerSleep>().Length;
			int num2 = 0;
			PlayerSleep[] array = UnityEngine.Object.FindObjectsByType<PlayerSleep>();
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].isSleeping)
				{
					num2++;
				}
			}
			sleepText.gameObject.SetActive(value: true);
			sleepText.text = ((num > 1) ? $"Uyuyorsun... ({num2}/{num})\nÇıkmak için E" : "Uyuyorsun...");
			CancelInvoke("HideText");
		}
		else
		{
			CancelInvoke("HideText");
			Invoke("HideText", 1f);
		}
	}

	[Server]
	public void ForceWake()
	{
		if (!NetworkServer.active)
		{
			UnityEngine.Debug.LogWarning("[Server] function 'System.Void PlayerSleep::ForceWake()' called when server was not active");
		}
		else if (isSleeping)
		{
			if (DayNightCycle.Instance != null)
			{
				DayNightCycle.Instance.NetworkanySleeping = false;
			}
			NetworkisSleeping = false;
		}
	}

	[IteratorStateMachine(typeof(_003CRaidSleepTransition_003Ed__30))]
	[Server]
	private IEnumerator RaidSleepTransition(PlayerSleep[] all)
	{
		if (!NetworkServer.active)
		{
			UnityEngine.Debug.LogWarning("[Server] function 'System.Collections.IEnumerator PlayerSleep::RaidSleepTransition(PlayerSleep[])' called when server was not active");
			return null;
		}
		return new _003CRaidSleepTransition_003Ed__30(0)
		{
			_003C_003E4__this = this
		};
	}

	public PlayerSleep()
	{
		_Mirror_SyncVarHookDelegate_isSleeping = OnSleepChanged;
	}

	public override bool Weaved()
	{
		return true;
	}

	protected void UserCode_CmdTrySleep()
	{
		if (isSleeping)
		{
			return;
		}
		DayNightCycle instance = DayNightCycle.Instance;
		if (!(instance == null))
		{
			if (!instance.isNight)
			{
				TargetMessage(base.connectionToClient, "Sadece gece uyuyabilirsin.");
				return;
			}
			if (IsRaidActive())
			{
				TargetMessage(base.connectionToClient, "Baskın sırasında uyuyamazsın!");
				return;
			}
			NetworkisSleeping = true;
			CheckAllAsleep();
		}
	}

	protected static void InvokeUserCode_CmdTrySleep(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			UnityEngine.Debug.LogError("Command CmdTrySleep called on client.");
		}
		else
		{
			((PlayerSleep)obj).UserCode_CmdTrySleep();
		}
	}

	protected void UserCode_CmdWake()
	{
		if (isSleeping)
		{
			NetworkisSleeping = false;
		}
	}

	protected static void InvokeUserCode_CmdWake(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkServer.active)
		{
			UnityEngine.Debug.LogError("Command CmdWake called on client.");
		}
		else
		{
			((PlayerSleep)obj).UserCode_CmdWake();
		}
	}

	protected void UserCode_TargetMessage__NetworkConnection__String(NetworkConnection target, string msg)
	{
		if (!(sleepText == null))
		{
			sleepText.gameObject.SetActive(value: true);
			sleepText.text = msg;
			CancelInvoke("HideText");
			Invoke("HideText", 2.5f);
		}
	}

	protected static void InvokeUserCode_TargetMessage__NetworkConnection__String(NetworkBehaviour obj, NetworkReader reader, NetworkConnectionToClient senderConnection)
	{
		if (!NetworkClient.active)
		{
			UnityEngine.Debug.LogError("TargetRPC TargetMessage called on server.");
		}
		else
		{
			((PlayerSleep)obj).UserCode_TargetMessage__NetworkConnection__String(null, reader.ReadString());
		}
	}

	static PlayerSleep()
	{
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerSleep), "System.Void PlayerSleep::CmdTrySleep()", InvokeUserCode_CmdTrySleep, requiresAuthority: true);
		RemoteProcedureCalls.RegisterCommand(typeof(PlayerSleep), "System.Void PlayerSleep::CmdWake()", InvokeUserCode_CmdWake, requiresAuthority: true);
		RemoteProcedureCalls.RegisterRpc(typeof(PlayerSleep), "System.Void PlayerSleep::TargetMessage(Mirror.NetworkConnection,System.String)", InvokeUserCode_TargetMessage__NetworkConnection__String);
	}

	protected override void SerializeSyncVars(NetworkWriter writer, bool forceAll)
	{
		base.SerializeSyncVars(writer, forceAll);
		if (forceAll)
		{
			writer.WriteBool(isSleeping);
			return;
		}
		writer.WriteVarULong(syncVarDirtyBits);
		if ((syncVarDirtyBits & 1L) != 0L)
		{
			writer.WriteBool(isSleeping);
		}
	}

	protected override void DeserializeSyncVars(NetworkReader reader, bool initialState)
	{
		base.DeserializeSyncVars(reader, initialState);
		if (initialState)
		{
			GeneratedSyncVarDeserialize(ref isSleeping, _Mirror_SyncVarHookDelegate_isSleeping, reader.ReadBool());
			return;
		}
		long num = (long)reader.ReadVarULong();
		if ((num & 1L) != 0L)
		{
			GeneratedSyncVarDeserialize(ref isSleeping, _Mirror_SyncVarHookDelegate_isSleeping, reader.ReadBool());
		}
	}
}
