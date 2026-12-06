using System;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Inventory.UI
{
    

public class InventoryItem : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IEndDragHandler, IDropHandler, IDragHandler
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
   [SerializeField] private Image itemImage;

   [SerializeField] private TMP_Text quantityTxt;
   [SerializeField] private Image selectImage;

   public event Action<InventoryItem> OnItemClicked, OnItemDroppedOn, OnItemBeginDrag, OnItemEndDrag, OnRightMouseBtnCLick;

   private bool empty = true;

   public void Awake()
    {
        ResetData();
        Deselect();
    }

   public void ResetData()
   {    
        this.itemImage.gameObject.SetActive(false);
        this.empty = true;
   }

   public void Deselect()
   {
       this.selectImage.enabled = false;
   }

   public void SetData(Sprite sprite, int quantity)
   {
        this.itemImage.gameObject.SetActive(true);
        this.itemImage.sprite = sprite;
        this.quantityTxt.text = quantity + "";
        this.empty = false;
   }

   public void Select()
    {
        this.selectImage.enabled = true;
    }

    public void OnPointerClick(PointerEventData pointerData)
    {

        if(pointerData.button == PointerEventData.InputButton.Right)
        {
            OnRightMouseBtnCLick?.Invoke(this);
        }

        else
        {
            OnItemClicked?.Invoke(this);
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if(empty)
        {
            return;
        }

        OnItemBeginDrag?.Invoke(this);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        OnItemEndDrag?.Invoke(this);
    }

    public void OnDrop(PointerEventData eventData)
    {
        OnItemDroppedOn?.Invoke(this);
    }

    public void OnDrag(PointerEventData eventData)
    {
       
    }
}
}