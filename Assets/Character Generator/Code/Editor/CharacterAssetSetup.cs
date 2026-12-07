using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// Keeps the generator ready to use (nothing is baked - CharacterView draws the shared sheets with a palette shader):
    ///  1) import settings + slicing into frame sprites of the sheets: Art/CharacterMask.png and Art/Parts/*/*.png (masks:
    ///     uncompressed, point, linear), Art/CharacterFixed.png (plain colours) and Art/Character.png (reference colours
    ///     for thumbnails). Nothing is imported with Read/Write: <see cref="CharacterBaker"/> reads the source PNGs in the
    ///     editor and copies through the GPU in a build, so the build holds no second CPU copy of the sheets.
    ///     The codes of every mask are checked against the palette limits (<see cref="CharacterBaker.ValidateMask"/>);
    ///  2) one <see cref="CharacterPart"/> per part PNG in Data/Parts/&lt;Slot&gt; with its frame sprites;
    ///  3) the <see cref="CharacterLibrary"/> (sheets, frame sprites, parts) and the shared palette material;
    ///  4) points every <see cref="CharacterData"/> at the library and removes sheets baked by older versions.
    /// Runs on load and whenever a sheet changes; does nothing when everything is up to date.
    /// The sheets themselves are built by <see cref="CharacterArtBuilder"/> (CharacterArtBuilder.BuildAll).
    /// </summary>
    [InitializeOnLoad]
    public static class CharacterAssetSetup
    {
        /// <summary>
        /// The folder of the generator (Art, Data, Materials...), found from the place of this script - so the folder can be
        /// named anything and renamed at any time. (A fixed path broke the automatic art rebuild as soon as the folder name
        /// and the constant disagreed: the files were looked up in a folder that did not exist, silently.)
        /// </summary>
        public static readonly string Root = FindRoot();
        public static readonly string ArtRoot = Root + "/Art";
        public static readonly string ColorSheetPath = ArtRoot + "/Character.png";
        public static readonly string MaskSheetPath = ArtRoot + "/CharacterMask.png";
        public static readonly string FixedSheetPath = ArtRoot + "/CharacterFixed.png";
        public static readonly string ShadowSheetPath = ArtRoot + "/CharacterShadow.png";
        /// <summary>The original hair (a mask over the bald body): drawn when a character has no hairstyle part.</summary>
        public static readonly string HairSheetPath = ArtRoot + "/CharacterHair.png";
        public static readonly string PartsArtRoot = ArtRoot + "/Parts";
        public static readonly string DataRoot = Root + "/Data";
        public static readonly string PartsRoot = DataRoot + "/Parts";
        public static readonly string CharactersRoot = DataRoot + "/Characters";
        public static readonly string LibraryPath = DataRoot + "/CharacterLibrary.asset";
        public static readonly string ProfilePath = DataRoot + "/CharacterGenerationProfile.asset";
        public static readonly string DefaultDataPath = DataRoot + "/New Character.asset";
        public static readonly string MaterialPath = Root + "/Materials/CharacterPalette.mat";

        const string ScriptSuffix = "/Code/Editor/CharacterAssetSetup.cs";

        static string FindRoot()
        {
            try
            {
                string assets = UnityEngine.Application.dataPath; // <project>/Assets
                foreach (string file in Directory.GetFiles(assets, "CharacterAssetSetup.cs", SearchOption.AllDirectories))
                {
                    string path = file.Replace('\\', '/');
                    if (!path.EndsWith(ScriptSuffix, System.StringComparison.OrdinalIgnoreCase)) continue;
                    string root = path.Substring(0, path.Length - ScriptSuffix.Length);
                    return "Assets" + root.Substring(assets.Replace('\\', '/').Length);
                }
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("[Character] Can't locate the generator folder: " + e.Message);
            }
            return "Assets/PixelCharacterGeneratorFREE";
        }

        struct PartDefaults
        {
            public string name;
            public int weight;
            public bool hiddenUnderHat, matchHair;
            public int hatLift;
        }

        static PartDefaults D(string name, int weight, bool hiddenUnderHat = false, bool matchHair = false, int hatLift = 0) =>
            new PartDefaults { name = name, weight = weight, hiddenUnderHat = hiddenUnderHat, matchHair = matchHair, hatLift = hatLift };

        static readonly Dictionary<string, PartDefaults> Known = new Dictionary<string, PartDefaults>
        {
            // hats
            ["beanie"] = D("Beanie", 10), ["cap"] = D("Cap", 10), ["sunhat"] = D("Sun Hat", 7),
            ["catears"] = D("Cat Ears", 6, matchHair: true), ["headband"] = D("Headband with Bow", 8),
            // hairstyles
            ["ponytail"] = D("Ponytail", 10), ["pigtails"] = D("Pigtails", 9), ["bun"] = D("Bun", 7, hiddenUnderHat: true),
            ["long"] = D("Long Hair", 9), ["ears"] = D("Ears", 7, hiddenUnderHat: true), ["fluffy"] = D("Fluffy", 7, hatLift: 1),
            // short haircuts (painted on the bald skull)
            ["bald"] = D("Bald", 3), ["crew"] = D("Crew Cut", 10), ["buzz"] = D("Buzz Cut", 7), ["quiff"] = D("Quiff", 8, hiddenUnderHat: true),
            ["sidepart"] = D("Side Part", 9),
            // eyes
            ["big"] = D("Big Shiny Eyes", 10), ["lashes"] = D("Lashes", 8), ["sleepy"] = D("Sleepy Eyes", 5), ["tall"] = D("Tall Eyes", 6),
            // tops
            ["tshirt"] = D("T-Shirt", 10), ["overalls"] = D("Overalls", 7), ["striped"] = D("Striped Shirt", 8), ["hoodie"] = D("Hoodie", 8),
            // pants
            ["shorts"] = D("Shorts", 10), ["skirt"] = D("Skirt", 8), ["cuffed"] = D("Cuffed Jeans", 8),
        };

        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public bool queued; }

        static readonly StaticState State = new StaticState();

        static CharacterAssetSetup()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return; // background import process: never touch assets
            EditorApplication.delayCall += Queue;
        }

        static readonly HashSet<System.Action> WaitingForEditMode = new HashSet<System.Action>();

        /// <summary>
        /// Runs <paramref name="queue"/> (one of the Queue methods) when Play Mode has ended. Rebuilding assets while the
        /// game runs is skipped, but must not be forgotten: the old code dropped it, so a change made while playing (a
        /// recompile with new art) was never applied until the next domain reload.
        /// </summary>
        public static void RunWhenEditing(System.Action queue)
        {
            if (!WaitingForEditMode.Add(queue)) return;
            if (WaitingForEditMode.Count == 1) EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            var waiting = WaitingForEditMode.ToList();
            WaitingForEditMode.Clear();
            foreach (System.Action queue in waiting) queue();
        }

        /// <summary>Schedules <see cref="Rebuild"/> once (safe to call many times).</summary>
        public static void Queue()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess() || State.queued) return;
            State.queued = true;
            EditorApplication.delayCall += () =>
            {
                State.queued = false;
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    RunWhenEditing(Queue);
                    return;
                }
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    Queue(); // try again when Unity is done importing / compiling
                    return;
                }
                Rebuild(false);
            };
        }

        /// <summary>Import settings, slicing, parts, library, material. Returns the library.</summary>
        public static CharacterLibrary Rebuild(bool verbose)
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return FindLibrary();
            if (!File.Exists(MaskSheetPath) || !File.Exists(FixedSheetPath) || !File.Exists(ColorSheetPath))
            {
                if (verbose) Debug.LogWarning($"[Character] Missing sheets in {ArtRoot}. Rebuild the art with CharacterArtBuilder.BuildAll().");
                return null;
            }

            bool changed = EnsureReference(ColorSheetPath);
            bool bodyReimported = EnsureSheet(MaskSheetPath, true);
            changed |= bodyReimported;
            changed |= EnsureSheet(FixedSheetPath, false);
            if (File.Exists(ShadowSheetPath)) changed |= EnsureSheet(ShadowSheetPath, false); // made by the art builder (older art has none)
            if (File.Exists(HairSheetPath))
            {
                bool hairReimported = EnsureSheet(HairSheetPath, true);
                changed |= hairReimported;
                if (hairReimported || verbose) ValidateMask(HairSheetPath);
            }
            if (changed) CharacterBaker.ClearCache();
            if (bodyReimported || verbose) ValidateMask(MaskSheetPath);

            Dictionary<Texture2D, CharacterPart> partsByMask = PartsByMask(); // one search, not one per PNG
            var parts = new List<CharacterPart>();
            foreach (PartSlot slot in CharacterSchema.Slots)
            {
                string dir = $"{PartsArtRoot}/{slot}";
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) continue;
                    bool reimported = EnsureSheet(path, true);
                    changed |= reimported;
                    if (reimported) CharacterBaker.ClearCache();
                    CharacterPart part = EnsurePart(path, slot, reimported, partsByMask);
                    if (part != null) parts.Add(part);
                    if (reimported || verbose) ValidateMask(path);
                }
            }

            CharacterLibrary library = EnsureLibrary(parts, changed);
            EnsureDefaultCharacter(library);
            int migrated = FixCharacters(library);
            AssetDatabase.SaveAssets();
            if (verbose)
                Debug.Log($"[Character] Library: {parts.Count} parts, {library.bodySprites.Count(s => s != null)} frames. " +
                          $"Updated {migrated} character(s).", library);
            return library;
        }

        public static CharacterLibrary FindLibrary()
        {
            var lib = AssetDatabase.LoadAssetAtPath<CharacterLibrary>(LibraryPath);
            if (lib != null) return lib;
            string guid = AssetDatabase.FindAssets("t:" + nameof(CharacterLibrary)).FirstOrDefault();
            return guid != null ? AssetDatabase.LoadAssetAtPath<CharacterLibrary>(AssetDatabase.GUIDToAssetPath(guid)) : null;
        }

        /// <summary>Every CharacterData asset (cached, see <see cref="CharacterAssetCache"/>).</summary>
        public static IEnumerable<CharacterData> AllCharacters() => CharacterAssetCache.Characters;

        /// <summary>Every CharacterPart by its mask texture - one FindAssets for the whole rebuild.</summary>
        public static Dictionary<Texture2D, CharacterPart> PartsByMask()
        {
            var map = new Dictionary<Texture2D, CharacterPart>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(CharacterPart)))
            {
                var part = AssetDatabase.LoadAssetAtPath<CharacterPart>(AssetDatabase.GUIDToAssetPath(guid));
                if (part != null && part.mask != null && !map.ContainsKey(part.mask)) map.Add(part.mask, part);
            }
            return map;
        }

        /// <summary>Logs mask pixels the palette shader can't draw (region codes past the palette, tones past the last one).</summary>
        static void ValidateMask(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) return;
            string problem = CharacterBaker.ValidateMask(CharacterBaker.GetPixels(texture));
            if (problem != null) Debug.LogError($"[Character] {path}: {problem}", texture);
        }

        // ================================================================= import

        /// <summary>
        /// Character.png: only a reference (thumbnails / portraits read its fixed-colour pixels). Imported as a single
        /// Sprite like the other sheets: a sheet is never a power of two, and a Sprite keeps its exact size.
        /// </summary>
        static bool EnsureReference(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return false;
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                !importer.isReadable && importer.textureCompression == TextureImporterCompression.Uncompressed &&
                importer.filterMode == FilterMode.Point) return false;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.isReadable = false; // CharacterBaker reads the PNG itself: no CPU copy in the build
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Point;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = false;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            return true;
        }

        /// <summary>
        /// A sheet in the CharacterSheet layout, sliced into one sprite per frame (pivot at the feet).
        /// Masks: linear (exact bytes). Never Read/Write (see <see cref="CharacterBaker"/>). Returns true if it was (re)imported.
        /// </summary>
        static bool EnsureSheet(string path, bool mask)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return false;
            bool settingsOk = importer.textureType == TextureImporterType.Sprite &&
                              importer.spriteImportMode == SpriteImportMode.Multiple &&
                              importer.spritePixelsPerUnit == CharacterSheet.PixelsPerUnit &&
                              importer.filterMode == FilterMode.Point && !importer.mipmapEnabled &&
                              importer.textureCompression == TextureImporterCompression.Uncompressed &&
                              importer.sRGBTexture == !mask && !importer.isReadable &&
                              importer.alphaIsTransparency == false;
            if (settingsOk && IsSliced(path, importer)) return false;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = CharacterSheet.PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.sRGBTexture = !mask;      // masks hold numbers, not colours
            importer.isReadable = false;       // no CPU copy in the build: CharacterBaker reads the PNG / the GPU
            importer.alphaIsTransparency = false;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            Slice(importer);
            return true;
        }

        static bool IsSliced(string path, TextureImporter importer)
        {
            importer.GetSourceTextureWidthAndHeight(out _, out int h);
            Dictionary<string, Sprite> byName = SpritesByName(path);
            int expected = 0;
            foreach (var (anim, dir, f) in CharacterSheet.AllFrames())
            {
                expected++;
                if (!byName.TryGetValue(CharacterSheet.SpriteName(anim, dir, f), out Sprite s)) return false;
                RectInt r = CharacterSheet.CellRect(anim, dir, f, h);
                if (s.rect != new Rect(r.x, r.y, r.width, r.height)) return false;
            }
            return byName.Count == expected;
        }

        static void Slice(TextureImporter importer)
        {
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            var oldIds = new Dictionary<string, GUID>();
            foreach (SpriteRect r in provider.GetSpriteRects())
                oldIds.TryAdd(r.name, r.spriteID);

            var pivot = new Vector2(0.5f, CharacterSheet.GroundY / (float)CharacterSheet.CellHeight);
            var rects = new List<SpriteRect>();
            foreach (var (anim, dir, f) in CharacterSheet.AllFrames())
            {
                RectInt cell = CharacterSheet.CellRect(anim, dir, f, h);
                if (cell.xMax > w || cell.y < 0) continue;
                string name = CharacterSheet.SpriteName(anim, dir, f);
                rects.Add(new SpriteRect
                {
                    name = name,
                    rect = new Rect(cell.x, cell.y, cell.width, cell.height),
                    alignment = SpriteAlignment.Custom,
                    pivot = pivot,
                    border = Vector4.zero,
                    spriteID = oldIds.TryGetValue(name, out GUID id) ? id : GUID.Generate(),
                });
            }
            provider.SetSpriteRects(rects.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                ?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            (provider.targetObject as AssetImporter)?.SaveAndReimport();
        }

        static Dictionary<string, Sprite> SpritesByName(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().GroupBy(s => s.name).ToDictionary(g => g.Key, g => g.First());

        /// <summary>Frame sprites of a sheet indexed by CharacterSheet.Index.</summary>
        static Sprite[] FrameSprites(string path)
        {
            Dictionary<string, Sprite> byName = SpritesByName(path);
            var sprites = new Sprite[CharacterSheet.TotalSlots];
            foreach (var (anim, dir, f) in CharacterSheet.AllFrames())
                if (byName.TryGetValue(CharacterSheet.SpriteName(anim, dir, f), out Sprite s))
                    sprites[CharacterSheet.Index(anim, dir, f)] = s;
            return sprites;
        }

        static bool SameSprites(Sprite[] a, Sprite[] b) => a != null && b != null && a.SequenceEqual(b);

        // ================================================================= parts / library

        static CharacterPart EnsurePart(string maskPath, PartSlot slot, bool reimported,
            Dictionary<Texture2D, CharacterPart> partsByMask)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
            if (texture == null) return null;
            partsByMask.TryGetValue(texture, out CharacterPart part);
            if (part == null)
            {
                string key = Path.GetFileNameWithoutExtension(maskPath);
                string folder = $"{PartsRoot}/{slot}";
                EnsureFolder(folder);
                part = ScriptableObject.CreateInstance<CharacterPart>();
                part.id = key.ToLowerInvariant();
                part.slot = slot;
                part.mask = texture;
                if (Known.TryGetValue(part.id, out PartDefaults d))
                {
                    part.displayName = d.name;
                    part.weight = d.weight;
                    part.hiddenUnderHat = d.hiddenUnderHat;
                    part.matchHairColor = d.matchHair;
                    part.hatLift = d.hatLift;
                }
                else
                {
                    part.displayName = ObjectNames.NicifyVariableName(key);
                }
                AssetDatabase.CreateAsset(part, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{key}.asset"));
                partsByMask[texture] = part;
                reimported = true;
            }

            bool dirty = false;
            if (part.slot != slot) { part.slot = slot; dirty = true; }
            Sprite[] sprites = FrameSprites(maskPath);
            if (!SameSprites(part.sprites, sprites)) { part.sprites = sprites; dirty = true; }
            if (reimported || dirty)
            {
                CharacterBaker.SheetPixels px = CharacterBaker.GetPixels(texture);
                bool behind = px.IsValid && px.Pixels.Any(c => c.a != 0 && (c.b & CharacterMaskFormat.BehindFlag) != 0);
                if (part.hasBehindPixels != behind) { part.hasBehindPixels = behind; dirty = true; }
            }
            if (dirty) EditorUtility.SetDirty(part);
            return part;
        }

        static CharacterLibrary EnsureLibrary(List<CharacterPart> parts, bool sheetsChanged)
        {
            var library = AssetDatabase.LoadAssetAtPath<CharacterLibrary>(LibraryPath);
            if (library == null)
            {
                EnsureFolder(DataRoot);
                library = ScriptableObject.CreateInstance<CharacterLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            bool changed = library.NeedsSave; // loaded from the old format: store the new one
            library.MarkSaved();
            CharacterGenerationProfile profile = EnsureProfile();
            if (library.profile == null && profile != null) { library.profile = profile; changed = true; }
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(ColorSheetPath);
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskSheetPath);
            var fixedSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(FixedSheetPath);
            if (library.colorSheet != color) { library.colorSheet = color; changed = true; }
            if (library.maskSheet != mask) { library.maskSheet = mask; changed = true; }
            if (library.fixedSheet != fixedSheet) { library.fixedSheet = fixedSheet; changed = true; }
            var shadowSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(ShadowSheetPath);
            if (library.shadowSheet != shadowSheet) { library.shadowSheet = shadowSheet; changed = true; }

            Sprite[] body = FrameSprites(MaskSheetPath);
            if (!SameSprites(library.bodySprites, body)) { library.bodySprites = body; changed = true; }
            Sprite[] fixedSprites = FrameSprites(FixedSheetPath);
            if (!SameSprites(library.fixedSprites, fixedSprites)) { library.fixedSprites = fixedSprites; changed = true; }
            Sprite[] shadowSprites = FrameSprites(ShadowSheetPath);
            if (!SameSprites(library.shadowSprites, shadowSprites)) { library.shadowSprites = shadowSprites; changed = true; }
            var hairSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(HairSheetPath);
            if (library.hairSheet != hairSheet) { library.hairSheet = hairSheet; changed = true; }
            Sprite[] hairSprites = FrameSprites(HairSheetPath);
            if (!SameSprites(library.hairSprites, hairSprites)) { library.hairSprites = hairSprites; changed = true; }

            Material material = EnsureMaterial();
            if (library.paletteMaterial != material) { library.paletteMaterial = material; changed = true; }
            if (library.fixedMaterial == null)
            {
                library.fixedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
                if (library.fixedMaterial != null) changed = true;
            }

            foreach (PartSlot slot in CharacterSchema.Slots)
            {
                List<CharacterPart> list = library.GetList(slot);
                changed |= list.RemoveAll(p => p == null || p.mask == null || p.slot != slot) > 0;
                foreach (CharacterPart p in parts.Where(p => p.slot == slot))
                {
                    if (list.Contains(p)) continue;
                    list.Add(p);
                    changed = true;
                }
            }
            if (changed || sheetsChanged) EditorUtility.SetDirty(library);
            return library;
        }

        /// <summary>The generation profile asset (swatches, names, rules), created with the built-in defaults if missing.</summary>
        static CharacterGenerationProfile EnsureProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<CharacterGenerationProfile>(ProfilePath);
            if (profile != null) return profile;
            string guid = AssetDatabase.FindAssets("t:" + nameof(CharacterGenerationProfile)).FirstOrDefault();
            if (guid != null) return AssetDatabase.LoadAssetAtPath<CharacterGenerationProfile>(AssetDatabase.GUIDToAssetPath(guid));
            EnsureFolder(DataRoot);
            profile = ScriptableObject.CreateInstance<CharacterGenerationProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            return profile;
        }

        static Material EnsureMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Shader shader = Shader.Find(CharacterPalette.ShaderName);
            if (shader == null) return mat;
            if (mat == null)
            {
                EnsureFolder(Path.GetDirectoryName(MaterialPath)?.Replace('\\', '/'));
                mat = new Material(shader) { name = "CharacterPalette" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static void EnsureDefaultCharacter(CharacterLibrary library)
        {
            if (AssetDatabase.LoadAssetAtPath<CharacterData>(DefaultDataPath) != null) return;
            EnsureFolder(DataRoot);
            var data = ScriptableObject.CreateInstance<CharacterData>();
            data.characterName = "New Character";
            data.library = library;
            data.RefreshId();
            AssetDatabase.CreateAsset(data, DefaultDataPath);
        }

        /// <summary>Every character points at the library; sheets baked by older versions are removed from the assets.</summary>
        static int FixCharacters(CharacterLibrary library)
        {
            int count = 0;
            foreach (CharacterData data in AllCharacters())
            {
                bool dirty = false;
                if (data.library == null) { data.library = library; dirty = true; }
                if (string.IsNullOrEmpty(data.id)) { data.RefreshId(); dirty = true; }
                if (data.look != null && data.look.NeedsSave) { data.look.MarkSaved(); dirty = true; } // old format -> new
                string path = AssetDatabase.GetAssetPath(data);
                foreach (Object sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                {
                    if (!(sub is Texture2D) && !(sub is Sprite)) continue;
                    Object.DestroyImmediate(sub, true); // old baked sheet + its 145 sprites
                    dirty = true;
                }
                if (!dirty) continue;
                EditorUtility.SetDirty(data);
                data.NotifyChanged();
                count++;
            }
            return count;
        }

        /// <summary>Creates a new generated character asset in Data/Characters (unique among the existing ones).</summary>
        public static CharacterData CreateRandomCharacter(PaletteHarmony harmony = PaletteHarmony.Auto)
        {
            CharacterLibrary library = FindLibrary() ?? Rebuild(false);
            if (library == null) return null;
            List<CharacterData> all = AllCharacters().ToList();
            var data = ScriptableObject.CreateInstance<CharacterData>();
            data.library = library;
            CharacterGenerator.Result result = CharacterGenerator.Generate(data, library, CharacterGenerator.NewSeed(),
                all.Select(c => c.look), new HashSet<string>(all.Select(c => c.characterName)), harmony);
            if (!result.unique)
                Debug.LogWarning($"[Character] {data.characterName} is close to an existing character (difference " +
                                 $"{result.difference:0.00} after {result.attempts} attempts). Add parts or colours, or lower " +
                                 "Min Difference in the generation profile.");
            EnsureFolder(CharactersRoot);
            AssetDatabase.CreateAsset(data, AssetDatabase.GenerateUniqueAssetPath($"{CharactersRoot}/{data.characterName}.asset"));
            AssetDatabase.SaveAssets();
            return data;
        }

        [MenuItem("Tools/Character Generator/New Random Character")]
        static void MenuNewCharacter()
        {
            CharacterData data = CreateRandomCharacter();
            if (data == null) return;
            Selection.activeObject = data;
            EditorGUIUtility.PingObject(data);
        }

        public static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent)) return;
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }

    /// <summary>Re-runs the setup when a sheet or part PNG changes; keeps <see cref="CharacterAssetCache"/> in sync.</summary>
    class CharacterSheetPostprocessor : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            bool Relevant(string p) => p.StartsWith(CharacterAssetSetup.ArtRoot) &&
                                       p.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase) &&
                                       !p.EndsWith("NEW CHARACTER.png") &&
                                       !p.StartsWith(CharacterArtBuilder.AuthoringRoot) && // guide, palette, drawings
                                       !p.StartsWith(CharacterAssetSetup.ArtRoot + "/Environment"); // grass / path tiles
            if (imported.Any(Relevant) || deleted.Any(Relevant) || moved.Any(Relevant))
            {
                CharacterBaker.ClearCache();
                CharacterAssetSetup.Queue();
            }
            CharacterAssetCache.OnAssetsChanged(imported, deleted, moved, movedFrom);
        }
    }
}
