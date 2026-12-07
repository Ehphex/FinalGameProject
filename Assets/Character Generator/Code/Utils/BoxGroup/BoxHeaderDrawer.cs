#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator
{
    [CustomPropertyDrawer(typeof(BoxHeaderAttribute))]
    public class BoxHeaderDrawer : DecoratorDrawer
    {
        private const float Height = 28f;
        private const float LineWidth = 4f;
        private const float Padding = 6f;

        private static readonly Color[] Palette =
        {
            new Color(0.20f, 0.65f, 0.95f, 1f), // Sky
            new Color(0.35f, 0.75f, 0.95f, 1f), // Azure
            new Color(0.35f, 0.85f, 0.70f, 1f), // Mint
            new Color(0.45f, 0.85f, 0.78f, 1f), // Seafoam
            new Color(0.30f, 0.80f, 0.55f, 1f), // Emerald
            new Color(0.65f, 0.85f, 0.45f, 1f), // Lime
            new Color(0.95f, 0.90f, 0.45f, 1f), // Lemon
            new Color(0.95f, 0.75f, 0.35f, 1f), // Amber
            new Color(0.95f, 0.70f, 0.55f, 1f), // Peach
            new Color(0.95f, 0.55f, 0.45f, 1f), // Coral
            new Color(0.95f, 0.45f, 0.55f, 1f), // Rose
            new Color(0.95f, 0.55f, 0.80f, 1f), // Pink
            new Color(0.75f, 0.65f, 0.95f, 1f), // Lavender
            new Color(0.65f, 0.55f, 0.95f, 1f), // Violet
            new Color(0.70f, 0.50f, 0.85f, 1f), // Purple
            new Color(0.55f, 0.65f, 0.75f, 1f), // Slate
            new Color(0.55f, 0.70f, 0.80f, 1f), // Steel
            new Color(0.90f, 0.85f, 0.70f, 1f), // Sand
            new Color(0.80f, 0.70f, 0.60f, 1f), // Cocoa
            new Color(0.75f, 0.75f, 0.78f, 1f), // Smoke
        };

        /// <summary>
        /// The one header title <see cref="BoxGroupInspector"/> is drawing as a collapsible group right now, or
        /// null. That header must not also draw itself here, or the group would be titled twice.
        ///
        /// Matched by title rather than switched off wholesale: a nested [Serializable] class can carry headers
        /// of its own, and those are drawn from inside
        /// the parent property - a blanket flag would have hidden every one of them. Always restored in a
        /// finally, so a failed draw can't leave a title suppressed for good.
        /// </summary>
        internal sealed class StaticState { public string suppressedTitle; }

        internal static readonly StaticState State = new StaticState();

        private bool IsSuppressed => State.suppressedTitle != null && ((BoxHeaderAttribute)attribute).Title == State.suppressedTitle;

        public override float GetHeight() => IsSuppressed ? 0f : Height + 4f;

        public override void OnGUI(Rect position)
        {
            if (IsSuppressed)
                return;

            var attr = (BoxHeaderAttribute)attribute;
            Draw(position, attr.Title, attr.ColorKey);
        }

        // Use this from custom inspectors.
        public static void Draw(Rect position, string title, SoftColor colorKey)
        {
            var bg = new Rect(position.x, position.y + 2f, position.width, Height);
            GUI.Box(bg, GUIContent.none, EditorStyles.helpBox);

            Color c = GetSoftColor(colorKey);

            var line = new Rect(bg.x + 1f, bg.y + 1f, LineWidth, bg.height - 2f);
            EditorGUI.DrawRect(line, c);

            GUIStyle labelStyle = EditorStyles.boldLabel;
            float textHeight = labelStyle.CalcHeight(new GUIContent(title), bg.width);
            float textY = bg.y + (bg.height - textHeight) * 0.5f;

            var labelRect = new Rect(
                bg.x + LineWidth + Padding,
                textY,
                bg.width - LineWidth - Padding,
                textHeight
            );

            EditorGUI.LabelField(labelRect, title, labelStyle);
        }

        /// <summary>The palette colour for <paramref name="key"/>, shared with <see cref="BoxFoldoutDrawer"/>.</summary>
        public static Color GetSoftColor(SoftColor key)
        {
            int idx = (int)key;
            if (idx < 0 || idx >= Palette.Length)
                return Palette[(int)SoftColor.Mint];
            return Palette[idx];
        }
    }
}
#endif
