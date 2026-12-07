#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Draws every <see cref="BoxHeaderAttribute"/> in the project as a collapsible group instead of a plain
    /// strip: a coloured header that folds the fields under it away, those fields indented behind a matching
    /// accent line, and a count of how many of the group's object references are filled in.
    ///
    /// Built on the headers already in the code rather than a per-field attribute. A grouping attribute that has
    /// to go on every field would have to be a PropertyDrawer, and Unity only runs one of those per field - it
    /// would have silently replaced the <c>[Range]</c>, <c>[Min]</c>, <c>[ReadOnly]</c> and <c>[ShowIf]</c>
    /// drawers on some 137 fields, and drawn a header on every element of 62 arrays. A decorator plus this
    /// inspector leaves all of that alone.
    ///
    /// It stands in for the default inspector of anything without an editor of its own (see the two subclasses
    /// below), so a type with no headers is handed straight back to <see cref="Editor.OnInspectorGUI"/> and looks
    /// exactly as it did before.
    /// </summary>
    public abstract class BoxGroupInspector : Editor
    {
        #region Layout

        private const float HeaderHeight = 24f;
        private const float HeaderTopMargin = 4f;
        private const float AccentWidth = 4f;
        private const float BodyAccentWidth = 2f;

        private static readonly Color HeaderBg = new(0.22f, 0.22f, 0.22f, 1f);
        private static readonly Color TitleColor = new(0.88f, 0.88f, 0.88f);
        private static readonly Color ArrowColor = new(0.6f, 0.6f, 0.6f);
        private static readonly Color OkColor = new(0.45f, 0.85f, 0.5f);
        private static readonly Color WarnColor = new(0.95f, 0.65f, 0.25f);

        private const string PrefsPrefix = "FluffyAlchemist.BoxGroup.";

        #endregion

        #region Group Lookup

        /// <summary>Which field starts which group, per type. Built once by reflection - a serialized object is walked every repaint, and this must not be.</summary>
        private static readonly Dictionary<Type, Dictionary<string, BoxHeaderAttribute>> HeaderCache = new();

        private static Dictionary<string, BoxHeaderAttribute> GetHeaders(Type type)
        {
            if (HeaderCache.TryGetValue(type, out Dictionary<string, BoxHeaderAttribute> cached))
                return cached;

            var headers = new Dictionary<string, BoxHeaderAttribute>();

            // Base types too: a serialized object lists inherited fields as well, and they carry their own headers.
            for (Type current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var header = field.GetCustomAttribute<BoxHeaderAttribute>();
                    if (header != null)
                        headers[field.Name] = header;
                }
            }

            HeaderCache[type] = headers;
            return headers;
        }

        #endregion

        #region Inspector

        public override void OnInspectorGUI()
        {
            Dictionary<string, BoxHeaderAttribute> headers = GetHeaders(target.GetType());

            // Nothing to group: hand it back to the default inspector untouched.
            if (headers.Count == 0)
            {
                base.OnInspectorGUI();
                return;
            }

            serializedObject.Update();

            DrawEntries(CollectEntries(headers));

            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>One visible property, and the group it opens (null when it just continues the group above).</summary>
        private readonly struct Entry
        {
            public readonly SerializedProperty Property;
            public readonly BoxHeaderAttribute StartsGroup;

            public Entry(SerializedProperty property, BoxHeaderAttribute startsGroup)
            {
                Property = property;
                StartsGroup = startsGroup;
            }
        }

        /// <summary>Walks the serialized object once, in declaration order, tagging the properties that open a group.</summary>
        private List<Entry> CollectEntries(Dictionary<string, BoxHeaderAttribute> headers)
        {
            var entries = new List<Entry>();

            SerializedProperty property = serializedObject.GetIterator();
            bool enterChildren = true;

            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                headers.TryGetValue(property.name, out BoxHeaderAttribute header);
                entries.Add(new Entry(property.Copy(), header));
            }

            return entries;
        }

        private void DrawEntries(List<Entry> entries)
        {
            BoxHeaderAttribute group = null;
            bool open = true;
            bool bodyStarted = false;

            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];

                if (entry.StartsGroup != null)
                {
                    if (bodyStarted)
                    {
                        EndBody();
                        bodyStarted = false;
                    }

                    group = entry.StartsGroup;
                    CountReferences(entries, i, out int total, out int filled);
                    open = DrawHeader(group, total, filled);

                    if (open)
                    {
                        BeginBody(group);
                        bodyStarted = true;
                    }
                }

                if (group != null && !open)
                    continue;

                DrawProperty(entry);
            }

            if (bodyStarted)
                EndBody();
        }

        private void DrawProperty(Entry entry)
        {
            SerializedProperty property = entry.Property;

            if (property.name == "m_Script")
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(property);

                return;
            }

            // Only this field's own header is hushed, and only while it is being drawn; the group above it is
            // already showing that title. Headers inside a nested [Serializable] class keep drawing normally.
            string previous = BoxHeaderDrawer.State.suppressedTitle;
            if (entry.StartsGroup != null)
                BoxHeaderDrawer.State.suppressedTitle = entry.StartsGroup.Title;

            try
            {
                EditorGUILayout.PropertyField(property, true);
            }
            finally
            {
                BoxHeaderDrawer.State.suppressedTitle = previous;
            }
        }

        /// <summary>How many object references the group starting at <paramref name="startIndex"/> holds, and how many are assigned: what the header reports.</summary>
        private static void CountReferences(List<Entry> entries, int startIndex, out int total, out int filled)
        {
            total = 0;
            filled = 0;

            for (int i = startIndex; i < entries.Count; i++)
            {
                // The next header ends this group.
                if (i > startIndex && entries[i].StartsGroup != null)
                    return;

                SerializedProperty property = entries[i].Property;
                if (property.propertyType != SerializedPropertyType.ObjectReference)
                    continue;

                total++;
                if (property.objectReferenceValue != null)
                    filled++;
            }
        }

        #endregion

        #region Drawing

        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        private sealed class StaticState { public GUIStyle arrowStyle; public GUIStyle titleStyle; public GUIStyle warnStyle; public GUIStyle okStyle; }

        private static readonly StaticState State = new StaticState();

        // EditorPrefs is the registry on Windows: read each flag once instead of on every repaint
        private static readonly Dictionary<string, bool> OpenCache = new();

        private static bool IsOpen(string key)
        {
            if (!OpenCache.TryGetValue(key, out bool open)) OpenCache[key] = open = EditorPrefs.GetBool(key, true);
            return open;
        }

        private static void SetOpen(string key, bool open)
        {
            OpenCache[key] = open;
            EditorPrefs.SetBool(key, open);
        }

        /// <summary>The header row: accent strip, ▶/▼, title and the reference count. Clicking anywhere on it folds the group.</summary>
        private bool DrawHeader(BoxHeaderAttribute group, int totalReferences, int filledReferences)
        {
            GUILayout.Space(HeaderTopMargin);

            Rect rect = GUILayoutUtility.GetRect(0f, HeaderHeight, GUILayout.ExpandWidth(true));
            Color accent = BoxHeaderDrawer.GetSoftColor(group.ColorKey);

            EditorGUI.DrawRect(rect, HeaderBg);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, AccentWidth, rect.height), accent);

            string key = Key(group);
            bool open = IsOpen(key);

            State.arrowStyle ??= new GUIStyle(EditorStyles.label) { fontSize = 9, alignment = TextAnchor.MiddleCenter, normal = { textColor = ArrowColor } };
            GUI.Label(new Rect(rect.x + AccentWidth + 4f, rect.y, 14f, rect.height), open ? "▼" : "▶", State.arrowStyle);

            State.titleStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, normal = { textColor = TitleColor } };
            GUI.Label(new Rect(rect.x + AccentWidth + 20f, rect.y, rect.width - 130f, rect.height), group.Title, State.titleStyle);

            if (totalReferences > 0)
            {
                int missing = totalReferences - filledReferences;
                string text = missing > 0 ? $"⚠ {missing} empty" : $"✓ {totalReferences}";
                State.warnStyle ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = WarnColor } };
                State.okStyle ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = OkColor } };
                GUI.Label(new Rect(rect.xMax - 104f, rect.y, 100f, rect.height), text, missing > 0 ? State.warnStyle : State.okStyle);
            }

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && rect.Contains(Event.current.mousePosition))
            {
                // Saved for the next pass, but this one still reports the old state on purpose: folding here
                // would change how many controls the rest of this pass draws, and IMGUI checks that against the
                // Layout pass that came before it. The repaint below runs the whole thing again, consistently.
                SetOpen(key, !open);
                Event.current.Use();
                Repaint();
            }

            return open;
        }

        /// <summary>Opens the group's body: indented, behind a faded accent line that ties the fields to their header.</summary>
        private static void BeginBody(BoxHeaderAttribute group)
        {
            Rect body = EditorGUILayout.BeginVertical();

            if (Event.current.type == EventType.Repaint && body.height > 1f)
            {
                Color accent = BoxHeaderDrawer.GetSoftColor(group.ColorKey);
                EditorGUI.DrawRect(new Rect(body.x, body.y, BodyAccentWidth, body.height), new Color(accent.r, accent.g, accent.b, 0.4f));
            }

            EditorGUI.indentLevel++;
        }

        private static void EndBody()
        {
            EditorGUI.indentLevel--;
            EditorGUILayout.EndVertical();
            GUILayout.Space(2f);
        }

        /// <summary>One remembered open/closed flag per type and group title.</summary>
        private string Key(BoxHeaderAttribute group) => $"{PrefsPrefix}{target.GetType().FullName}.{group.Title}";

        #endregion
    }

    /// <summary>
    /// Applies <see cref="BoxGroupInspector"/> to every component without an inspector of its own. A component
    /// that has one keeps it (Unity always prefers the more specific editor) and one without any
    /// <see cref="BoxHeaderAttribute"/> is drawn exactly as the default inspector would.
    /// </summary>
    [CustomEditor(typeof(MonoBehaviour), true)]
    [CanEditMultipleObjects]
    public class BoxGroupMonoBehaviourInspector : BoxGroupInspector
    {
    }

    /// <summary>The same for assets: ItemSO, DialogSO, the registries and everything else built on ScriptableObject.</summary>
    [CustomEditor(typeof(ScriptableObject), true)]
    [CanEditMultipleObjects]
    public class BoxGroupScriptableObjectInspector : BoxGroupInspector
    {
    }
}
#endif
