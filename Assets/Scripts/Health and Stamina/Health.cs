using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
using Version3;

namespace Version2
{
    public class Health : MonoBehaviour
    {
        [SerializeField] private int maxHealth = 10;
        [SerializeField] private FieldSO currentHealth;
        [SerializeField] private Renderer renderer;
        [SerializeField] private float flashTime = 0.2f;
        

        public UnityEvent<int, int> OnHealthChange;

        public int MaxHealth => maxHealth;
        public int CurrentHealth => (int) currentHealth.Value;
        private void Start()
        {
            currentHealth.Value = maxHealth;
            OnHealthChange?.Invoke(CurrentHealth, maxHealth);
        }

        public void Reduce(int damage)
        {
            if (damage <= 0)
            {
                return;
            }
            currentHealth.Value -= damage;
            OnHealthChange?.Invoke(CurrentHealth, maxHealth);
            CreateHitFeedback();
            if (currentHealth.Value <= 0)
            {
                Die();
            }
        }

        public void AddHealth(int amount)
        {
            if (amount <= 0) return;

            currentHealth.Value = Mathf.Min(currentHealth.Value + amount, maxHealth);
            OnHealthChange?.Invoke(CurrentHealth, maxHealth);
        }

        private void CreateHitFeedback()
        {
            StartCoroutine(FlashFeedback());
        }

        private IEnumerator FlashFeedback()
        {
            renderer.material.SetInt("_Flash", 1);
            yield return new WaitForSeconds(flashTime);
            renderer.material.SetInt("_Flash", 0);
        }

        private void Die()
        {
            Debug.Log("Died");
            currentHealth.Value = 1;
            OnHealthChange?.Invoke(CurrentHealth, maxHealth);
        }
    }
}
