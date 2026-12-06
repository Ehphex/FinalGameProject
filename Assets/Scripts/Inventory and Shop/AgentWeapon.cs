using UnityEngine;
using Inventory.Model;
using UnityEngine.Events;

public class AgentWeapon : MonoBehaviour
{
    [SerializeField] private Equiippa weapon;
    [SerializeField] private UIInventorySO inventoryData;

    public UnityEvent<Equiippa> OnWeaponChanged;

    public Equiippa EquippedWeapon => weapon;
    public int WeaponStrength => weapon != null ? weapon.strength : 0;

    private void Start()
    {
        OnWeaponChanged?.Invoke(weapon);
    }

    public void SetWeapon(Equiippa weaponItemSO)
    {
        if (weapon != null)
        {
            inventoryData.AddItem(weapon, 1);
        }

        weapon = weaponItemSO;
        OnWeaponChanged.Invoke(weapon);
    }
}
