#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Edit-mode preview of every <see cref="CharacterView"/> from ONE EditorApplication.update callback: each view moves
    /// its animation on, and the Scene view is repainted at most once per tick, however many characters changed frame.
    /// </summary>
    internal static class CharacterViewEditorTicker
    {
        static readonly List<CharacterView> Views = new List<CharacterView>();
        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public double lastTime; public bool hooked; }

        static readonly StaticState State = new StaticState();

        public static void Register(CharacterView view)
        {
            if (view == null || Views.Contains(view)) return;
            Views.Add(view);
            if (State.hooked) return;
            State.hooked = true;
            State.lastTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        public static void Unregister(CharacterView view)
        {
            Views.Remove(view);
            if (Views.Count > 0 || !State.hooked) return;
            State.hooked = false;
            EditorApplication.update -= Tick;
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Min((float)(now - State.lastTime), 0.1f);
            State.lastTime = now;
            if (Application.isPlaying) return; // Update() drives the views in play mode

            bool repaint = false;
            for (int i = Views.Count - 1; i >= 0; i--)
            {
                CharacterView view = Views[i];
                if (view == null) { Views.RemoveAt(i); continue; }
                repaint |= view.EditorTick(dt);
            }
            if (repaint) SceneView.RepaintAll();
        }
    }
}
#endif
