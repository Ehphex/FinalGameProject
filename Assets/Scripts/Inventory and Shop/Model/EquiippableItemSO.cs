using System;
using System.Collections.Generic;
using Inventory.Model;
using UnityEngine;

namespace Inventory.Model
{
    [CreateAssetMenu]
    public class Equiippa : InventorySO, IDestroyableItem, IItemAction
    {
        [SerializeField] public int strength = 10;
        public string ActionName => "Equip";

        [field: SerializeField] public AudioClip actionSFX {get; private set; }

        public bool PerformAction(GameObject character, List<ItemParameter> itemState)
        {
            AgentWeapon weaponSystem = character.GetComponent<AgentWeapon>();
            if (weaponSystem != null)
            {
                weaponSystem.SetWeapon(this);
                return true;
            }
            return false;
        }
    }
}
