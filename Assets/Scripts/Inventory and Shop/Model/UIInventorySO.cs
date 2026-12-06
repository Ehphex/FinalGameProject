using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using Unity.VisualScripting;
using UnityEngine;
namespace Inventory.Model
{
    

[CreateAssetMenu]
public class UIInventorySO : ScriptableObject
{
    // Start is called once before the first execution of Update after the MonoBehaviour is create
    [SerializeField] private List<UIInventoryItem> inventoryItems;  

    [field : SerializeField] public int Size { get; private set; } = 10;

    public event Action<Dictionary<int, UIInventoryItem>> OnInventoryUpdated;
    public void Initialize()
    {
        inventoryItems = new List<UIInventoryItem>();
        for (int i = 0; i < Size; i++)
        {
            inventoryItems.Add(UIInventoryItem.GetEmptyItem());
        }
    }

    public int AddItem(InventorySO item, int quantity, List<ItemParameter> itemState = null)
    {
        if(item.IsStackable == false)
        {
            for (int i = 0; i < inventoryItems.Count; i++)
            {
                while(quantity > 0 && IsInventoryFull() == false)
                {
                    quantity -= AddItemToFirstFreeSLot(item, 1, itemState);    
                }
                InformAboutChange();
                return quantity;
            }
        }
        quantity = AddStackableItem(item, quantity);
        InformAboutChange();
        return quantity;
    }

    private int AddItemToFirstFreeSLot(InventorySO item, int quantity, List<ItemParameter> itemState = null)
    {
         UIInventoryItem newItem = new UIInventoryItem
        {
            item = item,
            quantity = quantity, 
            itemState = new List<ItemParameter>(itemState  == null ? item.DefaultParametersList : itemState)       };

        for (int i = 0; i < inventoryItems.Count; i++)
        {
            if(inventoryItems[i].IsEmpty)
            {
                inventoryItems[i] = newItem;
                return quantity;
            }
        }
        return 0;
    }
    
    private int AddNonStackableItem(InventorySO item, int quantity)
    {
        UIInventoryItem newItem = new UIInventoryItem
        {
            item = item,
            quantity = quantity,
        };

        for (int i = 0; i < inventoryItems.Count; i++)
        {
            if(inventoryItems[i].IsEmpty)
            {
                inventoryItems[i] = newItem;
                return quantity;
            }
        }
        return 0;
    }

    private bool IsInventoryFull()
        => inventoryItems.Where(item => item.IsEmpty).Any() == false;
        

    private int AddStackableItem(InventorySO item, int quantity)
    {
        for (int i = 0; i < inventoryItems.Count; i++)
        {
            if (inventoryItems[i].IsEmpty)
            continue;
            if (inventoryItems[i].item.ID == item.ID)
            {
                int amountPossibleToTake = inventoryItems[i].item.MaxStackSize - inventoryItems[i].quantity;

                if (quantity > amountPossibleToTake)
                {
                    inventoryItems[i] = inventoryItems[i].ChangeQuantity(inventoryItems[i].item.MaxStackSize);
                    quantity -= amountPossibleToTake;
                }

                else
                {
                    inventoryItems[i] = inventoryItems[i].ChangeQuantity(inventoryItems[i].quantity + quantity);
                    InformAboutChange();
                    return 0;
                }
            }      
        }

        while(quantity > 0 && IsInventoryFull() == false)
        {
            int newQuantity = Mathf.Clamp(quantity, 0, item.MaxStackSize);
            quantity -= newQuantity;
            AddItemToFirstFreeSLot(item, newQuantity);
        }
        return quantity;
    }

    public void AddItem(UIInventoryItem item)
    {
        AddItem(item.item, item.quantity);
    }

    public void RemoveItem(int itemIndex, int amount)
    {
        if (inventoryItems.Count > itemIndex)
        {
            if (inventoryItems[itemIndex].IsEmpty)
                return;

            int reminder = inventoryItems[itemIndex].quantity - amount;
            if (reminder <= 0)
                inventoryItems[itemIndex] = UIInventoryItem.GetEmptyItem();
            else
                inventoryItems[itemIndex] = inventoryItems[itemIndex].ChangeQuantity(reminder);
            InformAboutChange();
        }
    }

    public Dictionary<int, UIInventoryItem> GetCurrentInventoryState()
    {
        Dictionary<int, UIInventoryItem> returnValue = new Dictionary<int, UIInventoryItem>();
        for(int i = 0; i < inventoryItems.Count; i++)
        {
            if(inventoryItems[i].IsEmpty) 
                continue;
            returnValue[i] = inventoryItems[i];
        }

        return returnValue;
    }

    public UIInventoryItem GetItemAt(int itemIndex)
    {
        return inventoryItems[itemIndex];
    }

    public void SwapItems(int itemIndex1, int itemIndex2)
    {
        UIInventoryItem item1 = inventoryItems[itemIndex1];
        inventoryItems[itemIndex1] = inventoryItems[itemIndex2];
        inventoryItems[itemIndex2] = item1;
        InformAboutChange();

    }

    private void InformAboutChange()
    {
       OnInventoryUpdated?.Invoke(GetCurrentInventoryState());     
    }
}

[Serializable]

public struct UIInventoryItem
{
    public int quantity;
    public InventorySO item;

    public List<ItemParameter> itemState;

    public bool IsEmpty => item == null;

    public UIInventoryItem ChangeQuantity(int newQuantity)
    {
        return new UIInventoryItem
        {
          item = this.item, quantity = newQuantity, itemState = new List<ItemParameter>(this.itemState)

        };
    }

    public static UIInventoryItem GetEmptyItem()
        => new UIInventoryItem
        {
            item = null, quantity = 0, itemState = new List<ItemParameter>()
        };
}
}




