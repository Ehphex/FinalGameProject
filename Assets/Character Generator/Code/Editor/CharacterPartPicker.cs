using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Dropdown with a picture of every option of a slot, each one shown on the current character (one 48x32 frame per
    /// option, all baked by a single prepared <see cref="CharacterBaker.CellBaker"/>). Options that clash with the rest of
    /// the look (incompatible parts, rules) get a red frame, and the reason shows as a tooltip and under the grid.
    /// </summary>
    public class CharacterPartPicker : PopupWindowContent
    {
        const int Columns = 4;
        const float Thumb = 84f;      // width of a picture (3:2)
        const float LabelHeight = 16f;
        const float Pad = 6f;
        const float Header = 24f;
        const float Footer = 34f;
        const float MaxHeight = 480f;

        readonly PartSlot _slot;
        readonly List<CharacterPart> _options;
        readonly CharacterPart _current;
        readonly CharacterLook _look;
        readonly CharacterLibrary _library;
        readonly Action<CharacterPart> _onPick;
        readonly List<Texture2D> _thumbs = new List<Texture2D>();
        readonly List<string> _problems = new List<string>();
        Vector2 _scroll;
        int _hover = -1;

        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public GUIStyle label; public GUIStyle title; public GUIStyle footer; }

        static readonly StaticState State = new StaticState();

        static float ThumbH => Thumb * 2f / 3f;

        /// <summary>What "no part" is called: nothing for a hat, the original look for the rest.</summary>
        public static string NoneLabel(PartSlot slot) => slot == PartSlot.Hat ? "None" : "Original";

        /// <summary>The part of the 48x32 cell worth looking at for a slot: x, y from the top-left, 3:2.</summary>
        public static RectInt Crop(PartSlot slot) => slot switch
        {
            PartSlot.Hat => new RectInt(11, 0, 27, 18),
            PartSlot.Hair => new RectInt(9, 1, 30, 20),
            PartSlot.Eyes => new RectInt(17, 7, 15, 10),
            PartSlot.Top => new RectInt(12, 12, 24, 16),
            PartSlot.Pants => new RectInt(14, 16, 21, 14),
            _ => new RectInt(0, 0, CharacterSheet.CellWidth, CharacterSheet.CellHeight),
        };

        /// <summary>Texture coordinates of <see cref="Crop"/> (textures start at the bottom-left).</summary>
        public static Rect CropUV(PartSlot slot)
        {
            RectInt crop = Crop(slot);
            float cw = CharacterSheet.CellWidth, ch = CharacterSheet.CellHeight;
            return new Rect(crop.x / cw, (ch - crop.y - crop.height) / ch, crop.width / cw, crop.height / ch);
        }

        public CharacterPartPicker(PartSlot slot, List<CharacterPart> options, CharacterPart current, CharacterLook look,
            CharacterLibrary library, Action<CharacterPart> onPick)
        {
            _slot = slot;
            _options = options;
            _current = current;
            _look = look;
            _library = library;
            _onPick = onPick;
        }

        int Rows => (_options.Count + Columns - 1) / Columns;
        float ContentHeight => Rows * (ThumbH + LabelHeight + Pad) + Pad;

        public override Vector2 GetWindowSize() =>
            new Vector2(Columns * (Thumb + Pad) + Pad + 14f, Mathf.Min(MaxHeight, Header + ContentHeight + Footer + 4f));

        public override void OnOpen()
        {
            editorWindow.wantsMouseMove = true;

            // prepared once for every option: sheets, colour table, one scratch look and one pixel buffer
            var baker = new CharacterBaker.CellBaker(_library);
            CharacterLook look = _look.Clone();
            CharacterPart hat = look.GetPart(PartSlot.Hat);
            Color32[] cell = null;
            foreach (CharacterPart part in _options)
            {
                _problems.Add(CharacterGenerator.Incompatibility(_look, _slot, part, _library));

                foreach (CharacterRegion region in CharacterSchema.ColorRegions) // undo the previous option's rule colours
                    look.SetColor(region, _look.GetColor(region));
                look.SetPart(_slot, part);
                look.SetPart(PartSlot.Hat, _slot == PartSlot.Hair ? null : _slot == PartSlot.Hat ? part : hat); // whole hairstyle
                CharacterGenerator.ApplyRules(look, _library); // e.g. cat ears in the hair colour
                cell = baker.Bake(look, CharacterAnim.Idle, CharacterDirection.Down, 0, cell);
                Texture2D tex = null;
                if (cell != null)
                {
                    tex = CharacterBaker.NewCellTexture();
                    tex.hideFlags = HideFlags.HideAndDontSave;
                    tex.SetPixels32(cell);
                    tex.Apply(false);
                }
                _thumbs.Add(tex);
            }
        }

        public override void OnClose()
        {
            foreach (Texture2D t in _thumbs)
                if (t != null) UnityEngine.Object.DestroyImmediate(t);
            _thumbs.Clear();
        }

        public override void OnGUI(Rect rect)
        {
            State.label ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, clipping = TextClipping.Clip };
            State.title ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft };
            State.footer ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { richText = false };

            var titleRect = new Rect(rect.x + Pad, rect.y, rect.width - 2 * Pad, Header);
            EditorGUIUtility.SetIconSize(new Vector2(16, 16));
            GUI.Label(titleRect, new GUIContent($" {_slot}  ·  {_options.Count} options", CharacterEditorIcons.ForSlot(_slot)), State.title);
            EditorGUIUtility.SetIconSize(Vector2.zero);

            var view = new Rect(rect.x, rect.y + Header, rect.width, rect.height - Header - Footer);
            var content = new Rect(0, 0, view.width - 14f, ContentHeight);
            _scroll = GUI.BeginScrollView(view, _scroll, content);

            Event e = Event.current;
            int hover = -1;
            Rect uv = CropUV(_slot);

            for (int i = 0; i < _options.Count; i++)
            {
                int col = i % Columns, row = i / Columns;
                var cell = new Rect(Pad + col * (Thumb + Pad), Pad + row * (ThumbH + LabelHeight + Pad), Thumb, ThumbH + LabelHeight);
                var image = new Rect(cell.x, cell.y, Thumb, ThumbH);
                bool selected = _options[i] == _current;
                bool hovered = cell.Contains(e.mousePosition);
                string problem = _problems[i];
                if (hovered) hover = i;

                if (e.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(image, CharacterEditorTheme.ThumbBackground);
                    if (_thumbs[i] != null) GUI.DrawTextureWithTexCoords(image, _thumbs[i], uv, true);
                    if (problem != null) EditorGUI.DrawRect(image, CharacterEditorTheme.IncompatibleOverlay);
                    if (hovered) EditorGUI.DrawRect(image, CharacterEditorTheme.HoverOverlay);

                    if (problem != null) Frame(image, CharacterEditorTheme.IncompatibleFrame, selected ? 3f : 2f);
                    else if (selected) Frame(image, CharacterEditorTheme.SelectedFrame, 2f);
                    else if (hovered) Frame(image, CharacterEditorTheme.HoverFrame, 1f);
                }
                string name = _options[i] == null ? NoneLabel(_slot) : _options[i].Label;
                Color old = GUI.contentColor;
                if (problem != null) GUI.contentColor = CharacterEditorTheme.IncompatibleText;
                GUI.Label(new Rect(cell.x - 2, cell.y + ThumbH + 1, Thumb + 4, LabelHeight), name, State.label);
                GUI.contentColor = old;
                if (problem != null) GUI.Label(image, new GUIContent(string.Empty, "Incompatible: " + problem));

                if (e.type == EventType.MouseDown && e.button == 0 && hovered)
                {
                    _onPick(_options[i]);
                    e.Use();
                    editorWindow.Close();
                    GUI.EndScrollView();
                    return;
                }
            }
            GUI.EndScrollView();

            DrawFooter(new Rect(rect.x + Pad, rect.yMax - Footer, rect.width - 2 * Pad, Footer));

            if (e.type == EventType.MouseMove && hover != _hover)
            {
                _hover = hover;
                editorWindow.Repaint();
            }
        }

        /// <summary>Why the hovered option clashes (tooltips can be slow to appear in popups), or a hint.</summary>
        void DrawFooter(Rect r)
        {
            string problem = _hover >= 0 && _hover < _problems.Count ? _problems[_hover] : null;
            if (problem != null)
            {
                Color old = GUI.contentColor;
                GUI.contentColor = CharacterEditorTheme.IncompatibleText;
                GUI.Label(r, "Incompatible: " + problem.Replace('\n', ' '), State.footer);
                GUI.contentColor = old;
            }
            else if (_problems.Exists(p => p != null))
            {
                GUI.Label(r, "Red options clash with the other parts of this character.", State.footer);
            }
        }

        static void Frame(Rect r, Color c, float w)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, w, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
        }
    }
}
