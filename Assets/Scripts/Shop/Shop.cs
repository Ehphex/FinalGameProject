using System.Collections.Generic;
using UnityEngine;
using Version2;

public class ShopUI : MonoBehaviour
{
    [SerializeField] private ShopCOntroll shopController;
    [SerializeField] private ShopCatalogSO catalog;
    [SerializeField] private ShopSlotUI slotPrefab;
    [SerializeField] private Transform slotContainer;
    [SerializeField] private Gold playerGold;

    private readonly List<ShopSlotUI> spawnedSlots = new List<ShopSlotUI>();

    private void OnEnable()
    {
        if (playerGold == null)
        {
            playerGold = FindAnyObjectByType<Gold>();
        }

        if (playerGold != null)
        {
            playerGold.OnGoldChange.AddListener(HandleGoldChanged);
        }

        RebuildSlots();
    }

    private void OnDisable()
    {
        if (playerGold != null)
        {
            playerGold.OnGoldChange.RemoveListener(HandleGoldChanged);
        }
    }

    public void RebuildSlots()
    {
        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            if (spawnedSlots[i] != null)
            {
                Destroy(spawnedSlots[i].gameObject);
            }
        }
        spawnedSlots.Clear();

        if (catalog == null || catalog.Listings == null || slotPrefab == null || slotContainer == null)
        {
            return;
        }

        for (int i = 0; i < catalog.Listings.Length; i++)
        {
            ShopSlotUI slot = Instantiate(slotPrefab, slotContainer);
            slot.Setup(shopController, i, catalog.Listings[i]);
            spawnedSlots.Add(slot);
        }
    }

    private void HandleGoldChanged(int currentGold)
    {
        for (int i = 0; i < spawnedSlots.Count; i++)
        {
            if (spawnedSlots[i] != null)
            {
                spawnedSlots[i].Refresh();
            }
        }
    }
}