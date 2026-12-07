using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Changes the chance of every part with a tag, optionally only while another picked part has a condition tag.
    /// Examples: "winter" parts x3 (a seasonal event); with a "formal" top, "sporty" pants x0 (forbidden).
    /// </summary>
    [CreateAssetMenu(menuName = "Character Generator/Rules/Tag Weight", fileName = "Tag Weight Rule", order = 31)]
    public class TagWeightRule : CharacterRule
    {
        [Tooltip("Parts with this tag get their weight multiplied.")]
        [BoxFoldout("Tags", SoftColor.Coral)] public string targetTag;
        [Tooltip("Optional: apply only while another picked part has this tag (empty = always).")]
        [BoxFoldout] public string whenTag;
        [Tooltip("0 = never, 1 = unchanged, 3 = three times as likely.")]
        [Min(0f)] public float multiplier = 2f;

        public override float PartWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate)
        {
            if (!active || candidate == null || string.IsNullOrEmpty(targetTag) || !candidate.HasTag(targetTag)) return 1f;
            if (!string.IsNullOrEmpty(whenTag))
            {
                bool found = false;
                foreach (PartSlot other in CharacterSchema.Slots)
                {
                    if (other == slot) continue;
                    CharacterPart p = ctx.DecidedPart(other);
                    if (p != null && p.HasTag(whenTag)) { found = true; break; }
                }
                if (!found) return 1f;
            }
            return multiplier;
        }
    }
}
