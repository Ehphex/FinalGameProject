using System;
using Microsoft.Unity.VisualStudio.Editor;
using TMPro;
using UnityEngine;
using Version2;

public class HealthUI : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [SerializeField] TMP_Text healthText;
    [SerializeField] private Health health;

    public void OnEnable()
    {
        if (health != null)
        {
            health.OnHealthChange.AddListener(UpdateHealthUI);
            UpdateHealthUI(health.CurrentHealth, health.MaxHealth);
        }
    }

    public void OnDisable()
    {
        if (health != null)
        {
            health.OnHealthChange.RemoveListener(UpdateHealthUI);
        }
    }
    public void UpdateHealthUI(int current, int max)
    {
        if (healthText != null)
        {
            healthText.text = $"{current} / {max}";
        } 
    }
}
