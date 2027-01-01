using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Isotope.Editor
{
    /// <summary>
    /// Automatically configures and slices the ISOTOPE HUD transparent RGBA sprite sheets
    /// under Assets/Sprites/UI/HUD/ using Unity 6's ISpriteEditorDataProvider API.
    /// </summary>
    public sealed class IsotopeHudSpriteImporter : AssetPostprocessor
    {
        public const string HudSpriteFolder = "Assets/Sprites/UI/HUD/";
        public const string ProtonSheetPath = HudSpriteFolder + "HUD_Proton_Sheet.png";
        public const string IonSheetPath    = HudSpriteFolder + "HUD_Conductivity_Ion_Anim_Sheet.png";
        public const string CoresSheetPath  = HudSpriteFolder + "HUD_Cores_And_Dread_Sheet.png";

        private void OnPreprocessTexture()
        {
            if (!IsHudSheet(assetPath))
                return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            foreach (string path in importedAssets)
            {
                if (IsHudSheet(path))
                {
                    ApplySlicesIfNeeded(path);
                }
            }
        }

        [MenuItem("Isotope/HUD/Re-Slice HUD Sprite Sheets")]
        public static void ResliceAllHudSheets()
        {
            string[] paths = { ProtonSheetPath, IonSheetPath, CoresSheetPath };
            foreach (string path in paths)
            {
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
                {
                    Debug.LogWarning($"[IsotopeHudSpriteImporter] Missing HUD sheet at '{path}'.");
                    continue;
                }

                ApplySlicesIfNeeded(path, forceReimport: true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[IsotopeHudSpriteImporter] Sliced all ISOTOPE HUD sprite sheets.");
        }

        private static bool IsHudSheet(string path)
        {
            return string.Equals(path, ProtonSheetPath, StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, IonSheetPath, StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, CoresSheetPath, StringComparison.OrdinalIgnoreCase);
        }

        public static void ApplySlicesIfNeeded(string path, bool forceReimport = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;

            List<SpriteRect> desired = BuildSpriteRects(path);
            if (desired == null || desired.Count == 0)
                return;

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider dataProvider = factories.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
                return;

            dataProvider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = dataProvider.GetSpriteRects();

            if (!forceReimport && MatchesExisting(existing, desired))
                return;

            // Preserve existing GUIDs by name when re-slicing so prefab references never break
            var guidByName = new Dictionary<string, GUID>(StringComparer.Ordinal);
            if (existing != null)
            {
                foreach (SpriteRect sr in existing)
                {
                    if (!string.IsNullOrEmpty(sr.name))
                        guidByName[sr.name] = sr.spriteID;
                }
            }

            for (int i = 0; i < desired.Count; i++)
            {
                if (guidByName.TryGetValue(desired[i].name, out GUID prevId))
                    desired[i].spriteID = prevId;
                else
                    desired[i].spriteID = GUID.Generate();
            }

            dataProvider.SetSpriteRects(desired.ToArray());
            dataProvider.Apply();
            importer.SaveAndReimport();
        }

        private static bool MatchesExisting(SpriteRect[] existing, List<SpriteRect> desired)
        {
            if (existing == null || existing.Length != desired.Count)
                return false;

            var map = new Dictionary<string, Rect>(StringComparer.Ordinal);
            foreach (SpriteRect sr in existing)
                map[sr.name] = sr.rect;

            foreach (SpriteRect d in desired)
            {
                if (!map.TryGetValue(d.name, out Rect r))
                    return false;
                if (r != d.rect)
                    return false;
            }

            return true;
        }

        private static List<SpriteRect> BuildSpriteRects(string path)
        {
            var list = new List<SpriteRect>();

            if (string.Equals(path, ProtonSheetPath, StringComparison.OrdinalIgnoreCase))
            {
                // 1280 x 768 — 5 cols x 3 rows of 256x256 (Unity Y=0 is bottom)
                string[,] names =
                {
                    // Top row (y = 512)
                    { "Proton_Active", "Proton_Stressed", "Proton_Empty", "Proton_Decayed", "Proton_Critical" },
                    // Middle row (y = 256)
                    { "Proton_Add_0", "Proton_Add_1", "Proton_Add_2", "Proton_Add_3", "Proton_CalibratedLattice" },
                    // Bottom row (y = 0)
                    { "Proton_Del_0", "Proton_Del_1", "Proton_Del_2", "Proton_Del_3", "Proton_DecayBurst" }
                };

                for (int rowFromTop = 0; rowFromTop < 3; rowFromTop++)
                {
                    int unityY = (2 - rowFromTop) * 256;
                    for (int col = 0; col < 5; col++)
                    {
                        list.Add(MakeRect(names[rowFromTop, col], col * 256, unityY, 256, 256));
                    }
                }
            }
            else if (string.Equals(path, IonSheetPath, StringComparison.OrdinalIgnoreCase))
            {
                // 1024 x 1024 — 2 cols x 4 rows of 512x256
                for (int rowFromTop = 0; rowFromTop < 4; rowFromTop++)
                {
                    int unityY = (3 - rowFromTop) * 256;
                    list.Add(MakeRect($"Ion_Add_{rowFromTop}", 0, unityY, 512, 256));
                    list.Add(MakeRect($"Ion_Del_{rowFromTop}", 512, unityY, 512, 256));
                }
            }
            else if (string.Equals(path, CoresSheetPath, StringComparison.OrdinalIgnoreCase))
            {
                // 1280 x 768 — 5 cols x 3 rows (with Reserve Vials & Plasma Bubbles cleanly split into 128x256 halves)
                // Row 0 (top, y = 512): 5 Subatomic Core Dials
                string[] cores = { "Core_Neutral", "Core_Alpha", "Core_Cathode", "Core_Gamma", "Core_Isotope" };
                for (int c = 0; c < 5; c++)
                    list.Add(MakeRect(cores[c], c * 256, 512, 256, 256));

                // Row 1 (middle, y = 256): Modular Overlays & Secondary Gauges
                list.Add(MakeRect("Overlay_GammaLockBar", 0, 256, 256, 256));
                list.Add(MakeRect("ReserveVial_Empty",   256, 256, 128, 256));
                list.Add(MakeRect("ReserveVial_Charged", 384, 256, 128, 256));
                list.Add(MakeRect("BubblePip_Empty",     512, 256, 128, 256));
                list.Add(MakeRect("BubblePip_Active",    640, 256, 128, 256));
                list.Add(MakeRect("Dial_PlumbGyro",      768, 256, 256, 256));
                list.Add(MakeRect("Pod_DreadGauges",    1024, 256, 256, 256));

                // Row 2 (bottom, y = 0): 5 Arc Lamp Battery States
                string[] lamps = { "ArcLamp_Blackout", "ArcLamp_LowAmber", "ArcLamp_HighUV", "ArcLamp_Critical", "ArcLamp_SiphonJolt" };
                for (int c = 0; c < 5; c++)
                    list.Add(MakeRect(lamps[c], c * 256, 0, 256, 256));
            }

            return list;
        }

        private static SpriteRect MakeRect(string name, int x, int y, int width, int height)
        {
            return new SpriteRect
            {
                name = name,
                rect = new Rect(x, y, width, height),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = Vector4.zero
            };
        }
    }
}
