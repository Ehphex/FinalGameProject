using UnityEngine;
using Inventory.Model;
using System;
using System.Collections;
using NUnit.Framework.Constraints;

public class Item : MonoBehaviour
{
    [field: SerializeField] public InventorySO InventoryItem { get; private set; }
    [field: SerializeField] public int  quantity { get; set; } = 1;

    [SerializeField] private AudioSource audioSource;

    [SerializeField] private float duration = 0.3f;

    private void Start()
    {
        GetComponent<SpriteRenderer>().sprite = InventoryItem.ItemImage;
    }

    internal void DestroyItem()
    {
        GetComponent<Collider2D>().enabled = false;
        StartCoroutine(AnimateItemPickup());
    }

    private IEnumerator AnimateItemPickup()
    {
        audioSource.Play();
        Vector3 startScale = transform.localScale;
        Vector3 endScale = Vector3.zero;
        float currentTime = 0;

        while (currentTime < duration)
        {
            currentTime += Time.deltaTime;
            transform.localScale = Vector3.Lerp(startScale, endScale, currentTime / duration);
            yield return null;
        }

        transform.localScale = endScale;
        Destroy(gameObject);
    }
}
