using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Scene handles for the walk zone of a <see cref="CharacterWanderer"/>: drag the sides to resize, the middle to move
    /// (the gizmo itself is drawn by the component, so it also shows while the object is not selected).
    /// </summary>
    [CustomEditor(typeof(CharacterWanderer))]
    [CanEditMultipleObjects]
    public class CharacterWandererEditor : UnityEditor.Editor
    {
        readonly BoxBoundsHandle _handle = new BoxBoundsHandle { axes = PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Y };

        void OnSceneGUI()
        {
            var wanderer = (CharacterWanderer)target;
            using (new Handles.DrawingScope(Matrix4x4.TRS(wanderer.Origin, Quaternion.identity, Vector3.one)))
            {
                _handle.center = wanderer.ZoneCenter;
                _handle.size = wanderer.ZoneSize;
                _handle.SetColor(new Color(0.35f, 0.9f, 0.55f, 1f));
                EditorGUI.BeginChangeCheck();
                _handle.DrawHandle();
                if (!EditorGUI.EndChangeCheck()) return;
                Undo.RecordObject(wanderer, "Edit Walk Zone");
                wanderer.SetZone(_handle.center, _handle.size);
                EditorUtility.SetDirty(wanderer);
            }
        }
    }
}
