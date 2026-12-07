using System.IO;
using System.Linq;
using PixelCharacterGenerator.EditorTools.Art;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace PixelCharacterGenerator.EditorTools
{
    /// <summary>
    /// <see cref="Create"/> (no menu entry, call it from code): draws the 16x16 grass and dirt path tiles
    /// (<see cref="ArtGrass"/>, <see cref="ArtPath"/>) into Art/Environment, imports them as sliced sprite sheets, makes a
    /// Tile asset per picture and fills a Tilemap under the characters of the open scene - grass everywhere, with a winding
    /// path whose edges pick the right one of the 47 path tiles from the neighbouring cells.
    /// Safe to run again: the files are only rewritten when the art changes and the old "Grass Ground" object is replaced.
    /// The pixels have the size of the character's pixels (32 per unit), so a tile is half a unit wide.
    /// </summary>
    public static class CharacterGroundSetup
    {
        const string ObjectName = "Grass Ground";
        const string GrassPrefix = "grass", PathPrefix = "path";
        const int FieldWidth = 96, FieldHeight = 64; // tiles: 48 x 32 units around the origin
        const int FieldSeed = 20240;
        const int GroundSortingOrder = -100;         // under every character (their sorting groups start at 0)

        public static bool Create()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return false;

            string root = GeneratorRoot();
            RemoveOldVersion(root); // the first version kept its files in <root>/Environment
            string folder = root + "/Art/Environment";
            CharacterAssetSetup.EnsureFolder(folder);

            Sprite[] grassSprites = EnsureSheet(folder, "GrassTiles.png", ArtGrass.Atlas(), ArtGrass.Columns, ArtGrass.Rows, ArtGrass.Count, GrassPrefix);
            Sprite[] pathSprites = EnsureSheet(folder, "PathTiles.png", ArtPath.Atlas(), ArtPath.Columns, ArtPath.Rows, ArtPath.Count, PathPrefix);
            if (grassSprites == null || pathSprites == null) return false;
            Tile[] grass = EnsureTiles(folder, GrassPrefix, grassSprites);
            Tile[] path = EnsureTiles(folder, PathPrefix, pathSprites);

            GameObject old = GameObject.Find(ObjectName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var rootObject = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(rootObject, "Create Ground");
            var grid = rootObject.AddComponent<Grid>();
            float cell = ArtGrass.TileSize / (float)CharacterSheet.PixelsPerUnit;
            grid.cellSize = new Vector3(cell, cell, 0f);

            var go = new GameObject("Grass");
            go.transform.SetParent(rootObject.transform, false);
            var map = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = GroundSortingOrder;
            Material material = GraphicsSettings.defaultRenderPipeline != null
                ? GraphicsSettings.defaultRenderPipeline.default2DMaterial
                : null;
            if (material != null) renderer.sharedMaterial = material;

            // the layouts are indexed like the tilemap: x to the right, y upwards
            int[,] layout = ArtGrass.Layout(FieldWidth, FieldHeight, FieldSeed);
            bool[,] paths = ArtPath.Layout(FieldWidth, FieldHeight, FieldSeed);
            var positions = new Vector3Int[FieldWidth * FieldHeight];
            var cells = new TileBase[positions.Length];
            int n = 0;
            for (int x = 0; x < FieldWidth; x++)
            for (int y = 0; y < FieldHeight; y++)
            {
                positions[n] = new Vector3Int(x - FieldWidth / 2, y - FieldHeight / 2, 0);
                if (paths[x, y])
                {
                    int variant = (int)(ArtGrass.Hash(x, y, 5) * 1000);
                    cells[n] = path[ArtPath.TileIndex(ArtPath.MaskAt(paths, x, y), variant)];
                }
                else cells[n] = grass[layout[x, y]];
                n++;
            }
            map.SetTiles(positions, cells);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = rootObject;
            return true;
        }

        // ------------------------------------------------------------------ assets

        /// <summary>The generator's folder (works before and after it is renamed).</summary>
        static string GeneratorRoot()
        {
            string root = CharacterAssetSetup.Root;
            if (AssetDatabase.IsValidFolder(root)) return root;
            CharacterLibrary library = CharacterAssetSetup.FindLibrary();
            string path = library != null ? AssetDatabase.GetAssetPath(library) : null; // <root>/Data/CharacterLibrary.asset
            return !string.IsNullOrEmpty(path) ? Path.GetDirectoryName(Path.GetDirectoryName(path))?.Replace('\\', '/') : "Assets";
        }

        /// <summary>The first version of this tool wrote to &lt;root&gt;/Environment: all art lives in Art now.</summary>
        static void RemoveOldVersion(string root)
        {
            string old = root + "/Environment";
            if (AssetDatabase.IsValidFolder(old) && AssetDatabase.LoadAssetAtPath<Texture2D>(old + "/GrassTiles.png") != null)
                AssetDatabase.DeleteAsset(old);
        }

        static string FullPath(string assetPath) =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", assetPath);

        static string SpriteName(string prefix, int index) => $"{prefix}_{index:00}";

        /// <summary>Writes an atlas if it changed, imports and slices it. Returns the sprites in atlas order.</summary>
        static Sprite[] EnsureSheet(string folder, string fileName, ArtImage atlas, int columns, int rows, int count, string prefix)
        {
            string path = folder + "/" + fileName;
            byte[] png = PngCodec.Encode(atlas);
            string full = FullPath(path);
            bool written = !File.Exists(full) || !File.ReadAllBytes(full).SequenceEqual(png);
            if (written)
            {
                File.WriteAllBytes(full, png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[Character] Can't import {path}.");
                return null;
            }
            if (written || !IsConfigured(importer, path, count, prefix)) Configure(importer, columns, rows, count, prefix);

            Sprite[] sprites = LoadSprites(path, count, prefix);
            if (sprites == null) Debug.LogError($"[Character] {path} has no '{prefix}' sprites after slicing.");
            return sprites;
        }

        static bool IsConfigured(TextureImporter importer, string path, int count, string prefix)
        {
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Multiple ||
                importer.spritePixelsPerUnit != CharacterSheet.PixelsPerUnit || importer.filterMode != FilterMode.Point ||
                importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed)
                return false;
            return LoadSprites(path, count, prefix) != null;
        }

        static void Configure(TextureImporter importer, int columns, int rows, int count, string prefix)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = CharacterSheet.PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; // tiles are plain squares: no mesh tracing
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            // one sprite per tile, named prefix_00 ... (pivot in the middle); the art goes top row first
            int height = rows * ArtGrass.TileSize;
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            var oldIds = provider.GetSpriteRects().GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First().spriteID);
            var rects = new SpriteRect[count];
            for (int i = 0; i < rects.Length; i++)
            {
                int col = i % columns, row = i / columns;
                string name = SpriteName(prefix, i);
                rects[i] = new SpriteRect
                {
                    name = name,
                    rect = new Rect(col * ArtGrass.TileSize, height - (row + 1) * ArtGrass.TileSize, ArtGrass.TileSize, ArtGrass.TileSize),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    border = Vector4.zero,
                    spriteID = oldIds.TryGetValue(name, out GUID id) ? id : GUID.Generate(),
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                ?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            (provider.targetObject as AssetImporter)?.SaveAndReimport();
        }

        static Sprite[] LoadSprites(string path, int count, string prefix)
        {
            var byName = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().GroupBy(s => s.name).ToDictionary(g => g.Key, g => g.First());
            var sprites = new Sprite[count];
            for (int i = 0; i < sprites.Length; i++)
                if (!byName.TryGetValue(SpriteName(prefix, i), out sprites[i])) return null;
            return sprites;
        }

        /// <summary>One Tile asset per sprite (reused when it exists).</summary>
        static Tile[] EnsureTiles(string folder, string prefix, Sprite[] sprites)
        {
            string tilesFolder = folder + "/Tiles";
            CharacterAssetSetup.EnsureFolder(tilesFolder);
            var tiles = new Tile[sprites.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                string path = $"{tilesFolder}/{SpriteName(prefix, i)}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = sprites[i];
                    tile.colliderType = Tile.ColliderType.None;
                    AssetDatabase.CreateAsset(tile, path);
                }
                else if (tile.sprite != sprites[i])
                {
                    tile.sprite = sprites[i];
                    EditorUtility.SetDirty(tile);
                }
                tiles[i] = tile;
            }
            AssetDatabase.SaveAssets();
            return tiles;
        }
    }
}
