using System.Collections.Generic;

namespace PixelCharacterGenerator
{
    /// <summary>Picks the part of a slot: the library's chance, the part weights and every rule's weight multiplier.</summary>
    public static class PartSelector
    {
        internal struct Candidate
        {
            public CharacterPart part;
            public float weight;
        }

        /// <summary>Weight multiplier of all rules for a candidate (null = the original); 0 = forbidden.</summary>
        public static float RuleWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate)
        {
            float w = 1f;
            foreach (ICharacterRule rule in ctx.Rules)
            {
                w *= rule.PartWeight(ctx, slot, candidate);
                if (w <= 0f) return 0f;
            }
            return w;
        }

        /// <summary>
        /// A part for <paramref name="slot"/> or null (the original).
        /// <paramref name="forceChange"/>: the result differs from <paramref name="avoid"/> whenever possible.
        /// </summary>
        public static CharacterPart Pick(GenerationContext ctx, PartSlot slot, CharacterPart avoid = null, bool forceChange = false)
        {
            if (ctx.Library == null) return null;
            CharacterLibrary.SlotSettings settings = ctx.Library.GetSlot(slot);

            List<Candidate> candidates = ctx.CandidateBuffer;
            candidates.Clear();
            foreach (CharacterPart p in settings.parts)
            {
                if (p == null || p.weight <= 0 || p.slot != slot) continue;
                if (forceChange && CharacterLook.SamePart(p, avoid)) continue;
                float w = p.weight * RuleWeight(ctx, slot, p);
                if (w > 0f) candidates.Add(new Candidate { part = p, weight = w });
            }

            // may the slot keep the original? (not when a rule requires a part, nor when re-rolling away from the original)
            bool originalAllowed = !(forceChange && avoid == null) && RuleWeight(ctx, slot, null) > 0f;
            if (candidates.Count == 0) return null;
            if (originalAllowed && !GenRandom.Chance(ctx.Random, settings.chance)) return null;
            return GenRandom.PickWeighted(ctx.Random, candidates, c => c.weight).part;
        }
    }
}
