using UnityEngine;
using UnityEngine.Events;
using Version3;

namespace Version2
{
    public class Gold : MonoBehaviour
    {
        [SerializeField] private int startingGold = 100;
        [SerializeField] private int maxGold = 9999;
        [SerializeField] private FieldSO currentGold;

        public UnityEvent<int> OnGoldChange;

        public int MaxGold => maxGold;
        public int CurrentGold => currentGold != null ? (int)currentGold.Value : startingGold;

        private static bool hasInitializedSession = false;

        private void Awake()
        {
            if (currentGold != null && !hasInitializedSession)
            {
                currentGold.Value = Mathf.Clamp(startingGold, 0, maxGold);
                hasInitializedSession = true;
            }
        }

        private void Start()
        {
            OnGoldChange?.Invoke(CurrentGold);
        }

        public bool CanAfford(int amount)
        {
            return amount >= 0 && CurrentGold >= amount;
        }

        public void AddGold(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            if (currentGold != null)
            {
                currentGold.Value = Mathf.Clamp(currentGold.Value + amount, 0, maxGold);
            }

            OnGoldChange?.Invoke(CurrentGold);
        }

        public bool SpendGold(int amount)
        {
            if (amount <= 0)
            {
                return true;
            }

            if (CurrentGold < amount)
            {
                return false;
            }

            if (currentGold != null)
            {
                currentGold.Value = Mathf.Max(0, currentGold.Value - amount);
            }

            OnGoldChange?.Invoke(CurrentGold);
            return true;
        }
    }
}
