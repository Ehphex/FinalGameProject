using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopSlotUI : MonoBehaviour
{
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Button buyButton;

    private ShopCOntroll controller;
    private int listingIndex;
    private ShopListing currentListing;

    public void Setup(ShopCOntroll shopController, int index, ShopListing listing)
    {
        controller = shopController;
        listingIndex = index;
        currentListing = listing;

        if (listing.item != null)
        {
            if (iconImage != null)
            {
                iconImage.sprite = listing.item.ItemImage;
            }

            if (nameText != null)
            {
                nameText.text = string.IsNullOrWhiteSpace(listing.item.Name)
                    ? listing.item.name
                    : listing.item.Name;
            }
        }

        if (priceText != null)
        {
            priceText.text = $"{listing.price} G";
        }

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(HandleBuyClicked);
        }

        Refresh();
    }

    public void Refresh()
    {
        if (buyButton != null && controller != null)
        {
            buyButton.interactable = controller.CanBuy(currentListing);
        }
    }

    private void HandleBuyClicked()
    {
        if (controller != null)
        {
            controller.BuyItem(listingIndex);
        }
    }
}
