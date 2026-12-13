using Mirror;
using UnityEngine;

public class PlayerCamera : NetworkBehaviour
{
	public Transform cameraTransform;

	public float mouseSensitivity = 2f;

	private float verticalRotation;

	public override void OnStartLocalPlayer()
	{
		if (cameraTransform == null)
		{
			cameraTransform = transform.Find("Camera");
		}

		if (cameraTransform == null)
		{
			Debug.LogError("[PlayerCamera] Local player camera transform is missing.", this);
			return;
		}

		cameraTransform.gameObject.SetActive(value: true);
		Camera gameplayCamera = cameraTransform.GetComponent<Camera>();
		if (gameplayCamera != null)
		{
			gameplayCamera.enabled = true;
			gameplayCamera.targetDisplay = 0;
		}

		Debug.Log("[PlayerCamera] Local gameplay camera activated: " + cameraTransform.name
			+ " active=" + cameraTransform.gameObject.activeInHierarchy
			+ " enabled=" + (gameplayCamera != null && gameplayCamera.enabled));
		Cursor.lockState = CursorLockMode.Locked;
	}

	private void Update()
	{
		if (!UIState.MenuOpen && base.isLocalPlayer)
		{
			float num = Input.GetAxis("Mouse X") * mouseSensitivity;
			float num2 = Input.GetAxis("Mouse Y") * mouseSensitivity;
			base.transform.Rotate(Vector3.up * num);
			verticalRotation -= num2;
			verticalRotation = Mathf.Clamp(verticalRotation, -80f, 80f);
			cameraTransform.localRotation = Quaternion.Euler(verticalRotation, 0f, 0f);
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
