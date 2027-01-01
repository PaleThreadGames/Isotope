using System;
using System.Collections.Generic;
using System.IO;
using Isotope.World.Parallax;
using Isotope.World.Zone1;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Isotope.Editor
{
    /// <summary>
    /// Programmatically builds Zone 1: Enclave Zero — The Maker's Foundry
    /// at Assets/Scenes/Zone1_EnclaveZero.unity using sliced tilesets, 4-layer parallax,
    /// Cinemachine 3 camera tracking/confinement, URP 2D lighting, props, and live enemies.
    /// Zero placeholder white squares. Zero floating blocks.
    /// </summary>
    public static class Zone1SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Zone1_EnclaveZero.unity";

        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
        private const string DoorPrefabPath = "Assets/Prefabs/Environment/Door.prefab";
        private const string VolumeProfilePath = "Assets/DefaultVolumeProfile.asset";
        private const string TransitionDataPath = "Assets/Settings/TransitionData.asset";
        private const string PlayerRefPath = "Assets/Configs/PlayerReference.asset";

        private const string SlagHuskPrefabPath = "Assets/Prefabs/Enemies/Zone1/SlagHusk.prefab";
        private const string RebarAmalgamPrefabPath = "Assets/Prefabs/Enemies/Zone1/RebarAmalgam.prefab";
        private const string CherenkovMidgePrefabPath = "Assets/Prefabs/Enemies/Zone1/CherenkovMidgeSwarm.prefab";

        // Canonical palette (#0D1014 background, #E89A3C tungsten-amber, #3BF0FF Cherenkov cyan)
        private static readonly Color CameraBgColor = new Color(0.051f, 0.063f, 0.078f, 1f); // #0D1014
        private static readonly Color GlobalAmbientColor = new Color(0.76f, 0.82f, 0.90f, 1f);
        private static readonly Color TungstenAmber = new Color(0.910f, 0.604f, 0.235f, 1f);  // #E89A3C
        private static readonly Color CyanAccent = new Color(0.231f, 0.941f, 1.000f, 1f);     // #3BF0FF
        private static readonly Color SlagOrange = new Color(0.95f, 0.44f, 0.16f, 1f);
        private static readonly Color BioGammaGlow = new Color(0.47f, 0.88f, 0.32f, 1f);
        private static readonly Color SubRailSapphire = new Color(0.24f, 0.61f, 1.00f, 1f);

        // World grid extents: X [-36..+154], Y [-20..+28]
        private const int GridMinX = -36;
        private const int GridMaxX = 154;
        private const int GridMinY = -20;
        private const int GridMaxY = 28;
        private const int GridWidth = GridMaxX - GridMinX + 1;
        private const int GridHeight = GridMaxY - GridMinY + 1;

        private enum TerrainMat : byte
        {
            Empty = 0,
            Concrete = 1,
            Iron = 2,
            Hazard = 3
        }

        private static int _groundLayer;
        private static int _ignoreRaycastLayer;
        private static Material _urpLitSpriteMat;
        private static Dictionary<string, Tile> _tiles;
        private static Dictionary<string, Sprite> _tileSprites;
        private static TerrainMat[,] _terrainBuffer;

        private static Tilemap _backwallTilemap;
        private static Tilemap _terrainTilemap;
        private static Tilemap _detailsTilemap;

        [MenuItem("Isotope/Build Zone 1 Enclave Zero Scene")]
        public static void BuildZone1Scene()
        {
            _groundLayer = LayerMask.NameToLayer("Ground");
            if (_groundLayer < 0) _groundLayer = 6;

            _ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (_ignoreRaycastLayer < 0) _ignoreRaycastLayer = 2;

            _urpLitSpriteMat = ResolveUrpLitSpriteMaterial();

            // Load tiles and sprites (importing/slicing first if tiles haven't been built yet)
            _tiles = Zone1SpriteImporterUtility.LoadAllTiles();
            if (_tiles.Count < 64)
            {
                Zone1SpriteImporterUtility.ImportAllZone1SpritesAndTiles();
                _tiles = Zone1SpriteImporterUtility.LoadAllTiles();
            }
            _tileSprites = Zone1SpriteImporterUtility.LoadTilesetSprites();

            _terrainBuffer = new TerrainMat[GridWidth, GridHeight];

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupCoreSystemsAndCamera(out Camera mainCamera);
            SetupParallaxBackground(mainCamera);
            SetupGridAndTilemaps();

            // 1. Carve and paint all solid terrain into _terrainBuffer, then auto-tile onto Tilemap_Terrain
            CarveWorldTerrain();
            FlushTerrainBufferToTilemap();

            // 2. Paint rich interior backwalls, open parallax arch frames, structural pillars/chains/struts, and details
            PaintRoomBackwallsAndStructure();

            // 3. Instantiate interactive mechanics, props, landmarks, lighting, and live enemies per room
            BuildRoom1ParadoxCradleObjects();
            BuildRoom2MakersBenchObjects();
            BuildRoom3HallOfFailuresObjects();
            BuildRoom4TurbineWingObjects();
            BuildRoom5FreightApproachObjects();
            BuildRoom6FourWayJunctionObjects();

            // Compress bounds and attach/bake Static Rigidbody2D + TilemapCollider2D + CompositeCollider2D synchronously
            _backwallTilemap.CompressBounds();
            _terrainTilemap.CompressBounds();
            _detailsTilemap.CompressBounds();

            GameObject terrainObj = _terrainTilemap.gameObject;
            Rigidbody2D terrainRb = terrainObj.AddComponent<Rigidbody2D>();
            terrainRb.bodyType = RigidbodyType2D.Static;
            terrainRb.simulated = true;

            TilemapCollider2D tmCollider = terrainObj.AddComponent<TilemapCollider2D>();
            tmCollider.maximumTileChangeCount = 10000;
            tmCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            tmCollider.ProcessTilemapChanges();

            CompositeCollider2D composite = terrainObj.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.generationType = CompositeCollider2D.GenerationType.Synchronous;

            tmCollider.ProcessTilemapChanges();
            Physics2D.SyncTransforms();
            composite.GenerateGeometry();
            Physics2D.SyncTransforms();

            EnsureDirectoryForAsset(ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Zone1SceneBuilder] Built '{ScenePath}' successfully with rich tilemaps, 4-layer parallax, Cinemachine 3, props, and live enemies.");
        }

        #region Core Systems, Camera, Cinemachine & Parallax

        private static void SetupCoreSystemsAndCamera(out Camera mainCamera)
        {
            GameObject systemsRoot = new GameObject("--- CORE SYSTEMS ---");

            // Player Prefab at (-20, 1.2)
            GameObject playerInstance = null;
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab != null)
            {
                playerInstance = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                playerInstance.name = "Player";
                playerInstance.transform.position = new Vector3(-20f, 1.2f, 0f);
                SpriteRenderer playerSr = playerInstance.GetComponent<SpriteRenderer>();
                if (playerSr != null)
                {
                    playerSr.sortingOrder = 6;
                }
            }
            else
            {
                Debug.LogError($"[Zone1SceneBuilder] Missing Player prefab at '{PlayerPrefabPath}'.");
            }

            // WorldCameraBounds on Ignore Raycast (layer 2) so projectiles & gameplay raycasts never hit it
            GameObject boundsGo = new GameObject("WorldCameraBounds");
            boundsGo.layer = _ignoreRaycastLayer;
            boundsGo.transform.SetParent(systemsRoot.transform, false);
            PolygonCollider2D confinerPoly = boundsGo.AddComponent<PolygonCollider2D>();
            confinerPoly.isTrigger = true;
            confinerPoly.SetPath(0, new[]
            {
                new Vector2(-28f, -10.5f),
                new Vector2(146f, -10.5f),
                new Vector2(146f, 21.5f),
                new Vector2(-28f, 21.5f)
            });

            // Main Camera + URP + CinemachineBrain + AudioListener
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(systemsRoot.transform, false);
            camGo.transform.position = new Vector3(-20f, 4f, -10f);

            mainCamera = camGo.AddComponent<Camera>();
            mainCamera.orthographic = true;
            mainCamera.orthographicSize = 6f;
            mainCamera.nearClipPlane = 0.3f;
            mainCamera.farClipPlane = 1000f;
            mainCamera.allowHDR = true;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = CameraBgColor;

            UniversalAdditionalCameraData urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderShadows = true;
            urpCamData.renderPostProcessing = true;

            CinemachineBrain brain = camGo.AddComponent<CinemachineBrain>();
            brain.ShowCameraFrustum = true;
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.SmartUpdate;
            brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;

            camGo.AddComponent<AudioListener>();

            // CinemachineCamera + CinemachineFollow + CinemachineConfiner2D
            GameObject vcamGo = new GameObject("CinemachineCamera");
            vcamGo.transform.SetParent(systemsRoot.transform, false);
            vcamGo.transform.position = new Vector3(-20f, 2.2f, -10f);

            CinemachineCamera vcam = vcamGo.AddComponent<CinemachineCamera>();
            if (playerInstance != null)
            {
                vcam.Target = new CameraTarget
                {
                    TrackingTarget = playerInstance.transform,
                    LookAtTarget = playerInstance.transform,
                    CustomLookAtTarget = true
                };
            }

            LensSettings lens = LensSettings.Default;
            lens.OrthographicSize = 6f;
            lens.NearClipPlane = 0.3f;
            lens.FarClipPlane = 1000f;
            lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            vcam.Lens = lens;

            CinemachineFollow follow = vcamGo.AddComponent<CinemachineFollow>();
            follow.FollowOffset = new Vector3(0f, 1.0f, -10f);

            CinemachineConfiner2D confiner = vcamGo.AddComponent<CinemachineConfiner2D>();
            confiner.BoundingShape2D = confinerPoly;
            confiner.Damping = 0.5f;
            confiner.SlowingDistance = 3f;
            confiner.InvalidateBoundingShapeCache();

            // Global Post-Processing Volume
            GameObject volumeGo = new GameObject("Global Volume");
            volumeGo.transform.SetParent(systemsRoot.transform, false);
            Volume globalVolume = volumeGo.AddComponent<Volume>();
            globalVolume.isGlobal = true;
            globalVolume.priority = 1f;
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null)
            {
                globalVolume.sharedProfile = profile;
            }

            // Global Ambient Light 2D
            GameObject globalLightGo = new GameObject("Global Light 2D");
            globalLightGo.transform.SetParent(systemsRoot.transform, false);
            Light2D globalLight = globalLightGo.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.intensity = 0.56f;
            globalLight.color = GlobalAmbientColor;

            // SceneBootstrapper
            GameObject bootstrapperGo = new GameObject("SceneBootstrapper");
            bootstrapperGo.transform.SetParent(systemsRoot.transform, false);
            SceneBootstrapper bootstrapper = bootstrapperGo.AddComponent<SceneBootstrapper>();
            SerializedObject bootSo = new SerializedObject(bootstrapper);
            TransitionDataSO transitionData = AssetDatabase.LoadAssetAtPath<TransitionDataSO>(TransitionDataPath);
            PlayerReferenceSO playerRef = AssetDatabase.LoadAssetAtPath<PlayerReferenceSO>(PlayerRefPath);
            if (transitionData != null)
            {
                bootSo.FindProperty("_transitionData").objectReferenceValue = transitionData;
            }
            if (playerRef != null)
            {
                bootSo.FindProperty("_playerReference").objectReferenceValue = playerRef;
            }
            bootSo.ApplyModifiedPropertiesWithoutUndo();

            // Attach Analog Diegetic HUD (IsotopeHUD.prefab + PlayerSurvivalTelemetry) if built
            IsotopeHudPrefabBuilder.AddHudToActiveScene();
        }

        private static void SetupParallaxBackground(Camera mainCamera)
        {
            GameObject parallaxRoot = new GameObject("--- PARALLAX BACKGROUND ---");
            parallaxRoot.transform.position = new Vector3(-20f, 4f, 0f);

            ParallaxController controller = parallaxRoot.AddComponent<ParallaxController>();
            if (mainCamera != null)
            {
                controller.CameraTransform = mainCamera.transform;
            }

            CreateParallaxLayerChild(
                parallaxRoot.transform,
                "Layer0_FoundryAbyss",
                Zone1SpriteImporterUtility.ParallaxLayer0Path,
                sortingOrder: -50,
                factor: new Vector2(0.90f, 0.92f),
                tint: new Color(0.50f, 0.56f, 0.66f, 1f));

            CreateParallaxLayerChild(
                parallaxRoot.transform,
                "Layer1_TurbineGallery",
                Zone1SpriteImporterUtility.ParallaxLayer1Path,
                sortingOrder: -40,
                factor: new Vector2(0.72f, 0.78f),
                tint: new Color(0.52f, 0.58f, 0.68f, 1f));

            CreateParallaxLayerChild(
                parallaxRoot.transform,
                "Layer2_GantryAndRigs",
                Zone1SpriteImporterUtility.ParallaxLayer2Path,
                sortingOrder: -30,
                factor: new Vector2(0.48f, 0.58f),
                tint: new Color(0.56f, 0.62f, 0.72f, 1f));

            CreateParallaxLayerChild(
                parallaxRoot.transform,
                "Layer3_NearColumns",
                Zone1SpriteImporterUtility.ParallaxLayer3Path,
                sortingOrder: -20,
                factor: new Vector2(0.22f, 0.30f),
                tint: new Color(0.62f, 0.68f, 0.78f, 1f));

            controller.RefreshLayers();
        }

        private static void CreateParallaxLayerChild(
            Transform parent,
            string layerName,
            string spriteAssetPath,
            int sortingOrder,
            Vector2 factor,
            Color tint)
        {
            GameObject layerGo = new GameObject(layerName);
            layerGo.transform.SetParent(parent, false);
            layerGo.transform.localPosition = Vector3.zero;

            SpriteRenderer sr = layerGo.AddComponent<SpriteRenderer>();
            sr.sprite = Zone1SpriteImporterUtility.LoadSingleSprite(spriteAssetPath);
            sr.sortingOrder = sortingOrder;
            sr.color = tint;
            if (_urpLitSpriteMat != null)
            {
                sr.sharedMaterial = _urpLitSpriteMat;
            }

            ParallaxLayer layer = layerGo.AddComponent<ParallaxLayer>();
            layer.ParallaxFactor = factor;
            layer.MaxVerticalDrift = 2.5f;
            layer.EnsureEditorTiles();
        }

        private static void SetupGridAndTilemaps()
        {
            GameObject gridGo = new GameObject("Grid");
            gridGo.transform.position = Vector3.zero;
            Grid grid = gridGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);
            grid.cellLayout = GridLayout.CellLayout.Rectangle;

            // 1. Tilemap_Backwall (sortingOrder = -10)
            GameObject backwallGo = new GameObject("Tilemap_Backwall");
            backwallGo.transform.SetParent(gridGo.transform, false);
            _backwallTilemap = backwallGo.AddComponent<Tilemap>();
            TilemapRenderer backwallRenderer = backwallGo.AddComponent<TilemapRenderer>();
            backwallRenderer.sortingOrder = -10;
            backwallRenderer.sortOrder = TilemapRenderer.SortOrder.BottomLeft;
            if (_urpLitSpriteMat != null)
            {
                backwallRenderer.sharedMaterial = _urpLitSpriteMat;
            }

            // 2. Tilemap_Terrain (layer = Ground 6, sortingOrder = 0 — colliders attached & baked right after painting tiles)
            GameObject terrainGo = new GameObject("Tilemap_Terrain");
            terrainGo.layer = _groundLayer;
            terrainGo.transform.SetParent(gridGo.transform, false);
            _terrainTilemap = terrainGo.AddComponent<Tilemap>();
            TilemapRenderer terrainRenderer = terrainGo.AddComponent<TilemapRenderer>();
            terrainRenderer.sortingOrder = 0;
            if (_urpLitSpriteMat != null)
            {
                terrainRenderer.sharedMaterial = _urpLitSpriteMat;
            }

            // 3. Tilemap_Details (sortingOrder = 1 — above Terrain 0, behind Enemies 4 & Player 6)
            GameObject detailsGo = new GameObject("Tilemap_Details");
            detailsGo.transform.SetParent(gridGo.transform, false);
            _detailsTilemap = detailsGo.AddComponent<Tilemap>();
            TilemapRenderer detailsRenderer = detailsGo.AddComponent<TilemapRenderer>();
            detailsRenderer.sortingOrder = 1;
            detailsRenderer.sortOrder = TilemapRenderer.SortOrder.BottomLeft;
            if (_urpLitSpriteMat != null)
            {
                detailsRenderer.sharedMaterial = _urpLitSpriteMat;
            }
        }

        #endregion

        #region Solid Terrain Carving & Auto-Tiling

        private static void CarveWorldTerrain()
        {
            // =========================================================================
            // OUTER SHELL & DEEP FOUNDATIONS (Thick 8-12 tile concrete bedrock & overburden)
            // =========================================================================

            // Far-west solid concrete wall (X: -36 .. -29, Y: -18 .. +26)
            FillSolidRect(-36, -29, -18, 26, TerrainMat.Concrete);

            // Far-east solid concrete wall (X: 146 .. 153, Y: -18 .. +26)
            FillSolidRect(146, 153, -18, 26, TerrainMat.Concrete);

            // =========================================================================
            // ROOM 1: THE PARADOX CRADLE (X: -28 .. -8, Floor top Y=0, Ceiling Y=11)
            // + Overhead Maker's Sealed Drafting Room (Y: 13 .. 18)
            // =========================================================================
            FillSolidRect(-28, -8, -12, -1, TerrainMat.Concrete);
            // Iron containment pad directly under Paradox Cradle
            FillSolidRect(-23, -17, -2, -1, TerrainMat.Iron);
            FillSolidRect(-24, -24, -1, -1, TerrainMat.Hazard);
            FillSolidRect(-16, -16, -1, -1, TerrainMat.Hazard);

            // West observation balcony (X: -28 .. -24, Y: 4 .. 4, top Y=5) — flush against X=-29 west wall & column!
            FillSolidRect(-28, -24, 4, 4, TerrainMat.Hazard);

            // Grounded onboarding step on east side (X: -13 .. -10, Y: 0 .. 1, top Y=2)
            FillSolidRect(-13, -10, 0, 0, TerrainMat.Concrete);
            FillSolidRect(-12, -10, 1, 1, TerrainMat.Iron);

            // Room 1 ceiling + Sealed Drafting Room overhead vault
            FillSolidRect(-28, -22, 11, 12, TerrainMat.Concrete);
            FillSolidRect(-21, -15, 11, 11, TerrainMat.Hazard); // Visible 1-tile sealed overhead gantry hatch!
            FillSolidRect(-14, -8, 11, 12, TerrainMat.Concrete);
            // Sealed Drafting Room walls & roof (Y: 13..24)
            FillSolidRect(-28, -24, 13, 24, TerrainMat.Concrete);
            FillSolidRect(-12, -8, 13, 24, TerrainMat.Concrete);
            FillSolidRect(-23, -13, 18, 24, TerrainMat.Concrete);

            // Bulkhead 1->2 at X: -9 .. -7 (Doorway Y: 0 .. 4, upper bulkhead Y: 5 .. 12)
            FillSolidRect(-9, -7, 5, 10, TerrainMat.Iron);

            // =========================================================================
            // ROOM 2: THE MAKER'S BENCH (X: -7 .. +14, Floor top Y=0, Ceiling Y=11)
            // =========================================================================
            FillSolidRect(-7, 14, -12, -1, TerrainMat.Concrete);
            FillSolidRect(-7, 14, 11, 22, TerrainMat.Concrete);

            // Raised Iron workshop dais for Maintenance Workbench #1 (X: 0 .. 6, Y: 0, top Y=1)
            FillSolidRect(0, 6, 0, 0, TerrainMat.Iron);
            FillSolidRect(-1, -1, 0, 0, TerrainMat.Hazard);
            FillSolidRect(7, 7, 0, 0, TerrainMat.Hazard);

            // Grounded stair block on west side leading toward mezzanine catwalk (X: -5 .. -3, Y: 0..2, top Y=3)
            FillSolidRect(-5, -3, 0, 1, TerrainMat.Concrete);
            FillSolidRect(-5, -4, 2, 2, TerrainMat.Iron);

            // Bulkhead 2->3 at X: 13 .. 15 (Doorway Y: 0 .. 4, upper bulkhead Y: 5 .. 11)
            FillSolidRect(13, 15, 5, 10, TerrainMat.Iron);

            // =========================================================================
            // ROOM 3: THE HALL OF FAILURES (X: 15 .. 44, Floor top Y=0, Ceiling Y=13)
            // =========================================================================
            FillSolidRect(15, 44, -12, -1, TerrainMat.Concrete);
            FillSolidRect(15, 44, 13, 22, TerrainMat.Concrete);

            // Cracked Furnace Floor Vault grate in center (X: 27 .. 31, Y: -2 .. -1)
            FillSolidRect(27, 31, -2, -1, TerrainMat.Iron);
            FillSolidRect(26, 26, -1, -1, TerrainMat.Hazard);
            FillSolidRect(32, 32, -1, -1, TerrainMat.Hazard);

            // Grounded west access block (X: 15 .. 17, Y: 0..2, top Y=3)
            FillSolidRect(15, 17, 0, 1, TerrainMat.Concrete);
            FillSolidRect(15, 16, 2, 2, TerrainMat.Iron);

            // Two solid elevated gallery piers at Y=5..6 (top Y=7 — generous clearance above all 7 Empty Test-Rigs!)
            FillSolidRect(18, 21, 5, 6, TerrainMat.Iron);
            FillSolidRect(38, 41, 5, 6, TerrainMat.Iron);

            // Bulkhead 3->4 at X: 43 .. 45 (Doorway Y: 0 .. 4, upper bulkhead Y: 5 .. 13)
            FillSolidRect(43, 45, 5, 13, TerrainMat.Iron);

            // =========================================================================
            // ROOM 4: OUTER TURBINE WING (X: 45 .. 84, Pit top Y=-4, Ceiling Y=14)
            // =========================================================================
            // West entry deck (X: 45 .. 51, top Y=0)
            FillSolidRect(45, 51, -14, -1, TerrainMat.Concrete);
            FillSolidRect(50, 51, -1, -1, TerrainMat.Hazard);

            // Sunken conduit pit floor (X: 52 .. 77, Y: -14 .. -5, top Y=-4)
            FillSolidRect(52, 77, -14, -5, TerrainMat.Concrete);
            FillSolidRect(55, 74, -5, -5, TerrainMat.Iron);
            // Grounded pit recovery stairs on west & east pit walls
            FillSolidRect(52, 53, -4, -3, TerrainMat.Iron);
            FillSolidRect(76, 77, -4, -3, TerrainMat.Iron);

            // East exit deck (X: 78 .. 84, top Y=0)
            FillSolidRect(78, 84, -14, -1, TerrainMat.Concrete);
            FillSolidRect(78, 79, -1, -1, TerrainMat.Hazard);

            // Ceiling (X: 45 .. 84, Y: 14 .. 24)
            FillSolidRect(45, 84, 14, 24, TerrainMat.Concrete);

            // Elevated Turbine Wing Bridge Piers (ALL supported by vertical steel columns down to Y=-4!)
            FillSolidRect(54, 57, 1, 1, TerrainMat.Hazard); // Platform A 1-tile Hazard girder span (top Y=2)
            FillSolidRect(62, 68, 2, 3, TerrainMat.Iron);   // Platform B Central Turbine Gantry (top Y=4)
            FillSolidRect(71, 75, 1, 1, TerrainMat.Hazard); // Platform C 1-tile Hazard girder span (top Y=2)

            // Bulkhead 4->5 at X: 83 .. 85 (Doorway Y: 0 .. 4, upper bulkhead Y: 5 .. 14)
            FillSolidRect(83, 85, 5, 13, TerrainMat.Iron);

            // =========================================================================
            // ROOM 5: LOWER SLAG-CONDUIT & FREIGHT APPROACH (X: 85 .. 120, Lower top Y=-5, Ceiling Y=14)
            // =========================================================================
            // West entry deck (X: 85 .. 90, top Y=0)
            FillSolidRect(85, 90, -16, -1, TerrainMat.Concrete);
            FillSolidRect(89, 90, -1, -1, TerrainMat.Hazard);

            // Lower Slag-Conduit Freight Deck (X: 91 .. 113, Y: -16 .. -6, top Y=-5)
            FillSolidRect(91, 113, -16, -6, TerrainMat.Concrete);
            FillSolidRect(93, 111, -6, -6, TerrainMat.Iron);
            // Grounded recovery steps & central slag pier
            FillSolidRect(91, 92, -5, -4, TerrainMat.Iron);
            FillSolidRect(100, 103, -5, -4, TerrainMat.Concrete);
            FillSolidRect(100, 103, -4, -4, TerrainMat.Hazard);
            FillSolidRect(112, 113, -5, -4, TerrainMat.Iron);

            // East exit deck (X: 114 .. 120, top Y=0)
            FillSolidRect(114, 120, -16, -1, TerrainMat.Concrete);
            FillSolidRect(114, 115, -1, -1, TerrainMat.Hazard);

            // Ceiling (X: 85 .. 120, Y: 14 .. 24)
            FillSolidRect(85, 120, 14, 24, TerrainMat.Concrete);

            // Upper Bypass Solid Deck (X: 106 .. 111, Y: 3 .. 4, top Y=5 — supported by full columns to Y=-5!)
            FillSolidRect(106, 111, 3, 4, TerrainMat.Iron);

            // Bulkhead 5->6 at X: 119 .. 121 (Doorway Y: 0 .. 4, upper bulkhead Y: 5 .. 20)
            FillSolidRect(119, 121, 5, 20, TerrainMat.Concrete);
            FillSolidRect(119, 121, 5, 7, TerrainMat.Iron);

            // =========================================================================
            // ROOM 6: THE FOUR-WAY JUNCTION (X: 121 .. 145, Y: -8 .. +20)
            // =========================================================================
            // Deep sub-floor beneath entire junction (Y: -18 .. -9, top Y=-8)
            FillSolidRect(119, 145, -18, -9, TerrainMat.Concrete);
            FillSolidRect(130, 135, -9, -9, TerrainMat.Hazard); // South Freight Drop hatch rim

            // Lower-West wall sealing Crypts vestibule below Room 5 (X: 118..120, Y: -8..-1, leaving West Hatch alcove at X=121)
            FillSolidRect(118, 120, -8, -1, TerrainMat.Iron);

            // West Main Overhang Landing (X: 121 .. 127, Y: -2 .. -1, top Y=0; open vestibule Y: -8..-3 underneath!)
            FillSolidRect(121, 127, -2, -1, TerrainMat.Iron);
            FillSolidRect(127, 127, -1, -1, TerrainMat.Hazard);

            // East Main Foundation & Stepped Bio-Lock Terrace (X: 138 .. 145, solid down to Y=-18!)
            FillSolidRect(138, 145, -18, -1, TerrainMat.Concrete);
            FillSolidRect(138, 138, -1, -1, TerrainMat.Hazard);
            FillSolidRect(139, 145, 0, 0, TerrainMat.Concrete);   // Step 1 (top Y=1)
            FillSolidRect(140, 145, 1, 2, TerrainMat.Iron);       // Bio-Lock Terrace (top Y=3)
            // Upper wall above East Bio-Lock airlock (Airlock height Y: 3..7, solid wall Y: 8..15)
            FillSolidRect(143, 145, 8, 15, TerrainMat.Concrete);

            // Tier 4 solid intermediate landing (X: 125 .. 130, Y: 10 .. 11, top Y=12 — +4u from Tier 3, -4u below Tier 5!)
            FillSolidRect(125, 130, 10, 11, TerrainMat.Iron);

            // Tier 5 Upper Emergency Shaft Airlock Deck (X: 133 .. 145, Y: 14 .. 15, top Y=16 — anchored into East Wall!)
            FillSolidRect(133, 145, 14, 15, TerrainMat.Iron);
            FillSolidRect(133, 134, 15, 15, TerrainMat.Hazard);

            // Atrium Ceiling (X: 121 .. 145, Y: 20 .. 26)
            FillSolidRect(121, 145, 20, 26, TerrainMat.Concrete);
        }

        private static void FillSolidRect(int minX, int maxX, int minY, int maxY, TerrainMat mat)
        {
            int x0 = Mathf.Clamp(minX, GridMinX, GridMaxX);
            int x1 = Mathf.Clamp(maxX, GridMinX, GridMaxX);
            int y0 = Mathf.Clamp(minY, GridMinY, GridMaxY);
            int y1 = Mathf.Clamp(maxY, GridMinY, GridMaxY);

            for (int y = y0; y <= y1; y++)
            {
                int gy = y - GridMinY;
                for (int x = x0; x <= x1; x++)
                {
                    int gx = x - GridMinX;
                    _terrainBuffer[gx, gy] = mat;
                }
            }
        }

        private static bool IsSolidAt(int x, int y)
        {
            if (x < GridMinX || x > GridMaxX || y < GridMinY || y > GridMaxY)
            {
                return true;
            }
            return _terrainBuffer[x - GridMinX, y - GridMinY] != TerrainMat.Empty;
        }

        private static void FlushTerrainBufferToTilemap()
        {
            for (int y = GridMinY; y <= GridMaxY; y++)
            {
                for (int x = GridMinX; x <= GridMaxX; x++)
                {
                    TerrainMat mat = _terrainBuffer[x - GridMinX, y - GridMinY];
                    if (mat == TerrainMat.Empty)
                    {
                        continue;
                    }

                    bool up = IsSolidAt(x, y + 1);
                    bool down = IsSolidAt(x, y - 1);
                    bool left = IsSolidAt(x - 1, y);
                    bool right = IsSolidAt(x + 1, y);

                    string tileName = SelectAutoTileName(x, y, mat, up, down, left, right);
                    Tile tile = GetTile(tileName);
                    if (tile != null)
                    {
                        _terrainTilemap.SetTile(new Vector3Int(x, y, 0), tile);
                    }
                }
            }
        }

        private static string SelectAutoTileName(int x, int y, TerrainMat mat, bool up, bool down, bool left, bool right)
        {
            int variant = ((x * 73856093) ^ (y * 19349663)) & 1;

            if (mat == TerrainMat.Hazard && !up && !down)
            {
                if (!left) return "Hazard_L";
                if (!right) return "Hazard_R";
                return variant == 0 ? "Hazard_M1" : "Hazard_M2";
            }

            if (mat == TerrainMat.Iron || mat == TerrainMat.Hazard)
            {
                if (!up && !left) return "Iron_TL";
                if (!up && !right) return "Iron_TR";
                if (!up) return variant == 0 ? "Iron_TM1" : "Iron_TM2";
                if (!down && !left) return "Concrete_BL";
                if (!down && !right) return "Concrete_BR";
                if (!down) return variant == 0 ? "Concrete_BM1" : "Concrete_BM2";
                if (!left) return "Iron_L";
                if (!right) return "Iron_R";
                return variant == 0 ? "Iron_Fill1" : "Iron_Fill2";
            }

            // Concrete (and buried Hazard interiors)
            if (!up && !left) return "Concrete_TL";
            if (!up && !right) return "Concrete_TR";
            if (!up) return variant == 0 ? "Concrete_TM1" : "Concrete_TM2";
            if (!down && !left) return "Concrete_BL";
            if (!down && !right) return "Concrete_BR";
            if (!down) return variant == 0 ? "Concrete_BM1" : "Concrete_BM2";
            if (!left) return "Concrete_L";
            if (!right) return "Concrete_R";
            return variant == 0 ? "Concrete_Fill1" : "Concrete_Fill2";
        }

        #endregion

        #region Backwall Architecture, Open Parallax Arches, Structural Supports & Details

        private static void PaintRoomBackwallsAndStructure()
        {
            // -------------------------------------------------------------------------
            // ROOM 1: Enclosed Paradox Cradle + Overhead Sealed Drafting Room
            // -------------------------------------------------------------------------
            FillEnclosedBackwall(-28, -8, 0, 10, archEvery: 6);
            FillEnclosedBackwall(-23, -13, 12, 17, archEvery: 5);

            // Horizontal glowing Cyan containment busbar behind the Paradox Cradle
            PaintCyanConduitRun(-26, -14, 1);

            // Thorne's 4-panel horizontal chalk equation murals in Room 1 (framed clear of pillars)
            PaintChalkMural(-28, 6);
            PaintChalkMural(-17, 3);
            PaintHorizontalPipeRun(-27, -9, 9);

            // West balcony structural support (Strut_L flush against west wall + vertical steel column down to Y=0!)
            SetStructuralOverlay(-28, 3, "Strut_L");
            PaintVerticalSteelPillar(-24, 0, 3);

            // Scorched blast ring decals & floor cables under Paradox Cradle
            SetDetail(-21, 0, "Decal_Scorch0");
            SetDetail(-20, 0, "Decal_Scorch1");
            SetDetail(-19, 0, "Decal_Scorch0");
            SetDetail(-27, 0, "Trim_Rubble0");
            SetDetail(-15, 0, "Trim_FloorCables0");
            SetDetail(-14, 0, "Trim_FloorCables1");

            // -------------------------------------------------------------------------
            // ROOM 2: Enclosed Maker's Bench Workshop
            // -------------------------------------------------------------------------
            FillEnclosedBackwall(-7, 14, 0, 10, archEvery: 6);
            PaintHorizontalPipeRun(-6, 12, 9);

            // Stencils, cyan busbar & chalk schematics around The Maker's Bench
            PaintCyanConduitRun(-4, 11, 1);
            SetBackwallBase(1, 4, "Backwall_Stencil0");
            SetBackwallBase(5, 4, "Backwall_Stencil1");
            PaintChalkMural(8, 3);
            PaintChalkMural(-6, 3);

            // Floor cables & workshop rubble
            SetDetail(-2, 0, "Trim_FloorCables0");
            SetDetail(-1, 0, "Trim_FloorCables1");
            SetDetail(8, 0, "Trim_FloorCables0");
            SetDetail(9, 0, "Trim_FloorCables1");
            SetDetail(11, 0, "Trim_Rubble1");

            // -------------------------------------------------------------------------
            // ROOM 3: Enclosed Hall of Failures (7 Recessed Test-Rig Alcoves)
            // -------------------------------------------------------------------------
            FillEnclosedBackwall(15, 44, 0, 12, archEvery: 4);
            PaintHorizontalPipeRun(16, 42, 11);

            // Continuous cyan diagnostic busbar + chalk failure annotations across all 7 test-rig bays
            PaintCyanConduitRun(18, 41, 1);
            PaintChalkMural(22, 5);
            PaintChalkMural(28, 5);
            PaintChalkMural(34, 5);

            // Steel columns under both Room 3 elevated gallery piers (ZERO floating blocks!)
            PaintVerticalSteelPillar(18, 0, 4);
            PaintVerticalSteelPillar(21, 0, 4);
            PaintVerticalSteelPillar(38, 0, 4);
            PaintVerticalSteelPillar(41, 0, 4);

            // Cracked furnace floor scorch decals
            SetDetail(28, 0, "Decal_Scorch0");
            SetDetail(29, 0, "Decal_Scorch1");
            SetDetail(30, 0, "Decal_Scorch0");
            SetDetail(41, 0, "Trim_Rubble0");

            // -------------------------------------------------------------------------
            // ROOM 4: Turbine Wing — Open Industrial Arches Revealing 4-Layer Parallax!
            // -------------------------------------------------------------------------
            // Frame tall open windows: piers at [45..48], [59..60], [70..71], [81..84] + upper header [11..13] + pit dado [-4..-3]
            FillEnclosedBackwall(45, 48, 0, 13, archEvery: 3);
            FillEnclosedBackwall(59, 60, -4, 13, archEvery: 2);
            FillEnclosedBackwall(70, 71, -4, 13, archEvery: 2);
            FillEnclosedBackwall(81, 84, 0, 13, archEvery: 3);
            FillEnclosedBackwall(48, 81, 11, 13, archEvery: 6); // Upper spandrel frieze
            FillEnclosedBackwall(52, 77, -4, -3, archEvery: 5); // Sunken pit dado wall
            PaintHorizontalPipeRun(46, 82, 12);

            // Vertical ArchFrame trim along window edges so the parallax openings look architecturally framed
            PaintArchWindowBorder(48, 0, 10);
            PaintArchWindowBorder(59, -2, 10);
            PaintArchWindowBorder(60, -2, 10);
            PaintArchWindowBorder(70, -2, 10);
            PaintArchWindowBorder(71, -2, 10);
            PaintArchWindowBorder(81, 0, 10);

            // Steel support columns & chains for EVERY elevated platform in Room 4 (ZERO floating blocks!)
            PaintVerticalSteelPillar(54, -4, 0);
            PaintVerticalSteelPillar(57, -4, 0);
            SetStructuralOverlay(55, 0, "Strut_L");
            SetStructuralOverlay(56, 0, "Strut_R");

            PaintVerticalSteelPillar(63, -4, 1);
            PaintVerticalSteelPillar(67, -4, 1);
            PaintSuspensionChain(62, 4, 13);
            PaintSuspensionChain(68, 4, 13);

            PaintVerticalSteelPillar(71, -4, 0);
            PaintVerticalSteelPillar(75, -4, 0);
            SetStructuralOverlay(72, 0, "Strut_L");
            SetStructuralOverlay(74, 0, "Strut_R");

            SetDetail(47, 0, "Trim_FloorCables0");
            SetDetail(48, 0, "Trim_FloorCables1");
            SetDetail(56, -4, "Trim_Rubble0");
            SetDetail(73, -4, "Trim_Rubble1");

            // -------------------------------------------------------------------------
            // ROOM 5: Lower Slag-Conduit & Crane Bay — Tall Open Parallax Arches!
            // -------------------------------------------------------------------------
            FillEnclosedBackwall(85, 88, 0, 13, archEvery: 3);
            FillEnclosedBackwall(101, 102, -5, 13, archEvery: 2);
            FillEnclosedBackwall(116, 120, 0, 13, archEvery: 4);
            FillEnclosedBackwall(88, 116, 11, 13, archEvery: 6); // Overhead crane-bay frieze
            FillEnclosedBackwall(91, 113, -5, -4, archEvery: 5); // Lower slag-conduit dado

            PaintArchWindowBorder(88, 0, 10);
            PaintArchWindowBorder(101, -3, 10);
            PaintArchWindowBorder(102, -3, 10);
            PaintArchWindowBorder(116, 0, 10);

            // Continuous Overhead Crane Gantry Track across X: 89 .. 112 at Y = 10
            PaintHorizontalPipeRun(89, 112, 10);
            for (int x = 90; x <= 110; x += 4)
            {
                SetDetail(x, 13, (x & 1) == 0 ? "Trim_CeilingBracket0" : "Trim_CeilingBracket1");
                PaintSuspensionChain(x, 11, 13);
            }

            // Towering steel columns & ceiling chains supporting Room 5 Upper Bypass Deck (X: 106..111, Y: 3..4)
            PaintVerticalSteelPillar(106, -5, 2);
            PaintVerticalSteelPillar(111, -5, 2);
            PaintSuspensionChain(107, 5, 13);
            PaintSuspensionChain(110, 5, 13);

            SetDetail(95, -5, "Decal_Scorch0");
            SetDetail(96, -5, "Decal_Scorch1");
            SetDetail(105, -5, "Trim_Rubble0");
            SetDetail(117, 0, "Trim_FloorCables0");

            // -------------------------------------------------------------------------
            // ROOM 6: Four-Way Junction Atrium — Enclosed Gate Vestibules + Grand Atrium Arches!
            // -------------------------------------------------------------------------
            // Enclosed lower shaft & Crypts/Sub-Rail vestibule (Y: -8 .. 0)
            FillEnclosedBackwall(121, 145, -8, 0, archEvery: 5);
            // Enclosed East Bio-Lock chamber (X: 139..145, Y: 1..15)
            FillEnclosedBackwall(139, 145, 1, 15, archEvery: 4);
            // Enclosed West wall column (X: 121..123, Y: 1..19)
            FillEnclosedBackwall(121, 123, 1, 19, archEvery: 3);
            // Enclosed Upper Emergency Shaft chamber (X: 121..145, Y: 13..19)
            FillEnclosedBackwall(121, 145, 13, 19, archEvery: 5);
            // Central divider rib between two grand open parallax windows in Atrium center (X: 131..132, Y: 1..12)
            FillEnclosedBackwall(131, 132, 1, 12, archEvery: 2);

            PaintArchWindowBorder(123, 1, 12);
            PaintArchWindowBorder(131, 1, 12);
            PaintArchWindowBorder(132, 1, 12);
            PaintArchWindowBorder(139, 1, 12);

            PaintHorizontalPipeRun(122, 144, 18);
            SetBackwallBase(123, -6, "Backwall_Stencil0");
            SetBackwallBase(134, -6, "Backwall_Stencil1");
            PaintCyanConduitRun(140, 144, 4);
            SetBackwallBase(138, 17, "Backwall_Stencil0");

            // Structural columns, struts & chains for Room 6 overhangs & tiers (ZERO floating blocks!)
            PaintVerticalSteelPillar(123, -8, -3);
            PaintVerticalSteelPillar(127, -8, -3);

            // Lower shaft step catwalk pillars (X: 129..134, topY = -4.0f)
            PaintVerticalSteelPillar(129, -8, -5);
            PaintVerticalSteelPillar(134, -8, -5);

            // Tier 4 solid deck (X: 125..130, Y: 10..11, topY = 12.0f) columns & chains
            PaintVerticalSteelPillar(126, 4, 9);
            PaintSuspensionChain(125, 12, 19);
            PaintSuspensionChain(130, 12, 19);

            // Tier 5 Upper Emergency Shaft deck (X: 133..145, Y: 14..15) struts & chains
            SetStructuralOverlay(138, 13, "Strut_R");
            PaintSuspensionChain(133, 16, 19);
            PaintSuspensionChain(136, 16, 19);

            SetDetail(125, -8, "Trim_Rubble0");
            SetDetail(136, -8, "Trim_FloorCables1");
            SetDetail(141, 3, "Trim_FloorCables0");
        }

        private static void FillEnclosedBackwall(int minX, int maxX, int minY, int maxY, int archEvery)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    // Skip cells completely occluded inside thick solid terrain interior (leave 1-tile border behind edges)
                    if (IsSolidAt(x, y) && IsSolidAt(x - 1, y) && IsSolidAt(x + 1, y) && IsSolidAt(x, y - 1) && IsSolidAt(x, y + 1))
                    {
                        continue;
                    }

                    string tileName;
                    int modArch = archEvery > 1 ? ((x % archEvery) + archEvery) % archEvery : -1;
                    if (archEvery >= 3 && modArch == 0)
                    {
                        tileName = "Backwall_ArchFrame0";
                    }
                    else if (archEvery >= 3 && modArch == 1)
                    {
                        tileName = "Backwall_ArchFrame1";
                    }
                    else if (y == maxY - 2 && Mathf.Abs(x + 2) % 7 == 0)
                    {
                        tileName = (x & 1) == 0 ? "Backwall_Vent0" : "Backwall_Vent1";
                    }
                    else
                    {
                        int h = Mathf.Abs((x * 374761393) ^ (y * 668265263)) % 4;
                        tileName = $"Backwall_Panel{h}";
                    }

                    SetBackwallBase(x, y, tileName);
                }
            }
        }

        private static void PaintArchWindowBorder(int x, int minY, int maxY)
        {
            for (int y = minY; y <= maxY; y++)
            {
                if (!IsSolidAt(x, y))
                {
                    SetBackwallBase(x, y, (y & 1) == 0 ? "Backwall_ArchFrame0" : "Backwall_ArchFrame1");
                }
            }
        }

        private static void PaintChalkMural(int startX, int y)
        {
            SetBackwallBase(startX, y, "Backwall_Chalk0");
            SetBackwallBase(startX + 1, y, "Backwall_Chalk1");
            SetBackwallBase(startX + 2, y, "Backwall_Chalk2");
            SetBackwallBase(startX + 3, y, "Backwall_Chalk3");
        }

        private static void PaintCyanConduitRun(int minX, int maxX, int y)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!IsSolidAt(x, y))
                {
                    bool isNode = (x == minX + 2) || (x == maxX - 1) || (Mathf.Abs(x) % 5 == 0);
                    SetBackwallBase(x, y, isNode ? "Backwall_CyanConduit1" : "Backwall_CyanConduit0");
                }
            }
        }

        private static void PaintHorizontalPipeRun(int minX, int maxX, int y)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (IsSolidAt(x, y))
                {
                    continue;
                }

                string pipeTile;
                if (x == minX || x == maxX)
                {
                    pipeTile = "Pipe_Elbow";
                }
                else if (Mathf.Abs(x) % 7 == 0)
                {
                    pipeTile = "Pipe_Valve";
                }
                else
                {
                    pipeTile = (x & 1) == 0 ? "Pipe_H1" : "Pipe_H2";
                }

                SetStructuralOverlay(x, y, pipeTile);
            }
        }

        private static void PaintVerticalSteelPillar(int x, int bottomY, int topY)
        {
            if (topY < bottomY)
            {
                return;
            }

            for (int y = bottomY; y <= topY; y++)
            {
                if (IsSolidAt(x, y))
                {
                    continue;
                }

                string tileName;
                if (y == topY && topY > bottomY)
                {
                    tileName = "Pillar_Top";
                }
                else if (y == bottomY)
                {
                    tileName = "Pillar_Base";
                }
                else
                {
                    tileName = (y & 1) == 0 ? "Pillar_M1" : "Pillar_M2";
                }

                SetStructuralOverlay(x, y, tileName);
            }
        }

        private static void PaintSuspensionChain(int x, int bottomY, int ceilingUndersideY)
        {
            if (ceilingUndersideY < bottomY)
            {
                return;
            }

            SetDetail(x, ceilingUndersideY, (x & 1) == 0 ? "Trim_CeilingBracket0" : "Trim_CeilingBracket1");
            for (int y = bottomY; y <= ceilingUndersideY; y++)
            {
                if (!IsSolidAt(x, y))
                {
                    SetStructuralOverlay(x, y, (y & 1) == 0 ? "Chain_1" : "Chain_2");
                }
            }
        }

        private static void SetBackwallBase(int x, int y, string tileName)
        {
            Tile tile = GetTile(tileName);
            if (tile != null)
            {
                _backwallTilemap.SetTile(new Vector3Int(x, y, 0), tile);
            }
        }

        /// <summary>
        /// Places structural support/pipe tiles on z = 1 of Tilemap_Backwall so alpha-transparent
        /// pillars, struts, chains, and pipes composite cleanly OVER enclosed Backwall_Panel tiles (z = 0)
        /// AND over the 4-layer Parallax Background when in open archways, while remaining behind Props & Player.
        /// </summary>
        private static void SetStructuralOverlay(int x, int y, string tileName)
        {
            Tile tile = GetTile(tileName);
            if (tile != null)
            {
                _backwallTilemap.SetTile(new Vector3Int(x, y, 1), tile);
            }
        }

        private static void SetDetail(int x, int y, string tileName)
        {
            Tile tile = GetTile(tileName);
            if (tile != null)
            {
                _detailsTilemap.SetTile(new Vector3Int(x, y, 0), tile);
            }
        }

        private static Tile GetTile(string tileName)
        {
            if (_tiles != null && _tiles.TryGetValue(tileName, out Tile tile))
            {
                return tile;
            }
            return null;
        }

        private static Sprite GetTileSprite(string spriteName)
        {
            if (_tileSprites != null && _tileSprites.TryGetValue(spriteName, out Sprite sprite))
            {
                return sprite;
            }
            return null;
        }

        #endregion

        #region Room Objects, Props, Catwalks, Cranes, Gates, Lighting & Live Enemies

        private static void BuildRoom1ParadoxCradleObjects()
        {
            GameObject root = new GameObject("Room1_ParadoxCradle");

            Sprite cradleSprite = Zone1SpriteImporterUtility.LoadSingleSprite(Zone1SpriteImporterUtility.PropParadoxCradlePath);
            PlaceGroundedProp(root.transform, "Landmark_ParadoxCradle", cradleSprite, -20.0f, 0.0f, sortingOrder: -2);

            // Awakening Entrance
            GameObject entranceGo = new GameObject("Entrance_EnclaveZero_Start");
            entranceGo.transform.SetParent(root.transform, false);
            entranceGo.transform.position = new Vector3(-20f, 1.2f, 0f);
            SceneEntrance entrance = entranceGo.AddComponent<SceneEntrance>();
            SerializedObject entranceSo = new SerializedObject(entrance);
            entranceSo.FindProperty("_entranceID").stringValue = "EnclaveZero_Start";
            entranceSo.ApplyModifiedPropertiesWithoutUndo();

            // Cool Cherenkov Cyan Paradox Core Light + Flanking Warm Tungsten Hanging Lamps
            CreatePointLight(root.transform, "Light_ParadoxCradle_Cyan", new Vector2(-20.0f, 2.6f), CyanAccent, intensity: 2.10f, outerRadius: 11.0f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Room1_West", tileX: -25, ceilingUndersideY: 10, chainTiles: 2, TungstenAmber, 1.55f, 10.5f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Room1_East", tileX: -12, ceilingUndersideY: 10, chainTiles: 2, TungstenAmber, 1.55f, 10.5f);
        }

        private static void BuildRoom2MakersBenchObjects()
        {
            GameObject root = new GameObject("Room2_MakersBench");

            // Maintenance Workbench #1 ("The Maker's Bench") resting on the Y=1.0 Iron Dais
            Sprite benchSprite = Zone1SpriteImporterUtility.LoadSingleSprite(Zone1SpriteImporterUtility.PropMakersBenchPath);
            GameObject benchVisual = PlaceGroundedProp(root.transform, "Props_MakersBench", benchSprite, 3.0f, 1.0f, sortingOrder: -2);

            // Trigger on Ignore Raycast (layer 2) so PlayerProjectile never collides with it
            GameObject benchTriggerGo = new GameObject("MaintenanceWorkbench_01");
            benchTriggerGo.layer = _ignoreRaycastLayer;
            benchTriggerGo.transform.SetParent(root.transform, false);
            benchTriggerGo.transform.position = benchVisual != null ? benchVisual.transform.position : new Vector3(3.0f, 2.2f, 0f);
            BoxCollider2D benchCol = benchTriggerGo.AddComponent<BoxCollider2D>();
            benchCol.isTrigger = true;
            benchCol.size = new Vector2(3.6f, 2.8f);
            benchTriggerGo.AddComponent<MaintenanceWorkbench>();

            // Overhead Mezzanine One-Way Catwalk (X: -2 .. +8, topY = 5.5f) with steel columns & ceiling chains
            CreateTiledOneWayCatwalk(root.transform, "Catwalk_MakersLoft", startTileX: -2, widthTiles: 10, topY: 5.5f);
            PaintVerticalSteelPillar(-2, 0, 4);
            PaintVerticalSteelPillar(7, 0, 4);
            PaintSuspensionChain(0, 6, 10);
            PaintSuspensionChain(5, 6, 10);

            // Warm cozy workshop lighting
            PlaceCeilingHangingLamp(root.transform, "Lamp_Bench_West", tileX: -4, ceilingUndersideY: 10, chainTiles: 2, TungstenAmber, 1.45f, 10.0f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Bench_Main", tileX: 3, ceilingUndersideY: 10, chainTiles: 3, TungstenAmber, 2.05f, 12.5f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Bench_East", tileX: 10, ceilingUndersideY: 10, chainTiles: 2, TungstenAmber, 1.45f, 10.0f);
            CreatePointLight(root.transform, "Light_SchematicAccent_Cyan", new Vector2(6.5f, 3.2f), CyanAccent, intensity: 0.95f, outerRadius: 5.5f);
        }

        private static void BuildRoom3HallOfFailuresObjects()
        {
            GameObject root = new GameObject("Room3_HallOfFailures");

            // 7 Empty Test-Rigs (ISO-01 .. ISO-07 — strictly empty rigs & chalk notes per Unified Canon!)
            Sprite rigSprite = Zone1SpriteImporterUtility.LoadSingleSprite(Zone1SpriteImporterUtility.PropEmptyTestRigPath);
            for (int i = 1; i <= 7; i++)
            {
                float rigX = 20.0f + (i - 1) * 3.1f;
                PlaceGroundedProp(root.transform, $"TestRig_ISO0{i}_Empty", rigSprite, rigX, 0.0f, sortingOrder: -2);
            }

            // Central One-Way Catwalk spanning between the two pillared Iron piers (X: 22 .. 38, topY = 7.0f)
            CreateTiledOneWayCatwalk(root.transform, "Catwalk_HallOfFailures", startTileX: 22, widthTiles: 16, topY: 7.0f);
            PaintSuspensionChain(25, 7, 12);
            PaintSuspensionChain(30, 7, 12);
            PaintSuspensionChain(35, 7, 12);

            // Overhead gallery lamps + subtle furnace underglow
            PlaceCeilingHangingLamp(root.transform, "Lamp_Hall_West", tileX: 20, ceilingUndersideY: 12, chainTiles: 3, TungstenAmber, 1.60f, 11.0f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Hall_Center", tileX: 29, ceilingUndersideY: 12, chainTiles: 3, CyanAccent, 1.35f, 10.5f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Hall_East", tileX: 38, ceilingUndersideY: 12, chainTiles: 3, TungstenAmber, 1.60f, 11.0f);
            CreatePointLight(root.transform, "Light_FurnaceGrate_Ember", new Vector2(29.5f, 0.6f), SlagOrange, intensity: 1.20f, outerRadius: 6.5f);

            // Introductory lone Slag-Husk patrolling far-east exit of Room 3
            SpawnGroundedEnemy(root.transform, SlagHuskPrefabPath, "Enemy_SlagHusk_HallEast", 42.0f, groundTopY: 0.0f);
        }

        private static void BuildRoom4TurbineWingObjects()
        {
            GameObject root = new GameObject("Room4_TurbineWing");

            // One-Way recovery catwalk in sunken pit (X: 58 .. 61, topY = -1.0f) braced by column & strut
            CreateTiledOneWayCatwalk(root.transform, "Catwalk_TurbinePit", startTileX: 58, widthTiles: 4, topY: -1.0f);
            PaintVerticalSteelPillar(61, -4, -2);
            SetStructuralOverlay(58, -2, "Strut_L");

            // 45-Second Backup Generator Brownout Cycle Controller + 4 Hanging Outer-Wing Lamps
            GameObject brownoutGo = new GameObject("BrownoutCycleController");
            brownoutGo.transform.SetParent(root.transform, false);
            BrownoutCycleController brownout = brownoutGo.AddComponent<BrownoutCycleController>();

            List<Light2D> wingLights = new List<Light2D>
            {
                PlaceCeilingHangingLamp(root.transform, "Lamp_TurbineWing_01", tileX: 48, ceilingUndersideY: 13, chainTiles: 5, TungstenAmber, 1.55f, 11.5f),
                PlaceCeilingHangingLamp(root.transform, "Lamp_TurbineWing_02", tileX: 57, ceilingUndersideY: 13, chainTiles: 5, TungstenAmber, 1.55f, 11.5f),
                PlaceCeilingHangingLamp(root.transform, "Lamp_TurbineWing_03", tileX: 66, ceilingUndersideY: 13, chainTiles: 5, TungstenAmber, 1.65f, 12.0f),
                PlaceCeilingHangingLamp(root.transform, "Lamp_TurbineWing_04", tileX: 78, ceilingUndersideY: 13, chainTiles: 5, TungstenAmber, 1.55f, 11.5f)
            };
            brownout.SetControlledLights(wingLights);

            // Cherenkov conduit pit under-lighting
            CreatePointLight(root.transform, "Light_ConduitPit_CyanWest", new Vector2(58.5f, -3.2f), CyanAccent, intensity: 0.95f, outerRadius: 7.0f);
            CreatePointLight(root.transform, "Light_ConduitPit_CyanEast", new Vector2(70.5f, -3.2f), CyanAccent, intensity: 0.95f, outerRadius: 7.0f);

            // Live Instantiated Enemies (3x SlagHusk + 2x CherenkovMidgeSwarm)
            SpawnGroundedEnemy(root.transform, SlagHuskPrefabPath, "Enemy_SlagHusk_WingPit", 59.5f, groundTopY: -4.0f);
            SpawnGroundedEnemy(root.transform, SlagHuskPrefabPath, "Enemy_SlagHusk_CentralGantry", 65.5f, groundTopY: 4.0f);
            SpawnGroundedEnemy(root.transform, SlagHuskPrefabPath, "Enemy_SlagHusk_WingExit", 80.5f, groundTopY: 0.0f);

            SpawnFlyingEnemy(root.transform, CherenkovMidgePrefabPath, "Enemy_MidgeSwarm_WingWest", new Vector2(59.0f, 4.8f));
            SpawnFlyingEnemy(root.transform, CherenkovMidgePrefabPath, "Enemy_MidgeSwarm_WingEast", new Vector2(70.0f, 5.2f));
        }

        private static void BuildRoom5FreightApproachObjects()
        {
            GameObject root = new GameObject("Room5_FreightApproach");

            // Supported One-Way Catwalks
            CreateTiledOneWayCatwalk(root.transform, "Catwalk_FreightLower", startTileX: 94, widthTiles: 5, topY: -2.0f);
            PaintVerticalSteelPillar(94, -5, -3);
            PaintVerticalSteelPillar(98, -5, -3);

            CreateTiledOneWayCatwalk(root.transform, "Catwalk_FreightEast", startTileX: 112, widthTiles: 4, topY: 2.5f);
            PaintSuspensionChain(113, 3, 13);
            SetStructuralOverlay(115, 1, "Strut_R");

            // Moving Crane Platforms with Props_CranePlatform sprite
            Sprite craneSprite = Zone1SpriteImporterUtility.LoadSingleSprite(Zone1SpriteImporterUtility.PropCranePlatformPath);
            CreateMovingCranePlatform(
                root.transform,
                "MovingCrane_01_Horizontal",
                craneSprite,
                new Vector2(93.0f, 0.4f),
                new[] { new Vector2(93.0f, 0.4f), new Vector2(99.5f, 0.4f) },
                speed: 2.5f,
                waitSeconds: 0.8f);

            CreateMovingCranePlatform(
                root.transform,
                "MovingCrane_02_Diagonal",
                craneSprite,
                new Vector2(102.5f, -0.2f),
                new[] { new Vector2(102.5f, -0.2f), new Vector2(104.8f, 3.4f) },
                speed: 2.2f,
                waitSeconds: 0.8f);

            // Crane Bay Lighting
            PlaceCeilingHangingLamp(root.transform, "Lamp_Freight_West", tileX: 88, ceilingUndersideY: 13, chainTiles: 5, TungstenAmber, 1.50f, 11.0f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Freight_Center", tileX: 101, ceilingUndersideY: 13, chainTiles: 5, TungstenAmber, 1.60f, 12.0f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Freight_East", tileX: 115, ceilingUndersideY: 13, chainTiles: 5, TungstenAmber, 1.50f, 11.0f);
            CreatePointLight(root.transform, "Light_SlagDeck_Amber", new Vector2(97.0f, -3.8f), SlagOrange, intensity: 1.10f, outerRadius: 8.0f);
            CreatePointLight(root.transform, "Light_SlagDeck_East", new Vector2(108.5f, -3.8f), SlagOrange, intensity: 1.10f, outerRadius: 8.0f);

            // Live Instantiated Enemies (2x RebarAmalgam + 2x SlagHusk + 1x CherenkovMidgeSwarm)
            SpawnGroundedEnemy(root.transform, RebarAmalgamPrefabPath, "Enemy_RebarAmalgam_FreightWest", 96.5f, groundTopY: -5.0f);
            SpawnGroundedEnemy(root.transform, RebarAmalgamPrefabPath, "Enemy_RebarAmalgam_FreightEast", 108.0f, groundTopY: -5.0f);
            SpawnGroundedEnemy(root.transform, SlagHuskPrefabPath, "Enemy_SlagHusk_BypassDeck", 107.0f, groundTopY: 5.0f);
            SpawnGroundedEnemy(root.transform, SlagHuskPrefabPath, "Enemy_SlagHusk_FreightExit", 117.0f, groundTopY: 0.0f);
            SpawnFlyingEnemy(root.transform, CherenkovMidgePrefabPath, "Enemy_MidgeSwarm_CraneGap", new Vector2(101.5f, 4.2f));
        }

        private static void BuildRoom6FourWayJunctionObjects()
        {
            GameObject root = new GameObject("Room6_FourWayJunction");

            // Lower Shaft Step Catwalk (X: 129 .. 134, topY = -4.0f) so -8.0 -> -4.0 -> 0.0 is two clean 4.0u climbs!
            CreateTiledOneWayCatwalk(root.transform, "Catwalk_LowerShaftStep", startTileX: 129, widthTiles: 6, topY: -4.0f);

            // Central Shaft One-Way Bridge (X: 128 .. 137, topY = 0.0f) braced by diagonal wall struts
            CreateTiledOneWayCatwalk(root.transform, "Catwalk_CentralShaftBridge", startTileX: 128, widthTiles: 10, topY: 0.0f);
            SetStructuralOverlay(128, -1, "Strut_L");
            SetStructuralOverlay(137, -1, "Strut_R");

            // Vertical Atrium Staggered Climb Catwalks (4.0u increments: 0 -> 4 -> 8 -> 12 -> 16, all <= 4.42u Double-Jump max!)
            CreateTiledOneWayCatwalk(root.transform, "Catwalk_AtriumTier2_West", startTileX: 122, widthTiles: 7, topY: 4.0f);
            SetStructuralOverlay(122, 3, "Strut_L");
            PaintVerticalSteelPillar(127, 0, 3);

            CreateTiledOneWayCatwalk(root.transform, "Catwalk_AtriumTier3_East", startTileX: 134, widthTiles: 8, topY: 8.0f);
            SetStructuralOverlay(141, 7, "Strut_R");
            PaintSuspensionChain(135, 8, 19);
            PaintSuspensionChain(139, 8, 19);

            // =====================================================================
            // 4 CANONICAL INTERCONNECTED BIOME EXITS
            // =====================================================================
            GameObject doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DoorPrefabPath);
            Sprite blastDoorSprite = Zone1SpriteImporterUtility.LoadSingleSprite(Zone1SpriteImporterUtility.PropBlastDoorPath);

            // 1. West Quarantine Hatch (Open) -> Zone 2: The Lead-Lined Crypts (at X=121.5, floor Y=-8)
            CreateOpenDoorExit(
                root.transform,
                doorPrefab,
                "Gate_WestQuarantineHatch",
                doorX: 121.8f,
                groundTopY: -8.0f,
                destinationZone: "Zone 2: The Lead-Lined Crypts",
                entranceId: "EnclaveZero_WestQuarantineHatch");

            // 2. South Freight Drop (Open) -> Zone 3: The Sub-Rail Arteries (at X=133.0, floor Y=-8)
            CreateOpenDoorExit(
                root.transform,
                doorPrefab,
                "Gate_SouthFreightDrop",
                doorX: 133.0f,
                groundTopY: -8.0f,
                destinationZone: "Zone 3: The Sub-Rail Arteries",
                entranceId: "EnclaveZero_SouthFreightDrop");

            // 3. Upper Emergency Shaft (AlphaBlastDoor) -> Zone 4: The Condenser Spires (upright on Tier 5 Y=16)
            CreateLockedBlastDoorExit(
                root.transform,
                blastDoorSprite,
                "Gate_UpperEmergencyShaft",
                doorX: 143.5f,
                groundTopY: 16.0f,
                ZoneGateBlocker.GateType.AlphaBlastDoor,
                destinationZone: "Zone 4: The Condenser Spires");

            // 4. East Bio-Lock (AlphaAndGammaSeal) -> Zone 6: The Isotopic Conservatory (upright on Terrace Y=3)
            CreateLockedBlastDoorExit(
                root.transform,
                blastDoorSprite,
                "Gate_EastBioLock",
                doorX: 144.2f,
                groundTopY: 3.0f,
                ZoneGateBlocker.GateType.AlphaAndGammaSeal,
                destinationZone: "Zone 6: The Isotopic Conservatory");

            // Atrium Multi-Biome Atmospheric Lighting
            PlaceCeilingHangingLamp(root.transform, "Lamp_Atrium_UpperWest", tileX: 127, ceilingUndersideY: 19, chainTiles: 2, TungstenAmber, 1.20f, 10.0f);
            PlaceCeilingHangingLamp(root.transform, "Lamp_Atrium_UpperEast", tileX: 138, ceilingUndersideY: 19, chainTiles: 2, CyanAccent, 1.30f, 10.0f);
            CreatePointLight(root.transform, "Light_Atrium_CenterAmber", new Vector2(132.5f, 5.5f), TungstenAmber, intensity: 1.35f, outerRadius: 13.0f);
            CreatePointLight(root.transform, "Light_WestCryptsHatch_SicklyAmber", new Vector2(122.5f, -6.2f), new Color(0.92f, 0.52f, 0.18f, 1f), intensity: 1.05f, outerRadius: 6.5f);
            CreatePointLight(root.transform, "Light_SouthFreightDrop_Sapphire", new Vector2(133.0f, -6.5f), SubRailSapphire, intensity: 1.15f, outerRadius: 7.0f);
            CreatePointLight(root.transform, "Light_EastBioLock_Gamma", new Vector2(142.8f, 4.8f), BioGammaGlow, intensity: 1.30f, outerRadius: 7.5f);

            // Live Instantiated Guards (1x RebarAmalgam + 2x SlagHusk + 1x CherenkovMidgeSwarm)
            SpawnGroundedEnemy(root.transform, RebarAmalgamPrefabPath, "Enemy_RebarAmalgam_JunctionLower", 130.0f, groundTopY: -8.0f);
            SpawnGroundedEnemy(root.transform, SlagHuskPrefabPath, "Enemy_SlagHusk_BioLockTerrace", 141.0f, groundTopY: 3.0f);
            SpawnGroundedEnemy(root.transform, SlagHuskPrefabPath, "Enemy_SlagHusk_UpperAirlock", 137.0f, groundTopY: 16.0f);
            SpawnFlyingEnemy(root.transform, CherenkovMidgePrefabPath, "Enemy_MidgeSwarm_AtriumCenter", new Vector2(132.5f, 7.2f));
        }

        #endregion

        #region Reusable Instantiation Helpers

        private static GameObject PlaceGroundedProp(
            Transform parent,
            string name,
            Sprite sprite,
            float worldX,
            float groundTopY,
            int sortingOrder)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            sr.color = Color.white;
            if (_urpLitSpriteMat != null)
            {
                sr.sharedMaterial = _urpLitSpriteMat;
            }

            float halfHeight = 1.0f;
            if (sprite != null)
            {
                float ppu = sprite.pixelsPerUnit > 0.001f ? sprite.pixelsPerUnit : 64f;
                halfHeight = (sprite.rect.height / ppu) * 0.5f;
            }

            go.transform.position = new Vector3(worldX, groundTopY + halfHeight, 0f);
            return go;
        }

        private static Light2D PlaceCeilingHangingLamp(
            Transform parent,
            string name,
            int tileX,
            int ceilingUndersideY,
            int chainTiles,
            Color lightColor,
            float intensity,
            float outerRadius)
        {
            int chainBottomY = ceilingUndersideY - Mathf.Max(1, chainTiles) + 1;
            PaintSuspensionChain(tileX, chainBottomY, ceilingUndersideY);

            Sprite lampSprite = Zone1SpriteImporterUtility.LoadSingleSprite(Zone1SpriteImporterUtility.PropHangingLampPath);
            float worldX = tileX + 0.5f;
            float lampHeight = 1.0f;
            if (lampSprite != null)
            {
                float ppu = lampSprite.pixelsPerUnit > 0.001f ? lampSprite.pixelsPerUnit : 64f;
                lampHeight = lampSprite.rect.height / ppu;
            }

            float lampCenterY = chainBottomY - (lampHeight * 0.35f);
            GameObject lampGo = new GameObject(name);
            lampGo.transform.SetParent(parent, false);
            lampGo.transform.position = new Vector3(worldX, lampCenterY, 0f);

            SpriteRenderer sr = lampGo.AddComponent<SpriteRenderer>();
            sr.sprite = lampSprite;
            sr.sortingOrder = -1;
            sr.color = Color.white;
            if (_urpLitSpriteMat != null)
            {
                sr.sharedMaterial = _urpLitSpriteMat;
            }

            return CreatePointLight(lampGo.transform, $"{name}_Light2D", new Vector2(worldX, lampCenterY - lampHeight * 0.25f), lightColor, intensity, outerRadius);
        }

        private static GameObject CreateTiledOneWayCatwalk(
            Transform parent,
            string name,
            int startTileX,
            int widthTiles,
            float topY)
        {
            // Catwalk_L/M1/M2/R has its walkable steel grating deck at localY ~= -0.16 (with handrail rising to +0.44)
            int count = Mathf.Max(2, widthTiles);
            float centerX = startTileX + (count * 0.5f);
            float centerY = topY + 0.16f;

            GameObject catwalkGo = new GameObject(name);
            catwalkGo.layer = _groundLayer;
            catwalkGo.transform.SetParent(parent, false);
            catwalkGo.transform.position = new Vector3(centerX, centerY, 0f);

            BoxCollider2D col = catwalkGo.AddComponent<BoxCollider2D>();
            col.size = new Vector2(count, 0.24f);
            col.offset = new Vector2(0f, -0.28f);
            col.usedByEffector = true;

            PlatformEffector2D effector = catwalkGo.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.useOneWayGrouping = true;
            effector.surfaceArc = 160f;

            catwalkGo.AddComponent<OneWayCatwalk>();

            Sprite spriteL = GetTileSprite("Catwalk_L");
            Sprite spriteM1 = GetTileSprite("Catwalk_M1");
            Sprite spriteM2 = GetTileSprite("Catwalk_M2");
            Sprite spriteR = GetTileSprite("Catwalk_R");

            for (int i = 0; i < count; i++)
            {
                GameObject segGo = new GameObject($"Seg_{i:00}");
                segGo.transform.SetParent(catwalkGo.transform, false);
                segGo.transform.localPosition = new Vector3((-count * 0.5f) + 0.5f + i, 0f, 0f);

                SpriteRenderer sr = segGo.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 1;
                if (_urpLitSpriteMat != null)
                {
                    sr.sharedMaterial = _urpLitSpriteMat;
                }
                if (i == 0)
                {
                    sr.sprite = spriteL != null ? spriteL : spriteM1;
                }
                else if (i == count - 1)
                {
                    sr.sprite = spriteR != null ? spriteR : spriteM2;
                }
                else
                {
                    sr.sprite = (i & 1) == 0 ? spriteM1 : spriteM2;
                }
            }

            return catwalkGo;
        }

        private static GameObject CreateMovingCranePlatform(
            Transform parent,
            string name,
            Sprite craneSprite,
            Vector2 startPos,
            Vector2[] worldWaypoints,
            float speed,
            float waitSeconds)
        {
            GameObject craneGo = new GameObject(name);
            craneGo.layer = _groundLayer;
            craneGo.transform.SetParent(parent, false);
            craneGo.transform.position = new Vector3(startPos.x, startPos.y, 0f);

            SpriteRenderer sr = craneGo.AddComponent<SpriteRenderer>();
            sr.sprite = craneSprite;
            sr.sortingOrder = 2;
            sr.color = Color.white;
            if (_urpLitSpriteMat != null)
            {
                sr.sharedMaterial = _urpLitSpriteMat;
            }

            Vector2 spriteSize = new Vector2(3.5f, 0.75f);
            if (craneSprite != null)
            {
                float ppu = craneSprite.pixelsPerUnit > 0.001f ? craneSprite.pixelsPerUnit : 64f;
                spriteSize = new Vector2(craneSprite.rect.width / ppu, craneSprite.rect.height / ppu);
            }

            BoxCollider2D col = craneGo.AddComponent<BoxCollider2D>();
            col.size = new Vector2(spriteSize.x * 0.94f, Mathf.Min(0.55f, spriteSize.y * 0.65f));
            col.offset = new Vector2(0f, (spriteSize.y - col.size.y) * 0.35f);

            MovingCranePlatform crane = craneGo.AddComponent<MovingCranePlatform>();
            crane.ConfigureWorldWaypoints(worldWaypoints, speed, waitSeconds);

            return craneGo;
        }

        private static void CreateOpenDoorExit(
            Transform parent,
            GameObject doorPrefab,
            string gateName,
            float doorX,
            float groundTopY,
            string destinationZone,
            string entranceId)
        {
            GameObject doorGo;
            if (doorPrefab != null)
            {
                doorGo = (GameObject)PrefabUtility.InstantiatePrefab(doorPrefab, parent);
                doorGo.name = gateName;
            }
            else
            {
                doorGo = new GameObject(gateName);
                doorGo.transform.SetParent(parent, false);
                doorGo.AddComponent<BoxCollider2D>().isTrigger = true;
            }

            doorGo.layer = _ignoreRaycastLayer;

            float halfHeight = 1.6f;
            SpriteRenderer sr = doorGo.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                if (sr.sprite == null)
                {
                    // Door.prefab's legacy concept sprite was removed; assign Props_BlastDoor tinted as an open hatch frame
                    Sprite fallbackHatchSprite = Zone1SpriteImporterUtility.LoadSingleSprite(Zone1SpriteImporterUtility.PropBlastDoorPath);
                    sr.sprite = fallbackHatchSprite;
                    sr.color = new Color(0.55f, 0.65f, 0.72f, 1f);
                }

                if (_urpLitSpriteMat != null)
                {
                    sr.sharedMaterial = _urpLitSpriteMat;
                }

                sr.sortingOrder = -2;
                if (sr.sprite != null)
                {
                    float ppu = sr.sprite.pixelsPerUnit > 0.001f ? sr.sprite.pixelsPerUnit : 64f;
                    halfHeight = (sr.sprite.rect.height / ppu) * 0.5f * doorGo.transform.localScale.y;
                }
            }

            doorGo.transform.position = new Vector3(doorX, groundTopY + halfHeight, 0f);

            SceneEntrance entrance = doorGo.GetComponent<SceneEntrance>();
            if (entrance != null)
            {
                SerializedObject so = new SerializedObject(entrance);
                so.FindProperty("_entranceID").stringValue = entranceId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            SceneTransition transition = doorGo.GetComponent<SceneTransition>();
            if (transition != null)
            {
                SerializedObject transSo = new SerializedObject(transition);
                SerializedProperty targetSceneProp = transSo.FindProperty("_targetSceneName");
                if (targetSceneProp == null || string.IsNullOrEmpty(targetSceneProp.stringValue))
                {
                    transition.enabled = false;
                }
            }

            ZoneGateBlocker gate = doorGo.GetComponent<ZoneGateBlocker>();
            if (gate == null)
            {
                gate = doorGo.AddComponent<ZoneGateBlocker>();
            }
            gate.Configure(gateName, ZoneGateBlocker.GateType.Open, destinationZone, entranceId);
        }

        private static void CreateLockedBlastDoorExit(
            Transform parent,
            Sprite blastDoorSprite,
            string gateName,
            float doorX,
            float groundTopY,
            ZoneGateBlocker.GateType gateType,
            string destinationZone)
        {
            GameObject doorGo = PlaceGroundedProp(parent, gateName, blastDoorSprite, doorX, groundTopY, sortingOrder: 1);
            doorGo.layer = _groundLayer;

            Vector2 size = new Vector2(1.2f, 3.5f);
            if (blastDoorSprite != null)
            {
                float ppu = blastDoorSprite.pixelsPerUnit > 0.001f ? blastDoorSprite.pixelsPerUnit : 64f;
                size = new Vector2(Mathf.Max(0.8f, (blastDoorSprite.rect.width / ppu) * 0.8f), blastDoorSprite.rect.height / ppu);
            }

            BoxCollider2D col = doorGo.AddComponent<BoxCollider2D>();
            col.size = size;

            ZoneGateBlocker gate = doorGo.AddComponent<ZoneGateBlocker>();
            gate.Configure(gateName, gateType, destinationZone);
        }

        private static GameObject SpawnGroundedEnemy(
            Transform parent,
            string prefabPath,
            string instanceName,
            float worldX,
            float groundTopY)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[Zone1SceneBuilder] Enemy prefab missing at '{prefabPath}'.");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = instanceName;

            float halfHeight = 0.65f;
            BoxCollider2D box = instance.GetComponent<BoxCollider2D>();
            if (box != null)
            {
                halfHeight = (box.size.y * 0.5f) - box.offset.y + 0.05f;
            }

            SpriteRenderer sr = instance.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sortingOrder = 4;
            }

            instance.transform.position = new Vector3(worldX, groundTopY + halfHeight, 0f);
            return instance;
        }

        private static GameObject SpawnFlyingEnemy(
            Transform parent,
            string prefabPath,
            string instanceName,
            Vector2 worldPos)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[Zone1SceneBuilder] Flying enemy prefab missing at '{prefabPath}'.");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = instanceName;
            instance.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);

            SpriteRenderer sr = instance.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sortingOrder = 4;
            }

            return instance;
        }

        private static Light2D CreatePointLight(
            Transform parent,
            string name,
            Vector2 worldPos,
            Color color,
            float intensity,
            float outerRadius)
        {
            GameObject lightGo = new GameObject(name);
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);

            Light2D light2D = lightGo.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Point;
            light2D.color = color;
            light2D.intensity = intensity;
            light2D.pointLightOuterRadius = outerRadius;
            light2D.pointLightInnerRadius = outerRadius * 0.22f;
            light2D.falloffIntensity = 0.55f;
            return light2D;
        }

        private static Material ResolveUrpLitSpriteMaterial()
        {
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab != null)
            {
                SpriteRenderer playerSr = playerPrefab.GetComponent<SpriteRenderer>();
                if (playerSr != null && playerSr.sharedMaterial != null)
                {
                    return playerSr.sharedMaterial;
                }
            }

            string litMatPath = AssetDatabase.GUIDToAssetPath("a97c105638bdf8b4a8650670310a4cd3");
            if (!string.IsNullOrEmpty(litMatPath))
            {
                return AssetDatabase.LoadAssetAtPath<Material>(litMatPath);
            }

            return null;
        }

        private static void EnsureDirectoryForAsset(string assetPath)
        {
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        #endregion
    }
}
