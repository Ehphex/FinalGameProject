using System.Collections.Generic;

namespace PixelCharacterGenerator
{
    /// <summary>Picks a name from the profile, deterministic per seed, never one that is already taken.</summary>
    public static class NameGenerator
    {
        const int NameSalt = 7919;

        /// <summary>
        /// A free name: a random one from the list, else the next free one in the list, else "Name 2", "Name 3"...
        /// </summary>
        public static string Pick(CharacterGenerationProfile profile, int seed, ICollection<string> taken = null)
        {
            List<string> names = profile != null ? profile.names : null;
            var r = new System.Random(GenRandom.MixSeed(seed, NameSalt));
            string first = names != null && names.Count > 0 ? names[r.Next(names.Count)] : "Character";
            if (taken == null || taken.Count == 0) return first;

            // O(1) lookups even when the caller passes a List
            ICollection<string> set = taken is ISet<string> ? taken : new HashSet<string>(taken);
            if (!set.Contains(first)) return first;

            if (names != null && names.Count > 0)
            {
                int start = names.IndexOf(first);
                for (int i = 1; i < names.Count; i++)
                {
                    string candidate = names[(start + i) % names.Count];
                    if (!string.IsNullOrEmpty(candidate) && !set.Contains(candidate)) return candidate;
                }
            }

            for (int n = 2; ; n++)
            {
                string candidate = $"{first} {n}";
                if (!set.Contains(candidate)) return candidate;
            }
        }
    }
}
