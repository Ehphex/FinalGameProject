using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Everything one generator step works with: the look being built, the library, the profile, the random stream, the
    /// active rules and the locks. While parts are picked one slot after another, <see cref="IsDecided"/> tells a rule
    /// which slots already hold their final part (an undecided slot is empty, which does not mean "the original").
    /// Locked slots are decided before anything else; locked colours never change (<see cref="SetColor"/>).
    /// </summary>
    public sealed class GenerationContext
    {
        public CharacterLook Look { get; }
        public CharacterLibrary Library { get; }
        public CharacterGenerationProfile Profile { get; }
        public Random Random { get; }
        public IReadOnlyList<ICharacterRule> Rules { get; }
        /// <summary>What must not change (null = nothing is locked).</summary>
        public CharacterLocks Locks { get; }

        readonly bool[] _decided = new bool[CharacterSchema.SlotCount];

        /// <summary>Reused by <see cref="PartSelector.Pick"/> for every slot of this step (no static buffer).</summary>
        internal readonly List<PartSelector.Candidate> CandidateBuffer = new List<PartSelector.Candidate>();

        public GenerationContext(CharacterLook look, CharacterLibrary library, int seed, bool allDecided,
            CharacterLocks locks = null)
        {
            Look = look;
            Library = library;
            Profile = library != null ? library.Profile : CharacterGenerationProfile.Default;
            Random = new Random(seed);
            Rules = CharacterGenerator.RulesFor(Profile);
            Locks = locks;
            if (allDecided)
                for (int i = 0; i < _decided.Length; i++) _decided[i] = true;
        }

        public bool IsDecided(PartSlot slot) => _decided[(int)slot];

        public bool IsLocked(PartSlot slot) => Locks != null && Locks.IsLocked(slot);
        public bool IsLocked(CharacterRegion region) => Locks != null && Locks.IsLocked(region);

        /// <summary>The final part of a slot, or null if the slot holds the original or is not decided yet.</summary>
        public CharacterPart DecidedPart(PartSlot slot) => IsDecided(slot) ? Look.GetPart(slot) : null;

        /// <summary>Sets a colour unless it is locked (the random numbers are drawn either way: same seed, same rest).</summary>
        public void SetColor(CharacterRegion region, Color32 color)
        {
            if (!IsLocked(region)) Look.SetColor(region, color);
        }

        /// <summary>Changes a part after the pick (rules' AfterParts) unless the slot is locked. Returns true if it changed.</summary>
        public bool TrySetPart(PartSlot slot, CharacterPart part)
        {
            if (IsLocked(slot)) return false;
            Look.SetPart(slot, part);
            return true;
        }

        internal void Decide(PartSlot slot, CharacterPart part)
        {
            Look.SetPart(slot, part);
            _decided[(int)slot] = true;
        }

        internal void Undecide(PartSlot slot) => _decided[(int)slot] = false;
    }
}
