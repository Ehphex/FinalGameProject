using System;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// What 🎲 Generate (and the palette / body colour buttons) must keep: locked part slots, locked colour regions and
    /// the name. Stored per character (<see cref="CharacterData.locks"/>); picking a part or a colour by hand still works.
    /// Indexed like the look (slot = PartSlot value, colour = <see cref="CharacterSchema.ColorIndex"/>), so a new slot or
    /// region needs no change here.
    /// </summary>
    [Serializable]
    public class CharacterLocks
    {
        [SerializeField] bool[] slots = new bool[CharacterSchema.SlotCount];
        [SerializeField] bool[] colors = new bool[CharacterSchema.ColorCount];
        [Tooltip("Keep the name when generating.")]
        public bool name;

        public bool IsLocked(PartSlot slot)
        {
            int i = (int)slot;
            return slots != null && i >= 0 && i < slots.Length && slots[i];
        }

        public void SetLocked(PartSlot slot, bool locked)
        {
            int i = (int)slot;
            if (i < 0 || i >= CharacterSchema.SlotCount) return;
            EnsureArrays();
            slots[i] = locked;
        }

        public bool IsLocked(CharacterRegion region)
        {
            int i = CharacterSchema.ColorIndex(region);
            return colors != null && i >= 0 && i < colors.Length && colors[i];
        }

        public void SetLocked(CharacterRegion region, bool locked)
        {
            int i = CharacterSchema.ColorIndex(region);
            if (i < 0) return;
            EnsureArrays();
            colors[i] = locked;
        }

        /// <summary>True if anything is locked.</summary>
        public bool Any
        {
            get
            {
                if (name) return true;
                if (slots != null) foreach (bool b in slots) if (b) return true;
                if (colors != null) foreach (bool b in colors) if (b) return true;
                return false;
            }
        }

        public void Clear()
        {
            slots = new bool[CharacterSchema.SlotCount];
            colors = new bool[CharacterSchema.ColorCount];
            name = false;
        }

        void EnsureArrays()
        {
            if (slots == null || slots.Length != CharacterSchema.SlotCount) Array.Resize(ref slots, CharacterSchema.SlotCount);
            if (colors == null || colors.Length != CharacterSchema.ColorCount) Array.Resize(ref colors, CharacterSchema.ColorCount);
        }
    }
}
