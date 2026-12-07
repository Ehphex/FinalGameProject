#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// The parts of a <see cref="BoxFoldoutAttribute"/> group shared by the two ways one can be drawn:
    /// <see cref="BoxFoldoutDrawer"/>, for a type the default inspector draws field by field, and
    /// <see cref="BoxFoldoutInspector"/>, for a type whose own editor owns the layout. Both read the same
    /// open/closed flags, so a group folded in one is folded in the other.
    /// </summary>
    public static class BoxFoldoutGUI
    {
        #region Layout

        public const float HeaderHeight = 24f;
        public const float HeaderTopMargin = 4f;
        public const float AccentWidth = 3f;
        public const float BodyIndent = 10f;

        private static readonly Color HeaderBg = new(0.20f, 0.20f, 0.20f, 1f);
        private static readonly Color TitleColor = new(0.88f, 0.88f, 0.88f);
        private static readonly Color ArrowColor = new(0.60f, 0.60f, 0.60f);
        private static readonly Color WarnColor = new(0.95f, 0.65f, 0.25f);
        private static readonly Color OkColor = new(0.45f, 0.85f, 0.50f);

        private const string PrefsPrefix = "FluffyAlchemist.BoxFoldout.";

        #endregion

        #region Headers

        /// <summary>A field that opens a titled group: the attribute on it, and the type that declared it - which keys the group's open/closed state.</summary>
        public readonly struct Header
        {
            public readonly BoxFoldoutAttribute Attribute;
            public readonly Type DeclaringType;

            public Header(BoxFoldoutAttribute attribute, Type declaringType)
            {
                Attribute = attribute;
                DeclaringType = declaringType;
            }

            public bool IsValid => Attribute != null;
        }

        /// <summary>Per inspected type: which field opens which group. Built once by reflection - a serialized object is walked every repaint, and this must not be.</summary>
        private static readonly Dictionary<Type, Dictionary<string, Header>> HeaderCache = new();

        /// <summary>Every field of <paramref name="type"/> carrying a titled <see cref="BoxFoldoutAttribute"/>, inherited ones included.</summary>
        public static Dictionary<string, Header> GetHeaders(Type type)
        {
            if (HeaderCache.TryGetValue(type, out Dictionary<string, Header> cached))
                return cached;

            var headers = new Dictionary<string, Header>();

            // Base types too: a serialized object lists inherited fields as well, and they carry their own groups.
            for (Type current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var attr = field.GetCustomAttribute<BoxFoldoutAttribute>();

                    // A field hiding an inherited one of the same name wins, so the first match is kept.
                    if (attr != null && attr.StartsGroup && !headers.ContainsKey(field.Name))
                        headers[field.Name] = new Header(attr, current);
                }
            }

            HeaderCache[type] = headers;
            return headers;
        }

        #endregion

        #region State

        // EditorPrefs lives in the registry on Windows: reading it for every field on every repaint (GetPropertyHeight +
        // OnGUI, mouse moves included) made inspectors lag. Each flag is read once and then kept here.
        private static readonly Dictionary<(Type, string), bool> OpenCache = new();

        public static bool IsOpen(Type declaringType, string keyName, bool defaultOpen)
        {
            if (OpenCache.TryGetValue((declaringType, keyName), out bool open)) return open;
            open = EditorPrefs.GetBool(Key(declaringType, keyName), defaultOpen);
            OpenCache[(declaringType, keyName)] = open;
            return open;
        }

        public static void SetOpen(Type declaringType, string keyName, bool open)
        {
            OpenCache[(declaringType, keyName)] = open;
            EditorPrefs.SetBool(Key(declaringType, keyName), open);
        }

        /// <summary>One remembered flag per declaring type and group.</summary>
        private static string Key(Type declaringType, string keyName) => $"{PrefsPrefix}{declaringType?.FullName}.{keyName}";

        #endregion

        #region Drawing

        public static Color GetAccent(BoxFoldoutAttribute attribute) => BoxHeaderDrawer.GetSoftColor(attribute.ColorKey);

        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public GUIStyle arrowStyle; public GUIStyle titleStyle; public GUIStyle warnStyle; public GUIStyle okStyle; }

        static readonly StaticState State = new StaticState();

        /// <summary>
        /// The header row: background, accent strip, the toggle arrow, title and the empty-reference count.
        /// Returns true when it was clicked anywhere; applying the new state is left to the caller, as only it
        /// knows how its own layout has to react to the change.
        /// </summary>
        public static bool DrawHeaderRow(Rect rect, string title, Color accent, bool open, int totalReferences, int emptyReferences)
        {
            EditorGUI.DrawRect(rect, HeaderBg);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, AccentWidth, rect.height), accent);

            // styles are made once: a GUIStyle copy per header per event was a large part of the inspector's cost
            State.arrowStyle ??= new GUIStyle(EditorStyles.label) { fontSize = 9, alignment = TextAnchor.MiddleCenter, normal = { textColor = ArrowColor } };
            GUI.Label(new Rect(rect.x + AccentWidth + 4f, rect.y, 14f, rect.height), open ? "▼" : "▶", State.arrowStyle);

            State.titleStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, normal = { textColor = TitleColor } };
            GUI.Label(new Rect(rect.x + AccentWidth + 20f, rect.y, rect.width - 130f, rect.height), title, State.titleStyle);

            if (totalReferences > 0)
            {
                string text = emptyReferences > 0 ? $"⚠ {emptyReferences} empty" : $"✓ {totalReferences}";
                State.warnStyle ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = WarnColor } };
                State.okStyle ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = OkColor } };
                GUI.Label(new Rect(rect.xMax - 100f, rect.y, 94f, rect.height), text, emptyReferences > 0 ? State.warnStyle : State.okStyle);
            }

            return Event.current.type == EventType.MouseDown && Event.current.button == 0 && rect.Contains(Event.current.mousePosition);
        }

        /// <summary>The thin accent line down the left of a group's body, so its fields read as belonging to the header.</summary>
        public static void DrawBodyAccent(Rect rect, Color accent, float width) =>
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, width, rect.height), new Color(accent.r, accent.g, accent.b, 0.45f));

        #endregion
    }

    /// <summary>
    /// Draws <see cref="BoxFoldoutAttribute"/> groups for a type the default inspector draws field by field: the
    /// group's first field draws the header row (accent strip, toggle, title, and a count of empty references in
    /// the group) above itself; every field of the group is drawn with a thin accent line on its left while
    /// open, and takes no space at all while closed.
    ///
    /// A type with an editor of its own gets its groups from <see cref="BoxFoldoutInspector"/> instead, and this
    /// drawer steps aside for it - see <see cref="BoxFoldoutDrawer.StaticState.suppressedType"/>.
    /// </summary>
    [CustomPropertyDrawer(typeof(BoxFoldoutAttribute))]
    public class BoxFoldoutDrawer : PropertyDrawer
    {
        #region Suppression

        /// <summary>
        /// The type whose groups an editor is laying out itself right now (see <see cref="BoxFoldoutInspector"/>),
        /// or null. Fields it declares are drawn plainly here: that editor has already drawn their header, and
        /// the elements of a grouped array must not each draw one of their own.
        ///
        /// Matched by declaring type rather than switched off wholesale, so a nested [Serializable] class with
        /// groups of its own keeps them. Always restored in a finally, so a failed draw cannot leave a type
        /// suppressed for good.
        /// </summary>
        internal sealed class StaticState { public Type suppressedType; }

        internal static readonly StaticState State = new StaticState();

        private bool IsSuppressed =>
            State.suppressedType != null && fieldInfo != null && fieldInfo.DeclaringType != null && fieldInfo.DeclaringType.IsAssignableFrom(State.suppressedType);

        #endregion

        #region Group Lookup

        /// <summary>Which group a field belongs to and whether it opens it.</summary>
        private readonly struct Membership
        {
            public readonly BoxFoldoutAttribute Group;
            public readonly bool IsFirst;
            public readonly List<string> Members;

            public Membership(BoxFoldoutAttribute group, bool isFirst, List<string> members)
            {
                Group = group;
                IsFirst = isFirst;
                Members = members;
            }
        }

        /// <summary>Per declaring type: every field's group, built once from declaration order.</summary>
        private static readonly Dictionary<Type, Dictionary<string, Membership>> Cache = new();

        private static Membership GetMembership(FieldInfo field)
        {
            Type type = field?.DeclaringType;
            if (type == null)
                return default;

            if (!Cache.TryGetValue(type, out Dictionary<string, Membership> map))
            {
                map = BuildMap(type);
                Cache[type] = map;
            }

            return map.TryGetValue(field.Name, out Membership membership) ? membership : default;
        }

        private static Dictionary<string, Membership> BuildMap(Type type)
        {
            var map = new Dictionary<string, Membership>();
            BoxFoldoutAttribute current = null;
            List<string> members = null;

            // Declaration order: a bare [BoxFoldout] joins the nearest titled one above it.
            foreach (FieldInfo f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var attr = f.GetCustomAttribute<BoxFoldoutAttribute>();
                if (attr == null)
                    continue;

                bool first = attr.StartsGroup;
                if (first)
                {
                    current = attr;
                    members = new List<string>();
                }

                // A bare [BoxFoldout] before any titled one starts an untitled group of its own.
                if (current == null)
                {
                    current = attr;
                    members = new List<string>();
                    first = true;
                }

                members.Add(f.Name);
                map[f.Name] = new Membership(current, first, members);
            }

            return map;
        }

        #endregion

        #region Drawer

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            Membership m = GetMembership(fieldInfo);
            if (m.Group == null || IsSuppressed)
                return EditorGUI.GetPropertyHeight(property, label, true);

            bool open = IsOpen(m);
            float fieldHeight = EditorGUI.GetPropertyHeight(property, label, true);

            if (m.IsFirst)
                return BoxFoldoutGUI.HeaderTopMargin + BoxFoldoutGUI.HeaderHeight + (open ? EditorGUIUtility.standardVerticalSpacing + fieldHeight : 0f);

            // Closed: cancel the spacing the inspector adds after every property too, so no gap is left behind.
            return open ? fieldHeight : -EditorGUIUtility.standardVerticalSpacing;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            Membership m = GetMembership(fieldInfo);

            // Ungrouped, or grouped by the inspector instead: hand the field to the next drawer in the chain, so
            // [ReadOnly], [ShowIf] and the rest still get to run.
            if (m.Group == null || IsSuppressed)
            {
                EditorGUI.PropertyField(position, property, label, true);
                return;
            }

            bool open = IsOpen(m);
            Color accent = BoxFoldoutGUI.GetAccent(m.Group);

            if (m.IsFirst)
            {
                var header = new Rect(position.x, position.y + BoxFoldoutGUI.HeaderTopMargin, position.width, BoxFoldoutGUI.HeaderHeight);
                open = DrawGroupHeader(header, m, property, accent, open);

                if (!open)
                    return;

                position.y = header.yMax + EditorGUIUtility.standardVerticalSpacing;
                position.height = EditorGUI.GetPropertyHeight(property, label, true);
            }
            else if (!open)
            {
                return;
            }

            // Thin accent line down the left of the group's body, so the fields read as belonging to the header.
            var line = new Rect(position.x + 1f, position.y - 1f, 1f, position.height + EditorGUIUtility.standardVerticalSpacing);
            BoxFoldoutGUI.DrawBodyAccent(line, accent, line.width);

            var fieldRect = new Rect(position.x + BoxFoldoutGUI.BodyIndent, position.y, position.width - BoxFoldoutGUI.BodyIndent, position.height);
            EditorGUI.PropertyField(fieldRect, property, label, true);
        }

        /// <summary>Header row for the group this field opens. Clicking anywhere on it toggles the group.</summary>
        private bool DrawGroupHeader(Rect rect, Membership m, SerializedProperty property, Color accent, bool open)
        {
            string title = m.Group.Title ?? ObjectNames.NicifyVariableName(fieldInfo.Name);
            CountReferences(m, property, out int total, out int empty);

            if (BoxFoldoutGUI.DrawHeaderRow(rect, title, accent, open, total, empty))
            {
                open = !open;
                SetOpen(m, open);
                Event.current.Use();

                // The inspector draws each field in its own container; rebuild it so every field of the group
                // picks up the new height at once, not just the header.
                EditorApplication.delayCall += ActiveEditorTracker.sharedTracker.ForceRebuild;
            }

            return open;
        }

        /// <summary>How many of the group's fields are object references, and how many of those are empty.</summary>
        private static void CountReferences(Membership m, SerializedProperty property, out int total, out int empty)
        {
            total = 0;
            empty = 0;

            // Sibling fields live next to this one: same parent path, so this works inside nested classes too.
            string path = property.propertyPath;
            int dot = path.LastIndexOf('.');
            string parent = dot >= 0 ? path.Substring(0, dot + 1) : string.Empty;

            foreach (string member in m.Members)
            {
                SerializedProperty sibling = property.serializedObject.FindProperty(parent + member);
                if (sibling == null || sibling.propertyType != SerializedPropertyType.ObjectReference)
                    continue;

                total++;
                if (sibling.objectReferenceValue == null)
                    empty++;
            }
        }

        #endregion

        #region State

        /// <summary>One key per type and group: the title, or the group's first field for an untitled group.</summary>
        private string KeyName(Membership m) => m.Group.Title ?? m.Members[0];

        private bool IsOpen(Membership m) =>
            BoxFoldoutGUI.IsOpen(fieldInfo.DeclaringType, KeyName(m), m.Group.StartOpen || m.Group.Title == null);

        private void SetOpen(Membership m, bool open) => BoxFoldoutGUI.SetOpen(fieldInfo.DeclaringType, KeyName(m), open);

        #endregion
    }
}
#endif
