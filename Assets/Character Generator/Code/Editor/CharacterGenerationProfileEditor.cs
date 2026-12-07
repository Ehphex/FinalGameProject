using UnityEditor;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Inspector of a <see cref="CharacterGenerationProfile"/>: its fields are drawn in folding groups
    /// (Uniqueness, Parts, Colour schemes, Body colours, Clothes colours, Hat colours, Names).
    /// The groups are laid out by <see cref="BoxFoldoutInspector"/>, because the profile is mostly lists and
    /// a property drawer would draw a header on every element of a list.
    /// </summary>
    [CustomEditor(typeof(CharacterGenerationProfile))]
    [CanEditMultipleObjects]
    public class CharacterGenerationProfileEditor : BoxFoldoutInspector
    {
    }
}
