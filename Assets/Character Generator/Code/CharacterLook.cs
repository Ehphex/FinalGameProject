using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// How a character looks: the colour of every region + the chosen parts. The body, face and proportions always
    /// stay those of the original art; the defaults reproduce it exactly.
    /// Parts and colours are stored per slot / region (see <see cref="CharacterSchema"/>), so a new slot or region needs
    /// no change here. Every change through <see cref="SetPart"/> / <see cref="SetColor"/> bumps <see cref="Revision"/>,
    /// which views use to refresh themselves.
    /// </summary>
    [Serializable]
    public class CharacterLook : ISerializationCallbackReceiver
    {
        [Tooltip("Seed the look was generated from.")]
        public int seed;
        [Tooltip("Colour scheme used for the clothes (info).")]
        public PaletteHarmony harmony;
        [Tooltip("Version of the generator that made this look (the same seed can give another look in another version).")]
        public int generatorVersion;

        [Tooltip("Part per slot (index = PartSlot). Empty = the original.")]
        [SerializeField] CharacterPart[] parts = new CharacterPart[CharacterSchema.SlotCount];
        [Tooltip("Colour per region (index = CharacterSchema.ColorIndex).")]
        [SerializeField] Color32[] colors = CharacterSchema.CreateDefaultColors();

        [NonSerialized] int _revision;
        [NonSerialized] bool _upgraded;

        /// <summary>Changes on every edit (and after undo / load). Compare with a stored value to know if something changed.</summary>
        public int Revision => _revision;

        /// <summary>True if the look was loaded from the old format (named fields): save the asset to store the new one.</summary>
        public bool NeedsSave => _upgraded;

        public void MarkSaved() => _upgraded = false;

        // ================================================================= parts

        public CharacterPart GetPart(PartSlot slot)
        {
            int i = (int)slot;
            return parts != null && i >= 0 && i < parts.Length ? parts[i] : null;
        }

        public void SetPart(PartSlot slot, CharacterPart part)
        {
            EnsureArrays();
            int i = (int)slot;
            if (i < 0 || i >= parts.Length) return;
            parts[i] = part;
            _revision++;
        }

        /// <summary>True if the part of this slot is not drawn (a hairstyle hidden under a hat).</summary>
        public bool IsHidden(PartSlot slot)
        {
            CharacterPart part = GetPart(slot);
            return part != null && slot == PartSlot.Hair && part.hiddenUnderHat && GetPart(PartSlot.Hat) != null;
        }

        /// <summary>The part of a slot if it is drawn, null otherwise (see <see cref="IsHidden"/>).</summary>
        public CharacterPart GetVisiblePart(PartSlot slot) => IsHidden(slot) ? null : GetPart(slot);

        /// <summary>
        /// True if the hat covers the whole head (<see cref="CharacterPart.hidesHair"/>): no hair is drawn, not even the
        /// original one.
        /// </summary>
        public bool HairCoveredByHat
        {
            get
            {
                CharacterPart hat = GetPart(PartSlot.Hat);
                return hat != null && hat.hidesHair;
            }
        }

        /// <summary>
        /// True if the visible hairstyle is drawn above the eye styles (<see cref="CharacterPart.overEyes"/>: a fringe that
        /// hides an eye) - the layers use <see cref="CharacterSchema.DrawOrderHairOverEyes"/> then.
        /// </summary>
        public bool HairOverEyes
        {
            get
            {
                if (HairCoveredByHat) return false;
                CharacterPart hair = GetVisiblePart(PartSlot.Hair);
                return hair != null && hair.overEyes;
            }
        }

        /// <summary>The draw order of this look's layers (the hair goes above the eyes for a fringe that hides an eye).</summary>
        public PartSlot[] DrawOrder => HairOverEyes ? CharacterSchema.DrawOrderHairOverEyes : CharacterSchema.DrawOrder;

        /// <summary>
        /// Pixels the hat is drawn higher (negative: lower) than in its sheet: the hat's own
        /// <see cref="CharacterPart.hatOffset"/> plus the <see cref="CharacterPart.hatLift"/> of the visible hairstyle
        /// (a hat sits on voluminous hair). 0 without a hat.
        /// </summary>
        public int HatLift
        {
            get
            {
                CharacterPart hat = GetPart(PartSlot.Hat);
                if (hat == null) return 0;
                int lift = hat.hatOffset;
                CharacterPart hair = hat.hidesHair ? null : GetVisiblePart(PartSlot.Hair);
                if (hair != null) lift += hair.hatLift;
                return Mathf.Max(0, hat.sheetLift) + Mathf.Clamp(lift, -1, CharacterPart.MaxHatLift);
            }
        }

        // ================================================================= colours

        public Color32 GetColor(CharacterRegion region)
        {
            int i = CharacterSchema.ColorIndex(region);
            if (i < 0) return new Color32(255, 0, 255, 255);
            return colors != null && i < colors.Length ? colors[i] : CharacterSchema.DefaultColor(region);
        }

        public void SetColor(CharacterRegion region, Color32 c)
        {
            int i = CharacterSchema.ColorIndex(region);
            if (i < 0) return;
            EnsureArrays();
            c.a = 255;
            colors[i] = c;
            _revision++;
        }

        // ================================================================= copy / identity

        /// <summary>A deep copy (own arrays; the parts themselves are shared assets).</summary>
        public CharacterLook Clone()
        {
            var copy = (CharacterLook)MemberwiseClone();
            copy.parts = parts != null ? (CharacterPart[])parts.Clone() : new CharacterPart[CharacterSchema.SlotCount];
            copy.colors = colors != null ? (Color32[])colors.Clone() : CharacterSchema.CreateDefaultColors();
            copy._revision = 0;
            copy._upgraded = false;
            return copy;
        }

        /// <summary>Stable 8-digit hex hash of the parts and colours (FNV-1a) - the same look always gives the same id.</summary>
        public string Hash()
        {
            uint h = 2166136261u;
            void Mix(uint v) { unchecked { h = (h ^ v) * 16777619u; } }
            void MixString(string s)
            {
                if (s == null) { Mix(0); return; }
                foreach (char c in s) Mix(c);
                Mix(255);
            }
            void MixColor(Color32 c) { Mix(c.r); Mix(c.g); Mix(c.b); }

            foreach (PartSlot slot in CharacterSchema.Slots)
            {
                CharacterPart part = GetPart(slot);
                MixString(part != null ? part.Key : null);
            }
            foreach (CharacterRegion region in CharacterSchema.ColorRegions)
                MixColor(GetColor(region));
            return $"chr_{h:x8}";
        }

        /// <summary>Same part? Compared by id (stable across duplicated / re-imported assets), by reference if there is no id.</summary>
        public static bool SamePart(CharacterPart a, CharacterPart b)
        {
            if (a == b) return true;
            if (a == null || b == null) return false;
            return !string.IsNullOrEmpty(a.id) && a.id == b.id && a.slot == b.slot;
        }

        /// <summary>
        /// "How different do these two characters look", 0 = identical. Weights come from the profile
        /// (null = <see cref="CharacterGenerationProfile.Default"/>).
        /// </summary>
        public static float Difference(CharacterLook a, CharacterLook b, CharacterGenerationProfile profile = null)
        {
            if (a == null || b == null) return float.MaxValue;
            if (profile == null) profile = CharacterGenerationProfile.Default;
            float d = 0f;
            foreach (CharacterGenerationProfile.SlotWeight w in profile.partDifference)
                if (!SamePart(a.GetPart(w.slot), b.GetPart(w.slot))) d += w.weight;
            foreach (CharacterGenerationProfile.ColorWeight w in profile.colorDifference)
            {
                if (w.onlyIfBothHavePart && (a.GetPart(w.partSlot) == null || b.GetPart(w.partSlot) == null)) continue;
                d += ColorMath.Distance(a.GetColor(w.region), b.GetColor(w.region)) * w.weight;
            }
            return d;
        }

        // ================================================================= serialization

        void EnsureArrays()
        {
            if (parts == null || parts.Length != CharacterSchema.SlotCount)
            {
                var resized = new CharacterPart[CharacterSchema.SlotCount];
                if (parts != null) Array.Copy(parts, resized, Mathf.Min(parts.Length, resized.Length));
                parts = resized;
            }
            if (colors == null || colors.Length != CharacterSchema.ColorCount)
            {
                Color32[] resized = CharacterSchema.CreateDefaultColors();
                if (colors != null) Array.Copy(colors, resized, Mathf.Min(colors.Length, resized.Length));
                colors = resized;
            }
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            if (HasLegacyData()) UpgradeLegacy();
            EnsureArrays(); // a slot / region was added since the asset was saved
            _revision++;
        }

        // ---- format 1 (named fields), read once and cleared. Remove once every asset was saved in the new format.
        // Old assets always have an opaque skin colour; the cleared / new state is all zero.
        [SerializeField, HideInInspector, FormerlySerializedAs("hat")] CharacterPart legacyHat;
        [SerializeField, HideInInspector, FormerlySerializedAs("hair")] CharacterPart legacyHair;
        [SerializeField, HideInInspector, FormerlySerializedAs("eyes")] CharacterPart legacyEyes;
        [SerializeField, HideInInspector, FormerlySerializedAs("top")] CharacterPart legacyTop;
        [SerializeField, HideInInspector, FormerlySerializedAs("pants")] CharacterPart legacyPants;
        [SerializeField, HideInInspector, FormerlySerializedAs("skinColor")] Color32 legacySkin;
        [SerializeField, HideInInspector, FormerlySerializedAs("eyeColor")] Color32 legacyEye;
        [SerializeField, HideInInspector, FormerlySerializedAs("hairColor")] Color32 legacyHairColor;
        [SerializeField, HideInInspector, FormerlySerializedAs("topColor")] Color32 legacyTopColor;
        [SerializeField, HideInInspector, FormerlySerializedAs("shirtColor")] Color32 legacyShirt;
        [SerializeField, HideInInspector, FormerlySerializedAs("pantsColor")] Color32 legacyPantsColor;
        [SerializeField, HideInInspector, FormerlySerializedAs("shoesColor")] Color32 legacyShoes;
        [SerializeField, HideInInspector, FormerlySerializedAs("hatColor")] Color32 legacyHatColor;
        [SerializeField, HideInInspector, FormerlySerializedAs("hatAccentColor")] Color32 legacyHatAccent;
        [SerializeField, HideInInspector, FormerlySerializedAs("accentColor")] Color32 legacyAccent;

        // (no UnityEngine.Object comparisons here: OnAfterDeserialize may run off the main thread)
        bool HasLegacyData() => legacySkin.a != 0;

        void UpgradeLegacy()
        {
            parts = new CharacterPart[CharacterSchema.SlotCount];
            parts[(int)PartSlot.Hat] = legacyHat;
            parts[(int)PartSlot.Hair] = legacyHair;
            parts[(int)PartSlot.Eyes] = legacyEyes;
            parts[(int)PartSlot.Top] = legacyTop;
            parts[(int)PartSlot.Pants] = legacyPants;

            colors = CharacterSchema.CreateDefaultColors();
            void Put(CharacterRegion r, Color32 c) { c.a = 255; colors[CharacterSchema.ColorIndex(r)] = c; }
            Put(CharacterRegion.Skin, legacySkin);
            Put(CharacterRegion.Eyes, legacyEye);
            Put(CharacterRegion.Hair, legacyHairColor);
            Put(CharacterRegion.Top, legacyTopColor);
            Put(CharacterRegion.Shirt, legacyShirt);
            Put(CharacterRegion.Pants, legacyPantsColor);
            Put(CharacterRegion.Shoes, legacyShoes);
            Put(CharacterRegion.Hat, legacyHatColor);
            Put(CharacterRegion.HatAccent, legacyHatAccent);
            Put(CharacterRegion.Accent, legacyAccent);
            if (generatorVersion == 0) generatorVersion = 1;

            legacyHat = legacyHair = legacyEyes = legacyTop = legacyPants = null;
            legacySkin = legacyEye = legacyHairColor = legacyTopColor = legacyShirt = legacyPantsColor =
                legacyShoes = legacyHatColor = legacyHatAccent = legacyAccent = default;
            _upgraded = true;
        }
    }
}
