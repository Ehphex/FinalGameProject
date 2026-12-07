using System;
using System.Collections.Generic;
using UnityEditor;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Every CharacterData asset of the project, found once and then kept: inspectors no longer run FindAssets each time a
    /// character is selected. The asset postprocessor (CharacterSheetPostprocessor) drops the list when a character asset
    /// is created, deleted or moved; editing an existing character does not, the loaded objects are the same.
    /// </summary>
    public static class CharacterAssetCache
    {
        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public List<CharacterData> characters; public int version; }

        static readonly StaticState State = new StaticState();
        static readonly HashSet<string> Paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Changes whenever the list is dropped: compare with a stored value to know if a cached copy is stale.</summary>
        public static int Version => State.version;

        public static IReadOnlyList<CharacterData> Characters
        {
            get
            {
                if (State.characters == null || State.characters.Exists(c => c == null)) Load();
                return State.characters;
            }
        }

        public static void Invalidate()
        {
            State.characters = null;
            State.version++;
        }

        static void Load()
        {
            State.characters = new List<CharacterData>();
            Paths.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(CharacterData)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<CharacterData>(path);
                if (data == null) continue;
                State.characters.Add(data);
                Paths.Add(path);
            }
        }

        internal static void OnAssetsChanged(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (State.characters == null) return; // nothing cached yet
            bool stale = false;
            foreach (string p in deleted) stale |= Paths.Contains(p);
            foreach (string p in movedFrom) stale |= Paths.Contains(p);
            foreach (string p in moved) stale |= IsNewCharacter(p);
            foreach (string p in imported) stale |= IsNewCharacter(p);
            if (stale) Invalidate();
        }

        static bool IsNewCharacter(string path) =>
            path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) && !Paths.Contains(path) &&
            AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(CharacterData);
    }
}
