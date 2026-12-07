using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// CharacterView inspector: the fields, buttons for every animation / direction, and a frame slider with
    /// play / pause and step buttons for looking at an animation frame by frame (in edit and play mode).
    /// </summary>
    [CustomEditor(typeof(CharacterView))]
    [CanEditMultipleObjects]
    public class CharacterViewEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space(4);
            EditorGUIUtility.SetIconSize(new Vector2(16, 16));
            try
            {
                DrawAnimationButtons();
                EditorGUILayout.Space(4);
                DrawFrameScrubber();
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }
        }

        void DrawAnimationButtons()
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Idle")) ForAll(v => v.Play(CharacterAnim.Idle, true));
            if (GUILayout.Button("Walk")) ForAll(v => v.Play(CharacterAnim.Walk, true));
            if (GUILayout.Button("Hurt")) ForAll(v => v.Hurt());
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent(" Happy", CharacterEditorIcons.Happy))) ForAll(v => v.Happy());
            if (GUILayout.Button(new GUIContent(" Angry", CharacterEditorIcons.Angry))) ForAll(v => v.Angry());
            if (GUILayout.Button("Death")) ForAll(v => v.Die());
            if (GUILayout.Button("Revive")) ForAll(v => v.Revive());
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent(CharacterEditorIcons.ArrowLeft, "Face left"))) ForAll(v => v.Direction = CharacterDirection.Left);
            if (GUILayout.Button(new GUIContent(CharacterEditorIcons.ArrowUp, "Face up"))) ForAll(v => v.Direction = CharacterDirection.Up);
            if (GUILayout.Button(new GUIContent(CharacterEditorIcons.ArrowDown, "Face down"))) ForAll(v => v.Direction = CharacterDirection.Down);
            if (GUILayout.Button(new GUIContent(CharacterEditorIcons.ArrowRight, "Face right"))) ForAll(v => v.Direction = CharacterDirection.Right);
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>
        /// Frame slider of the current animation. Dragging it (or stepping) pauses the view on that frame; Play resumes.
        /// In edit mode the view also needs "Animate In Editor" to play, which Play switches on.
        /// </summary>
        void DrawFrameScrubber()
        {
            var view = (CharacterView)target;
            int count = view.FrameCount;
            bool playing = !view.Paused && (Application.isPlaying || view.AnimateInEditor);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label($"Frame  ·  {view.Animation} {view.Direction}", EditorStyles.miniBoldLabel);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(new GUIContent(playing ? CharacterEditorIcons.Pause : CharacterEditorIcons.Play,
                        playing ? "Pause on the current frame" : "Play"), GUILayout.Width(28), GUILayout.Height(20)))
                {
                    bool play = !playing;
                    ForAll(v =>
                    {
                        v.Paused = !play;
                        if (play && !Application.isPlaying) v.AnimateInEditor = true;
                    });
                }
                if (GUILayout.Button(new GUIContent(CharacterEditorIcons.ArrowLeft, "Previous frame"), GUILayout.Width(24), GUILayout.Height(20)))
                    ForAll(v => Show(v, (v.Frame - 1 + v.FrameCount) % v.FrameCount));

                EditorGUI.BeginChangeCheck();
                int frame = EditorGUILayout.IntSlider(view.Frame, 0, Mathf.Max(0, count - 1), GUILayout.Height(20));
                if (EditorGUI.EndChangeCheck()) ForAll(v => Show(v, frame));

                if (GUILayout.Button(new GUIContent(CharacterEditorIcons.ArrowRight, "Next frame"), GUILayout.Width(24), GUILayout.Height(20)))
                    ForAll(v => Show(v, (v.Frame + 1) % v.FrameCount));
                GUILayout.Label($"{view.Frame + 1} / {count}", EditorStyles.miniLabel, GUILayout.Width(40));
                EditorGUILayout.EndHorizontal();
            }

            // keep the slider moving while the preview plays
            if (playing && Event.current.type == EventType.Repaint) Repaint();
        }

        static void Show(CharacterView view, int frame)
        {
            view.Paused = true;
            view.SetFrame(frame);
            SceneView.RepaintAll();
        }

        void ForAll(System.Action<CharacterView> action)
        {
            foreach (Object t in targets)
            {
                var view = (CharacterView)t;
                Undo.RecordObject(view, "Character Animation");
                action(view);
                EditorUtility.SetDirty(view);
            }
        }
    }
}
