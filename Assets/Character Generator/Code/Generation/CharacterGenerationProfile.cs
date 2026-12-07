using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>A named colour with a relative chance to be picked.</summary>
    [Serializable]
    public struct Swatch
    {
        public string name;
        public Color32 color;
        [Min(0)] public int weight;

        public Swatch(string name, string hex, int weight)
        {
            this.name = name;
            color = ColorMath.Hex(hex);
            this.weight = weight;
        }
    }

    /// <summary>
    /// Data of the generator, editable without touching code: colour swatches, names, uniqueness settings and the
    /// generation rules. Referenced by <see cref="CharacterLibrary.profile"/>; without one the built-in
    /// <see cref="Default"/> (the values below) is used.
    /// </summary>
    [CreateAssetMenu(menuName = "Character Generator/Generation Profile", fileName = "CharacterGenerationProfile", order = 13)]
    public class CharacterGenerationProfile : ScriptableObject
    {
        [Serializable]
        public struct SlotWeight
        {
            public PartSlot slot;
            [Tooltip("Added to the difference when the two characters have different parts in this slot.")]
            public float weight;
            public SlotWeight(PartSlot slot, float weight) { this.slot = slot; this.weight = weight; }
        }

        [Serializable]
        public struct ColorWeight
        {
            public CharacterRegion region;
            [Tooltip("Multiplies the perceived colour distance of this region.")]
            public float weight;
            [Tooltip("Count this colour only if both characters have a part in Part Slot (e.g. the hat colour).")]
            public bool onlyIfBothHavePart;
            public PartSlot partSlot;

            public ColorWeight(CharacterRegion region, float weight)
            {
                this.region = region;
                this.weight = weight;
                onlyIfBothHavePart = false;
                partSlot = default;
            }

            public ColorWeight(CharacterRegion region, float weight, PartSlot onlyWith)
            {
                this.region = region;
                this.weight = weight;
                onlyIfBothHavePart = true;
                partSlot = onlyWith;
            }
        }

        // ================================================================= uniqueness

        [BoxFoldout("Uniqueness", SoftColor.Sky)]
        [Tooltip("A new character must differ at least this much from every existing one.")]
        [Min(0f)] public float minDifference = 0.45f;
        [Tooltip("How many candidates to try before settling for the most different one.")]
        [Min(1)] public int maxAttempts = 200;

        public List<SlotWeight> partDifference = new List<SlotWeight>
        {
            new SlotWeight(PartSlot.Hat, 0.4f), new SlotWeight(PartSlot.Hair, 0.35f), new SlotWeight(PartSlot.Top, 0.3f),
            new SlotWeight(PartSlot.Pants, 0.2f), new SlotWeight(PartSlot.Eyes, 0.1f),
        };

        public List<ColorWeight> colorDifference = new List<ColorWeight>
        {
            new ColorWeight(CharacterRegion.Hair, 0.7f), new ColorWeight(CharacterRegion.Top, 0.8f),
            new ColorWeight(CharacterRegion.Pants, 0.4f), new ColorWeight(CharacterRegion.Skin, 0.6f),
            new ColorWeight(CharacterRegion.Hat, 0.5f, PartSlot.Hat),
        };

        // ================================================================= parts

        [BoxFoldout("Parts", SoftColor.Mint)]
        [Tooltip("A hairstyle that hides under hats (bun, spikes...) + a hat: chance to drop the hat so the hair shows.")]
        [Range(0f, 1f)] public float showHiddenHairChance = 0.7f;

        [Tooltip("Extra rules (assets made with Create > Character Generator > Rules). Applied after the built-in ones.")]
        public List<CharacterRule> rules = new List<CharacterRule>();

        // ================================================================= colours

        [BoxFoldout("Colour schemes", SoftColor.Lavender, false)]
        [Tooltip("Schemes Auto picks from.")]
        public PaletteHarmony[] autoHarmonies =
        {
            PaletteHarmony.Monochrome, PaletteHarmony.Analogous, PaletteHarmony.Complementary,
            PaletteHarmony.SplitComplementary, PaletteHarmony.Triadic, PaletteHarmony.Neutral,
        };

        [BoxFoldout("Body colours", SoftColor.Amber, false)]
        public List<Swatch> skins = new List<Swatch>
        {
            new Swatch("Porcelain", "#F2D9C6", 6), new Swatch("Peach", "#EBC8A7", 10), // peach = the original
            new Swatch("Honey", "#D9A97A", 8), new Swatch("Tan", "#C68B5E", 7), new Swatch("Bronze", "#A86E45", 6),
            new Swatch("Umber", "#7E5236", 5),
        };

        public List<Swatch> hairColors = new List<Swatch>
        {
            new Swatch("black", "#2E2630", 9), new Swatch("dark brown", "#4D3329", 10),
            new Swatch("brown", "#8F5252", 10), // the original
            new Swatch("auburn", "#8E3B2A", 6), new Swatch("ginger", "#C66A34", 6), new Swatch("blonde", "#E0BF78", 7),
            new Swatch("platinum", "#EAE0C8", 3), new Swatch("grey", "#9C97A0", 3),
        };

        [Tooltip("Used with the library's Fantasy Hair Chance.")]
        public List<Swatch> fantasyHair = new List<Swatch>
        {
            new Swatch("pink", "#E58DB6", 4), new Swatch("blue", "#5E8FD8", 3), new Swatch("mint", "#6CC4A6", 3),
            new Swatch("lavender", "#A88BD8", 3),
        };

        public List<Swatch> eyeColors = new List<Swatch>
        {
            new Swatch("dark", "#592D36", 12), // the original
            new Swatch("brown", "#6B4226", 6), new Swatch("blue", "#3D6AB4", 5), new Swatch("green", "#3E8A50", 4),
            new Swatch("hazel", "#8A6A2E", 3), new Swatch("grey", "#5F6676", 3), new Swatch("violet", "#7A4FB0", 1),
        };

        [BoxFoldout("Clothes colours", SoftColor.Coral, false)]
        [Tooltip("Base hues of the schemes (the top colour).")]
        public List<Swatch> fabrics = new List<Swatch>
        {
            new Swatch("red", "#C0453A", 8), new Swatch("crimson", "#8E2C3B", 5), new Swatch("orange", "#D9822B", 6),
            new Swatch("mustard", "#D4A537", 6), new Swatch("olive", "#7A8B3A", 5), new Swatch("green", "#3E7A4A", 8),
            new Swatch("teal", "#2F8A8A", 6), new Swatch("sky", "#5BA3D9", 7), new Swatch("navy", "#2E3F73", 6),
            new Swatch("blue", "#4A5DB5", 7), new Swatch("purple", "#6E4A9E", 5), new Swatch("plum", "#7A3E6E", 4),
            new Swatch("pink", "#D97AA5", 5), new Swatch("rose", "#8F5252", 6), new Swatch("brown", "#7A5236", 6),
            new Swatch("tan", "#B89468", 4),
        };

        public List<Swatch> neutrals = new List<Swatch>
        {
            new Swatch("brown", "#7A5236", 8), new Swatch("dark brown", "#4E3424", 6), new Swatch("tan", "#B89468", 5),
            new Swatch("grey", "#7D7F86", 5), new Swatch("charcoal", "#3A3B42", 7), new Swatch("navy", "#2E3F73", 6),
            new Swatch("cream", "#E6DCC3", 4),
        };

        public List<Swatch> denim = new List<Swatch>
        {
            new Swatch("denim", "#4A5786", 10), new Swatch("dark denim", "#2F3A5E", 6), new Swatch("light denim", "#6F86B8", 4),
            new Swatch("black", "#33303A", 4), new Swatch("khaki", "#A48F6A", 4), new Swatch("brown", "#6B4A36", 3),
        };

        [Tooltip("The shirt under the jacket.")]
        public List<Swatch> shirts = new List<Swatch>
        {
            new Swatch("cream", "#FCECD1", 10), new Swatch("white", "#F4F2EE", 8), new Swatch("light grey", "#D8D8DC", 3),
        };

        public List<Swatch> shoes = new List<Swatch>
        {
            new Swatch("brown", "#6A3948", 8), new Swatch("dark brown", "#4E3424", 6), new Swatch("black", "#2E2A33", 6),
            new Swatch("tan", "#9A6A44", 4), new Swatch("white", "#E6E2DA", 2),
        };

        [Tooltip("Light trim of hats (bands, bows), used about half of the time.")]
        [BoxFoldout("Hat colours", SoftColor.Peach, false)] public Color32 hatTrimColor = new Color32(240, 228, 200, 255);

        [Tooltip("Inner colour of hats painted in the hair colour (the inside of cat ears).")]
        [BoxFoldout] public Color32 matchHairAccentColor = new Color32(242, 167, 184, 255);

        // ================================================================= names

        [BoxFoldout("Names", SoftColor.Slate, false)]
        public List<string> names = new List<string>
        {
            "Tom", "Anna", "Max", "Lily", "Oscar", "Mia", "Leo", "Ruby", "Finn", "Ella", "Hugo", "Ivy", "Jack", "Nora",
            "Theo", "Zoe", "Otto", "Lena", "Felix", "Iris", "Arlo", "Maya", "Bruno", "Clara", "Dexter", "Elsie", "Gus",
            "Hazel", "Ike", "June", "Kip", "Lola", "Milo", "Nell", "Ollie", "Pip", "Quinn", "Rosa", "Sid", "Tilly",
            "Wren", "Yuri", "Abel", "Bea", "Cosmo", "Dot", "Ezra", "Flo", "Gil", "Mabel", "Rufus", "Greta", "Percy",
        };

        // ================================================================= default

        /// <summary>Mutable static state, kept in one readonly holder and cleared on every Play Mode start.</summary>
        sealed class StaticState { public CharacterGenerationProfile defaultProfile; }

        static readonly StaticState State = new StaticState();

        /// <summary>Works with "Enter Play Mode Options" (no domain reload): every Play session starts from fresh defaults.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStaticState() => State.defaultProfile = null;

        /// <summary>The built-in profile (the values above), used when a library has none.</summary>
        public static CharacterGenerationProfile Default
        {
            get
            {
                if (State.defaultProfile != null) return State.defaultProfile;
                CharacterGenerationProfile profile = CreateInstance<CharacterGenerationProfile>();
                profile.name = "Default Generation Profile";
                profile.hideFlags = HideFlags.HideAndDontSave;
                return State.defaultProfile = profile;
            }
        }

        void OnValidate()
        {
            maxAttempts = Mathf.Max(1, maxAttempts);
            if (autoHarmonies == null || autoHarmonies.Length == 0) autoHarmonies = new[] { PaletteHarmony.Analogous };
        }
    }
}
