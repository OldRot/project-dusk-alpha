using TMPro;
using UnityEngine;

public class InteractPrompt : MonoBehaviour
{
	public static InteractPrompt Instance;

	[Header("Referanslar")]
	public CanvasGroup group;

	public TextMeshProUGUI keyText;

	public TextMeshProUGUI labelText;

	public TextMeshProUGUI statusText;

	[Header("Ayarlar")]
	public float fadeSpeed = 10f;

	private float targetAlpha;

	private void Awake()
	{
		Instance = this;
		if (group == null)
		{
			group = GetComponent<CanvasGroup>();
		}
		if (group == null)
		{
			group = base.gameObject.AddComponent<CanvasGroup>();
		}
		group.alpha = 0f;
		group.blocksRaycasts = false;
		group.interactable = false;
		if (statusText != null)
		{
			statusText.gameObject.SetActive(value: false);
		}
	}

	private void Update()
	{
		if (!(group == null))
		{
			group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, fadeSpeed * Time.deltaTime);
		}
	}

	public static void Show(string key, string label)
	{
		Show(key, label, "");
	}

	public static void Show(string key, string label, string status)
	{
		if (Instance == null)
		{
			Instance = Object.FindAnyObjectByType<InteractPrompt>(FindObjectsInactive.Include);
		}
		if (Instance == null)
		{
			return;
		}
		if (!Instance.gameObject.activeSelf)
		{
			Instance.gameObject.SetActive(value: true);
		}
		if (Instance.group == null)
		{
			Instance.group = Instance.GetComponent<CanvasGroup>();
			if (Instance.group == null)
			{
				Instance.group = Instance.gameObject.AddComponent<CanvasGroup>();
			}
		}
		if (Instance.keyText != null)
		{
			Instance.keyText.text = key;
		}
		if (Instance.labelText != null)
		{
			Instance.labelText.text = label;
		}
		if (Instance.statusText != null)
		{
			Instance.statusText.text = status;
			Instance.statusText.gameObject.SetActive(!string.IsNullOrEmpty(status));
		}
		Instance.targetAlpha = 1f;
	}

	public static void Hide()
	{
		if (!(Instance == null))
		{
			Instance.targetAlpha = 0f;
		}
	}
}
