using System;
using System.Collections.Generic;
using UnityEngine;
namespace Inventory.Model
{
public abstract class InventorySO : ScriptableObject
{
    [field : SerializeField] public bool IsStackable { get; set; }

    public EntityId ID => GetEntityId();

    [field : SerializeField] public int MaxStackSize { get; set; } = 1;

    [field : SerializeField] public string Name { get; set; }

    [field : SerializeField][TextArea] public string Description { get; set; }

    [field : SerializeField] public Sprite ItemImage { get; set; }

    [field : SerializeField] public List<ItemParameter> DefaultParametersList { get; set; }
}

[Serializable]

public struct ItemParameter : IEquatable<ItemParameter>
{
    public ItemParameterSO itemParameter;
    public float value;

    public bool Equals(ItemParameter other)
    {
        return other.itemParameter == itemParameter;
    }
}
}
