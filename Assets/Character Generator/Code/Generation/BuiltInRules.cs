using System.Collections.Generic;

namespace PixelCharacterGenerator
{
    /// <summary>Rules every profile uses: they implement the flags of <see cref="CharacterPart"/>.</summary>
    public static class BuiltInRules
    {
        public static readonly IReadOnlyList<ICharacterRule> All = new ICharacterRule[]
        {
            new PartCompatibilityRule(),
            new HiddenHairRule(),
            new MatchHairColorRule(),
            new FixedHatColorRule(),
        };
    }

    /// <summary><see cref="CharacterPart.incompatibleParts"/> / <see cref="CharacterPart.incompatibleTags"/>, both directions.</summary>
    public sealed class PartCompatibilityRule : ICharacterRule
    {
        public float PartWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate)
        {
            if (candidate == null) return 1f;
            foreach (PartSlot other in CharacterSchema.Slots)
            {
                if (other == slot) continue;
                if (!CharacterPart.Compatible(candidate, ctx.DecidedPart(other))) return 0f;
            }
            return 1f;
        }

        public void AfterParts(GenerationContext ctx) { }
        public void AfterColors(GenerationContext ctx) { }

        public void Validate(CharacterLook look, List<string> problems)
        {
            PartSlot[] slots = CharacterSchema.Slots;
            for (int i = 0; i < slots.Length; i++)
            for (int j = i + 1; j < slots.Length; j++)
            {
                CharacterPart a = look.GetPart(slots[i]), b = look.GetPart(slots[j]);
                if (!CharacterPart.Compatible(a, b)) problems.Add($"{a.Label} and {b.Label} are marked as incompatible.");
            }
        }
    }

    /// <summary>A hairstyle hidden under hats + a hat: usually drop the hat so the hairstyle shows (profile.showHiddenHairChance).</summary>
    public sealed class HiddenHairRule : ICharacterRule
    {
        public float PartWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate) => 1f;

        public void AfterParts(GenerationContext ctx)
        {
            if (ctx.Look.IsHidden(PartSlot.Hair) && GenRandom.Chance(ctx.Random, ctx.Profile.showHiddenHairChance))
                ctx.TrySetPart(PartSlot.Hat, null);
        }

        public void AfterColors(GenerationContext ctx) { }
        public void Validate(CharacterLook look, List<string> problems) { }
    }

    /// <summary><see cref="CharacterPart.matchHairColor"/>: the hat takes the hair colour (cat ears) + a pink inside.</summary>
    public sealed class MatchHairColorRule : ICharacterRule
    {
        public float PartWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate) => 1f;
        public void AfterParts(GenerationContext ctx) { }

        public void AfterColors(GenerationContext ctx)
        {
            CharacterPart hat = ctx.Look.GetPart(PartSlot.Hat);
            if (hat == null || !hat.matchHairColor) return;
            ctx.SetColor(CharacterRegion.Hat, ctx.Look.GetColor(CharacterRegion.Hair));
            ctx.SetColor(CharacterRegion.HatAccent, ctx.Profile.matchHairAccentColor);
        }

        public void Validate(CharacterLook look, List<string> problems) { }
    }

    /// <summary>
    /// <see cref="CharacterPart.fixedHatColor"/> / <see cref="CharacterPart.fixedHatAccentColor"/>: hats that only make
    /// sense in their own colours (a gold crown, a white chef's hat) keep them whatever colour scheme is rolled.
    /// </summary>
    public sealed class FixedHatColorRule : ICharacterRule
    {
        public float PartWeight(GenerationContext ctx, PartSlot slot, CharacterPart candidate) => 1f;
        public void AfterParts(GenerationContext ctx) { }

        public void AfterColors(GenerationContext ctx)
        {
            CharacterPart hat = ctx.Look.GetPart(PartSlot.Hat);
            if (hat == null) return;
            if (hat.fixedHatColor) ctx.SetColor(CharacterRegion.Hat, hat.hatColor);
            if (hat.fixedHatAccentColor) ctx.SetColor(CharacterRegion.HatAccent, hat.hatAccentColor);
        }

        public void Validate(CharacterLook look, List<string> problems) { }
    }
}
