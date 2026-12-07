using System;
using UnityEngine;
using UnityEngine.UI;
using Version2;

public class AttackScript : MonoBehaviour
{
    public enum AttackType
    {
        Melee,
        Ranged
    }

    [Header("Equipment Bonus")]
    [SerializeField] private int bonusDamage = 0;

    public int BonusDamage => bonusDamage;

    public void SetBonusDamage(int amount)
    {
        bonusDamage = Mathf.Max(0, amount);
    }

    [Header("Combat Setup")]
    [SerializeField] private bool isPlayer = true;
    [SerializeField] private int maxMeleeHealth = 100;
    [SerializeField] private int maxRangeHealth = 100;
    [SerializeField] private int meleeDamage = 12;
    [SerializeField] private int rangeDamage = 12;
    [SerializeField] private float guardReduction = 0.5f;
    
    [Header("Targeting")]
    [SerializeField] private AttackScript enemyTarget;

    [Header("UI Bars")]
    [SerializeField] private Slider meleeHealthSlider;
    [SerializeField] private Slider rangeHealthSlider;

    private Health linkedHealth;
    private Stamina linkedStamina;
    private int currentMeleeHealth;
    private int currentRangeHealth;
    private bool isAlive = true;
    private bool guarding;
    private bool wasKilled;
    private bool wasCaptured;
    public bool IsPlayer => isPlayer;
    public bool IsAlive => isAlive;
    public bool WasKilled => wasKilled;
    public bool WasCaptured => wasCaptured;

    private void Awake()
    {
        ResetCombatStats();
    }

    private void Start()
    {
        if (isPlayer)
        {
            BindToPersistentHealth();
            BindToPersistentStamina();
        }
    }

    private void OnDestroy()
    {
        if (linkedHealth != null)
        {
            linkedHealth.OnHealthChange.RemoveListener(HandlePersistentHealthChanged);
        }

        if (linkedStamina != null)
        {
            linkedStamina.OnStaminaChange.RemoveListener(HandlePersistentStaminaChanged);
        }
    }

    private void BindToPersistentStamina()
    {
        if (linkedStamina != null)
        {
            linkedStamina.OnStaminaChange.RemoveListener(HandlePersistentStaminaChanged);
        }

        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            linkedStamina = playerObj.GetComponentInChildren<Stamina>();
        }

        if (linkedStamina == null)
        {
            linkedStamina = FindAnyObjectByType<Stamina>();
        }

