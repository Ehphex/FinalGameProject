using Inventory.Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EquippedItemUI : MonoBehaviour
{
    [SerializeField] private AgentWeapon agentWeapon;
    [SerializeField] private Image equippedIcon;
    [SerializeField] private TMP_Text strengthText;

    private void OnEnable()
    {
        if (agentWeapon != null)
        {
            agentWeapon.OnWeaponChanged.AddListener(UpdateEquippedUI);
            UpdateEquippedUI(agentWeapon.EquippedWeapon);
        }
    }

    private void OnDisable()
    {
        if (agentWeapon != null)
        {
            agentWeapon.OnWeaponChanged.RemoveListener(UpdateEquippedUI);
        }
    }

    public void UpdateEquippedUI(Equiippa equippedItem)
    {
        if (equippedItem != null && equippedItem.ItemImage != null)
        {
            if (equippedIcon != null)
            {
                equippedIcon.gameObject.SetActive(true);
                equippedIcon.sprite = equippedItem.ItemImage;
            }

            if (strengthText != null)
            {
                strengthText.text = $"STR {equippedItem.strength}";
            }
        }
        else
        {
            if (equippedIcon != null)
            {
                equippedIcon.sprite = null;
                equippedIcon.gameObject.SetActive(false);
            }

            if (strengthText != null)
            {
                strengthText.text = "";
            }
        }
    }
}
