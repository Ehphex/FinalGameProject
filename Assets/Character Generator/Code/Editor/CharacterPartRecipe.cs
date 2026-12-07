using System;
using System.Collections.Generic;
using PixelCharacterGenerator.EditorTools.Art;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// A part made without code (editor-only asset). Combine any of:
    ///  * a drawing - a 192x32 PNG with 4 pictures of 48x32 (down, up, left, right) painted with the part palette over
    ///    Art/Authoring/PartGuide.png; it follows the head (or the feet) through every frame of every animation.
    ///    Semi-transparent pixels are drawn behind the body; an empty "left" picture is the "right" one mirrored;
    ///  * recolour rules - e.g. jacket -> shirt (a t-shirt), pants -> skin on the lower half (shorts).
    /// The Character Art builder turns it into Art/Parts/&lt;Slot&gt;/&lt;id&gt;.png and a <see cref="CharacterPart"/>
    /// (the Parts and Art window).
    /// </summary>
    [CreateAssetMenu(menuName = "Character Generator/Part Recipe", fileName = "New Part Recipe", order = 13)]
    public class CharacterPartRecipe : ScriptableObject
    {
        [Serializable]
        public class Recolour
        {
            public CharacterRegion from = CharacterRegion.Top;
            public CharacterRegion to = CharacterRegion.Shirt;
            [Tooltip("Only the upper / lower half of the region (split per frame).")]
            public ArtRows rows = ArtRows.All;
        }

        [Tooltip("File name of the part: lowercase, no spaces. Must not clash with another part of the same slot.")]
        [BoxFoldout("Part", SoftColor.Mint)] public string id = "new_part";
        [BoxFoldout] public string displayName = "New Part";
        [BoxFoldout] public PartSlot slot = PartSlot.Hat;
        [Tooltip("Relative chance for the generator to pick this part.")]
        [Min(0)] public int weight = 10;
        [Tooltip("Hairstyles: not drawn while the character wears a hat.")]
        [BoxFoldout("Flags", SoftColor.Amber)] public bool hiddenUnderHat;
        [Tooltip("Hats: painted in the hair colour by the generator.")]
        [BoxFoldout] public bool matchHairColor;
        [Tooltip("Hats: no hair at all is drawn while this hat is worn (a closed helmet).")]
        [BoxFoldout] public bool hidesHair;
        [Tooltip("Hairstyles: pixels a hat is lifted by while this hairstyle is worn (voluminous hair).")]
        [Range(0, CharacterPart.MaxHatLift)] public int hatLift;
        [Tooltip("Hats: moves the hat up (+1) or down (-1) by one pixel on every character.")]
        [Range(-1, 1)] public int hatOffset;

        [Tooltip("192x32 PNG: 4 pictures of 48x32 (down, up, left, right) painted with the part palette over PartGuide.png.\n" +
                 "Semi-transparent pixels = behind the body. Empty left picture = the right one mirrored.")]
        [BoxFoldout("Drawing (optional)", SoftColor.Lavender)] public Texture2D drawing;
        [Tooltip("The drawing follows this point through every frame (bobbing, hops, kneeling).")]
        [BoxFoldout] public ArtAnchor anchor = ArtAnchor.Head;
        [Tooltip("Not drawn during the happy / angry faces and the hurt flashes (eye styles...).")]
        [BoxFoldout] public bool skipInEmotes;

        [Header("Recolour (optional)")]
        public List<Recolour> recolour = new List<Recolour>();

        /// <summary>Problems found by the last build (shown in the inspector and the window).</summary>
        [NonSerialized] public List<string> issues = new List<string>();

        void OnValidate()
        {
            if (!string.IsNullOrEmpty(id)) id = id.Trim().ToLowerInvariant().Replace(' ', '_');
            CharacterArtBuilder.QueueRecipes();
        }
    }
}