        if (linkedStamina != null)
        {
            linkedStamina.OnStaminaChange.AddListener(HandlePersistentStaminaChanged);
            HandlePersistentStaminaChanged(linkedStamina.CurrentStamina, linkedStamina.MaxStamina);
        }
        else
        {
            Debug.LogWarning($"[AttackScript] Could not find persistent Stamina for {gameObject.name}.", this);
        }
    }

    private void HandlePersistentStaminaChanged(int current, int max)
    {
        maxRangeHealth = max;
        currentRangeHealth = Mathf.Clamp(current, 0, maxRangeHealth);

        if (currentMeleeHealth > 0 && currentRangeHealth > 0 && !wasKilled && !wasCaptured)
        {
            isAlive = true;
        }

        RefreshHealthUI();   
    }

    private void BindToPersistentHealth()
    {

        if (linkedHealth != null)
        {
            linkedHealth.OnHealthChange.RemoveListener(HandlePersistentHealthChanged);
        }

        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            linkedHealth = playerObj.GetComponentInChildren<Health>();
        }

        if (linkedHealth == null)
        {
            linkedHealth = FindAnyObjectByType<Health>();
        }

        if (linkedHealth != null)
        {
           linkedHealth.OnHealthChange.AddListener(HandlePersistentHealthChanged);
           HandlePersistentHealthChanged(linkedHealth.CurrentHealth, linkedHealth.MaxHealth);
        }

        else
        {
            Debug.LogWarning($"[AttackScript] Could not find persistent Health for {gameObject.name}.", this);
        }
    }

    private void HandlePersistentHealthChanged(int current, int max)
    {
        maxMeleeHealth = max;
        currentMeleeHealth = Mathf.Clamp(current, 0, maxMeleeHealth);

        if (currentMeleeHealth > 0 && currentRangeHealth > 0 && !wasKilled && !wasCaptured)
        {
            isAlive = true;
        }

        RefreshHealthUI();
    }

    public void ResetCombatStats()
    {
        currentMeleeHealth = maxMeleeHealth;
        currentRangeHealth = maxRangeHealth;
        isAlive = true;
        guarding = false;
        wasKilled = false;
        wasCaptured = false;
        RefreshHealthUI();
    }

    public void SetTarget(AttackScript target)
    {
        enemyTarget = target;
    }

    public bool CanAct()
    {
        return isAlive && enemyTarget != null && enemyTarget.IsAlive;
    }

    public void UseMeleeAttack()
    {
        if (!CanAct())
        {
            return;
        }

        int totalDamage = meleeDamage + (isPlayer ? bonusDamage : 0);
<<<<<<< Updated upstream
        enemyTarget.TakeDamage(AttackType.Melee, totalDamage, this);
        Debug.Log(gameObject.name + " uses Melee attack for " + totalDamage +
        " damage (base " + meleeDamage + " + bonus " + (isPlayer ? bonusDamage : 0) + ").");
=======

        enemyTarget.TakeDamage(AttackType.Melee, totalDamage, this);
        Debug.Log(gameObject.name + " uses Melee attack for " + totalDamage + " damage.");
>>>>>>> Stashed changes
    }

    public void UseRangedAttack()
    {
        if (!CanAct())
        {
            return;
        }

<<<<<<< Updated upstream
        int totalDamage = rangeDamage + (isPlayer ? bonusDamage : 0);
        enemyTarget.TakeDamage(AttackType.Ranged, totalDamage, this);
        Debug.Log(gameObject.name + " uses Range attack for " + totalDamage +
        " damage (base " + rangeDamage + " + bonus " + (isPlayer ? bonusDamage : 0) + ").");
=======
        int totalDamage = meleeDamage + (isPlayer ? bonusDamage : 0);

        enemyTarget.TakeDamage(AttackType.Ranged, rangeDamage, this);
        Debug.Log(gameObject.name + " uses Range attack for " + totalDamage + " damage.");
>>>>>>> Stashed changes
    }

    public void Guard()
    {
        guarding = true;
        Debug.Log(gameObject.name + " guards and reduces incoming damage.");
    }

    public void TakeDamage(AttackType type, int amount, AttackScript attacker)
    {
        if (!isAlive)
        {
            return;
        }

        int finalAmount = amount;

        if (guarding)
        {
            finalAmount = Mathf.RoundToInt(amount * (1f - guardReduction));
            guarding = false;
        }

        if (type == AttackType.Melee)
        {

            // Push damage back to Version2.Health so FieldSO and HealthUI update
            if (isPlayer && linkedHealth != null)
            {
                linkedHealth.Reduce(finalAmount);
                currentMeleeHealth = Mathf.Clamp(linkedHealth.CurrentHealth, 0, maxMeleeHealth);
            }
            else
            {
                currentMeleeHealth = Mathf.Clamp(currentMeleeHealth - finalAmount, 0, maxMeleeHealth);
            }

            if (currentMeleeHealth <= 0 || (isPlayer && linkedHealth != null && linkedHealth.IsDead))
            {
                currentMeleeHealth = 0;
                wasKilled = true;
                wasCaptured = false;
                isAlive = false;
                Debug.Log(gameObject.name + " was killed.");
            }
        }
        else
        {
            if (isPlayer && linkedStamina != null)
            {
                linkedStamina.Reduce(finalAmount);
                currentRangeHealth = Mathf.Clamp(linkedStamina.CurrentStamina, 0, maxRangeHealth);
            }
            else
            {
                currentRangeHealth = Mathf.Clamp(currentRangeHealth - finalAmount, 0, maxRangeHealth);
            }

            Debug.Log(gameObject.name + " range health/stamina = " + currentRangeHealth + "/" + maxRangeHealth + " after " + amount + " damage.");

            if (currentRangeHealth <= 0)
            {
                currentRangeHealth = 0;
                wasCaptured = true;
                wasKilled = false;
                isAlive = false;
                Debug.Log(gameObject.name + " was captured.");
            }
        }

        RefreshHealthUI();
    }

    private void RefreshHealthUI()
    {
        if (meleeHealthSlider != null)
        {
            meleeHealthSlider.maxValue = maxMeleeHealth;
            meleeHealthSlider.value = currentMeleeHealth;
        }

        if (rangeHealthSlider != null)
        {
            rangeHealthSlider.maxValue = maxRangeHealth;
            rangeHealthSlider.value = currentRangeHealth;
        }
    }
}