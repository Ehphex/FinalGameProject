using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
using Version3;

namespace Version2
{
    public class Stamina : MonoBehaviour
    {
        [SerializeField] private int maxStamina = 10;
        [SerializeField] private FieldSO currentStamina;

        public UnityEvent<int, int> OnStaminaChange;

        public int MaxStamina => maxStamina;
        public int CurrentStamina => (int)currentStamina.Value;

        private static bool hasInitializedSession = false;
        private void Awake()
        {
            if (currentStamina != null && !hasInitializedSession)
            {
                currentStamina.Value = maxStamina;
                hasInitializedSession = true;
            }
        }

        private void Start()
        {
            OnStaminaChange?.Invoke(CurrentStamina, maxStamina);
        }

        public void Reduce(int amount)
        {
            if (amount <= 0)
            {
                return;
            }
            currentStamina.Value = Mathf.Max(currentStamina.Value - amount, 0);
            OnStaminaChange?.Invoke(CurrentStamina, maxStamina);
        }

        public void AddStamina(int amount)
        {
            if (amount <= 0) return;

            currentStamina.Value = Mathf.Min(currentStamina.Value + amount, maxStamina);
            OnStaminaChange?.Invoke(CurrentStamina, maxStamina);
        }

        public void RestoreFullStamina()
        {
            if (currentStamina != null)
            {
                currentStamina.Value = maxStamina;
            }

            OnStaminaChange?.Invoke(CurrentStamina, maxStamina);
        }
    }
}