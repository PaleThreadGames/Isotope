using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Isotope.Editor
{
    /// <summary>
    /// Deterministically configures Unity 6 TextureImporter settings, SpriteRects via
    /// <see cref="SpriteDataProviderFactories"/> (<see cref="ISpriteEditorDataProvider"/>),
    /// and generates all 64 <see cref="Tile"/> assets for Zone 1: Enclave Zero.
    /// </summary>
    public static class Zone1SpriteImporterUtility
    {
        public const string ParallaxLayer0Path = "Assets/Sprites/Environments/EnclaveZero/Parallax_Layer0_FoundryAbyss.png";
        public const string ParallaxLayer1Path = "Assets/Sprites/Environments/EnclaveZero/Parallax_Layer1_TurbineGallery.png";
        public const string ParallaxLayer2Path = "Assets/Sprites/Environments/EnclaveZero/Parallax_Layer2_GantryAndRigs.png";
        public const string ParallaxLayer3Path = "Assets/Sprites/Environments/EnclaveZero/Parallax_Layer3_NearColumns.png";

        public const string PropParadoxCradlePath = "Assets/Sprites/Environments/EnclaveZero/Props_ParadoxCradle.png";
        public const string PropMakersBenchPath = "Assets/Sprites/Environments/EnclaveZero/Props_MakersBench.png";
        public const string PropEmptyTestRigPath = "Assets/Sprites/Environments/EnclaveZero/Props_EmptyTestRig.png";
        public const string PropHangingLampPath = "Assets/Sprites/Environments/EnclaveZero/Props_HangingLamp.png";
        public const string PropBlastDoorPath = "Assets/Sprites/Environments/EnclaveZero/Props_BlastDoor.png";
        public const string PropCranePlatformPath = "Assets/Sprites/Environments/EnclaveZero/Props_CranePlatform.png";

        public const string TilesetTexturePath = "Assets/Sprites/Tilesets/EnclaveZero/EnclaveZero_Tileset.png";
        public const string TilesetManifestPath = "Assets/Sprites/Tilesets/EnclaveZero/TilesetManifest.txt";
        public const string TilesOutputFolder = "Assets/Sprites/Tilesets/EnclaveZero/Tiles";

        public static readonly string[] ParallaxAssetPaths =
        {
            ParallaxLayer0Path,
            ParallaxLayer1Path,
            ParallaxLayer2Path,
            ParallaxLayer3Path
        };

        public static readonly string[] PropAssetPaths =
        {
            PropParadoxCradlePath,
            PropMakersBenchPath,
            PropEmptyTestRigPath,
            PropHangingLampPath,
            PropBlastDoorPath,
            PropCranePlatformPath
        };

        /// <summary>
        /// Canonical 8x8 tile layout (row 0 = top row of image, col 0..7 = left-to-right).
        /// </summary>
        public static readonly string[,] CanonicalTileGrid = new string[8, 8]
        {
            // Row 0
            { "Concrete_TL", "Concrete_TM1", "Concrete_TM2", "Concrete_TR", "Iron_TL", "Iron_TM1", "Iron_TM2", "Iron_TR" },
            // Row 1
            { "Concrete_L", "Concrete_Fill1", "Concrete_Fill2", "Concrete_R", "Iron_L", "Iron_Fill1", "Iron_Fill2", "Iron_R" },
            // Row 2
            { "Concrete_BL", "Concrete_BM1", "Concrete_BM2", "Concrete_BR", "Hazard_L", "Hazard_M1", "Hazard_M2", "Hazard_R" },
            // Row 3
            { "Catwalk_L", "Catwalk_M1", "Catwalk_M2", "Catwalk_R", "Pillar_Top", "Pillar_M1", "Pillar_M2", "Pillar_Base" },
            // Row 4
            { "Strut_L", "Strut_R", "Chain_1", "Chain_2", "Pipe_H1", "Pipe_H2", "Pipe_Valve", "Pipe_Elbow" },
            // Row 5
            { "Backwall_Panel0", "Backwall_Panel1", "Backwall_Panel2", "Backwall_Panel3", "Backwall_Vent0", "Backwall_Vent1", "Backwall_ArchFrame0", "Backwall_ArchFrame1" },
            // Row 6
            { "Backwall_Chalk0", "Backwall_Chalk1", "Backwall_Chalk2", "Backwall_Chalk3", "Decal_Scorch0", "Decal_Scorch1", "Trim_Rubble0", "Trim_Rubble1" },
            // Row 7
            { "Trim_CeilingBracket0", "Trim_CeilingBracket1", "Trim_FloorCables0", "Trim_FloorCables1", "Backwall_Stencil0", "Backwall_Stencil1", "Backwall_CyanConduit0", "Backwall_CyanConduit1" }
        };

        [MenuItem("Isotope/Import Zone 1 Sprites & Slice Tileset")]
        public static void ImportAllZone1SpritesAndTiles()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            int importedSingles = 0;
            for (int i = 0; i < ParallaxAssetPaths.Length; i++)
            {
                if (ConfigureSingleSprite(ParallaxAssetPaths[i], pixelsPerUnit: 32f, FilterMode.Point))
                {
                    importedSingles++;
                }
            }

            for (int i = 0; i < PropAssetPaths.Length; i++)
            {
                if (ConfigureSingleSprite(PropAssetPaths[i], pixelsPerUnit: 64f, FilterMode.Point))
                {
                    importedSingles++;
                }
            }

            int createdTiles = SliceTilesetAndGenerateTileAssets();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Debug.Log($"[Zone1SpriteImporterUtility] Configured {importedSingles} single sprites (Parallax @ 32 PPU, Props @ 64 PPU) and generated/updated {createdTiles} Tile assets in '{TilesOutputFolder}'.");
        }

        public static bool AreAllRequiredArtFilesOnDisk(out List<string> missingPaths)
        {
            missingPaths = new List<string>();

            for (int i = 0; i < ParallaxAssetPaths.Length; i++)
            {
                if (!File.Exists(ParallaxAssetPaths[i]))
                {
                    missingPaths.Add(ParallaxAssetPaths[i]);
                }
            }

            for (int i = 0; i < PropAssetPaths.Length; i++)
            {
                if (!File.Exists(PropAssetPaths[i]))
                {
                    missingPaths.Add(PropAssetPaths[i]);
                }
            }

            if (!File.Exists(TilesetTexturePath))
            {
                missingPaths.Add(TilesetTexturePath);
            }

            return missingPaths.Count == 0;
        }

        public static bool ConfigureSingleSprite(string assetPath, float pixelsPerUnit, FilterMode filterMode)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[Zone1SpriteImporterUtility] Sprite file not found on disk: '{assetPath}'.");
                return false;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[Zone1SpriteImporterUtility] Failed to obtain TextureImporter for '{assetPath}'.");
                return false;
            }

            ApplyBaseImporterSettings(importer, SpriteImportMode.Single, pixelsPerUnit, filterMode);
            importer.SaveAndReimport();

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider != null)
            {
                dataProvider.InitSpriteEditorDataProvider();

                int texWidth = 0;
                int texHeight = 0;
                ITextureDataProvider texProvider = dataProvider.GetDataProvider<ITextureDataProvider>();
                if (texProvider != null)
                {
                    texProvider.GetTextureActualWidthAndHeight(out texWidth, out texHeight);
                }

                if (texWidth <= 0 || texHeight <= 0)
                {
                    Texture2D loadedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                    if (loadedTex != null)
                    {
                        texWidth = loadedTex.width;
                        texHeight = loadedTex.height;
                    }
                }

                SpriteRect[] rects = dataProvider.GetSpriteRects();
                string spriteName = Path.GetFileNameWithoutExtension(assetPath);
                if (rects != null && rects.Length > 0)
                {
                    rects[0].name = spriteName;
                    rects[0].alignment = SpriteAlignment.Center;
                    rects[0].pivot = new Vector2(0.5f, 0.5f);
                    if (texWidth > 0 && texHeight > 0)
                    {
                        rects[0].rect = new Rect(0f, 0f, texWidth, texHeight);
                    }
                    dataProvider.SetSpriteRects(new[] { rects[0] });
                }
                else if (texWidth > 0 && texHeight > 0)
                {
                    SpriteRect singleRect = new SpriteRect
                    {
                        name = spriteName,
                        spriteID = GUID.Generate(),
                        rect = new Rect(0f, 0f, texWidth, texHeight),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f)
                    };
                    dataProvider.SetSpriteRects(new[] { singleRect });
                }

                dataProvider.Apply();
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }

            return true;
        }

        public static int SliceTilesetAndGenerateTileAssets()
        {
            if (!File.Exists(TilesetTexturePath))
            {
                Debug.LogWarning($"[Zone1SpriteImporterUtility] Tileset file not found: '{TilesetTexturePath}'.");
                return 0;
            }

            AssetDatabase.ImportAsset(TilesetTexturePath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(TilesetTexturePath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[Zone1SpriteImporterUtility] Failed to get TextureImporter for '{TilesetTexturePath}'.");
                return 0;
            }

            // Ensure Multiple mode is active before initializing ISpriteEditorDataProvider
            ApplyBaseImporterSettings(importer, SpriteImportMode.Multiple, 32f, FilterMode.Point);
            importer.isReadable = true;
            importer.SaveAndReimport();

            string[,] tileNames = ResolveTileNameGrid();

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
            {
                Debug.LogError($"[Zone1SpriteImporterUtility] ISpriteEditorDataProvider unavailable for '{TilesetTexturePath}'.");
                return 0;
            }

            dataProvider.InitSpriteEditorDataProvider();

            int texWidth = 256;
            int texHeight = 256;
            ITextureDataProvider texProvider = dataProvider.GetDataProvider<ITextureDataProvider>();
            if (texProvider != null)
            {
                texProvider.GetTextureActualWidthAndHeight(out int actualW, out int actualH);
                if (actualW >= 8 && actualH >= 8)
                {
                    texWidth = actualW;
                    texHeight = actualH;
                }
            }

            // Preserve existing Sprite GUIDs by name so re-slicing never invalidates serialized sprite references
            Dictionary<string, GUID> existingGuids = new Dictionary<string, GUID>(StringComparer.Ordinal);
            SpriteRect[] existingRects = dataProvider.GetSpriteRects();
            if (existingRects != null)
            {
                for (int i = 0; i < existingRects.Length; i++)
                {
                    if (!string.IsNullOrEmpty(existingRects[i].name) && !existingGuids.ContainsKey(existingRects[i].name))
                    {
                        existingGuids.Add(existingRects[i].name, existingRects[i].spriteID);
                    }
                }
            }

            ISpriteNameFileIdDataProvider nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                IEnumerable<SpriteNameFileIdPair> existingPairs = nameFileIdProvider.GetNameFileIdPairs();
                if (existingPairs != null)
                {
                    foreach (SpriteNameFileIdPair pair in existingPairs)
                    {
                        if (pair != null && !string.IsNullOrEmpty(pair.name) && !existingGuids.ContainsKey(pair.name))
                        {
                            existingGuids.Add(pair.name, pair.GetFileGUID());
                        }
                    }
                }
            }

            float cellWidth = texWidth / 8f;
            float cellHeight = texHeight / 8f;

            SpriteRect[] newRects = new SpriteRect[64];
            List<SpriteNameFileIdPair> newPairs = new List<SpriteNameFileIdPair>(64);

            int index = 0;
            for (int row = 0; row < 8; row++)
            {
                for (int col = 0; col < 8; col++)
                {
                    string tileName = tileNames[row, col];
                    if (!existingGuids.TryGetValue(tileName, out GUID guid) || guid.Empty())
                    {
                        guid = GUID.Generate();
                    }

                    // Row 0 is the TOP row of the image; Unity SpriteRect (0,0) is BOTTOM-LEFT
                    float rectX = col * cellWidth;
                    float rectY = texHeight - ((row + 1) * cellHeight);

                    SpriteRect sr = new SpriteRect
                    {
                        name = tileName,
                        spriteID = guid,
                        rect = new Rect(rectX, rectY, cellWidth, cellHeight),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        border = Vector4.zero
                    };

                    newRects[index++] = sr;
                    newPairs.Add(new SpriteNameFileIdPair(tileName, guid));
                }
            }

            dataProvider.SetSpriteRects(newRects);
            nameFileIdProvider?.SetNameFileIdPairs(newPairs);
            dataProvider.Apply();

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();

            // Build/Update all 64 Tile assets in Assets/Sprites/Tilesets/EnclaveZero/Tiles/
            EnsureAssetFolderExists(TilesOutputFolder);
            Dictionary<string, Sprite> spritesByName = LoadTilesetSprites();

            int generatedCount = 0;
            for (int row = 0; row < 8; row++)
            {
                for (int col = 0; col < 8; col++)
                {
                    string tileName = tileNames[row, col];
                    if (!spritesByName.TryGetValue(tileName, out Sprite sprite) || sprite == null)
                    {
                        Debug.LogWarning($"[Zone1SpriteImporterUtility] Sliced sprite '{tileName}' missing from '{TilesetTexturePath}'.");
                        continue;
                    }

                    string tileAssetPath = $"{TilesOutputFolder}/{tileName}.asset";
                    Tile tileAsset = AssetDatabase.LoadAssetAtPath<Tile>(tileAssetPath);
                    if (tileAsset == null)
                    {
                        tileAsset = ScriptableObject.CreateInstance<Tile>();
                        AssetDatabase.CreateAsset(tileAsset, tileAssetPath);
                    }

                    tileAsset.name = tileName;
                    tileAsset.sprite = sprite;
                    tileAsset.color = Color.white;
                    tileAsset.transform = Matrix4x4.identity;
                    tileAsset.flags = TileFlags.LockColor;
                    tileAsset.colliderType = IsSolidTerrainTile(row, tileName)
                        ? Tile.ColliderType.Grid
                        : Tile.ColliderType.None;

                    EditorUtility.SetDirty(tileAsset);
                    generatedCount++;
                }
            }

            return generatedCount;
        }

        public static bool IsSolidTerrainTile(int row, string tileName)
        {
            if (row >= 0 && row <= 2)
            {
                return true;
            }

            if (string.IsNullOrEmpty(tileName))
            {
                return false;
            }

            return tileName.StartsWith("Concrete_", StringComparison.Ordinal)
                || tileName.StartsWith("Iron_", StringComparison.Ordinal)
                || tileName.StartsWith("Hazard_", StringComparison.Ordinal);
        }

        public static Dictionary<string, Sprite> LoadTilesetSprites()
        {
            Dictionary<string, Sprite> map = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            UnityEngine.Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(TilesetTexturePath);
            if (allAssets == null)
            {
                return map;
            }

            for (int i = 0; i < allAssets.Length; i++)
            {
                if (allAssets[i] is Sprite sprite && !string.IsNullOrEmpty(sprite.name))
                {
                    map[sprite.name] = sprite;
                }
            }

            return map;
        }

        public static Dictionary<string, Tile> LoadAllTiles()
        {
            Dictionary<string, Tile> map = new Dictionary<string, Tile>(StringComparer.Ordinal);
            for (int row = 0; row < 8; row++)
            {
                for (int col = 0; col < 8; col++)
                {
                    string tileName = CanonicalTileGrid[row, col];
                    string path = $"{TilesOutputFolder}/{tileName}.asset";
                    Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                    if (tile != null)
                    {
                        map[tileName] = tile;
                    }
                }
            }

            return map;
        }

        public static Sprite LoadSingleSprite(string assetPath)
        {
            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (direct != null)
            {
                return direct;
            }

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (subAssets != null)
            {
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Sprite subSprite)
                    {
                        return subSprite;
                    }
                }
            }

            return null;
        }

        private static void ApplyBaseImporterSettings(
            TextureImporter importer,
            SpriteImportMode mode,
            float pixelsPerUnit,
            FilterMode filterMode)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.alphaIsTransparency = true;
            importer.filterMode = filterMode;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.sRGBTexture = true;

            TextureImporterSettings texSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(texSettings);
            texSettings.spriteMode = (int)mode;
            texSettings.spritePixelsPerUnit = pixelsPerUnit;
            texSettings.spriteAlignment = (int)SpriteAlignment.Center;
            texSettings.spritePivot = new Vector2(0.5f, 0.5f);
            texSettings.spriteMeshType = SpriteMeshType.FullRect;
            texSettings.spriteGenerateFallbackPhysicsShape = false;
            texSettings.alphaIsTransparency = true;
            texSettings.filterMode = filterMode;
            texSettings.mipmapEnabled = false;
            importer.SetTextureSettings(texSettings);
        }

        private static string[,] ResolveTileNameGrid()
        {
            string[,] grid = new string[8, 8];
            Array.Copy(CanonicalTileGrid, grid, CanonicalTileGrid.Length);

            if (!File.Exists(TilesetManifestPath))
            {
                return grid;
            }

            // Support optional manifest lines formatted as "row,col=Name" or "[row,col] Name" while keeping canonical names authoritative
            string[] lines = File.ReadAllLines(TilesetManifestPath);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i]?.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                // Only override if canonical entry is somehow empty (canonical layout is fixed by spec)
                int eqIdx = line.IndexOf('=');
                if (eqIdx > 0)
                {
                    string lhs = line.Substring(0, eqIdx).Trim().Trim('[', ']');
                    string rhs = line.Substring(eqIdx + 1).Trim();
                    string[] parts = lhs.Split(',');
                    if (parts.Length == 2
                        && int.TryParse(parts[0].Trim(), out int r)
                        && int.TryParse(parts[1].Trim(), out int c)
                        && r >= 0 && r < 8 && c >= 0 && c < 8
                        && string.IsNullOrEmpty(grid[r, c])
                        && !string.IsNullOrEmpty(rhs))
                    {
                        grid[r, c] = rhs;
                    }
                }
            }

            return grid;
        }

        private static void EnsureAssetFolderExists(string assetFolderPath)
        {
            string normalized = assetFolderPath.Replace('\\', '/').TrimEnd('/');
            string[] segments = normalized.Split('/');
            string current = segments[0];

            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }
                current = next;
            }
        }
    }
}
