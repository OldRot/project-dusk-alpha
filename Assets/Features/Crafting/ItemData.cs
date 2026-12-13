using UnityEngine;

[CreateAssetMenu(fileName = "New Item", menuName = "Inventory/Item")]
public class ItemData : ScriptableObject
{
	[Header("Temel Bilgi")]
	public string itemID;

	public string displayName;

	public ItemType type;

	[Header("Görsel")]
	public Sprite icon;

	[Header("Dünya Objesi")]
	[Tooltip("Yere atılınca spawn olacak pickup prefab'ı")]
	public GameObject worldPrefab;

	[Tooltip("Elde tutulacak model (worldPrefab'tan farklı olabilir)")]
	public GameObject handPrefab;

	[Tooltip("Elde tutarken konum/rotasyon/ölçek düzeltmesi")]
	public Vector3 handPosition = Vector3.zero;

	public Vector3 handRotation = Vector3.zero;

	public float handScale = 1f;

	[Tooltip("Modelin hangi noktasından tutulacağı (yerel uzayda). Sapın konumunu buraya gir.")]
	public Vector3 handPivot = Vector3.zero;

	[Tooltip("Yere atılınca uygulanacak rotasyon (derece). Sıfırsa prefab'ın kendi duruşu kullanılır.")]
	public Vector3 dropRotation = Vector3.zero;

	[Tooltip("Ek yükseklik. Genelde 0 bırak.")]
	public float dropHeightOffset;

	[Header("Yığınlama")]
	public int maxStack = 99;

	[Header("Ağırlık")]
	public float weight = 1f;

	[Header("Yemek (sadece Food tipi için)")]
	public float hungerRestore;

	public float thirstRestore;

	[Header("Sağlık (sadece Medical tipi için)")]
	public float healthRestore;

	[Header("Silah (sadece Weapon tipi)")]
	[Tooltip("Açıksa ateşli silah (ışın), kapalıysa yakın dövüş (küre)")]
	public bool ranged;

	public float damage = 30f;

	[Tooltip("Yakın dövüşte vuruş mesafesi, ateşli silahta menzil")]
	public float attackRange = 2.5f;

	[Tooltip("Sadece yakın dövüş: vuruş genişliği")]
	public float attackRadius = 0.9f;

	public float attackCooldown = 0.7f;

	[Tooltip("Havadayken eklenen dağılma")]
	public float spreadAir = 6f;

	[Tooltip("Koşarken ekstra çarpan")]
	public float sprintMultiplier = 1.6f;

	[Tooltip("Bu hızın üstü koşu sayılır")]
	public float sprintSpeed = 5f;

	[Tooltip("Vurunca zombiyi kaç saniye durdursun (0 = yok)")]
	public float stunDuration;

	[Header("Dağılma (sadece ranged, derece)")]
	public float spreadBase = 1.2f;

	[Tooltip("Koşarken eklenen dağılma")]
	public float spreadMove = 4f;

	[Tooltip("Her atışta eklenen dağılma")]
	public float spreadPerShot = 1.3f;

	public float spreadMax = 9f;

	[Tooltip("Saniyede ne kadar toparlansın")]
	public float spreadRecover = 5f;

	[Header("Radyasyon")]
	[Tooltip("Zırh: radyasyonu ne kadar azaltsın (0-1)")]
	[Range(0f, 1f)]
	public float radiationResist;

	[Tooltip("İlaç: kullanınca radyasyonu ne kadar düşürsün")]
	public float radiationCure;

	[Tooltip("Asit yağmuruna karşı koruma (0-1)")]
	[Range(0f, 1f)]
	public float acidResist;

	[Header("Yakıt (sadece Fuel tipi)")]
	[Tooltip("Araca eklenecek yakıt miktarı")]
	public float fuelAmount = 50f;

	[Header("Araç (sadece VehicleKit tipi)")]
	public GameObject vehiclePrefab;

	public GameObject vehiclePreviewPrefab;

	[Header("Dayanıklılık")]
	public float maxDurability;

	[Header("Zırh")]
	[Range(0f, 0.5f)]
	public float damageReduction;

	[Header("Loot")]
	public bool randomDurabilityOnLoot = true;

	public bool randomDurabilityOnCraft;

	[Range(0f, 1f)]
	public float minLootDurability = 0.3f;

	[Range(0f, 1f)]
	public float maxLootDurability = 0.8f;

	[Header("Barikat")]
	public GameObject barricadePrefab;

	public GameObject barricadePreviewPrefab;

	[Tooltip("Yan yana dizilim için barikat genişliği (metre)")]
	public float barricadeWidth;

	[Header("Cephane")]
	[Tooltip("Bu silahın kullandığı mermi item ID'si (boşsa mermi gerekmez)")]
	public string ammoItemID = "";

	[Tooltip("Mermi bitince çalacak ses")]
	public AudioClip emptyClickSound;

	[Tooltip("Şarjör kapasitesi")]
	public int magazineSize = 7;

	[Tooltip("Reload süresi (saniye)")]
	public float reloadTime = 2f;

	[Header("Tamir")]
	[Tooltip("Bu item barikat tamir edebilir")]
	public bool canRepair;

	[Tooltip("Her vuruşta barikatın yüzde kaçı onarılsın")]
	[Range(0.01f, 0.5f)]
	public float repairPercent = 0.1f;
}
