using UnityEngine;
using Inventory.Model;
using Inventory;

public class ShopCOntroll : MonoBehaviour
{
    [SerializeField] private ShopCatalogSO catalog;
    [SerializeField] private UIInventorySO inventoryData;
    [SerializeField] private Version2.Gold playerGold;
    [SerializeField] private GameObject shopPanel;

    public bool IsOpen => shopPanel != null && shopPanel.activeSelf;
    private void Awake()
    {

        if (playerGold == null)
        {
            playerGold = FindAnyObjectByType<Version2.Gold>();
        }
    }

    private void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.X))
        {
            CloseShop();
        }
    }

    public void OpenShop(ShopCatalogSO customCatalog = null)
    {
        if (customCatalog != null)
        {
            catalog = customCatalog;
        }

        if (shopPanel != null)
        {
            shopPanel.SetActive(true);
        }
    }

    public void CloseShop()
    {
        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }
    }

    public bool CanBuy(ShopListing listing)
    {
        if (listing.item == null || playerGold == null || inventoryData == null)
        {
            return false;
        }

        int qty = Mathf.Max(1, listing.quantity);
        return playerGold.CanAfford(listing.price * qty);
    }

    public bool BuyItem(int index)
    {
        if (catalog == null || catalog.Listings == null || index < 0 || index >= catalog.Listings.Length)
        {
            return false;
        }

        ShopListing listing = catalog.Listings[index];
        int qty = Mathf.Max(1, listing.quantity);

        if (listing.item == null || playerGold == null || inventoryData == null)
        {
            return false;
        }

        if (!playerGold.CanAfford(listing.price * qty))
        {
            return false;
        }

        // Check if inventory has room before spending gold.
        // Adjust this call to match your InventorySO / InventoryController add method signature.
        int remainder = inventoryData.AddItem(listing.item, qty);
        int addedCount = qty - remainder;

        if (addedCount <= 0)
        {
            return false;
        }

        playerGold.SpendGold(listing.price * addedCount);
        return true;
    }
}
