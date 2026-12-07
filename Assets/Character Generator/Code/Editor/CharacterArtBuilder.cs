using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCharacterGenerator.EditorTools.Art;
using UnityEditor;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Builds every sheet of the character from the hand-drawn source (Art/NEW CHARACTER.png) - all in C#, inside Unity:
    ///  * Art/Character.png, Art/CharacterMask.png, Art/CharacterFixed.png (the body, the emotes);
    ///  * Art/Parts/&lt;Slot&gt;/&lt;id&gt;.png for the built-in parts, every <see cref="CharacterPartRecipe"/> and the
    ///    installed parts of add-on packs (<see cref="CharacterPartPack"/>);
    ///  * Art/Authoring/PartGuide.png + PartPalette.png for artists who draw new parts.
    /// Files are only written when their pixels change. Runs when the source, a recipe or a drawing changes, or from
    /// the Parts and Art window.
    /// </summary>
    public static class CharacterArtBuilder
    {
        public static readonly string SourcePath = CharacterAssetSetup.ArtRoot + "/NEW CHARACTER.png";
        public static readonly string AuthoringRoot = CharacterAssetSetup.ArtRoot + "/Authoring";
        public static readonly string DrawingsRoot = AuthoringRoot + "/Drawings";
        public static readonly string GuidePath = AuthoringRoot + "/PartGuide.png";
        public static readonly string PalettePath = AuthoringRoot + "/PartPalette.png";
        public static readonly string RecipesRoot = CharacterAssetSetup.DataRoot + "/PartRecipes";

        /// <summary>
        /// Version of the frame building (ArtFrames / ArtParts). Bump it whenever a code change gives other pixels for the
        /// same source: every project rebuilds its sheets once after compiling. History: 2 = standing back view for
        /// Idle / Happy / Angry facing up (was the first, mid-step walk-up frame); 3 = level back-view legs, the hair tip under the back of the head is hair (not a floating piece of the top); 4 = the hoodie hood sits on the shoulders (it followed the bobbing head and showed the neck); 5, 6 = the back view breathes with the whole upper body (the arms dip whole, the jacket squashes); 7 = the ground shadow has its own sheet (CharacterShadow.png); 8 = the body is bald, the original hair has its own sheet (CharacterHair.png), short haircuts are painted on the skull; 9 = the front idle keeps the head of its first frame (the fringe no longer jumps under a hat brim).
        /// </summary>
        public const int ArtVersion = 9;
        const string ArtVersionFile = "Library/CharacterGenerator.ArtVersion.txt";

        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public List<List<Frame>> rows; public DateTime rowsStamp; public bool recipesQueued; public bool allQueued; }

        static readonly StaticState State = new StaticState();

        // ------------------------------------------------------------------ triggers

        [InitializeOnLoadMethod]
        static void RebuildIfArtCodeChanged()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            string stored = File.Exists(ArtVersionFile) ? File.ReadAllText(ArtVersionFile).Trim() : "";
            if (stored == ArtVersion.ToString()) return;
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(FullPath(SourcePath))) QueueAll(); // BuildAll stores the version when done
            };
        }

        /// <summary>Rebuild the recipes once Unity is idle (safe to call many times, e.g. from OnValidate).</summary>
        public static void QueueRecipes()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess() || State.recipesQueued) return;
            State.recipesQueued = true;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    State.recipesQueued = false;
                    QueueRecipes();
                    return;
                }
                State.recipesQueued = false;
                if (EditorApplication.isPlayingOrWillChangePlaymode) CharacterAssetSetup.RunWhenEditing(QueueRecipes);
                else BuildRecipes(false);
            };
        }

        /// <summary>Rebuild everything once Unity is idle.</summary>
        public static void QueueAll()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess() || State.allQueued) return;
            State.allQueued = true;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    State.allQueued = false;
                    QueueAll();
                    return;
                }
                State.allQueued = false;
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    Debug.Log("[Character] The art is updated when Play Mode ends.");
                    CharacterAssetSetup.RunWhenEditing(QueueAll);
                }
                else BuildAll(false);
            };
        }

        // ------------------------------------------------------------------ builds

        /// <summary>The labelled frames of the source (cached until the source file changes).</summary>
        public static List<List<Frame>> Frames()
        {
            string full = FullPath(SourcePath);
            if (!File.Exists(full)) return null;
            DateTime stamp = File.GetLastWriteTimeUtc(full);
            if (State.rows == null || stamp != State.rowsStamp)
            {
                State.rows = ArtFrames.BuildFrames(ArtImage.Load(full));
                State.rowsStamp = stamp;
            }
            return State.rows;
        }

        /// <summary>Base sheets, built-in parts, recipes, helper images. Returns the number of files written.</summary>
        public static int BuildAll(bool verbose)
        {
            List<List<Frame>> rows = Frames();
            if (rows == null)
            {
                Debug.LogError($"[Character] No source art at {SourcePath}.");
                return 0;
            }
            var written = new List<string>();
            try
            {
                AssetDatabase.StartAssetEditing();
                var (colour, mask, fixedSheet, shadowSheet) = ArtFrames.WriteSheets(rows);
                Write(CharacterAssetSetup.ColorSheetPath, colour, written);
                Write(CharacterAssetSetup.MaskSheetPath, mask, written);
                Write(CharacterAssetSetup.FixedSheetPath, fixedSheet, written);
                Write(CharacterAssetSetup.ShadowSheetPath, shadowSheet, written);
                Write(CharacterAssetSetup.HairSheetPath, ArtFrames.WritePart(rows, ArtHair.Original), written);
                foreach (var (slot, parts) in ArtParts.BuiltIn)
                foreach (var (id, fn) in parts)
                    Write($"{CharacterAssetSetup.PartsArtRoot}/{slot}/{id}.png", ArtFrames.WritePart(rows, fn), written);
                WriteHelpers(rows, written);
                BuildRecipeFiles(rows, written);
                CharacterPartPack.RedrawInstalled(rows, written); // add-on packs follow the new frames too
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            Finish(written, verbose);
            File.WriteAllText(ArtVersionFile, ArtVersion.ToString());
            return written.Count;
        }

        /// <summary>Only the parts made from recipes. Returns the number of files written.</summary>
        public static int BuildRecipes(bool verbose)
        {
            List<List<Frame>> rows = Frames();
            if (rows == null) return 0;
            var written = new List<string>();
            try
            {
                AssetDatabase.StartAssetEditing();
                BuildRecipeFiles(rows, written);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            Finish(written, verbose);
            return written.Count;
        }

        static void Finish(List<string> written, bool verbose)
        {
            if (written.Count > 0)
            {
                foreach (string path in written) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                CharacterBaker.ClearCache();
            }
            CharacterAssetSetup.Rebuild(false);
            ApplyRecipeSettings();
            AssetDatabase.SaveAssets();
            if (verbose)
                Debug.Log(written.Count == 0
                    ? "[Character] Art is up to date."
                    : $"[Character] Wrote {written.Count} sheet(s):\n{string.Join("\n", written)}");
        }

        /// <summary>The part guide shows the character with its original hair (parts are usually drawn over it).</summary>
        static void WriteHelpers(List<List<Frame>> rows, List<string> written)
        {
            Write(GuidePath, ArtRecipe.GuideImage(rows, ArtFrames.WriteSheets(rows, false).colour), written);
            Write(PalettePath, ArtPalette.PaletteImage(), written);
        }

        // ------------------------------------------------------------------ recipes

        public static IEnumerable<CharacterPartRecipe> AllRecipes() =>
            AssetDatabase.FindAssets("t:" + nameof(CharacterPartRecipe))
                .Select(g => AssetDatabase.LoadAssetAtPath<CharacterPartRecipe>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(r => r != null);

        public static string OutputPath(CharacterPartRecipe recipe) =>
            $"{CharacterAssetSetup.PartsArtRoot}/{recipe.slot}/{recipe.id}.png";

        internal static bool IsBuiltIn(PartSlot slot, string id) =>
            ArtParts.BuiltIn.Any(s => s.slot == slot.ToString() && s.parts.Any(p => p.id == id));

        static void BuildRecipeFiles(List<List<Frame>> rows, List<string> written)
        {
            var used = new HashSet<string>();
            foreach (CharacterPartRecipe recipe in AllRecipes())
            {
                recipe.issues = new List<string>();
                if (string.IsNullOrWhiteSpace(recipe.id))
                {
                    recipe.issues.Add("The id is empty.");
                    continue;
                }
                if (IsBuiltIn(recipe.slot, recipe.id))
                {
                    recipe.issues.Add($"\"{recipe.id}\" is a built-in {recipe.slot} part - pick another id.");
                    continue;
                }
                if (!used.Add($"{recipe.slot}/{recipe.id}"))
                {
                    recipe.issues.Add($"Another recipe already makes {recipe.slot}/{recipe.id}.");
                    continue;
                }

                ArtRecipe art = ToArt(recipe);
                art.SetReferences(rows);
                recipe.issues.AddRange(art.Warnings);
                if (art.Drawing.Count == 0 && art.Remaps.Count == 0)
                {
                    recipe.issues.Add("Nothing to draw: add a drawing or a recolour rule.");
                    continue;
                }
                // a hairstyle is drawn over the original hair (the body is bald, see ArtHair)
                Func<Frame, Mask> build = recipe.slot == PartSlot.Hair
                    ? f => ArtHair.Over(ArtHair.Original(f), art.Build(f))
                    : (Func<Frame, Mask>)art.Build;
                ArtImage mask = ArtFrames.WritePart(rows, build);
                if (mask.Pixels.All(p => p.A == 0)) recipe.issues.Add("The part draws nothing on the character.");
                Write(OutputPath(recipe), mask, written);
            }
        }

        /// <summary>The engine-independent recipe of an asset.</summary>
        public static ArtRecipe ToArt(CharacterPartRecipe recipe)
        {
            var art = new ArtRecipe { Anchor = recipe.anchor, SkipInEmotes = recipe.skipInEmotes };
            if (recipe.drawing != null)
            {
                string path = AssetDatabase.GetAssetPath(recipe.drawing);
                try
                {
                    art.ReadDrawing(ArtImage.Load(FullPath(path)));
                }
                catch (Exception e)
                {
                    art.Warnings.Add($"Can't read the drawing {path}: {e.Message}");
                }
            }
            foreach (CharacterPartRecipe.Recolour rule in recipe.recolour)
                art.Remaps.Add(new ArtRemap((int)rule.from, (int)rule.to, rule.rows));
            return art;
        }

        /// <summary>Name, weight and flags of the recipe go to the generated CharacterPart.</summary>
        static void ApplyRecipeSettings()
        {
            Dictionary<Texture2D, CharacterPart> partsByMask = CharacterAssetSetup.PartsByMask(); // one search for all recipes
            foreach (CharacterPartRecipe recipe in AllRecipes())
            {
                var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(OutputPath(recipe));
                if (mask == null || !partsByMask.TryGetValue(mask, out CharacterPart part)) continue;
                bool same = part.displayName == recipe.displayName && part.weight == recipe.weight &&
                            part.hiddenUnderHat == recipe.hiddenUnderHat && part.matchHairColor == recipe.matchHairColor &&
                            part.hatLift == recipe.hatLift && part.hatOffset == recipe.hatOffset &&
                            part.hidesHair == recipe.hidesHair && part.id == recipe.id;
                if (same) continue;
                part.id = recipe.id;
                part.displayName = recipe.displayName;
                part.weight = recipe.weight;
                part.hiddenUnderHat = recipe.hiddenUnderHat;
                part.matchHairColor = recipe.matchHairColor;
                part.hatLift = recipe.hatLift;
                part.hatOffset = recipe.hatOffset;
                part.hidesHair = recipe.hidesHair;
                EditorUtility.SetDirty(part);
            }
        }

        /// <summary>A new recipe + an empty drawing to paint, ready to edit. Returns the recipe.</summary>
        public static CharacterPartRecipe CreateRecipe(PartSlot slot, string id, bool withDrawing)
        {
            id = string.IsNullOrWhiteSpace(id) ? "new_part" : id.Trim().ToLowerInvariant().Replace(' ', '_');
            CharacterAssetSetup.EnsureFolder(RecipesRoot);
            var recipe = ScriptableObject.CreateInstance<CharacterPartRecipe>();
            recipe.id = id;
            recipe.displayName = ObjectNames.NicifyVariableName(id.Replace('_', ' '));
            recipe.slot = slot;
            recipe.anchor = slot == PartSlot.Pants ? ArtAnchor.Feet : ArtAnchor.Head;
            recipe.skipInEmotes = slot == PartSlot.Eyes;

            if (withDrawing)
            {
                List<List<Frame>> rows = Frames();
                if (rows != null)
                {
                    var written = new List<string>();
                    WriteHelpers(rows, written);
                    foreach (string p in written) AssetDatabase.ImportAsset(p);
                }
                CharacterAssetSetup.EnsureFolder(DrawingsRoot);
                string drawingPath = AssetDatabase.GenerateUniqueAssetPath($"{DrawingsRoot}/{id}.png");
                new ArtImage(ArtRecipe.DrawingDirs.Length * ArtFrames.CW, ArtFrames.CH).Save(FullPath(drawingPath));
                AssetDatabase.ImportAsset(drawingPath);
                recipe.drawing = AssetDatabase.LoadAssetAtPath<Texture2D>(drawingPath);
            }

            AssetDatabase.CreateAsset(recipe, AssetDatabase.GenerateUniqueAssetPath($"{RecipesRoot}/{id}.asset"));
            AssetDatabase.SaveAssets();
            return recipe;
        }

        // ------------------------------------------------------------------ files

        public static string FullPath(string assetPath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));

        /// <summary>Writes the PNG only if its pixels changed (no needless re-imports).</summary>
        internal static void Write(string assetPath, ArtImage image, List<string> written)
        {
            string full = FullPath(assetPath);
            if (File.Exists(full))
            {
                try
                {
                    if (SamePixels(ArtImage.Load(full), image)) return;
                }
                catch
                {
                    // unreadable / foreign PNG: overwrite it
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            image.Save(full);
            written.Add(assetPath);
        }

        static bool SamePixels(ArtImage a, ArtImage b)
        {
            if (a.Width != b.Width || a.Height != b.Height) return false;
            for (int i = 0; i < a.Pixels.Length; i++)
            {
                Rgba x = a.Pixels[i], y = b.Pixels[i];
                if (x.A == 0 && y.A == 0) continue;
                if (x != y) return false;
            }
            return true;
        }
    }

    /// <summary>Rebuilds the art when the source, a drawing or the helper images change.</summary>
    class CharacterArtPostprocessor : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            if (imported.Contains(CharacterArtBuilder.SourcePath))
                CharacterArtBuilder.QueueAll();
            else if (imported.Concat(moved).Concat(deleted).Any(p => p.StartsWith(CharacterArtBuilder.DrawingsRoot)))
                CharacterArtBuilder.QueueRecipes();
        }
    }
}
