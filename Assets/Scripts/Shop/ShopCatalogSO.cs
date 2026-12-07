using System;
using UnityEngine;
using Inventory.Model;

[Serializable]
public struct ShopListing
{
    public InventorySO item;
    [Min(0)] public int price;
    [Min(1)] public int quantity;
}

[CreateAssetMenu(fileName = "ShopCatalogSO", menuName = "Shop/Shop Catalog")]
public class ShopCatalogSO : ScriptableObject
{
    [SerializeField] private ShopListing[] listings;

    public ShopListing[] Listings => listings;
}
