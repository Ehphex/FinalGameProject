using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Character maker in the inspector of a CharacterData: an animated preview, Generate, palette harmony, a row of part
    /// boxes (click one for a grid of every option shown on this character, clashing ones marked red; each with a lock and
    /// a random button), the colour of every region, and a lock on every part, colour and the name - Generate and the
    /// palette buttons only re-roll what is not locked.
    /// Nothing is baked: every change goes straight to the CharacterViews (palette shader), so colours update live while
    /// you drag; the id, the thumbnail and the uniqueness check follow a moment after you stop.
    /// </summary>
    [CustomEditor(typeof(CharacterData))]
    public class CharacterDataEditor : UnityEditor.Editor
    {
        const string PrefHarmony = "CharacterGenerator.Maker.Harmony";
        const double RefreshDelay = 0.15;
        const int PreviewCrop = 32;   // the preview shows the middle 32x32 of the 48x32 cell

        static readonly CharacterAnim[] PreviewAnims = CharacterSheet.Anims;
        static readonly string[] PreviewAnimLabels = System.Array.ConvertAll(CharacterSheet.Anims, a => a.ToString());
        static readonly CharacterDirection[] PreviewDirs =
            { CharacterDirection.Left, CharacterDirection.Up, CharacterDirection.Down, CharacterDirection.Right };

        // the preview settings are shared by every character (pick Walk once, see every character walk)
        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public CharacterAnim previewAnim = CharacterAnim.Idle; public CharacterDirection previewDir = CharacterDirection.Down; public bool previewPlaying = true; public GUIStyle boxTitle; public GUIStyle boxName; public GUIStyle nameStyle; }

        static readonly StaticState State = new StaticState();

        CharacterLibrary _library;
        PaletteHarmony _harmony;
        string _uniqueInfo;
        MessageType _uniqueType = MessageType.None;
        string _generateInfo;
        List<string> _problems = new List<string>();
        List<CharacterData> _others;
        int _othersVersion = -1;
        int _seenCacheVersion;
        Texture2D _thumb;
        CharacterLook _thumbLook;
        int _thumbRevision = int.MinValue;

        // animated preview: one cell baked whenever the frame, the animation, the direction or the look changes
        CharacterBaker.CellBaker _baker;
        Texture2D _previewTex;
        Color32[] _previewBuffer;
        int _previewFrame;
        float _previewTime;
        double _lastTick;
        int _bakedKey = -1, _bakedRevision = int.MinValue;
        CharacterLook _bakedLook;


        /// <summary>What the part boxes show for one slot - worked out once per change of the look, not per GUI event.</summary>
        sealed class SlotInfo
        {
            public string Problem;
            public readonly GUIContent Title = new GUIContent();
            public readonly GUIContent Box = new GUIContent();
            public readonly GUIContent Name = new GUIContent();
            public readonly GUIContent Dice = new GUIContent();
            public readonly GUIContent DiceLocked = new GUIContent();
        }

        readonly SlotInfo[] _slotInfo = new SlotInfo[CharacterSchema.SlotCount];
        CharacterLook _slotLook;
        int _slotRevision = int.MinValue;
        static readonly Dictionary<(string, bool), GUIContent> LockContents = new Dictionary<(string, bool), GUIContent>();

        bool _refreshPending;
        double _refreshAt;

        CharacterData Character => (CharacterData)target;
        CharacterLook Look => Character.look;
        CharacterLocks Locks => Character.locks ??= new CharacterLocks();

        static bool InImportWorker => AssetDatabase.IsAssetImportWorkerProcess();

        // ------------------------------------------------------------------ lifecycle
        void OnEnable()
        {
            // Unity also creates this editor in background import processes (Project window previews): do nothing there
            if (InImportWorker) return;
            Character.look ??= new CharacterLook();
            Character.locks ??= new CharacterLocks();
            _library = Character.library != null ? Character.library : CharacterAssetSetup.FindLibrary();
            _harmony = (PaletteHarmony)EditorPrefs.GetInt(PrefHarmony, 0);
            UpdateThumb();
            UpdateUniqueness();
            Undo.undoRedoPerformed += OnUndo;
            EditorApplication.update += Tick;
            _seenCacheVersion = CharacterAssetCache.Version;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndo;
            EditorApplication.update -= Tick;
            if (_refreshPending && Character != null) RefreshNow(); // don't lose the id of the last change
            if (_thumb != null) DestroyImmediate(_thumb);
            if (_previewTex != null) DestroyImmediate(_previewTex);
        }

        void OnUndo()
        {
            if (Character == null) return;
            Character.NotifyChanged();
            ScheduleRefresh();
        }

        /// <summary>
        /// Moves the preview animation on, and refreshes id / uniqueness once nothing changed for a moment (colour
        /// dragging stays smooth; the pictures themselves follow every change at once, see <see cref="EnsurePictures"/>).
        /// </summary>
        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Min((float)(now - _lastTick), 0.1f);
            _lastTick = now;
            if (_seenCacheVersion != CharacterAssetCache.Version)
            {
                // a character was created / deleted / moved: compare against the new set
                _seenCacheVersion = CharacterAssetCache.Version;
                ScheduleRefresh();
            }
            if (State.previewPlaying && _library != null) AdvancePreview(dt);
            if (_refreshPending && now >= _refreshAt) RefreshNow();
        }

        void AdvancePreview(float dt)
        {
            int count = CharacterSheet.FrameCount(State.previewAnim);
            float weight = CharacterSheet.FrameWeight(State.previewAnim, _previewFrame);
            // one-shot animations hold their last frame a moment before the preview starts them again
            if (!CharacterSheet.Loops(State.previewAnim) && _previewFrame == count - 1) weight *= 5f;
            _previewTime += dt * CharacterSheet.DefaultFps(State.previewAnim) / weight;
            if (_previewTime < 1f) return;
            _previewTime = 0f;
            _previewFrame = (_previewFrame + 1) % count;
            Repaint();
        }

        void ScheduleRefresh()
        {
            _refreshPending = true;
            _refreshAt = EditorApplication.timeSinceStartup + RefreshDelay;
        }

        /// <summary>The look changed: the views update at once (palette), the rest a moment later.</summary>
        void LookChanged(bool immediate)
        {
            if (Character.library == null) Character.library = _library;
            EditorUtility.SetDirty(Character);
            Character.NotifyChanged();
            if (immediate) RefreshNow();
            else ScheduleRefresh();
        }

        void RefreshNow()
        {
            if (Character == null) return;
            _refreshPending = false;
            Character.RefreshId();
            EditorUtility.SetDirty(Character);
            _baker = null; // the sheets may have been rebuilt
            UpdateThumb();
            UpdateUniqueness();
            Repaint();
        }

        void UpdateThumb()
        {
            _thumb = CharacterBaker.BakeCellTexture(Look, _library, CharacterAnim.Idle, CharacterDirection.Down, 0, _thumb);
            _thumbLook = Look;
            _thumbRevision = Look != null ? Look.Revision : 0;
        }

        /// <summary>Labels, tooltips and clashes of the part boxes (the clash check clones the look and runs every rule twice).</summary>
        void UpdateSlotInfo()
        {
            foreach (PartSlot slot in CharacterSchema.Slots)
            {
                SlotInfo info = _slotInfo[(int)slot] ??= new SlotInfo();
                CharacterPart current = Look.GetPart(slot);
                string label = current == null ? CharacterPartPicker.NoneLabel(slot) : current.Label;
                info.Problem = CharacterGenerator.Incompatibility(Look, slot, current, _library);
                info.Title.text = " " + slot;
                info.Box.tooltip = $"{slot}: {label}\nClick to see every option on this character" +
                                   (info.Problem != null ? "\n\n" + info.Problem : "");
                info.Name.text = label;
                info.Name.tooltip = label;
                info.Dice.tooltip = "Random " + slot;
                info.DiceLocked.tooltip = slot + " is locked";
            }
            _slotLook = Look;
            _slotRevision = Look.Revision;
        }

        /// <summary>Re-bakes the part thumbnails and the preview frame when the look changed (also while a colour is dragged).</summary>
        void EnsurePictures()
        {
            if (_library == null || Look == null) return;
            if (_thumb == null || _thumbLook != Look || _thumbRevision != Look.Revision) UpdateThumb();
            if (_slotLook != Look || _slotRevision != Look.Revision) UpdateSlotInfo();

            int frame = Mathf.Clamp(_previewFrame, 0, CharacterSheet.FrameCount(State.previewAnim) - 1);
            int key = ((int)State.previewAnim * 8 + (int)State.previewDir) * 16 + frame;
            if (_previewTex != null && key == _bakedKey && _bakedLook == Look && _bakedRevision == Look.Revision) return;
            _baker ??= new CharacterBaker.CellBaker(_library);
            _previewBuffer = _baker.Bake(Look, State.previewAnim, State.previewDir, frame, _previewBuffer);
            if (_previewBuffer == null) return;
            if (_previewTex == null)
            {
                _previewTex = CharacterBaker.NewCellTexture();
                _previewTex.hideFlags = HideFlags.HideAndDontSave;
            }
            _previewTex.SetPixels32(_previewBuffer);
            _previewTex.Apply(false);
            _bakedKey = key;
            _bakedLook = Look;
            _bakedRevision = Look.Revision;
        }

        /// <summary>The other characters of the project (from the shared cache - no FindAssets per selection).</summary>
        List<CharacterData> Others
        {
            get
            {
                if (_others == null || _othersVersion != CharacterAssetCache.Version)
                {
                    _others = CharacterAssetCache.Characters.Where(c => c != null && c != Character).ToList();
                    _othersVersion = CharacterAssetCache.Version;
                }
                _others.RemoveAll(c => c == null);
                return _others;
            }
        }

        /// <summary>
        /// Rule problems + how close the nearest other character is. Exact copies (same id) are reported as such;
        /// characters without a look are skipped (they used to make "closest" null).
        /// </summary>
        void UpdateUniqueness()
        {
            _problems = CharacterGenerator.FindProblems(Look, _library);
            _uniqueType = MessageType.None;
            if (Look == null)
            {
                _uniqueInfo = null;
                return;
            }

            CharacterData closest = null;
            float min = float.MaxValue;
            var copies = new List<string>();
            foreach (CharacterData o in Others)
            {
                if (o.look == null) continue;
                if (!string.IsNullOrEmpty(o.id) && o.id == Character.id) copies.Add(o.characterName);
                float d = CharacterGenerator.Difference(Look, o.look, _library);
                if (d < min) { min = d; closest = o; }
            }

            if (closest == null)
            {
                _uniqueInfo = "No other characters yet.";
                _uniqueType = MessageType.Info;
                return;
            }
            if (copies.Count > 0)
            {
                _uniqueInfo = "Identical look to: " + string.Join(", ", copies) + ". Generate again or change a part / colour.";
                _uniqueType = MessageType.Error;
                return;
            }
            float threshold = CharacterGenerator.MinDifference(_library);
            bool unique = min >= threshold;
            _uniqueInfo = (unique ? "Unique look. " : "Very similar to another character. ") +
                          $"Most similar: {closest.characterName} - difference {min:0.00} (min {threshold:0.00})";
            _uniqueType = unique ? MessageType.Info : MessageType.Warning;
        }

        // ------------------------------------------------------------------ GUI
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            if (_library == null)
            {
                EditorGUILayout.HelpBox("No CharacterLibrary yet. Build the art (CharacterArtBuilder.BuildAll) " +
                                        "and press the button.", MessageType.Warning);
                if (GUILayout.Button("Rebuild Library")) _library = CharacterAssetSetup.Rebuild(true);
                if (_library == null) return;
            }

            EnsurePictures();
            EditorGUIUtility.SetIconSize(new Vector2(16, 16));
            try
            {
                DrawTitle();
                EditorGUILayout.Space(4);
                DrawPreview();
                EditorGUILayout.Space(4);
                DrawGenerate();
                EditorGUILayout.Space(4);
                DrawParts();
                EditorGUILayout.Space(4);
                DrawColors();
            }
            finally
            {
                EditorGUIUtility.SetIconSize(Vector2.zero);
            }
            EditorGUILayout.Space(6);

            EditorGUI.BeginChangeCheck();
            DrawPropertiesExcluding(serializedObject, "m_Script", "look", "id", "locks");
            bool changed = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();
            if (changed) Character.NotifyChanged();
        }

        void DrawTitle()
        {
            GUIStyle style = State.nameStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(string.IsNullOrEmpty(Character.characterName) ? "Unnamed" : Character.characterName, style,
                GUILayout.Height(22));
            GUILayout.FlexibleSpace();
            LockButton(Locks.name, "the name", v => Locks.name = v, 22f);
            EditorGUILayout.EndHorizontal();
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.TextField("ID", Character.id);
            if (!string.IsNullOrEmpty(_uniqueInfo)) EditorGUILayout.HelpBox(_uniqueInfo, _uniqueType);
            if (_problems != null && _problems.Count > 0)
                EditorGUILayout.HelpBox(string.Join("\n", _problems), MessageType.Warning);
            if (!string.IsNullOrEmpty(_generateInfo)) EditorGUILayout.HelpBox(_generateInfo, MessageType.Warning);
        }

        void DrawGenerate()
        {
            EditorGUILayout.BeginHorizontal();
            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = CharacterEditorTheme.GenerateButton;
            string tip = Locks.Any ? "A new character - locked parts, colours and the name stay" : "A new character";
            if (GUILayout.Button(new GUIContent(" Generate", CharacterEditorIcons.Dice, tip), GUILayout.Height(30)))
                Generate();
            GUI.backgroundColor = oldBg;
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(170)))
            {
                EditorGUI.BeginChangeCheck();
                _harmony = (PaletteHarmony)EditorGUILayout.EnumPopup(_harmony);
                if (EditorGUI.EndChangeCheck()) EditorPrefs.SetInt(PrefHarmony, (int)_harmony);
                EditorGUILayout.BeginHorizontal();
                foreach (Color c in CharacterGenerator.SchemePreview(_harmony == PaletteHarmony.Auto ? Look.harmony : _harmony,
                             Look.GetColor(CharacterRegion.Top)))
                    EditorGUI.DrawRect(GUILayoutUtility.GetRect(16, 12, GUILayout.Width(16)), c);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(!Locks.Any))
                    if (GUILayout.Button(new GUIContent("Unlock all", "Remove every lock"), EditorStyles.miniButton))
                        Change("Unlock All", () => Locks.Clear(), false);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent(" New palette", CharacterEditorIcons.Palette,
                    "A new main colour + matching clothes / hat colours (locked colours stay)")))
                Change("New Palette", () => CharacterGenerator.ApplyHarmony(Look, _harmony, CharacterGenerator.NewSeed(), true, _library, Locks));
            if (GUILayout.Button(new GUIContent(" Keep main colour", CharacterEditorIcons.Palette,
                    "Re-pick the other clothes / hat colours around the top colour (locked colours stay)")))
                Change("Palette", () => CharacterGenerator.ApplyHarmony(Look, _harmony, CharacterGenerator.NewSeed(), false, _library, Locks));
            if (GUILayout.Button(new GUIContent(" Hair & eyes", CharacterEditorIcons.Hair,
                    "New natural hair / eye colours (skin only if the library varies it; locked colours stay)")))
                Change("Body Colours", () => CharacterGenerator.RollBodyColors(Look, CharacterGenerator.NewSeed(), _library, Locks));
            EditorGUILayout.EndHorizontal();
        }

        void Generate()
        {
            Undo.RecordObject(Character, "Generate Character");
            List<CharacterData> others = Others;
            CharacterGenerator.Result result = CharacterGenerator.Generate(Character, _library, CharacterGenerator.NewSeed(),
                others.Select(o => o.look), new HashSet<string>(others.Select(o => o.characterName)), _harmony);
            _generateInfo = result.unique
                ? null
                : $"No look different enough from the others was found in {result.attempts} attempts" +
                  (Locks.Any ? " - the locks leave little to change. Unlock something and generate again." : ".");
            LookChanged(true);
        }

        // ------------------------------------------------------------------ preview

        /// <summary>
        /// The character as it will look in the game, animated: pick the animation and the direction, pause on a frame.
        /// Follows every change at once (parts, colours, Generate) - nothing is baked for it but one 48x32 frame.
        /// </summary>
        void DrawPreview()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                float avail = EditorGUIUtility.currentViewWidth - 44f;
                int scale = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(avail, 224f) / PreviewCrop), 3, 7);
                float size = PreviewCrop * scale;
                Rect area = GUILayoutUtility.GetRect(0f, size + 8f, GUILayout.ExpandWidth(true));
                var picture = new Rect(Mathf.Round(area.x + (area.width - size) / 2f), area.y + 4f, size, size);
                if (Event.current.type == EventType.Repaint)
                {
                    EditorGUI.DrawRect(picture, CharacterEditorTheme.ThumbBackground);
                    if (_previewTex != null)
                    {
                        float x0 = (CharacterSheet.CellWidth - PreviewCrop) / 2f / CharacterSheet.CellWidth;
                        GUI.DrawTextureWithTexCoords(picture, _previewTex, new Rect(x0, 0f, PreviewCrop / (float)CharacterSheet.CellWidth, 1f), true);
                    }
                    FrameRect(picture, CharacterEditorTheme.HoverFrame, 1f);
                }

                // animation
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                int current = System.Array.IndexOf(PreviewAnims, State.previewAnim);
                int picked = GUILayout.Toolbar(current, PreviewAnimLabels, EditorStyles.miniButton, GUILayout.MaxWidth(360f));
                if (picked != current && picked >= 0)
                {
                    State.previewAnim = PreviewAnims[picked];
                    _previewFrame = 0;
                    _previewTime = 0f;
                }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();

                // direction, play / pause, frame
                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                for (int i = 0; i < PreviewDirs.Length; i++)
                {
                    CharacterDirection d = PreviewDirs[i];
                    GUIStyle style = i == 0 ? EditorStyles.miniButtonLeft : i == PreviewDirs.Length - 1 ? EditorStyles.miniButtonRight : EditorStyles.miniButtonMid;
                    bool on = GUILayout.Toggle(State.previewDir == d, new GUIContent(DirectionIcon(d), "Face " + d.ToString().ToLowerInvariant()),
                        style, GUILayout.Width(28), GUILayout.Height(18));
                    if (on && State.previewDir != d) State.previewDir = d;
                }
                GUILayout.Space(8f);
                if (GUILayout.Button(new GUIContent(State.previewPlaying ? CharacterEditorIcons.Pause : CharacterEditorIcons.Play,
                        State.previewPlaying ? "Pause on this frame" : "Play"), EditorStyles.miniButton, GUILayout.Width(28), GUILayout.Height(18)))
                    State.previewPlaying = !State.previewPlaying;
                using (new EditorGUI.DisabledScope(State.previewPlaying))
                {
                    if (GUILayout.Button(new GUIContent(CharacterEditorIcons.ArrowRight, "Next frame"), EditorStyles.miniButton,
                            GUILayout.Width(24), GUILayout.Height(18)))
                        _previewFrame = (_previewFrame + 1) % CharacterSheet.FrameCount(State.previewAnim);
                }
                GUILayout.Label($"{_previewFrame + 1} / {CharacterSheet.FrameCount(State.previewAnim)}", EditorStyles.miniLabel, GUILayout.Width(36));
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
        }

        static Texture2D DirectionIcon(CharacterDirection d) => d switch
        {
            CharacterDirection.Left => CharacterEditorIcons.ArrowLeft,
            CharacterDirection.Up => CharacterEditorIcons.ArrowUp,
            CharacterDirection.Right => CharacterEditorIcons.ArrowRight,
            _ => CharacterEditorIcons.ArrowDown,
        };

        // ------------------------------------------------------------------ parts

        /// <summary>
        /// One box per slot in a row: the slot, a picture of the current part on this character and its name. Click a box
        /// to pick from a grid of every option (clashing ones marked red); under it the lock and the random button.
        /// </summary>
        void DrawParts()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Parts", EditorStyles.boldLabel);
                PartSlot[] slots = CharacterGenerator.Slots;
                const float gap = 6f, header = 18f, nameHeight = 15f, buttonsHeight = 18f;
                float avail = EditorGUIUtility.currentViewWidth - 44f;
                float boxWidth = Mathf.Floor(Mathf.Clamp((avail - gap * (slots.Length - 1)) / slots.Length, 48f, 108f));
                float boxHeight = Mathf.Round(boxWidth * 2f / 3f);
                float total = header + boxHeight + nameHeight + buttonsHeight + 4f;

                Rect row = GUILayoutUtility.GetRect(0f, total, GUILayout.ExpandWidth(true));
                float used = boxWidth * slots.Length + gap * (slots.Length - 1);
                float x = Mathf.Round(row.x + Mathf.Max(0f, (row.width - used) / 2f));
                for (int i = 0; i < slots.Length; i++)
                    DrawPartBox(new Rect(x + i * (boxWidth + gap), row.y, boxWidth, total), slots[i], header, boxHeight, nameHeight, buttonsHeight);

                foreach (PartSlot slot in slots)
                    if (Look.IsHidden(slot))
                        EditorGUILayout.HelpBox($"{Look.GetPart(slot).Label} is hidden under the hat.", MessageType.None);
            }
        }

        void DrawPartBox(Rect r, PartSlot slot, float header, float boxHeight, float nameHeight, float buttonsHeight)
        {
            State.boxTitle ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
            State.boxName ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, clipping = TextClipping.Clip };

            SlotInfo info = _slotInfo[(int)slot];
            if (info == null) return;
            bool locked = Locks.IsLocked(slot);
            string problem = info.Problem;

            info.Title.image = CharacterEditorIcons.ForSlot(slot); // a reference: the icons are cached
            GUI.Label(new Rect(r.x, r.y, r.width, header), info.Title, State.boxTitle);

            var box = new Rect(r.x, r.y + header, r.width, boxHeight);
            bool hovered = box.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(box, CharacterEditorTheme.ThumbBackground);
                if (_thumb != null) GUI.DrawTextureWithTexCoords(box, _thumb, CharacterPartPicker.CropUV(slot), true);
                if (hovered) EditorGUI.DrawRect(box, CharacterEditorTheme.HoverOverlay);
                if (problem != null) FrameRect(box, CharacterEditorTheme.IncompatibleFrame, 2f);
                else FrameRect(box, hovered ? CharacterEditorTheme.SelectedFrame : CharacterEditorTheme.HoverFrame, hovered ? 2f : 1f);
                DrawMenuMark(box);
            }
            if (GUI.Button(box, info.Box, GUIStyle.none))
            {
                CharacterPart current = Look.GetPart(slot);
                var options = new List<CharacterPart> { null };
                options.AddRange(_library.GetList(slot).Where(p => p != null));
                PopupWindow.Show(box, new CharacterPartPicker(slot, options, current, Look.Clone(), _library, p => SetPart(slot, p)));
            }

            Color old = GUI.contentColor;
            if (problem != null) GUI.contentColor = CharacterEditorTheme.IncompatibleText;
            GUI.Label(new Rect(r.x - 2f, box.yMax + 1f, r.width + 4f, nameHeight), info.Name, State.boxName);
            GUI.contentColor = old;

            // lock + random, sharing the width of the box
            float y = box.yMax + nameHeight + 2f, half = Mathf.Floor((r.width - 2f) / 2f);
            LockButton(new Rect(r.x, y, half, buttonsHeight), locked, slot.ToString(), v => Locks.SetLocked(slot, v));
            using (new EditorGUI.DisabledScope(locked))
            {
                GUIContent dice = locked ? info.DiceLocked : info.Dice;
                dice.image = CharacterEditorIcons.Dice;
                if (GUI.Button(new Rect(r.xMax - half, y, half, buttonsHeight), dice, EditorStyles.miniButton))
                    Change("Random " + slot, () => CharacterGenerator.RollSlot(Look, slot, CharacterGenerator.NewSeed(), _library, Locks));
            }
        }

        /// <summary>A small triangle in the bottom-right corner: "this opens a menu".</summary>
        static void DrawMenuMark(Rect box)
        {
            Color c = CharacterEditorTheme.HoverFrame;
            float x = box.xMax - 10f, y = box.yMax - 7f;
            EditorGUI.DrawRect(new Rect(x, y, 7f, 1f), c);
            EditorGUI.DrawRect(new Rect(x + 1f, y + 1f, 5f, 1f), c);
            EditorGUI.DrawRect(new Rect(x + 2f, y + 2f, 3f, 1f), c);
            EditorGUI.DrawRect(new Rect(x + 3f, y + 3f, 1f, 1f), c);
        }

        static void FrameRect(Rect r, Color c, float w)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - w, r.width, w), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, w, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - w, r.y, w, r.height), c);
        }

        void SetPart(PartSlot slot, CharacterPart part)
        {
            if (Character == null) return;
            Change("Change " + slot, () =>
            {
                Look.SetPart(slot, part);
                CharacterGenerator.ApplyRules(Look, _library, Locks); // e.g. cat ears take the hair colour
            });
        }

        void DrawColors()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Colours", EditorStyles.boldLabel);
                CharacterRegion[] regions = CharacterSchema.ColorRegions;
                for (int i = 0; i < regions.Length; i += 2)
                {
                    EditorGUILayout.BeginHorizontal();
                    for (int j = i; j < Mathf.Min(i + 2, regions.Length); j++)
                    {
                        CharacterRegion region = regions[j];
                        GUILayout.Label(ColorLabel(region), GUILayout.Width(74));
                        LockButton(Locks.IsLocked(region), ColorLabel(region), v => Locks.SetLocked(region, v), 18f);
                        EditorGUI.BeginChangeCheck();
                        Color c = EditorGUILayout.ColorField(GUIContent.none, Look.GetColor(region), true, false, false,
                            GUILayout.MinWidth(50));
                        if (EditorGUI.EndChangeCheck())
                        {
                            Undo.RecordObject(Character, "Change Colour");
                            Look.SetColor(region, c);
                            LookChanged(false); // live in the views, id / thumbnail when you stop dragging
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }
        }

        /// <summary>A padlock toggle: locked = Generate and the palette buttons keep this.</summary>
        void LockButton(bool locked, string what, System.Action<bool> set, float height)
        {
            if (GUILayout.Button(LockContent(locked, what), EditorStyles.miniButton, GUILayout.Width(22), GUILayout.Height(height)))
                ToggleLock(locked, set);
        }

        void LockButton(Rect r, bool locked, string what, System.Action<bool> set)
        {
            if (GUI.Button(r, LockContent(locked, what), EditorStyles.miniButton)) ToggleLock(locked, set);
        }

        static GUIContent LockContent(bool locked, string what)
        {
            if (!LockContents.TryGetValue((what, locked), out GUIContent content))
                LockContents[(what, locked)] = content = new GUIContent(string.Empty,
                    locked ? $"Locked: Generate keeps {what}. Click to unlock." : $"Lock {what} so Generate keeps it");
            content.image = CharacterEditorIcons.Lock(locked);
            return content;
        }

        void ToggleLock(bool locked, System.Action<bool> set)
        {
            Undo.RecordObject(Character, locked ? "Unlock" : "Lock");
            set(!locked);
            EditorUtility.SetDirty(Character);
        }

        static string ColorLabel(CharacterRegion r) => r switch
        {
            CharacterRegion.Top => "Jacket / top",
            CharacterRegion.Shirt => "Shirt",
            CharacterRegion.HatAccent => "Hat accent",
            CharacterRegion.Accent => "Details",
            _ => r.ToString(),
        };

        // ------------------------------------------------------------------ helpers
        void Change(string undoName, System.Action action, bool lookChanged = true)
        {
            Undo.RecordObject(Character, undoName);
            action();
            if (lookChanged) LookChanged(true);
            else EditorUtility.SetDirty(Character);
        }

        // Project window icon: the front idle frame painted on the CPU (needs nothing baked)
        public override Texture2D RenderStaticPreview(string assetPath, Object[] subAssets, int width, int height)
        {
            CharacterData data = Character;
            if (data == null) return null;
            CharacterLibrary library = data.library != null ? data.library : CharacterAssetSetup.FindLibrary();
            Color32[] cell = CharacterBaker.BakeCell(data.look, library, CharacterAnim.Idle, CharacterDirection.Down, 0);
            if (cell == null) return null;
            // square crop around the body (cells are 48x32)
            const int size = CharacterSheet.CellHeight;
            int x0 = (CharacterSheet.CellWidth - size) / 2;
            var dst = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                dst[y * width + x] = cell[(y * size / height) * CharacterSheet.CellWidth + x0 + x * size / width];
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels32(dst);
            tex.Apply();
            return tex;
        }
    }
}
