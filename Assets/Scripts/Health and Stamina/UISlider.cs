using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
using Version3;

namespace Version2
{
    public class UISlider : MonoBehaviour
    {
        [SerializeField]
        private Image sliderImage;

        [SerializeField] private FieldSO floatValue;

        private void OnEnable()
        {
            floatValue.OnValueChange += SetValue;
        }

        private void OnDisable()
        {
            floatValue.OnValueChange -= SetValue;
        }
        public void SetValue(float currentValue)
        {
            sliderImage.fillAmount = Mathf.Clamp01(currentValue);
        }
    }
}
