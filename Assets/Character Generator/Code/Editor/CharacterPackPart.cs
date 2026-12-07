using System;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// One part of an add-on pack (<see cref="CharacterPartPack"/>): what the pack's SETUP gives the
    /// <see cref="CharacterPart"/> it makes - name, weight, flags, fixed colours, tags. The art of the part is the PNG in
    /// <see cref="art"/> (kept in the pack's Art folder; empty = the file Art/&lt;Slot&gt;/&lt;id&gt;.png of the pack);
    /// editing these settings and pressing SETUP again updates the installed part.
    /// </summary>
    public class CharacterPackPart : ScriptableObject
    {
        [Tooltip("File name of the part (Art/Parts/<Slot>/<id>.png). Must not clash with another part of the same slot.")]
        [BoxFoldout("Part", SoftColor.Mint)] public string id;
        [BoxFoldout] public string displayName;
        [BoxFoldout] public PartSlot slot = PartSlot.Hat;
        [Tooltip("The part's mask sheet: a PNG in the pack's Art folder (Art/<Slot>/<id>.png). SETUP copies it into the " +
                 "generator (Character Generator/Art/Parts/<Slot>/<id>.png). Empty = the file Art/<Slot>/<id>.png of the pack's folder.")]
        [BoxFoldout] public Texture2D art;
        [Tooltip("Relative chance for the generator to pick this part (the built-in hats use 6 - 10).")]
        [Min(0)] public int weight = 6;

        [Tooltip("Hairstyles: not drawn while the character wears a hat.")]
        [BoxFoldout("Flags", SoftColor.Amber)] public bool hiddenUnderHat;
        [Tooltip("Hairstyles: drawn above the eye styles (a fringe that hides an eye). Press SETUP to apply.")]
        [BoxFoldout] public bool overEyes;
        [Tooltip("Hats: painted in the hair colour by the generator.")]
        [BoxFoldout] public bool matchHairColor;
        [Tooltip("Hats: no hair at all is drawn while this hat is worn (a closed helmet). Press SETUP to apply.")]
        [BoxFoldout] public bool hidesHair;
        [Tooltip("Hairstyles: pixels a hat is lifted by while this hairstyle is worn (voluminous hair).")]
        [Range(0, CharacterPart.MaxHatLift)] public int hatLift;
        [Tooltip("Hats: moves the hat up (+1) or down (-1) by one pixel on every character. Press SETUP to apply.")]
        [Range(-1, 1)] public int hatOffset;

        [Tooltip("Hats: the generator always paints the hat in Hat Color.")]
        [BoxFoldout("Fixed colours", SoftColor.Sand)] public bool fixedHatColor;
        [BoxFoldout] public Color hatColor = new Color32(196, 72, 84, 255);
        [Tooltip("Hats: the generator always paints the hat's details in Hat Accent Color.")]
        [BoxFoldout] public bool fixedHatAccentColor;
        [BoxFoldout] public Color hatAccentColor = new Color32(240, 228, 200, 255);

        [Tooltip("Tags of the part, for incompatibilities and tag rules (e.g. winter, formal).")]
        public string[] tags = Array.Empty<string>();

        public string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

        void OnValidate()
        {
            if (!string.IsNullOrEmpty(id)) id = id.Trim().ToLowerInvariant().Replace(' ', '_');
        }
    }
}
