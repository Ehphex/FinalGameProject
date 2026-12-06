using System;
using Unity.VisualScripting;
using UnityEngine;
namespace Version3
{
    [CreateAssetMenu(menuName ="Data/IntData")]
    public class FieldSO : ScriptableObject
    {
    // Start is called once before the first execution of Update after the MonoBehaviour is created

        [SerializeField] private float _value;

        public float Value
        {
            get => _value;
            set
            {
                _value = value;
                OnValueChange?.Invoke(_value);
            }
        }

        public event Action<float> OnValueChange;

    }
}

