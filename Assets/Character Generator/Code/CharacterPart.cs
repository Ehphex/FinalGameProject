using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// One part the generator can put on the character: a hat, a hairstyle, an eye style, a top or pants.
    /// <see cref="mask"/> is a sheet in the character layout (Art/Parts/&lt;Slot&gt;/&lt;id&gt;.png): R = region, G = tone,
    /// B = flags (see <see cref="CharacterMaskFormat"/>). CharacterView draws it as its own layer over the body with the
    /// character's palette. Created automatically for every PNG in Art/Parts (CharacterAssetSetup.Rebuild).
    /// <para>Compatibility: <see cref="tags"/> describe the part ("long", "formal", "winter"...);
    /// <see cref="incompatibleParts"/> / <see cref="incompatibleTags"/> keep the generator from combining it with other
    /// parts. Both directions are checked, so a rule only has to be written on one of the two parts.</para>
    /// </summary>
    [CreateAssetMenu(menuName = "Character Generator/Character Part", fileName = "New Part", order = 11)]
    public class CharacterPart : ScriptableObject
    {
        [BoxFoldout("Part", SoftColor.Mint)] public string id;
        [BoxFoldout] public string displayName;
        [BoxFoldout] public PartSlot slot;

        [Tooltip("Per-frame mask (uncompressed, point, linear) in the CharacterSheet layout, sliced into the frame sprites.")]
        [BoxFoldout] public Texture2D mask;

        [Tooltip("Relative chance for the generator to pick this part.")]
        [Min(0)] public int weight = 10;

        [Tooltip("Hairstyles only: pixels the hat is lifted by while this hairstyle is worn, so a hat sits on voluminous " +
                 "hair instead of sinking into it (0 = hats sit as drawn, 1 = fluffy hair).")]
        [Range(0, MaxHatLift)] public int hatLift;

        /// <summary>The highest <see cref="hatLift"/>: a hat must stay inside the frame (the Happy hop leaves 3 pixels).</summary>
        public const int MaxHatLift = 2;

        [Tooltip("Hats only: moves the hat up (+1) or down (-1) by one pixel on every character. Adds up with the " +
                 "Hat Lift of the hairstyle.")]
        [Range(-1, 1)] public int hatOffset;

        /// <summary>
        /// Hats only: rows the hat is drawn lower in its sheet than it is shown on the character (a tall hat is kept
        /// inside the frames that way); the views show it that many pixels higher. Set by the pack that made the part.
        /// </summary>
        [HideInInspector] public int sheetLift;

        [Tooltip("Hairstyles only: not drawn while the character wears a hat (bun, spikes...).")]
        [BoxFoldout("Flags", SoftColor.Amber)] public bool hiddenUnderHat;

        [Tooltip("Hairstyles only: drawn above the eye styles (a fringe that hides an eye). Without it the eyes are drawn on " +
                 "top of the hair.")]
        [BoxFoldout] public bool overEyes;

        [Tooltip("Hats only: the generator paints it in the hair colour (cat ears...).")]
        [BoxFoldout] public bool matchHairColor;

        [Tooltip("Hats only: no hair at all is drawn while this hat is worn (a closed helmet that covers the whole head).")]
        [BoxFoldout] public bool hidesHair;

        [Tooltip("Hats only: the generator always paints the hat in Hat Color (a gold crown, a white chef's hat...).")]
        [BoxFoldout("Fixed colours", SoftColor.Sand, false)] public bool fixedHatColor;
        [BoxFoldout] public Color32 hatColor = new Color32(196, 72, 84, 255);

        [Tooltip("Hats only: the generator always paints the hat's details in Hat Accent Color (a crown's ruby...).")]
        [BoxFoldout] public bool fixedHatAccentColor;
        [BoxFoldout] public Color32 hatAccentColor = new Color32(240, 228, 200, 255);

        [Header("Compatibility")]
        [Tooltip("Free-form tags of this part, used by incompatibleTags and by tag rules (e.g. long, formal, winter).")]
        public string[] tags = Array.Empty<string>();

        [Tooltip("Never generated together with these parts.")]
        public List<CharacterPart> incompatibleParts = new List<CharacterPart>();

        [Tooltip("Never generated together with parts that have one of these tags.")]
        public string[] incompatibleTags = Array.Empty<string>();

        /// <summary>One sprite per frame of <see cref="mask"/> (index = CharacterSheet.Index). Filled automatically.</summary>
        [HideInInspector] public Sprite[] sprites = new Sprite[0];

        /// <summary>True if some pixels are drawn behind the body (pigtails...): the view adds a second layer for them.</summary>
        [HideInInspector] public bool hasBehindPixels;

        public string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

        /// <summary>Stable identity of the part: <see cref="id"/>, or the asset name if it has none.</summary>
        public string Key => string.IsNullOrEmpty(id) ? name : id;

        public Sprite GetSprite(CharacterAnim anim, CharacterDirection dir, int frame)
        {
            int i = CharacterSheet.Index(anim, dir, frame);
            return sprites != null && i >= 0 && i < sprites.Length ? sprites[i] : null;
        }

        public bool HasTag(string tag)
        {
            if (string.IsNullOrEmpty(tag) || tags == null) return false;
            foreach (string t in tags)
                if (string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>True if this part itself forbids <paramref name="other"/> (one direction).</summary>
        public bool Forbids(CharacterPart other)
        {
            if (other == null) return false;
            if (incompatibleParts != null)
                foreach (CharacterPart p in incompatibleParts)
                    if (CharacterLook.SamePart(p, other)) return true;
            if (incompatibleTags != null)
                foreach (string t in incompatibleTags)
                    if (other.HasTag(t)) return true;
            return false;
        }

        /// <summary>Can these two parts be worn together? Checks both directions; null (the original) fits everything.</summary>
        public static bool Compatible(CharacterPart a, CharacterPart b) =>
            a == null || b == null || (!a.Forbids(b) && !b.Forbids(a));
    }
}
