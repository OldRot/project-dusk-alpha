using Mirror;
using UnityEngine;
using UnityEngine.UI;

public class PlayerMovement : NetworkBehaviour
{
	[Header("Movement")]
	public float walkSpeed = 5f;

	public float sprintSpeed = 9f;

	[Header("Stamina")]
	public float maxStamina = 100f;

	public float staminaDrain = 25f;

	public float staminaRegen = 15f;

	public Slider staminaBar;

	private float currentStamina;

	private bool isExhausted;

	public float exhaustCooldown = 3f;

	private float cooldownTimer;

	[Header("Gravity & Jump")]
	public float gravity = -20f;

	public float jumpHeight = 1.5f;

	[Tooltip("Energy spent per jump")]
	public float jumpStaminaCost = 15f;

	[Tooltip("Speed multiplier when overloaded")]
	public float overloadSpeedMultiplier = 0.45f;

	private PlayerInventory inv;

	private PlayerSleep sleep;

	private CharacterController controller;

	private Vector3 velocity;

	private float freezeTimer;

	public bool IsFrozen => freezeTimer > 0f;

	public void Freeze(float duration)
	{
		freezeTimer = Mathf.Max(freezeTimer, duration);
	}

	private void Start()
	{
		controller = GetComponent<CharacterController>();
		currentStamina = maxStamina;
		inv = GetComponent<PlayerInventory>();
		sleep = GetComponent<PlayerSleep>();
	}

	public override void OnStartLocalPlayer()
	{
		Slider[] array = Object.FindObjectsByType<Slider>(FindObjectsInactive.Include);
		foreach (Slider slider in array)
		{
			if (slider.gameObject.name == "StaminaBar")
			{
				staminaBar = slider;
				break;
			}
		}
		if (staminaBar != null)
		{
			staminaBar.maxValue = maxStamina;
			staminaBar.value = currentStamina;
		}
	}

	private void Update()
	{
		if (!base.isLocalPlayer || (sleep != null && sleep.isSleeping))
		{
			return;
		}
		bool isGrounded = controller.isGrounded;
		if (isGrounded && velocity.y < 0f)
		{
			velocity.y = -2f;
		}
		if (freezeTimer > 0f)
		{
			freezeTimer -= Time.deltaTime;
			velocity.y += gravity * Time.deltaTime;
			controller.Move(velocity * Time.deltaTime);
			return;
		}
		float axis = Input.GetAxis("Horizontal");
		float axis2 = Input.GetAxis("Vertical");
		Vector3 vector = base.transform.right * axis + base.transform.forward * axis2;
		bool key = Input.GetKey(KeyCode.LeftShift);
		bool flag = vector.magnitude > 0.1f;
		float num = walkSpeed;
		if ((key & flag) && currentStamina > 0f && (inv == null || inv.OverloadRatio < 0.99f))
		{
			num = sprintSpeed;
			currentStamina -= staminaDrain * Time.deltaTime;
			cooldownTimer = exhaustCooldown;
		}
		else if (cooldownTimer > 0f)
		{
			cooldownTimer -= Time.deltaTime;
		}
		else
		{
			currentStamina += staminaRegen * Time.deltaTime;
		}
		currentStamina = Mathf.Clamp(currentStamina, 0f, maxStamina);
		if (staminaBar != null)
		{
			staminaBar.value = currentStamina;
		}
		if (inv != null)
		{
			num *= Mathf.Lerp(1f, overloadSpeedMultiplier, inv.OverloadRatio);
		}
		controller.Move(vector * num * Time.deltaTime);
		bool flag2 = inv != null && inv.OverloadRatio >= 0.99f;
		if ((Input.GetButtonDown("Jump") & isGrounded) && currentStamina >= jumpStaminaCost && !flag2)
		{
			velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
			currentStamina = Mathf.Clamp(currentStamina - jumpStaminaCost, 0f, maxStamina);
			cooldownTimer = exhaustCooldown;
			if (staminaBar != null)
			{
				staminaBar.value = currentStamina;
			}
		}
		velocity.y += gravity * Time.deltaTime;
		controller.Move(velocity * Time.deltaTime);
	}

	public bool HasStamina()
	{
		return currentStamina > 5f;
	}

	public void DrainStamina(float amount)
	{
		currentStamina = Mathf.Clamp(currentStamina - amount, 0f, maxStamina);
		if (staminaBar != null)
		{
			staminaBar.value = currentStamina;
		}
	}

	public void TickStaminaOnly(float deltaTime)
	{
		if (cooldownTimer > 0f)
		{
			cooldownTimer -= deltaTime;
		}
		else
		{
			currentStamina += staminaRegen * deltaTime;
		}
		currentStamina = Mathf.Clamp(currentStamina, 0f, maxStamina);
		if (staminaBar != null)
		{
			staminaBar.value = currentStamina;
		}
	}

	public override bool Weaved()
	{
		return true;
	}
}
