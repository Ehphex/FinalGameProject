using System.Collections.Generic;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// A generation rule. The generator asks every rule (built-in ones first, then the profile's) at three points:
    /// <list type="bullet">
    /// <item><see cref="PartWeight"/> - while a slot is picked: multiplies the weight of a candidate (0 = forbidden).
    /// The candidate null is "the original" of the slot; giving it 0 forces a part.</item>
    /// <item><see cref="AfterParts"/> - once all parts are picked (generation of a whole look only).</item>
    /// <item><see cref="AfterColors"/> - after any colour change (generate, new palette, body colours, part change).</item>
    /// </list>
    /// <see cref="Validate"/> reports what a hand-made look breaks (shown in the character inspector).
    /// </summary>
    public interface ICharacterRule
    {
        float PartWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate);
        void AfterParts(GenerationContext ctx);
        void AfterColors(GenerationContext ctx);
        void Validate(CharacterLook look, List<string> problems);
    }

    /// <summary>
    /// Base of the rule assets designers add to a <see cref="CharacterGenerationProfile"/> (Create > Character Generator > Rules).
    /// Override only what the rule needs.
    /// </summary>
    public abstract class CharacterRule : ScriptableObject, ICharacterRule
    {
        [Tooltip("Off = the generator ignores this rule.")]
        public bool active = true;

        public virtual float PartWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate) => 1f;
        public virtual void AfterParts(GenerationContext ctx) { }
        public virtual void AfterColors(GenerationContext ctx) { }
        public virtual void Validate(CharacterLook look, List<string> problems) { }
    }
}
