using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// The single source of truth about the shape of a character: which part slots exist, in which order they are
    /// drawn and which regions can be recoloured. Looks, libraries, the generator, the views and the editor all read it,
    /// so adding a slot or a colour region is a change in one place (plus the enum value).
    /// </summary>
    public static class CharacterSchema
    {
        /// <summary>Every part slot, in enum order (= index in the look / library arrays).</summary>
        public static readonly PartSlot[] Slots;
        public static int SlotCount => Slots.Length;

        /// <summary>Order the part layers are drawn in (later = on top). Slots not listed are drawn last, in enum order.</summary>
        public static readonly PartSlot[] DrawOrder;

        /// <summary><see cref="DrawOrder"/> with the hair above the eyes (a hairstyle with <see cref="CharacterPart.overEyes"/>).</summary>
        public static readonly PartSlot[] DrawOrderHairOverEyes;

        /// <summary>Regions whose colour is part of a look, in the order shown by the editor and hashed by the id.</summary>
        public static readonly CharacterRegion[] ColorRegions =
        {
            CharacterRegion.Skin, CharacterRegion.Eyes, CharacterRegion.Hair, CharacterRegion.Top, CharacterRegion.Shirt,
            CharacterRegion.Pants, CharacterRegion.Shoes, CharacterRegion.Hat, CharacterRegion.HatAccent, CharacterRegion.Accent,
        };
        public static int ColorCount => ColorRegions.Length;

        /// <summary>The colours of the original art, same order as <see cref="ColorRegions"/>.</summary>
        static readonly Color32[] DefaultColors =
        {
            new Color32(235, 200, 167, 255), // skin
            new Color32(89, 45, 54, 255),    // eyes
            new Color32(143, 82, 82, 255),   // hair
            new Color32(143, 82, 82, 255),   // top
            new Color32(252, 236, 209, 255), // shirt
            new Color32(74, 87, 134, 255),   // pants
            new Color32(106, 57, 72, 255),   // shoes
            new Color32(196, 72, 84, 255),   // hat
            new Color32(240, 228, 200, 255), // hat accent
            new Color32(232, 184, 72, 255),  // accent
        };

        static readonly int[] ColorIndexOf = new int[256];

        static CharacterSchema()
        {
            Slots = (PartSlot[])Enum.GetValues(typeof(PartSlot));
            for (int i = 0; i < Slots.Length; i++)
                if ((int)Slots[i] != i)
                    Debug.LogError($"[Character] PartSlot values must be contiguous from 0 ({Slots[i]} = {(int)Slots[i]}).");

            // the hair is under the eyes: the body is bald and the hair (the original one too) is a layer, while eye styles
            // (lashes, tall eyes) draw on the edge of the fringe - as they did when the hair was part of the body
            var order = new List<PartSlot> { PartSlot.Top, PartSlot.Pants, PartSlot.Hair, PartSlot.Eyes, PartSlot.Hat };
            foreach (PartSlot s in Slots)
                if (!order.Contains(s)) order.Add(s);
            DrawOrder = order.ToArray();
            DrawOrderHairOverEyes = order.ToArray();
            int hairAt = Array.IndexOf(DrawOrderHairOverEyes, PartSlot.Hair), eyesAt = Array.IndexOf(DrawOrderHairOverEyes, PartSlot.Eyes);
            DrawOrderHairOverEyes[hairAt] = PartSlot.Eyes;
            DrawOrderHairOverEyes[eyesAt] = PartSlot.Hair;

            for (int i = 0; i < ColorIndexOf.Length; i++) ColorIndexOf[i] = -1;
            for (int i = 0; i < ColorRegions.Length; i++) ColorIndexOf[(int)ColorRegions[i]] = i;
            if (DefaultColors.Length != ColorRegions.Length)
                Debug.LogError("[Character] CharacterSchema.DefaultColors must match ColorRegions.");

            foreach (string problem in PaletteLimitProblems())
                Debug.LogError("[Character] " + problem);
        }

        /// <summary>
        /// The palette shader holds <see cref="CharacterPalette.Regions"/> regions x <see cref="CharacterPalette.Tones"/>
        /// tones (a fixed-size array in CharacterPalette.shader). A region or tone outside it would silently not be drawn,
        /// so say it loudly instead. Checked once when the schema loads (and on every editor load, see CharacterAssetSetup);
        /// the pixels of the mask sheets are checked on import (<see cref="CharacterBaker.ValidateMask"/>).
        /// </summary>
        public static List<string> PaletteLimitProblems()
        {
            var problems = new List<string>();
            foreach (CharacterRegion region in (CharacterRegion[])Enum.GetValues(typeof(CharacterRegion)))
            {
                if (CharacterMaskFormat.IsDrawableRegion((byte)region)) continue;
                problems.Add($"CharacterRegion.{region} = {(int)region}, but the palette holds only regions " +
                             $"0..{CharacterPalette.Regions - 1}. Raise CharacterPalette.Regions together with " +
                             "_Palette[] and 'region < N' in CharacterPalette.shader.");
            }

            int tones = Enum.GetValues(typeof(CharacterTone)).Length;
            if (tones != CharacterMaskFormat.ToneCount)
                problems.Add($"CharacterTone has {tones} values but CharacterMaskFormat.ToneCount is " +
                             $"{CharacterMaskFormat.ToneCount}. Change both, plus 'region * N' / 'min(tone, N-1)' and " +
                             "the _Palette[] size in CharacterPalette.shader.");

            foreach (CharacterRegion region in ColorRegions)
                if (region == CharacterRegion.Fixed || (int)region >= CharacterPalette.Regions)
                    problems.Add($"Colour region {region} cannot be recoloured by the palette shader.");
            return problems;
        }

        /// <summary>Index of a region in <see cref="ColorRegions"/>, -1 if its colour is not part of a look.</summary>
        public static int ColorIndex(CharacterRegion region) => ColorIndexOf[(int)region];

        public static bool IsColorRegion(CharacterRegion region) => ColorIndexOf[(int)region] >= 0;

        public static Color32 DefaultColor(CharacterRegion region)
        {
            int i = ColorIndex(region);
            return i >= 0 ? DefaultColors[i] : new Color32(255, 0, 255, 255);
        }

        /// <summary>A fresh copy of the default colours (index = <see cref="ColorIndex"/>).</summary>
        public static Color32[] CreateDefaultColors() => (Color32[])DefaultColors.Clone();
    }
}
