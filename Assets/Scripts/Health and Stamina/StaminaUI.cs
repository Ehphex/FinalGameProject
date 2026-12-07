using TMPro;
using UnityEngine;
using Version2;

public class StaminaUI : MonoBehaviour
{
    [SerializeField] private TMP_Text staminaText;
    [SerializeField] private Stamina stamina;

    public void OnEnable()
    {
        if (stamina != null)
        {
            stamina.OnStaminaChange.AddListener(UpdateStaminaUI);
            UpdateStaminaUI(stamina.CurrentStamina, stamina.MaxStamina);
        }
    }

    private void Start()
    {
        if (stamina != null)
        {
            UpdateStaminaUI(stamina.CurrentStamina, stamina.MaxStamina);
        }
    }

    public void OnDisable()
    {
        if (stamina != null)
        {
            stamina.OnStaminaChange.RemoveListener(UpdateStaminaUI);
        }
    }

    public void UpdateStaminaUI(int current, int max)
    {
        if (staminaText != null)
        {
            staminaText.text = $"{current} / {max}";
        }
    }
}
