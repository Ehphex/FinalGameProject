#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Base editor for a type that wants <see cref="BoxFoldoutAttribute"/> groups *and* sections it lays out by
    /// hand (<see cref="ItemSOEditor"/> and its prefab preview). The groups are drawn here, from the inspector,
    /// rather than left to <see cref="BoxFoldoutDrawer"/>, because a property drawer is the wrong tool once a
    /// custom editor is in play:
    ///
    /// - Unity runs a property drawer on every element of an array field, so a grouped array drew its header
    ///   once per element - and dragged every other drawer on the field (ShowIf, HideIf) into each element with
    ///   it, where their condition cannot resolve.
    /// - A property the editor draws itself, or hides, left a stray header behind.
    ///
    /// Here a group runs from its titled header to the next one, the way the regions of the inspected type
    /// already read: the bare [BoxFoldout] that the drawer needs on every following field is optional. While
    /// this draws, <see cref="BoxFoldoutDrawer.StaticState.suppressedType"/> keeps the drawer from drawing a second header
    /// over the top of these, and the fields go through their remaining drawers untouched.
    ///
    /// A type with no groups at all is drawn exactly as the default inspector would draw it.
    /// </summary>
    public abstract class BoxFoldoutInspector : Editor
    {
        #region Layout

        private const float BodyAccentWidth = 2f;

        #endregion

        #region Inspector

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawTopSection();

            Type type = target.GetType();
            List<Entry> entries = CollectEntries(BoxFoldoutGUI.GetHeaders(type));

            Type previous = BoxFoldoutDrawer.State.suppressedType;
            BoxFoldoutDrawer.State.suppressedType = type;

            try
            {
                DrawEntries(entries);
            }
            finally
            {
                BoxFoldoutDrawer.State.suppressedType = previous;
            }

            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>Drawn above the groups: whatever the editor lays out by hand. Nothing by default.</summary>
        protected virtual void DrawTopSection()
        {
        }

        /// <summary>
        /// False for a property this editor draws itself in <see cref="DrawTopSection"/>, or that does not apply
        /// to the asset as it is currently configured. A hidden property is left out of its group's reference
        /// count as well, and a group with nothing visible left in it draws no header at all.
        /// </summary>
        protected virtual bool ShouldDraw(SerializedProperty property) => true;

        /// <summary>One visible property, and the group it opens (invalid when it just continues the group above).</summary>
        private readonly struct Entry
        {
            public readonly SerializedProperty Property;
            public readonly BoxFoldoutGUI.Header Header;

            public Entry(SerializedProperty property, BoxFoldoutGUI.Header header)
            {
                Property = property;
                Header = header;
            }
        }

        /// <summary>Walks the serialized object once, in declaration order, tagging the properties that open a group.</summary>
        private List<Entry> CollectEntries(Dictionary<string, BoxFoldoutGUI.Header> headers)
        {
            var entries = new List<Entry>();

            SerializedProperty property = serializedObject.GetIterator();
            bool enterChildren = true;

            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                headers.TryGetValue(property.name, out BoxFoldoutGUI.Header header);
                entries.Add(new Entry(property.Copy(), header));
            }

            return entries;
        }

        private void DrawEntries(List<Entry> entries)
        {
            BoxFoldoutGUI.Header group = default;
            bool open = true;
            bool bodyStarted = false;

            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];

                if (entry.Header.IsValid)
                {
                    if (bodyStarted)
                    {
                        EndBody();
                        bodyStarted = false;
                    }

                    ScanGroup(entries, i, out int total, out int empty, out bool anyVisible);

                    // Nothing of this group applies to the asset right now: no header, no body, no empty box.
                    group = anyVisible ? entry.Header : default;
                    open = true;

                    if (anyVisible)
                    {
                        open = DrawGroupHeader(group, total, empty);

                        if (open)
                        {
                            BeginBody(group);
                            bodyStarted = true;
                        }
                    }
                }

                if (group.IsValid && !open)
                    continue;

                if (!ShouldDraw(entry.Property))
                    continue;

                DrawProperty(entry.Property);
            }

            if (bodyStarted)
                EndBody();
        }

        private static void DrawProperty(SerializedProperty property)
        {
            if (property.name == "m_Script")
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(property);

                return;
            }

            EditorGUILayout.PropertyField(property, true);
        }

        /// <summary>
        /// The group starting at <paramref name="startIndex"/>, up to the next header: how many object
        /// references it shows and how many of those are empty - what the header reports - and whether it has
        /// anything left to show at all.
        /// </summary>
        private void ScanGroup(List<Entry> entries, int startIndex, out int total, out int empty, out bool anyVisible)
        {
            total = 0;
            empty = 0;
            anyVisible = false;

            for (int i = startIndex; i < entries.Count; i++)
            {
                // The next header ends this group.
                if (i > startIndex && entries[i].Header.IsValid)
                    return;

                SerializedProperty property = entries[i].Property;
                if (!ShouldDraw(property))
                    continue;

                anyVisible = true;

                if (property.propertyType != SerializedPropertyType.ObjectReference)
                    continue;

                total++;
                if (property.objectReferenceValue == null)
                    empty++;
            }
        }

        #endregion

        #region Drawing

        private bool DrawGroupHeader(BoxFoldoutGUI.Header header, int totalReferences, int emptyReferences)
        {
            GUILayout.Space(BoxFoldoutGUI.HeaderTopMargin);

            Rect rect = GUILayoutUtility.GetRect(0f, BoxFoldoutGUI.HeaderHeight, GUILayout.ExpandWidth(true));
            BoxFoldoutAttribute attribute = header.Attribute;
            bool open = BoxFoldoutGUI.IsOpen(header.DeclaringType, attribute.Title, attribute.StartOpen);

            if (BoxFoldoutGUI.DrawHeaderRow(rect, attribute.Title, BoxFoldoutGUI.GetAccent(attribute), open, totalReferences, emptyReferences))
            {
                // Saved for the next pass, but this one still reports the old state on purpose: folding here
                // would change how many controls the rest of this pass draws, and IMGUI checks that against the
                // layout pass that came before it. The repaint below runs the whole thing again, consistently.
                BoxFoldoutGUI.SetOpen(header.DeclaringType, attribute.Title, !open);
                Event.current.Use();
                Repaint();
            }

            return open;
        }

        /// <summary>Opens the group's body: indented, behind a faded accent line that ties the fields to their header.</summary>
        private static void BeginBody(BoxFoldoutGUI.Header header)
        {
            Rect body = EditorGUILayout.BeginVertical();

            if (Event.current.type == EventType.Repaint && body.height > 1f)
                BoxFoldoutGUI.DrawBodyAccent(body, BoxFoldoutGUI.GetAccent(header.Attribute), BodyAccentWidth);

            EditorGUI.indentLevel++;
        }

        private static void EndBody()
        {
            EditorGUI.indentLevel--;
            EditorGUILayout.EndVertical();
            GUILayout.Space(2f);
        }

        #endregion
    }
}
#endif
