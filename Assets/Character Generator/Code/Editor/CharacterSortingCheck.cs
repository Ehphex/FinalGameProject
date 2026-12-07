using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Top-down characters need Y sorting: whoever stands lower on the screen is drawn in front. Every character has a
    /// SortingGroup with its pivot at the feet, so the 2D renderer only has to sort along the Y axis
    /// (Transparency Sort Mode = Custom Axis, axis (0, 1, 0)). Warns once per editor load when a 2D renderer of the
    /// project is set up otherwise (e.g. the generator was copied into another project). Read through SerializedObject,
    /// so this assembly needs no reference to URP.
    /// </summary>
    [InitializeOnLoad]
    static class CharacterSortingCheck
    {
        const int CustomAxis = 3; // TransparencySortMode.CustomAxis

        static CharacterSortingCheck()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            EditorApplication.delayCall += Check;
        }

        static void Check()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Renderer2DData"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Object data = AssetDatabase.LoadMainAssetAtPath(path);
                if (data == null) continue;
                var so = new SerializedObject(data);
                SerializedProperty mode = so.FindProperty("m_TransparencySortMode");
                SerializedProperty axis = so.FindProperty("m_TransparencySortAxis");
                if (mode == null || axis == null) continue;
                if (mode.intValue == CustomAxis && axis.vector3Value.y > 0f) continue;
                Debug.LogWarning($"[Character] {path}: set Transparency Sort Mode to Custom Axis with the axis (0, 1, 0), " +
                                 "so a character lower on the screen is drawn in front of the ones behind it.", data);
            }
        }
    }
}
