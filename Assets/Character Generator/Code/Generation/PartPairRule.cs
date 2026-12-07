using System.Collections.Generic;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// "When the character has part A, then part B is ..." - forbidden, required or more likely.
    /// Examples: a sun hat requires shorts; overalls forbid the hoodie; a beanie prefers the long hair.
    /// </summary>
    [CreateAssetMenu(menuName = "Character Generator/Rules/Part Pair", fileName = "Part Pair Rule", order = 30)]
    public class PartPairRule : CharacterRule
    {
        public enum Mode
        {
            [Tooltip("A and B are never generated together.")] Forbid,
            [Tooltip("With A, the slot of B always gets B.")] Require,
            [Tooltip("With A, B is Multiplier times more likely.")] Prefer,
        }

        [BoxFoldout("Rule", SoftColor.Coral)] public CharacterPart when;
        [BoxFoldout] public Mode mode = Mode.Prefer;
        [BoxFoldout] public CharacterPart then;
        [Tooltip("Prefer only: weight multiplier of B when A is worn.")]
        [Min(0f)] public float multiplier = 3f;

        bool Valid => active && when != null && then != null && when.slot != then.slot;

        static bool Has(GenerationContext ctx, CharacterPart p) =>
            ctx.IsDecided(p.slot) && CharacterLook.SamePart(ctx.Look.GetPart(p.slot), p);

        public override float PartWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate)
        {
            if (!Valid) return 1f;
            bool isWhen = CharacterLook.SamePart(candidate, when);
            bool isThen = CharacterLook.SamePart(candidate, then);
            switch (mode)
            {
                case Mode.Forbid:
                    if (isThen && Has(ctx, when)) return 0f;
                    if (isWhen && Has(ctx, then)) return 0f;
                    return 1f;
                case Mode.Require:
                    // A already worn: the slot of B takes B and nothing else (not even the original)
                    if (slot == then.slot && Has(ctx, when)) return isThen ? 1f : 0f;
                    // B's slot already holds something else: A can't be picked
                    if (isWhen && ctx.IsDecided(then.slot) && !Has(ctx, then)) return 0f;
                    return 1f;
                default:
                    return isThen && Has(ctx, when) ? multiplier : 1f;
            }
        }

        public override void Validate(CharacterLook look, List<string> problems)
        {
            if (!Valid) return;
            bool hasWhen = CharacterLook.SamePart(look.GetPart(when.slot), when);
            bool hasThen = CharacterLook.SamePart(look.GetPart(then.slot), then);
            if (mode == Mode.Forbid && hasWhen && hasThen) problems.Add($"Rule '{name}': {when.Label} forbids {then.Label}.");
            if (mode == Mode.Require && hasWhen && !hasThen) problems.Add($"Rule '{name}': {when.Label} requires {then.Label}.");
        }
    }
}
