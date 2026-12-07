using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Everything the generator works with: the base sheets, all parts (one <see cref="SlotSettings"/> per
    /// <see cref="PartSlot"/>) and the generation profile. Kept up to date automatically by
    /// CharacterAssetSetup.Rebuild (every PNG in Art/Parts/&lt;Slot&gt;).
    /// </summary>
    [CreateAssetMenu(menuName = "Character Generator/Character Library", fileName = "CharacterLibrary", order = 12)]
    public class CharacterLibrary : ScriptableObject, ISerializationCallbackReceiver
    {
        /// <summary>The parts of one slot and how often the generator uses one of them.</summary>
        [Serializable]
        public class SlotSettings
        {
            public PartSlot slot;
            [Tooltip("Chance of a part (otherwise the original).")]
            [Range(0f, 1f)] public float chance = 0.5f;
            public List<CharacterPart> parts = new List<CharacterPart>();

            public SlotSettings() { } // for the serializer

            public SlotSettings(PartSlot slot, float chance = 0.5f)
            {
                this.slot = slot;
                this.chance = chance;
            }
        }

        [Tooltip("The character in its original colours (Art/Character.png) - editor thumbnails / portraits.")]
        [BoxFoldout("Sheets and materials", SoftColor.Sky)] public Texture2D colorSheet;
        [Tooltip("What every pixel of the body is (Art/CharacterMask.png, sliced into the frame sprites).")]
        [BoxFoldout] public Texture2D maskSheet;
        [Tooltip("Only the fixed-colour pixels: ground shadow, hearts, flashes, ghost (Art/CharacterFixed.png, sliced).")]
        [BoxFoldout] public Texture2D fixedSheet;
        [Tooltip("Only the translucent ground shadow (Art/CharacterShadow.png, sliced): its own layer, so a view can hide it.")]
        [BoxFoldout] public Texture2D shadowSheet;
        [Tooltip("The original hair (Art/CharacterHair.png, sliced). The body is bald: this is drawn when a character has no " +
                 "hairstyle part, or wears a hat over a hairstyle that hides under hats.")]
        [BoxFoldout] public Texture2D hairSheet;
        [Tooltip("Shared material with the \"Character Generator/Character Palette\" shader.")]
        [BoxFoldout] public Material paletteMaterial;
        [Tooltip("Plain unlit sprite material for the fixed-colour layer (URP Sprite-Unlit-Default).")]
        [BoxFoldout] public Material fixedMaterial;

        [Tooltip("Swatches, names, uniqueness and rules of the generator. Empty = the built-in defaults.")]
        [BoxFoldout] public CharacterGenerationProfile profile;

        /// <summary>Frame sprites of <see cref="maskSheet"/> / <see cref="fixedSheet"/> (index = CharacterSheet.Index).</summary>
        [HideInInspector] public Sprite[] bodySprites = new Sprite[0];
        [HideInInspector] public Sprite[] fixedSprites = new Sprite[0];
        [HideInInspector] public Sprite[] shadowSprites = new Sprite[0];
        [HideInInspector] public Sprite[] hairSprites = new Sprite[0];

        [Header("Parts")]
        [SerializeField] List<SlotSettings> slots = new List<SlotSettings>();

        [Header("Colours")]
        [Tooltip("Off = every character keeps the skin tone of the original art.")]
        public bool varySkin;
        [Tooltip("Chance of a fantasy hair colour (pink, blue, mint, lavender).")]
        [Range(0f, 1f)] public float fantasyHairChance = 0.08f;

        [NonSerialized] bool _upgraded;

        /// <summary>True if the library was loaded from the old format: save the asset to store the new one.</summary>
        public bool NeedsSave => _upgraded;

        public void MarkSaved() => _upgraded = false;

        /// <summary>The profile to generate with (never null).</summary>
        public CharacterGenerationProfile Profile => profile != null ? profile : CharacterGenerationProfile.Default;

        public Sprite GetBodySprite(CharacterAnim anim, CharacterDirection dir, int frame) => Get(bodySprites, anim, dir, frame);
        public Sprite GetFixedSprite(CharacterAnim anim, CharacterDirection dir, int frame) => Get(fixedSprites, anim, dir, frame);
        public Sprite GetShadowSprite(CharacterAnim anim, CharacterDirection dir, int frame) => Get(shadowSprites, anim, dir, frame);
        /// <summary>The original hair of a frame (drawn in the Hair layer when the look shows no hairstyle part).</summary>
        public Sprite GetBaseHairSprite(CharacterAnim anim, CharacterDirection dir, int frame) => Get(hairSprites, anim, dir, frame);

        static Sprite Get(Sprite[] list, CharacterAnim anim, CharacterDirection dir, int frame)
        {
            int i = CharacterSheet.Index(anim, dir, frame);
            return list != null && i >= 0 && i < list.Length ? list[i] : null;
        }

        /// <summary>Settings of a slot (created if missing).</summary>
        public SlotSettings GetSlot(PartSlot slot)
        {
            EnsureSlots();
            foreach (SlotSettings s in slots)
                if (s.slot == slot) return s;
            return null; // unreachable after EnsureSlots
        }

        public List<CharacterPart> GetList(PartSlot slot) => GetSlot(slot).parts;

        public float Chance(PartSlot slot) => GetSlot(slot).chance;

        /// <summary>Every part of every slot.</summary>
        public IEnumerable<CharacterPart> AllParts()
        {
            EnsureSlots();
            foreach (SlotSettings s in slots)
            foreach (CharacterPart p in s.parts)
                if (p != null) yield return p;
        }

        /// <summary>One entry per slot, in enum order; removes duplicates / slots that no longer exist.</summary>
        void EnsureSlots()
        {
            slots ??= new List<SlotSettings>();
            if (slots.Count == CharacterSchema.SlotCount)
            {
                bool ok = true;
                for (int i = 0; i < slots.Count && ok; i++) ok = slots[i] != null && slots[i].slot == CharacterSchema.Slots[i];
                if (ok) return;
            }
            var ordered = new List<SlotSettings>(CharacterSchema.SlotCount);
            foreach (PartSlot slot in CharacterSchema.Slots)
            {
                SlotSettings found = slots.Find(s => s != null && s.slot == slot) ?? new SlotSettings(slot);
                found.parts ??= new List<CharacterPart>();
                ordered.Add(found);
            }
            slots = ordered;
        }

        void OnValidate() => EnsureSlots();

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            if (slots == null || slots.Count == 0) UpgradeLegacy();
            EnsureSlots();
        }

        // ---- format 1 (one list + one chance field per slot), read once and cleared.
        [SerializeField, HideInInspector, FormerlySerializedAs("hats")] List<CharacterPart> legacyHats;
        [SerializeField, HideInInspector, FormerlySerializedAs("hairStyles")] List<CharacterPart> legacyHair;
        [SerializeField, HideInInspector, FormerlySerializedAs("eyeStyles")] List<CharacterPart> legacyEyes;
        [SerializeField, HideInInspector, FormerlySerializedAs("tops")] List<CharacterPart> legacyTops;
        [SerializeField, HideInInspector, FormerlySerializedAs("pants")] List<CharacterPart> legacyPants;
        [SerializeField, HideInInspector, FormerlySerializedAs("hatChance")] float legacyHatChance = -1f;
        [SerializeField, HideInInspector, FormerlySerializedAs("hairChance")] float legacyHairChance = -1f;
        [SerializeField, HideInInspector, FormerlySerializedAs("eyesChance")] float legacyEyesChance = -1f;
        [SerializeField, HideInInspector, FormerlySerializedAs("topChance")] float legacyTopChance = -1f;
        [SerializeField, HideInInspector, FormerlySerializedAs("pantsChance")] float legacyPantsChance = -1f;

        void UpgradeLegacy()
        {
            bool any = legacyHats != null || legacyHair != null || legacyEyes != null || legacyTops != null ||
                       legacyPants != null || legacyHatChance >= 0f;
            slots = new List<SlotSettings>();
            void Add(PartSlot slot, List<CharacterPart> list, float chance, float fallback)
            {
                var s = new SlotSettings(slot, chance >= 0f ? chance : fallback);
                if (list != null) s.parts.AddRange(list);
                slots.Add(s);
            }
            // the defaults are those of format 1, so a brand-new library behaves like before
            Add(PartSlot.Hat, legacyHats, legacyHatChance, 0.55f);
            Add(PartSlot.Hair, legacyHair, legacyHairChance, 0.6f);
            Add(PartSlot.Eyes, legacyEyes, legacyEyesChance, 0.5f);
            Add(PartSlot.Top, legacyTops, legacyTopChance, 0.6f);
            Add(PartSlot.Pants, legacyPants, legacyPantsChance, 0.5f);

            legacyHats = legacyHair = legacyEyes = legacyTops = legacyPants = null;
            legacyHatChance = legacyHairChance = legacyEyesChance = legacyTopChance = legacyPantsChance = -1f;
            _upgraded = any;
        }
    }
}
