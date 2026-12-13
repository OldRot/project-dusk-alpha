using Mirror;
using TMPro;
using UnityEngine;

public class LoginManager : MonoBehaviour
{
	public GameObject loginPanel;

	public TMP_InputField nameInput;

	private void Awake()
	{
		// The original menu is intentionally not installed. DuskNext uses its own
		// responsive front end; this legacy component only remains as scene data.
		if (loginPanel != null) loginPanel.SetActive(false);
	}

	public void OnHostClicked()
	{
		SaveNameAndStart();
		NetworkManager networkManager = NetworkManager.singleton;
		if (networkManager == null)
		{
			Debug.LogError("[LoginManager] NetworkManager is missing.");
			return;
		}

		networkManager.StartHost();
	}

	public void OnClientClicked()
	{
		SaveNameAndStart();
		NetworkManager networkManager = NetworkManager.singleton;
		if (networkManager == null)
		{
			Debug.LogError("[LoginManager] NetworkManager is missing.");
			return;
		}

		networkManager.StartClient();
	}

	private void SaveNameAndStart()
	{
		string value = nameInput != null ? nameInput.text : null;
		if (string.IsNullOrWhiteSpace(value))
		{
			value = "Oyuncu";
		}
		PlayerPrefs.SetString("PlayerName", value);
		PlayerPrefs.Save();
		if (loginPanel != null)
		{
			loginPanel.SetActive(value: false);
		}
	}
}
