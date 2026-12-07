using System.Collections.Generic;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Procedural character generator - the entry point. Fully deterministic: the same seed + library + profile gives
    /// the same character (within one <see cref="Version"/>). The body, face and proportions never change - the
    /// generator picks parts (<see cref="PartSelector"/>, with the rules), a harmonious colour scheme
    /// (<see cref="PaletteGenerator"/>) and a name (<see cref="NameGenerator"/>), and makes sure the character differs
    /// from the existing ones. All data (swatches, names, thresholds, rules) lives in the library's
    /// <see cref="CharacterGenerationProfile"/>.
    /// </summary>
    public static class CharacterGenerator
    {
        /// <summary>
        /// Version of the generation algorithm, stored in every generated look. Bump it whenever a change makes the same
        /// seed give another look (different random calls, swatches...), so code relying on seeds can tell.
        /// </summary>
        public const int Version = 2;

        /// <summary>Every part slot (same as <see cref="CharacterSchema.Slots"/>).</summary>
        public static PartSlot[] Slots => CharacterSchema.Slots;

        /// <summary>Outcome of <see cref="Generate"/>.</summary>
        public struct Result
        {
            /// <summary>True if the look differs enough from every existing one.</summary>
            public bool unique;
            /// <summary>Difference to the most similar existing look (float.MaxValue if there are none).</summary>
            public float difference;
            /// <summary>Candidates generated.</summary>
            public int attempts;
        }

        // ================================================================= API

        /// <summary>
        /// Fills <paramref name="target"/> with a generated character whose look differs from every look in
        /// <paramref name="existing"/> by at least the profile's minDifference. If no candidate does within
        /// maxAttempts, the most different one is used and <see cref="Result.unique"/> is false.
        /// Whatever <see cref="CharacterData.locks"/> locks (parts, colours, the name) is kept from the current look.
        /// </summary>
        public static Result Generate(CharacterData target, CharacterLibrary library, int seed,
            IEnumerable<CharacterLook> existing = null, ICollection<string> takenNames = null,
            PaletteHarmony harmony = PaletteHarmony.Auto)
        {
            CharacterGenerationProfile profile = ProfileOf(library);
            var others = new List<CharacterLook>();
            if (existing != null)
                foreach (CharacterLook l in existing)
                    if (l != null) others.Add(l);

            CharacterLook keep = target.look;
            CharacterLocks locks = keep != null && target.locks != null && target.locks.Any ? target.locks : null;

            var result = new Result { difference = -1f };
            CharacterLook best = null;
            for (int attempt = 0; attempt < profile.maxAttempts; attempt++)
            {
                int s = attempt == 0 ? seed : GenRandom.MixSeed(seed, attempt);
                CharacterLook candidate = GenerateLook(library, s, harmony, keep, locks);
                result.attempts = attempt + 1;
                // the candidate is only interesting if it beats the best so far: stop comparing as soon as it can't
                float min = MinDifference(candidate, others, profile, result.difference);
                if (min > result.difference) { result.difference = min; best = candidate; }
                if (min >= profile.minDifference) break;
            }
            result.unique = result.difference >= profile.minDifference;

            target.look = best;
            if (locks == null || !locks.name || string.IsNullOrEmpty(target.characterName))
                target.characterName = NameGenerator.Pick(profile, best.seed, takenNames);
            target.RefreshId();
            target.NotifyChanged();
            return result;
        }

        /// <summary>
        /// A look for a single seed (no uniqueness check). With <paramref name="locks"/>, the locked parts and colours of
        /// <paramref name="keep"/> are taken over first, so the rules and the colour scheme build around them.
        /// </summary>
        public static CharacterLook GenerateLook(CharacterLibrary library, int seed, PaletteHarmony harmony = PaletteHarmony.Auto,
            CharacterLook keep = null, CharacterLocks locks = null)
        {
            var look = new CharacterLook { seed = seed, generatorVersion = Version };
            if (keep == null) locks = null;
            var ctx = new GenerationContext(look, library, seed, false, locks);
            if (locks != null)
            {
                foreach (PartSlot slot in CharacterSchema.Slots)
                    if (locks.IsLocked(slot)) ctx.Decide(slot, keep.GetPart(slot));
                foreach (CharacterRegion region in CharacterSchema.ColorRegions)
                    if (locks.IsLocked(region)) look.SetColor(region, keep.GetColor(region));
            }
            foreach (PartSlot slot in CharacterSchema.Slots)
                if (!ctx.IsDecided(slot)) ctx.Decide(slot, PartSelector.Pick(ctx, slot));
            foreach (ICharacterRule rule in ctx.Rules) rule.AfterParts(ctx);

            PaletteGenerator.RollBody(ctx);
            PaletteGenerator.ApplyHarmony(ctx, harmony, true);
            AfterColors(ctx);
            return look;
        }

        /// <summary>The 🎲 of one slot: a different part (or the original) - hats get matching colours. Locked slot: nothing.</summary>
        public static void RollSlot(CharacterLook look, PartSlot slot, int seed, CharacterLibrary library,
            CharacterLocks locks = null)
        {
            if (locks != null && locks.IsLocked(slot)) return;
            var ctx = new GenerationContext(look, library, seed, true, locks);
            CharacterPart current = look.GetPart(slot);
            ctx.Undecide(slot);
            CharacterPart part = PartSelector.Pick(ctx, slot, current, true);
            ctx.Decide(slot, part);
            if (slot == PartSlot.Hat && part != null) PaletteGenerator.RollHatColors(ctx);
            AfterColors(ctx);
        }

        /// <summary>New natural skin / eye / hair colours (skin only if the library allows it). Locked colours stay.</summary>
        public static void RollBodyColors(CharacterLook look, int seed, CharacterLibrary library, CharacterLocks locks = null)
        {
            var ctx = new GenerationContext(look, library, seed, true, locks);
            PaletteGenerator.RollBody(ctx);
            AfterColors(ctx);
        }

        /// <summary>New clothes / hat colours from a colour scheme. Returns the scheme used (Auto resolved). Locked colours stay.</summary>
        /// <param name="newBaseHue">True = a fresh main colour; false = keep the current top colour as the base.</param>
        public static PaletteHarmony ApplyHarmony(CharacterLook look, PaletteHarmony harmony, int seed, bool newBaseHue,
            CharacterLibrary library = null, CharacterLocks locks = null)
        {
            var ctx = new GenerationContext(look, library, seed, true, locks);
            PaletteHarmony used = PaletteGenerator.ApplyHarmony(ctx, harmony, newBaseHue);
            AfterColors(ctx);
            return used;
        }

        /// <summary>
        /// Re-applies the colour rules after a hand-made change (a part picked in the editor / by code): e.g. a hat
        /// painted in the hair colour follows the hair.
        /// </summary>
        public static void ApplyRules(CharacterLook look, CharacterLibrary library, CharacterLocks locks = null)
        {
            if (look == null) return;
            AfterColors(new GenerationContext(look, library, GenRandom.MixSeed(look.seed, look.Revision), true, locks));
        }

        /// <summary>
        /// Why <paramref name="part"/> can't go into <paramref name="slot"/> of <paramref name="look"/> (incompatible parts,
        /// rule violations), null if it fits. The editor marks such options in the part picker and skips them with ◀ ▶.
        /// </summary>
        public static string Incompatibility(CharacterLook look, PartSlot slot, CharacterPart part, CharacterLibrary library)
        {
            if (look == null || part == null) return null;
            // what the rest of the look already breaks without this slot does not count against the candidate
            CharacterLook test = look.Clone();
            test.SetPart(slot, null);
            List<string> without = FindProblems(test, library);
            test.SetPart(slot, part);
            List<string> after = FindProblems(test, library);
            after.RemoveAll(without.Contains);
            return after.Count > 0 ? string.Join("\n", after) : null;
        }

        /// <summary>What a look breaks (incompatible parts, rule violations) - empty if nothing.</summary>
        public static List<string> FindProblems(CharacterLook look, CharacterLibrary library)
        {
            var problems = new List<string>();
            if (look == null) return problems;
            foreach (ICharacterRule rule in RulesFor(ProfileOf(library))) rule.Validate(look, problems);
            return problems;
        }

        /// <summary>Swatches of a scheme around a colour (for the editor).</summary>
        public static Color[] SchemePreview(PaletteHarmony harmony, Color main) => PaletteGenerator.SchemePreview(harmony, main);

        /// <summary>The three hues of a scheme: main (top), second (pants / hat), pop (details).</summary>
        public static float[] SchemeHues(PaletteHarmony harmony, float hue) => PaletteGenerator.SchemeHues(harmony, hue);

        /// <summary>"How different do these looks look" with the library's weights.</summary>
        public static float Difference(CharacterLook a, CharacterLook b, CharacterLibrary library) =>
            CharacterLook.Difference(a, b, ProfileOf(library));

        /// <summary>The uniqueness threshold of the library's profile.</summary>
        public static float MinDifference(CharacterLibrary library) => ProfileOf(library).minDifference;

        public static int MixSeed(int seed, int salt) => GenRandom.MixSeed(seed, salt);

        /// <summary>A fresh random seed (for the Generate button / runtime spawns).</summary>
        public static int NewSeed() => GenRandom.NewSeed();

        // ================================================================= internals

        public static CharacterGenerationProfile ProfileOf(CharacterLibrary library) =>
            library != null ? library.Profile : CharacterGenerationProfile.Default;

        /// <summary>The built-in rules followed by the active rules of the profile.</summary>
        public static IReadOnlyList<ICharacterRule> RulesFor(CharacterGenerationProfile profile)
        {
            if (profile == null || profile.rules == null || profile.rules.Count == 0) return BuiltInRules.All;
            var rules = new List<ICharacterRule>(BuiltInRules.All);
            foreach (CharacterRule rule in profile.rules)
                if (rule != null && rule.active) rules.Add(rule);
            return rules;
        }

        static void AfterColors(GenerationContext ctx)
        {
            foreach (ICharacterRule rule in ctx.Rules) rule.AfterColors(ctx);
        }

        /// <summary>
        /// The smallest difference between <paramref name="candidate"/> and <paramref name="others"/>. Stops early (and
        /// returns a value &lt;= <paramref name="giveUpAt"/>) as soon as the candidate can't beat that value.
        /// </summary>
        static float MinDifference(CharacterLook candidate, List<CharacterLook> others, CharacterGenerationProfile profile,
            float giveUpAt)
        {
            float min = float.MaxValue;
            for (int i = 0; i < others.Count; i++)
            {
                float d = CharacterLook.Difference(candidate, others[i], profile);
                if (d < min)
                {
                    min = d;
                    if (min <= giveUpAt) break;
                }
            }
            return min;
        }
    }
}
