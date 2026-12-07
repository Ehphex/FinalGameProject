using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// One character: who it is + how it looks (<see cref="CharacterLook"/>: parts and colours). Nothing is baked:
    /// CharacterView draws the shared body / part sheets with this character's palette, so the asset stays tiny and a
    /// colour change shows instantly. In the editor press 🎲 Generate in the inspector; at runtime use <see cref="CreateRuntime"/>
    /// (and <see cref="Release"/> when the character is gone).
    /// </summary>
    [CreateAssetMenu(menuName = "Character Generator/Character Data", fileName = "New Character", order = 10)]
    public class CharacterData : ScriptableObject
    {
        [Tooltip("Hash of the look (parts + colours): the same look always has the same id. Read-only.")]
        public string id;
        [BoxFoldout("Character", SoftColor.Sky)]
        public string characterName = "Character";

        [Tooltip("The sheets and parts this character is drawn with.")]
        [BoxFoldout] public CharacterLibrary library;

        [BoxFoldout("Look", SoftColor.Mint)]
        public CharacterLook look = new CharacterLook();

        [Tooltip("What Generate keeps: locked parts, colours and the name (the lock buttons of the inspector).")]
        [HideInInspector] public CharacterLocks locks = new CharacterLocks();

        /// <summary>
        /// Raised when the data changes through the editor / generator so views refresh at once. Views also notice changes
        /// made by code through <see cref="CharacterLook.Revision"/>, so calling <see cref="NotifyChanged"/> is optional.
        /// </summary>
        public event Action Changed;

        /// <summary>True for characters made by <see cref="CreateRuntime"/> (not saved as an asset).</summary>
        public bool IsRuntime { get; private set; }

        public void NotifyChanged() => Changed?.Invoke();

        /// <summary>Recomputes <see cref="id"/> from the look.</summary>
        public void RefreshId() => id = look != null ? look.Hash() : "";

        /// <summary>
        /// A portrait sprite (front idle frame, painted on the CPU - needs readable sheets) for UI: inventories,
        /// character select screens. Creates a new texture: keep it, don't call it every frame.
        /// </summary>
        public Sprite CreatePortrait() => CharacterBaker.CreatePortrait(this);

#if UNITY_EDITOR
        void OnValidate() => Changed?.Invoke();
#endif

        // listeners must not outlive the asset (e.g. with domain reload disabled the asset survives play mode)
        void OnDisable() => Changed = null;

        /// <summary>
        /// Generates a runtime-only character (not saved as an asset). Instant: nothing is baked.
        /// The caller owns it: call <see cref="Release"/> when it is no longer used.
        /// </summary>
        public static CharacterData CreateRuntime(CharacterLibrary library, int seed,
            IEnumerable<CharacterLook> existing = null, PaletteHarmony harmony = PaletteHarmony.Auto,
            ICollection<string> takenNames = null)
        {
            var data = CreateInstance<CharacterData>();
            data.hideFlags = HideFlags.DontSave;
            data.IsRuntime = true;
            data.library = library;
            CharacterGenerator.Result result = CharacterGenerator.Generate(data, library, seed, existing, takenNames, harmony);
            if (!result.unique)
                Debug.LogWarning($"[Character] {data.characterName} is close to an existing character " +
                                 $"(difference {result.difference:0.00} after {result.attempts} attempts).");
            data.name = data.characterName;
            return data;
        }

        /// <summary>Destroys a character made by <see cref="CreateRuntime"/>; does nothing for assets.</summary>
        public void Release()
        {
            if (!IsRuntime) return;
            if (Application.isPlaying) Destroy(this);
            else DestroyImmediate(this);
        }
    }
}
