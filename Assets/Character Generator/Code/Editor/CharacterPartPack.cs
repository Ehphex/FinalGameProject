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
    /// An add-on pack of parts (Hats Pack #1...): the settings of its parts (<see cref="CharacterPackPart"/> assets) and
    /// their art: PNG mask sheets in the pack's own Art folder (Art/&lt;Slot&gt;/&lt;id&gt;.png, linked by
    /// <see cref="CharacterPackPart.art"/>). A pack subclasses this and lives in its own folder, outside the generator.
    ///
    /// <see cref="Setup"/> (the SETUP button) copies the art of every part into the generator
    /// (Art/Parts/&lt;Slot&gt;/&lt;id&gt;.png), lets <see cref="CharacterAssetSetup"/> make the <see cref="CharacterPart"/>
    /// assets and add them to the library, then gives each part the pack's settings. Installed parts are written
    /// again whenever the art is rebuilt (<see cref="RedrawInstalled"/>).
    /// </summary>
    public abstract class CharacterPartPack : ScriptableObject
    {
        [BoxFoldout("Pack", SoftColor.Lavender)] public string packName = "New Pack";
        [BoxFoldout] public string version = "1.0";
        [TextArea(2, 6)] public string description;

        [Tooltip("The parts of the pack. The art of each one is the PNG at Art/<Slot>/<id>.png in the pack's folder.")]
        public List<CharacterPackPart> parts = new List<CharacterPackPart>();

        /// <summary>Folder of the pack's art: "&lt;pack folder&gt;/Art".</summary>
        public string ArtFolder
        {
            get
            {
                string path = AssetDatabase.GetAssetPath(this);
                return string.IsNullOrEmpty(path) ? null : Path.GetDirectoryName(path)?.Replace('\\', '/') + "/Art";
            }
        }

        /// <summary>The art file a part is expected at: "&lt;pack folder&gt;/Art/&lt;Slot&gt;/&lt;id&gt;.png".</summary>
        public string PackArtPath(CharacterPackPart part) => $"{ArtFolder}/{part.slot}/{part.id}.png";

        /// <summary>The art of a part: the PNG linked in <see cref="CharacterPackPart.art"/>, else the file at <see cref="PackArtPath"/>.</summary>
        public Texture2D ArtOf(CharacterPackPart part)
        {
            if (part == null) return null;
            if (part.art != null) return part.art;
            return ArtFolder != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(PackArtPath(part)) : null;
        }

        /// <summary>
        /// The mask sheet of a part, read from its PNG in the pack's Art folder. Null with a <paramref name="problem"/>
        /// when the part has no art, or the PNG does not fit the generator's sheets.
        /// </summary>
        public ArtImage Render(CharacterPackPart part, List<List<Frame>> rows, out string problem)
        {
            problem = null;
            Texture2D art = ArtOf(part);
            if (art == null)
            {
                problem = $"{part.Label}: no art. Put the PNG at {PackArtPath(part)} (or link it in the part's Art field).";
                return null;
            }
            string path = AssetDatabase.GetAssetPath(art);
            ArtImage image;
            try
            {
                image = ArtImage.Load(CharacterArtBuilder.FullPath(path));
            }
            catch (Exception e)
            {
                problem = $"{part.Label}: can't read the art {path} ({e.Message}).";
                return null;
            }
            int width = ArtFrames.SheetWidth, height = rows.Count * ArtFrames.CH;
            if (image.Width != width || image.Height != height)
            {
                problem = $"{part.Label}: the art {path} is {image.Width}x{image.Height}, the sheets of this generator " +
                          $"are {width}x{height}. The art must be redrawn for this generator.";
                return null;
            }
            return image;
        }

        /// <summary>The part as a drawing (for the previews): read back from its PNG (a mask pixel is region / tone / flags in R / G / B).</summary>
        public Func<Frame, Mask> PartDrawing(CharacterPackPart part)
        {
            List<List<Frame>> rows = CharacterArtBuilder.Frames();
            if (part == null || rows == null) return null;
            ArtImage sheet = Render(part, rows, out _);
            if (sheet == null) return null;

            var cells = new Dictionary<Frame, (int row, int col)>();
            for (int r = 0; r < rows.Count; r++)
            for (int i = 0; i < rows[r].Count; i++)
                cells[rows[r][i]] = (r, i);
            return frame =>
            {
                var mask = new Mask();
                if (!cells.TryGetValue(frame, out var cell)) return mask;
                for (int y = 0; y < ArtFrames.CH; y++)
                for (int x = 0; x < ArtFrames.CW; x++)
                {
                    Rgba c = sheet[cell.col * ArtFrames.CW + x, cell.row * ArtFrames.CH + y];
                    if (c.A != 0) mask[(x, y)] = new MaskPx(c.R, c.G, c.B);
                }
                return mask;
            };
        }

        /// <summary>
        /// Rows a hat is drawn lower in its sheet than it is shown (see <see cref="CharacterPart.sheetLift"/>): a hat
        /// taller than the room above the head in some frames. 0 = drawn where it is shown. Only hats can use it: the
        /// views lift the hat layer, nothing else.
        /// </summary>
        public virtual int SheetLift(string id) => 0;

        /// <summary>The parts with an id (empty entries of the list are skipped).</summary>
        public IEnumerable<CharacterPackPart> ValidParts =>
            (parts ?? new List<CharacterPackPart>()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.id));

        /// <summary>Where SETUP writes the mask of a part.</summary>
        public static string ArtPath(CharacterPackPart part) => $"{CharacterAssetSetup.PartsArtRoot}/{part.slot}/{part.id}.png";

        /// <summary>True if the part's mask is in the generator.</summary>
        public static bool IsInstalled(CharacterPackPart part) => part != null && File.Exists(ArtPath(part));

        /// <summary>The <see cref="CharacterPart"/> made for an installed part (null if it is not installed).</summary>
        public static CharacterPart InstalledPart(CharacterPackPart part, Dictionary<Texture2D, CharacterPart> partsByMask = null)
        {
            if (!IsInstalled(part)) return null;
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath(part));
            if (mask == null) return null;
            partsByMask ??= CharacterAssetSetup.PartsByMask();
            return partsByMask.TryGetValue(mask, out CharacterPart p) ? p : null;
        }

        public int InstalledCount => ValidParts.Count(IsInstalled);

        /// <summary>Every pack in the project.</summary>
        public static IEnumerable<CharacterPartPack> All() =>
            AssetDatabase.FindAssets("t:" + nameof(CharacterPartPack))
                .Select(g => AssetDatabase.LoadAssetAtPath<CharacterPartPack>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(p => p != null);

        // ================================================================= setup

        /// <summary>
        /// Copies the art of every part into the generator and adds it to the library (again: updates it). Returns the problems
        /// (empty = every part is installed).
        /// </summary>
        public List<string> Setup()
        {
            var problems = new List<string>();
            List<List<Frame>> rows = CharacterArtBuilder.Frames();
            if (rows == null)
            {
                problems.Add($"No source art at {CharacterArtBuilder.SourcePath}: is the Character Generator in the project?");
                return problems;
            }

            var installed = new List<CharacterPackPart>();
            var written = new List<string>();
            var ids = new HashSet<string>();
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (CharacterPackPart part in ValidParts)
                {
                    string problem = Check(part, ids);
                    if (problem != null)
                    {
                        problems.Add(problem);
                        continue;
                    }
                    ArtImage mask = Render(part, rows, out problem);
                    if (mask == null)
                    {
                        problems.Add(problem);
                        continue;
                    }
                    if (mask.Pixels.All(p => p.A == 0))
                    {
                        problems.Add($"{part.Label}: draws nothing on the character.");
                        continue;
                    }
                    CharacterArtBuilder.Write(ArtPath(part), mask, written);
                    installed.Add(part);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            foreach (string path in written) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (written.Count > 0) CharacterBaker.ClearCache();
            CharacterAssetSetup.Rebuild(false); // import settings, slicing, CharacterPart assets, library

            Dictionary<Texture2D, CharacterPart> partsByMask = CharacterAssetSetup.PartsByMask();
            foreach (CharacterPackPart part in installed)
            {
                CharacterPart target = InstalledPart(part, partsByMask);
                if (target == null) problems.Add($"{part.Label}: the part asset was not created (see the Console).");
                else Apply(part, target, SheetLift(part.id));
            }
            AssetDatabase.SaveAssets();
            return problems;
        }

        /// <summary>Why a part can't be installed (null = it can).</summary>
        string Check(CharacterPackPart part, HashSet<string> ids)
        {
            if (CharacterArtBuilder.IsBuiltIn(part.slot, part.id))
                return $"{part.Label}: \"{part.id}\" is a built-in {part.slot} part - pick another id.";
            if (!ids.Add($"{part.slot}/{part.id}")) return $"{part.Label}: another part of the pack has the id \"{part.id}\".";
            foreach (CharacterPartPack other in All())
            {
                if (other == this) continue;
                if (other.ValidParts.Any(p => p.slot == part.slot && p.id == part.id && IsInstalled(p)))
                    return $"{part.Label}: \"{part.id}\" is already installed by the pack {other.packName}.";
            }
            return null;
        }

        /// <summary>The pack's settings on the generated part.</summary>
        static void Apply(CharacterPackPart from, CharacterPart to, int sheetLift)
        {
            to.sheetLift = from.slot == PartSlot.Hat ? Mathf.Max(0, sheetLift) : 0;
            to.id = from.id;
            to.displayName = from.Label;
            to.slot = from.slot;
            to.weight = from.weight;
            to.hiddenUnderHat = from.hiddenUnderHat;
            to.overEyes = from.overEyes;
            to.matchHairColor = from.matchHairColor;
            to.hidesHair = from.hidesHair;
            to.hatLift = from.hatLift;
            to.hatOffset = from.hatOffset;
            to.fixedHatColor = from.fixedHatColor;
            to.hatColor = from.hatColor;
            to.fixedHatAccentColor = from.fixedHatAccentColor;
            to.hatAccentColor = from.hatAccentColor;
            to.tags = from.tags != null ? (string[])from.tags.Clone() : Array.Empty<string>();
            EditorUtility.SetDirty(to);
        }

        /// <summary>Takes every installed part of the pack out of the generator (mask + part asset). Returns how many.</summary>
        public int Remove()
        {
            Dictionary<Texture2D, CharacterPart> partsByMask = CharacterAssetSetup.PartsByMask();
            int count = 0;
            foreach (CharacterPackPart part in ValidParts.Where(IsInstalled).ToList())
            {
                CharacterPart target = InstalledPart(part, partsByMask);
                if (target != null) AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(target));
                AssetDatabase.DeleteAsset(ArtPath(part));
                count++;
            }
            if (count > 0)
            {
                CharacterBaker.ClearCache();
                CharacterAssetSetup.Rebuild(false); // drops the deleted parts from the library
            }
            return count;
        }

        /// <summary>
        /// Redraws the installed parts of every pack on new frames (called by <see cref="CharacterArtBuilder.BuildAll"/>
        /// while the asset database is paused).
        /// </summary>
        internal static void RedrawInstalled(List<List<Frame>> rows, List<string> written)
        {
            foreach (CharacterPartPack pack in All())
            foreach (CharacterPackPart part in pack.ValidParts.Where(IsInstalled))
            {
                ArtImage mask = pack.Render(part, rows, out string problem);
                if (mask != null) CharacterArtBuilder.Write(ArtPath(part), mask, written);
                else Debug.LogWarning($"[Character] {pack.packName}: {problem}", pack);
            }
        }
    }
}
