using TMPro;
using UnityEngine;

public class TooltipUI : MonoBehaviour
{
	public static TooltipUI Instance;

	[Header("Referanslar")]
	public TextMeshProUGUI text;

	public CanvasGroup group;

	[Header("Ayarlar")]
	[Tooltip("Fare bekledikten kaç saniye sonra görünsün")]
	public float showDelay = 0.4f;

	public Vector2 offset = new Vector2(16f, -16f);

	private RectTransform rect;

	private string pendingText;

	private bool pending;

	private bool visible;

	private float timer;

	private void Awake()
	{
		Instance = this;
		rect = GetComponent<RectTransform>();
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
	}

	private void Update()
	{
		if (pending && !visible)
		{
			timer += Time.deltaTime;
			if (timer >= showDelay)
			{
				ShowNow();
			}
		}
		if (visible)
		{
			FollowMouse();
		}
	}

	private void ShowNow()
	{
		visible = true;
		if (text != null)
		{
			text.text = pendingText;
		}
		if (group != null)
		{
			group.alpha = 1f;
		}
		FollowMouse();
	}

	private void FollowMouse()
	{
		if (!(rect == null))
		{
			Vector2 vector = Input.mousePosition;
			Vector2 size = rect.rect.size;
			float num = vector.x + offset.x;
			float num2 = vector.y + offset.y;
			if (num + size.x > (float)Screen.width)
			{
				num = vector.x - size.x - offset.x;
			}
			if (num2 - size.y < 0f)
			{
				num2 = vector.y + size.y + 40f;
			}
			rect.position = new Vector2(num, num2);
		}
	}

	public static void Show(string content)
	{
		if (Instance == null)
		{
			Instance = Object.FindAnyObjectByType<TooltipUI>(FindObjectsInactive.Include);
		}
		if (Instance == null || string.IsNullOrEmpty(content))
		{
			return;
		}
		if (!Instance.gameObject.activeSelf)
		{
			Instance.gameObject.SetActive(value: true);
		}
		Instance.pendingText = content;
		Instance.pending = true;
		if (Instance.visible)
		{
			if (Instance.text != null)
			{
				Instance.text.text = content;
			}
		}
		else
		{
			Instance.timer = 0f;
		}
	}

	public static void Hide()
	{
		if (!(Instance == null))
		{
			Instance.pending = false;
			Instance.visible = false;
			Instance.timer = 0f;
			if (Instance.group != null)
			{
				Instance.group.alpha = 0f;
			}
		}
	}

	public static string BuildItemText(ItemData data)
	{
		if (data == null)
		{
			return "";
		}
		string text = ((!string.IsNullOrEmpty(data.displayName)) ? data.displayName : data.itemID);
		string text2 = "<b>" + text + "</b>";
		if (data.type == ItemType.Food)
		{
			if (data.hungerRestore > 0f)
			{
				text2 += $"\n<color=#ffcc66>+{data.hungerRestore:F0} açlık</color>";
			}
			if (data.thirstRestore > 0f)
			{
				text2 += $"\n<color=#66ccff>+{data.thirstRestore:F0} susuzluk</color>";
			}
		}
		else if (data.type == ItemType.Medical)
		{
			if (data.healthRestore > 0f)
			{
				text2 += $"\n<color=#ff8888>+{data.healthRestore:F0} can</color>";
			}
		}
		else if (data.type == ItemType.Fuel && data.fuelAmount > 0f)
		{
			text2 += $"\n<color=#ffaa44>+{data.fuelAmount:F0} yakıt</color>";
		}
		if (data.damageReduction > 0f)
		{
			text2 += $"\n<color=#cccccc>%{data.damageReduction * 100f:F0} hasar azaltma</color>";
		}
		if (data.radiationResist > 0f)
		{
			text2 += $"\n<color=#88ff88>%{data.radiationResist * 100f:F0} radyasyon direnci</color>";
		}
		if (data.acidResist > 0f)
		{
			text2 += $"\n<color=#aaff66>%{data.acidResist * 100f:F0} asit direnci</color>";
		}
		if (data.radiationCure > 0f)
		{
			text2 += $"\n<color=#88ffaa>-{data.radiationCure:F0} radyasyon</color>";
		}
		string text3 = "";
		if (data.type == ItemType.Food || data.type == ItemType.Medical)
		{
			text3 = "E  Kullan";
		}
		else if (data.type == ItemType.VehicleKit || data.type == ItemType.Barricade)
		{
			text3 = "E  Yerleştir";
		}
		else if (data.type == ItemType.Weapon)
		{
			text3 = "E  Ele al";
		}
		else if (data.type == ItemType.Fuel)
		{
			text3 = "E  Ele al  ·  Sol Tık  Araca doldur";
		}
		else if (data.type == ItemType.Armor)
		{
			text3 = "E  Kuşan";
		}
		else if (data.type == ItemType.Tool)
		{
			text3 = ((data.itemID == "flashlight") ? "E  Tak  ·  F  Aç/Kapa" : "E  Tak");
		}
		text2 += "\n<color=#999999>";
		if (text3.Length > 0)
		{
			text2 = text2 + text3 + "\n";
		}
		return text2 + "Q  At   ·   Shift+Q  Hepsini at</color>";
	}

	public static string BuildItemText(ItemData data, InventorySlot slot)
	{
		string text = BuildItemText(data);
		if (data == null || !Durability.Has(data))
		{
			return text;
		}
		float num = Durability.Current(slot, data);
		float num2 = Mathf.Clamp01(num / data.maxDurability);
		string arg = ((num2 <= 0.25f) ? "#ff6666" : ((num2 <= 0.5f) ? "#ffcc66" : "#88ff88"));
		int num3 = text.IndexOf("\n<color=#999999>");
		string text2 = $"\n<color={arg}>Dayanıklılık: {num:F0} / {data.maxDurability:F0}</color>";
		if (num3 >= 0)
		{
			return text.Insert(num3, text2);
		}
		return text + text2;
	}
}
