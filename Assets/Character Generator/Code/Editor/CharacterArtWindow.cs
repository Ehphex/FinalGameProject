using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCharacterGenerator.EditorTools.Art;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Parts and Art window (<see cref="Open"/>): rebuild the character art from the source, make new parts without code
    /// (part recipes: a drawing and / or recolour rules), the paint palette and a check of every part.
    /// </summary>
    public class CharacterArtWindow : EditorWindow
    {
        PartSlot _newSlot = PartSlot.Hat;
        string _newId = "my_part";
        bool _newWithDrawing = true;
        Vector2 _scroll;
        List<string> _maskIssues = new List<string>();

        /// <summary>Opens the window (no menu entry: call it from code, e.g. from your own tool).</summary>
        public static void Open()
        {
            var w = GetWindow<CharacterArtWindow>("Parts and Art");
            w.minSize = new Vector2(520, 520);
        }

        void OnEnable() => CheckMasks();

        void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawSource();
            EditorGUILayout.Space(6);
            DrawNewPart();
            EditorGUILayout.Space(6);
            DrawRecipes();
            EditorGUILayout.Space(6);
            DrawPalette();
            EditorGUILayout.Space(6);
            DrawMaskCheck();
            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------ source
        void DrawSource()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Character art", EditorStyles.boldLabel);
                var source = AssetDatabase.LoadAssetAtPath<Texture2D>(CharacterArtBuilder.SourcePath);
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField("Source", source, typeof(Texture2D), false);
                EditorGUILayout.LabelField(
                    "Idle, walk, hurt and death come from the source; happy / angry, the masks and the built-in parts are " +
                    "built from it in C#. Saving the source rebuilds everything automatically.", EditorStyles.wordWrappedMiniLabel);
                if (GUILayout.Button("Rebuild all art", GUILayout.Height(26)))
                {
                    CharacterArtBuilder.BuildAll(true);
                    CheckMasks();
                }
            }
        }

        // ------------------------------------------------------------------ new part
        void DrawNewPart()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("New part (no code)", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "1. Create the part. 2. Open its drawing (192x32: down, up, left, right) in your painting app, put " +
                    "Authoring/PartGuide.png under it as a layer and paint with the colours of PartPalette.png. " +
                    "Semi-transparent pixels = behind the body; leave \"left\" empty to mirror \"right\". " +
                    "3. Save - the part is rebuilt for every frame and appears in the generator. " +
                    "Instead of / besides a drawing, a part can recolour regions (e.g. jacket -> shirt).",
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.BeginHorizontal();
                _newSlot = (PartSlot)EditorGUILayout.EnumPopup(_newSlot, GUILayout.Width(80));
                _newId = EditorGUILayout.TextField(_newId);
                _newWithDrawing = GUILayout.Toggle(_newWithDrawing, "with drawing", GUILayout.Width(95));
                if (GUILayout.Button("Create", GUILayout.Width(70)))
                {
                    CharacterPartRecipe recipe = CharacterArtBuilder.CreateRecipe(_newSlot, _newId, _newWithDrawing);
                    Selection.activeObject = recipe;
                    EditorGUIUtility.PingObject(recipe);
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Show guide")) Ping(CharacterArtBuilder.GuidePath);
                if (GUILayout.Button("Show palette")) Ping(CharacterArtBuilder.PalettePath);
                if (GUILayout.Button("Open drawings folder"))
                {
                    CharacterAssetSetup.EnsureFolder(CharacterArtBuilder.DrawingsRoot);
                    EditorUtility.RevealInFinder(CharacterArtBuilder.FullPath(CharacterArtBuilder.DrawingsRoot));
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        static void Ping(string path)
        {
            Object o = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (o == null)
            {
                CharacterArtBuilder.BuildAll(false);
                o = AssetDatabase.LoadAssetAtPath<Object>(path);
            }
            if (o != null) EditorGUIUtility.PingObject(o);
        }

        // ------------------------------------------------------------------ recipes
        void DrawRecipes()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                List<CharacterPartRecipe> recipes = CharacterArtBuilder.AllRecipes().ToList();
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label($"Part recipes ({recipes.Count})", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Rebuild recipes", EditorStyles.miniButton, GUILayout.Width(110)))
                    CharacterArtBuilder.BuildRecipes(true);
                EditorGUILayout.EndHorizontal();
                if (recipes.Count == 0)
                    EditorGUILayout.LabelField("No recipes yet - create one above.", EditorStyles.miniLabel);
                foreach (CharacterPartRecipe recipe in recipes)
                {
                    EditorGUILayout.BeginHorizontal();
                    bool ok = recipe.issues == null || recipe.issues.Count == 0;
                    GUILayout.Label(ok ? CharacterEditorIcons.Check : CharacterEditorIcons.Warning, GUILayout.Width(18), GUILayout.Height(16));
                    GUILayout.Label($"{recipe.slot} / {recipe.displayName}  ({recipe.id})");
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(recipe.drawing == null))
                        if (GUILayout.Button("Edit drawing", EditorStyles.miniButtonLeft, GUILayout.Width(85)))
                            EditorUtility.OpenWithDefaultApp(CharacterArtBuilder.FullPath(AssetDatabase.GetAssetPath(recipe.drawing)));
                    if (GUILayout.Button("Select", EditorStyles.miniButtonRight, GUILayout.Width(55)))
                    {
                        Selection.activeObject = recipe;
                        EditorGUIUtility.PingObject(recipe);
                    }
                    EditorGUILayout.EndHorizontal();
                    if (!ok)
                        foreach (string issue in recipe.issues)
                            EditorGUILayout.HelpBox(issue, MessageType.Warning);
                }
            }
        }

        // ------------------------------------------------------------------ palette legend
        void DrawPalette()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Part palette (paint drawings with exactly these colours)", EditorStyles.boldLabel);
                ArtPalette.Key[] keys = ArtPalette.Keys;
                for (int i = 0; i < keys.Length; i += 2)
                {
                    EditorGUILayout.BeginHorizontal();
                    for (int j = i; j < Mathf.Min(i + 2, keys.Length); j++)
                    {
                        ArtPalette.Key k = keys[j];
                        Rect r = GUILayoutUtility.GetRect(18, 16, GUILayout.Width(18), GUILayout.Height(16));
                        EditorGUI.DrawRect(r, new Color32(k.Colour.R, k.Colour.G, k.Colour.B, 255));
                        GUILayout.Label($"{k.Name}", GUILayout.Width(130));
                        EditorGUILayout.SelectableLabel($"#{k.Colour.R:X2}{k.Colour.G:X2}{k.Colour.B:X2}",
                            GUILayout.Width(70), GUILayout.Height(16));
                    }
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.LabelField("Any colour with alpha below 250 is drawn behind the body.", EditorStyles.miniLabel);
            }
        }

        // ------------------------------------------------------------------ check of all part masks
        void DrawMaskCheck()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label("Part masks check", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Check", EditorStyles.miniButton, GUILayout.Width(60))) CheckMasks();
                EditorGUILayout.EndHorizontal();
                if (_maskIssues.Count == 0)
                {
                    EditorGUIUtility.SetIconSize(new Vector2(14, 14));
                    EditorGUILayout.LabelField(new GUIContent(" Every mask in Art/Parts has the right size and only known regions.",
                        CharacterEditorIcons.Check), EditorStyles.miniLabel);
                    EditorGUIUtility.SetIconSize(Vector2.zero);
                }
                foreach (string issue in _maskIssues) EditorGUILayout.HelpBox(issue, MessageType.Warning);
            }
        }

        /// <summary>
        /// Hand-made masks can also be dropped into Art/Parts/&lt;Slot&gt; directly: they must be in the sheet layout and use
        /// only known region / tone codes.
        /// </summary>
        void CheckMasks()
        {
            _maskIssues = new List<string>();
            string bodyPath = CharacterArtBuilder.FullPath(CharacterAssetSetup.MaskSheetPath);
            if (!File.Exists(bodyPath)) return;
            ArtImage body = ArtImage.Load(bodyPath);
            var known = new HashSet<int>
            {
                R.Outline, R.Skin, R.Eyes, R.Hair, R.Top, R.Shirt, R.Pants, R.Shoes, R.Hat, R.HatAccent, R.Accent, R.White,
                R.FlashRed, R.FlashWhite,
            };
            string root = CharacterArtBuilder.FullPath(CharacterAssetSetup.PartsArtRoot);
            if (!Directory.Exists(root)) return;
            foreach (string file in Directory.GetFiles(root, "*.png", SearchOption.AllDirectories))
            {
                string rel = file.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
                ArtImage img;
                try { img = ArtImage.Load(file); }
                catch (System.Exception e)
                {
                    _maskIssues.Add($"{rel}: can't read ({e.Message}).");
                    continue;
                }
                if (img.Width != body.Width || img.Height != body.Height)
                {
                    _maskIssues.Add($"{rel}: {img.Width}x{img.Height}, must be {body.Width}x{body.Height} (the sheet layout).");
                    continue;
                }
                int bad = img.Pixels.Count(p => p.A != 0 && (!known.Contains(p.R) || p.G > R.FlushDark));
                if (bad > 0) _maskIssues.Add($"{rel}: {bad} px with unknown region / tone codes.");
                if (img.Pixels.All(p => p.A == 0)) _maskIssues.Add($"{rel}: empty.");
            }
        }
    }
}
