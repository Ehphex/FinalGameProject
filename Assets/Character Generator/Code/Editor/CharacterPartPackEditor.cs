using System;
using System.Collections.Generic;
using System.Linq;
using PixelCharacterGenerator.EditorTools.Art;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>Pictures of a pack part on the character (idle: front, side, back, side) for the inspectors.</summary>
    internal static class CharacterPackPreview
    {
        const int CropX = 10, CropW = 28, CropH = 22, Gap = 3;

        /// <summary>Rows added above the frame: a tall hat reaches above row 0 of the cell (the views show it there).</summary>
        const int Pad = 8;

        /// <summary>Order of the pictures, as indices into ArtFrames.Dirs (down, up, left, right).</summary>
        static readonly int[] DirOrder = { 0, 2, 1, 3 };

        static readonly Color32 DefaultHat = new Color32(196, 72, 84, 255), DefaultAccent = new Color32(240, 228, 200, 255);

        /// <summary>Changes whenever the picture of the part would change.</summary>
        public static int Key(CharacterPackPart part, Texture2D art) =>
            HashCode.Combine(part.id, part.fixedHatColor, part.hatColor, part.fixedHatAccentColor, part.hatAccentColor,
                HashCode.Combine(part.slot, part.hidesHair, art != null ? art.imageContentsHash : default));

        public static Texture2D Render(CharacterPackPart part, Func<Frame, Mask> drawing, int sheetLift = 0)
        {
            List<List<Frame>> rows = CharacterArtBuilder.Frames();
            if (rows == null || drawing == null || part == null) return null;
            var palette = new Dictionary<int, Rgba>
            {
                [R.Hat] = ToRgba(part.fixedHatColor ? (Color32)part.hatColor : DefaultHat),
                [R.HatAccent] = ToRgba(part.fixedHatAccentColor ? (Color32)part.hatAccentColor : DefaultAccent),
            };

            int width = DirOrder.Length * CropW + (DirOrder.Length - 1) * Gap;
            int height = CropH + Pad;
            var pixels = new Color32[width * height];
            for (int i = 0; i < DirOrder.Length; i++)
            {
                Frame frame = rows[DirOrder[i]][0]; // the first idle frame of that direction
                // no hair under a part that is a hairstyle itself, nor under a helmet that covers the whole head
                bool hair = part.slot != PartSlot.Hair && !(part.slot == PartSlot.Hat && part.hidesHair);
                Rgba[,] cell = Compose(frame, hair ? ArtHair.Original(frame) : new Mask(), Lift(drawing(frame), sheetLift), palette);
                for (int y = 0; y < height; y++)
                for (int x = 0; x < CropW; x++)
                {
                    Rgba c = cell[CropX + x, y];
                    pixels[(height - 1 - y) * width + i * (CropW + Gap) + x] = new Color32(c.R, c.G, c.B, c.A);
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        static Rgba ToRgba(Color32 c) => new Rgba(c.r, c.g, c.b);

        /// <summary>The part where the character shows it: <paramref name="rows"/> higher than in its sheet.</summary>
        static Mask Lift(Mask mask, int rows)
        {
            var res = new Mask();
            foreach (var kv in mask) res[(kv.Key.x, kv.Key.y - rows)] = kv.Value; // may go above row 0: see Pad
            return res;
        }

        /// <summary>The bald body, the hair, then the part (pixels flagged "behind" only where nothing is drawn yet).</summary>
        static Rgba[,] Compose(Frame frame, Mask hair, Mask part, Dictionary<int, Rgba> palette)
        {
            var cell = new Rgba[ArtFrames.CW, ArtFrames.CH + Pad]; // the frame starts at row Pad
            foreach (var kv in ArtHair.Bald(frame).Px)
            {
                var (x, y) = kv.Key;
                y += Pad;
                if (x < 0 || y < 0 || x >= ArtFrames.CW || y >= ArtFrames.CH + Pad) continue;
                Px p = kv.Value;
                cell[x, y] = p.Region == R.Fixed || p.Region == R.Outline ? p.C : ArtFrames.Shade(ArtFrames.DefaultColours[p.Region], p.Region, p.Tone);
            }
            foreach (bool behind in new[] { true, false })
            foreach (Mask mask in new[] { hair, part })
            foreach (var kv in mask)
            {
                var (x, y) = kv.Key;
                y += Pad;
                if (x < 0 || y < 0 || x >= ArtFrames.CW || y >= ArtFrames.CH + Pad) continue;
                if (((kv.Value.Flags & R.Behind) != 0) != behind) continue;
                if (behind && cell[x, y].A == 255) continue;
                cell[x, y] = Colour(kv.Value, palette);
            }
            return cell;
        }

        static Rgba Colour(MaskPx p, Dictionary<int, Rgba> palette)
        {
            switch (p.Region)
            {
                case R.Outline: return ArtFrames.Black;
                case R.White:
                case R.FlashWhite: return ArtFrames.White;
                case R.FlashRed: return ArtFrames.Red;
            }
            if (!palette.TryGetValue(p.Region, out Rgba c) && !ArtFrames.DefaultColours.TryGetValue(p.Region, out c)) return ArtFrames.Black;
            return ArtFrames.Shade(c, p.Region, p.Tone);
        }
    }

    /// <summary>Caches the preview of each part until its look changes.</summary>
    internal sealed class CharacterPackPreviewCache
    {
        readonly Dictionary<CharacterPackPart, (int key, Texture2D texture)> _cache = new Dictionary<CharacterPackPart, (int, Texture2D)>();

        public Texture2D Get(CharacterPackPart part, CharacterPartPack pack)
        {
            if (part == null || pack == null) return null;
            int key = CharacterPackPreview.Key(part, pack.ArtOf(part));
            if (_cache.TryGetValue(part, out var entry) && entry.key == key && entry.texture != null) return entry.texture;
            if (entry.texture != null) UnityEngine.Object.DestroyImmediate(entry.texture);
            Texture2D texture = CharacterPackPreview.Render(part, pack.PartDrawing(part), pack.SheetLift(part.id));
            _cache[part] = (key, texture);
            return texture;
        }

        public void Clear()
        {
            foreach (var entry in _cache.Values)
                if (entry.texture != null) UnityEngine.Object.DestroyImmediate(entry.texture);
            _cache.Clear();
        }
    }

    /// <summary>The pack inspector: SETUP / Remove, what is installed, a picture of every part.</summary>
    [CustomEditor(typeof(CharacterPartPack), true)]
    public class CharacterPartPackEditor : UnityEditor.Editor
    {
        const float PreviewScale = 2f;

        readonly CharacterPackPreviewCache _previews = new CharacterPackPreviewCache();
        List<string> _lastProblems;
        string _lastResult;
        bool _showSettings;
        GUIStyle _title;

        CharacterPartPack Pack => (CharacterPartPack)target;

        void OnDisable() => _previews.Clear();

        public override void OnInspectorGUI()
        {
            _title ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 15 };
            CharacterPartPack pack = Pack;
            List<CharacterPackPart> parts = pack.ValidParts.ToList();
            int installed = parts.Count(CharacterPartPack.IsInstalled);

            EditorGUILayout.LabelField($"{pack.packName}  ·  v{pack.version}", _title, GUILayout.Height(22));
            if (!string.IsNullOrWhiteSpace(pack.description)) EditorGUILayout.HelpBox(pack.description, MessageType.None);

            bool generatorFound = CharacterArtBuilder.Frames() != null;
            if (!generatorFound)
                EditorGUILayout.HelpBox("The Character Generator was not found in the project (its source art " +
                                        $"{CharacterArtBuilder.SourcePath} is missing). Import it first.", MessageType.Error);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(installed == 0 ? "Not installed in the generator yet."
                : installed == parts.Count ? $"All {parts.Count} parts are installed in the generator."
                : $"{installed} of {parts.Count} parts are installed in the generator.", EditorStyles.miniBoldLabel);

            using (new EditorGUI.DisabledScope(!generatorFound || parts.Count == 0))
            {
                Color old = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.55f, 0.9f, 0.6f);
                if (GUILayout.Button(new GUIContent(installed == 0 ? "SETUP" : "SETUP (update)",
                        "Copies the art of every part (the PNGs of the pack's Art folder) into the generator, adds the parts to the Character Library and gives " +
                        "them the settings below. Safe to press again after changing a setting."), GUILayout.Height(34)))
                    RunSetup(pack);
                GUI.backgroundColor = old;
            }
            using (new EditorGUI.DisabledScope(installed == 0))
            {
                if (GUILayout.Button("Remove from the generator", EditorStyles.miniButton) &&
                    EditorUtility.DisplayDialog("Remove " + pack.packName,
                        $"Delete the {installed} installed part(s) of this pack from the generator (masks and part assets)?\n\n" +
                        "Characters wearing them lose these parts. The pack itself stays: SETUP brings them back.", "Remove", "Cancel"))
                {
                    int removed = pack.Remove();
                    _lastProblems = null;
                    _lastResult = $"Removed {removed} part(s) from the generator.";
                }
            }

            if (_lastResult != null) EditorGUILayout.HelpBox(_lastResult, _lastProblems != null && _lastProblems.Count > 0 ? MessageType.Warning : MessageType.Info);
            if (_lastProblems != null)
                foreach (string problem in _lastProblems) EditorGUILayout.HelpBox(problem, MessageType.Warning);

            EditorGUILayout.Space(6);
            DrawParts(pack, parts);

            EditorGUILayout.Space(6);
            _showSettings = EditorGUILayout.Foldout(_showSettings, "Pack settings and part list", true);
            if (_showSettings) DrawDefaultInspector();
        }

        void RunSetup(CharacterPartPack pack)
        {
            try
            {
                EditorUtility.DisplayProgressBar(pack.packName, "Copying the art of the parts...", 0.3f);
                _lastProblems = pack.Setup();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            int installed = pack.ValidParts.Count(CharacterPartPack.IsInstalled);
            _lastResult = _lastProblems.Count == 0
                ? $"Done: {installed} part(s) in the generator. New characters can now get them (Generate / New Random Character)."
                : $"{installed} part(s) in the generator, {_lastProblems.Count} problem(s):";
            Debug.Log($"[Character] {pack.packName}: {_lastResult}" +
                      (_lastProblems.Count > 0 ? "\n" + string.Join("\n", _lastProblems) : ""), pack);
        }

        void DrawParts(CharacterPartPack pack, List<CharacterPackPart> parts)
        {
            Dictionary<Texture2D, CharacterPart> partsByMask = null;
            foreach (CharacterPackPart part in parts)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        bool isInstalled = CharacterPartPack.IsInstalled(part);
                        EditorGUILayout.LabelField(new GUIContent(part.Label, isInstalled ? CharacterEditorIcons.Check : null),
                            EditorStyles.boldLabel);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("Settings", EditorStyles.miniButtonLeft, GUILayout.Width(60)))
                            Select(part);
                        using (new EditorGUI.DisabledScope(!isInstalled))
                        {
                            if (GUILayout.Button("Part", EditorStyles.miniButtonRight, GUILayout.Width(44)))
                            {
                                partsByMask ??= CharacterAssetSetup.PartsByMask();
                                CharacterPart installedPart = CharacterPartPack.InstalledPart(part, partsByMask);
                                if (installedPart != null) Select(installedPart);
                            }
                        }
                    }
                    string colours = (part.fixedHatColor ? "fixed hat colour" : "") +
                                     (part.fixedHatColor && part.fixedHatAccentColor ? ", " : "") +
                                     (part.fixedHatAccentColor ? "fixed accent colour" : "");
                    EditorGUILayout.LabelField($"{part.slot} · id \"{part.id}\" · weight {part.weight}" +
                                               (colours.Length > 0 ? " · " + colours : " · colours from the generator"),
                        EditorStyles.miniLabel);
                    DrawPreview(_previews.Get(part, pack));
                }
            }
        }

        internal static void DrawPreview(Texture2D preview)
        {
            if (preview == null) return;
            Rect r = GUILayoutUtility.GetRect(preview.width * PreviewScale, preview.height * PreviewScale, GUILayout.ExpandWidth(false));
            GUI.DrawTexture(r, preview, ScaleMode.ScaleToFit);
        }

        static void Select(UnityEngine.Object o)
        {
            Selection.activeObject = o;
            EditorGUIUtility.PingObject(o);
        }
    }

    /// <summary>A pack part: its settings, its picture and the pack it belongs to.</summary>
    [CustomEditor(typeof(CharacterPackPart))]
    public class CharacterPackPartEditor : UnityEditor.Editor
    {
        readonly CharacterPackPreviewCache _previews = new CharacterPackPreviewCache();
        CharacterPartPack _pack;

        void OnEnable()
        {
            var part = (CharacterPackPart)target;
            _pack = CharacterPartPack.All().FirstOrDefault(p => p.parts != null && p.parts.Contains(part));
        }

        void OnDisable() => _previews.Clear();

        public override void OnInspectorGUI()
        {
            var part = (CharacterPackPart)target;
            CharacterPartPack pack = _pack;
            if (pack != null)
            {
                CharacterPartPackEditor.DrawPreview(_previews.Get(part, pack));
                EditorGUILayout.LabelField(CharacterPartPack.IsInstalled(part)
                    ? "Installed in the generator. Press SETUP on the pack to apply changed settings."
                    : "Not installed yet: press SETUP on the pack.", EditorStyles.miniLabel);
                if (GUILayout.Button($"Open the pack ({pack.packName})", EditorStyles.miniButton))
                {
                    Selection.activeObject = pack;
                    EditorGUIUtility.PingObject(pack);
                }
                EditorGUILayout.Space(4);
            }
            else EditorGUILayout.HelpBox("This part belongs to no pack: add it to a pack's part list.", MessageType.Info);
            DrawDefaultInspector();
        }
    }
}
