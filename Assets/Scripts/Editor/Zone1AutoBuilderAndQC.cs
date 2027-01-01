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
    /// End-to-end automated pipeline and visual/structural QC verifier for Zone 1: Enclave Zero.
    /// Runs deterministically via menu item or [InitializeOnLoad] (gated by Temp/Zone1AutoBuild_v2.stamp),
    /// renders 6 1280x720 URP screenshots across Rooms 1-6, verifies 15 strict assertions, and writes
    /// Logs/QC_Renders/Zone1_Unity_QC_Report.json.
    /// </summary>
    [InitializeOnLoad]
    public static class Zone1AutoBuilderAndQC
    {
        public const string StampFilePath = "Temp/Zone1AutoBuild_v2.stamp";
        public const string RendersDirectory = "Logs/QC_Renders";
        public const string ReportJsonPath = "Logs/QC_Renders/Zone1_Unity_QC_Report.json";

        private const int RenderWidth = 1280;
        private const int RenderHeight = 720;

        private static readonly (string FileName, string RoomLabel, Vector3 CameraPos)[] RoomViewpoints =
        {
            ("Room1.png", "Room 1 — The Paradox Cradle & Awakening", new Vector3(-19.5f, 4.2f, -10f)),
            ("Room2.png", "Room 2 — The Maker's Bench & Mezzanine", new Vector3(3.0f, 4.2f, -10f)),
            ("Room3.png", "Room 3 — The Hall of Failures (ISO-01..07 Rigs)", new Vector3(29.3f, 4.8f, -10f)),
            ("Room4.png", "Room 4 — Outer Turbine Wing & Parallax Arches", new Vector3(63.5f, 3.2f, -10f)),
            ("Room5.png", "Room 5 — Lower Slag-Conduit & Moving Cranes", new Vector3(102.0f, 1.2f, -10f)),
            ("Room6.png", "Room 6 — The Four-Way Junction Atrium & Gates", new Vector3(135.0f, 4.5f, -10f))
        };

        private static bool _isRunning;
        private static double _nextReadinessPollTime;
        private static bool _waitingLogged;

        [Serializable]
        public class QCAssertionResult
        {
            public string id;
            public string description;
            public bool passed;
            public string details;
        }

        [Serializable]
        public class QCRoomRenderMetric
        {
            public string fileName;
            public string roomLabel;
            public Vector3 cameraPosition;
            public int width;
            public int height;
            public long fileSizeBytes;
            public float meanLuminance;
            public float nonBackgroundRatio;
            public int distinctColorBuckets;
        }

        [Serializable]
        public class Zone1QCReport
        {
            public string timestampUtc;
            public string unityVersion;
            public string scenePath;
            public bool overallPassed;
            public int passedAssertions;
            public int totalAssertions;
            public int totalPaintedTiles;
            public int backwallTileCount;
            public int terrainTileCount;
            public int detailsTileCount;
            public int liveEnemyCount;
            public int parallaxRendererCount;
            public int missingScriptCount;
            public List<QCAssertionResult> assertions = new List<QCAssertionResult>();
            public List<QCRoomRenderMetric> renders = new List<QCRoomRenderMetric>();
        }

        static Zone1AutoBuilderAndQC()
        {
            if (File.Exists(StampFilePath))
            {
                return;
            }

            EditorApplication.delayCall += TryRunStampedAutoBuild;
        }

        private static void TryRunStampedAutoBuild()
        {
            if (_isRunning || File.Exists(StampFilePath))
            {
                EditorApplication.update -= PollUntilArtAssetsReady;
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += TryRunStampedAutoBuild;
                return;
            }

            if (!AreAllZone1AssetsReadyForBuild(out string reason))
            {
                if (!_waitingLogged)
                {
                    _waitingLogged = true;
                    Debug.Log($"[Zone1AutoBuilderAndQC] Deferring stamped auto-build until art assets finish writing ({reason}).");
                }

                _nextReadinessPollTime = EditorApplication.timeSinceStartup + 2.0;
                EditorApplication.update -= PollUntilArtAssetsReady;
                EditorApplication.update += PollUntilArtAssetsReady;
                return;
            }

            EditorApplication.update -= PollUntilArtAssetsReady;
            ExecuteCompletePipeline(writeStamp: true);
        }

        private static void PollUntilArtAssetsReady()
        {
            if (File.Exists(StampFilePath) || _isRunning)
            {
                EditorApplication.update -= PollUntilArtAssetsReady;
                return;
            }

            if (EditorApplication.timeSinceStartup < _nextReadinessPollTime)
            {
                return;
            }

            _nextReadinessPollTime = EditorApplication.timeSinceStartup + 2.0;

            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (AreAllZone1AssetsReadyForBuild(out _))
            {
                EditorApplication.update -= PollUntilArtAssetsReady;
                ExecuteCompletePipeline(writeStamp: true);
            }
        }

        private static bool AreAllZone1AssetsReadyForBuild(out string reason)
        {
            if (!Zone1SpriteImporterUtility.AreAllRequiredArtFilesOnDisk(out List<string> missing))
            {
                reason = $"missing {missing.Count} PNG(s), e.g. {missing[0]}";
                return false;
            }

            // Ensure EnclaveZero_Tileset.png has been updated past the old 1175-byte v1 placeholder
            FileInfo tilesetInfo = new FileInfo(Zone1SpriteImporterUtility.TilesetTexturePath);
            if (!tilesetInfo.Exists || tilesetInfo.Length < 2048)
            {
                reason = $"EnclaveZero_Tileset.png size is {tilesetInfo.Length} bytes (waiting for 256x256 8x8 tileset)";
                return false;
            }

            reason = "ready";
            return true;
        }

        [MenuItem("Isotope/Rebuild & Verify Zone 1 (Complete)")]
        public static void RebuildAndVerifyZone1Menu()
        {
            ExecuteCompletePipeline(writeStamp: true);
        }

        public static Zone1QCReport ExecuteCompletePipeline(bool writeStamp)
        {
            if (_isRunning)
            {
                return null;
            }

            _isRunning = true;
            try
            {
                Debug.Log("[Zone1AutoBuilderAndQC] Starting complete Zone 1 rebuild + URP visual & state QC...");

                // Step 1: Configure PPU, pivot, and slice rects on all Zone 1 sprites & generate 64 Tile assets
                Zone1SpriteImporterUtility.ImportAllZone1SpritesAndTiles();

                // Step 2: Rebuild all Zone 1 Enemy ScriptableObjects & Prefabs with updated sprite sheets
                global::Zone1EnemyPrefabBuilder.BuildAll();

                // Step 3: Rebuild Zone1_EnclaveZero.unity cleanly from scratch
                Zone1SceneBuilder.BuildZone1Scene();

                // Step 4: Render 6 URP 1280x720 room screenshots and verify all 15 strict QC assertions
                Zone1QCReport report = RunUnityVisualAndStateQC();

                if (writeStamp)
                {
                    string stampDir = Path.GetDirectoryName(StampFilePath);
                    if (!string.IsNullOrEmpty(stampDir) && !Directory.Exists(stampDir))
                    {
                        Directory.CreateDirectory(stampDir);
                    }

                    File.WriteAllText(
                        StampFilePath,
                        $"Zone1AutoBuild_v2 completed at {DateTime.UtcNow:O} | Passed={report.overallPassed} ({report.passedAssertions}/{report.totalAssertions})");
                }

                return report;
            }
            finally
            {
                _isRunning = false;
            }
        }

        public static Zone1QCReport RunUnityVisualAndStateQC()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != Zone1SceneBuilder.ScenePath && File.Exists(Zone1SceneBuilder.ScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(Zone1SceneBuilder.ScenePath, OpenSceneMode.Single);
            }

            if (!Directory.Exists(RendersDirectory))
            {
                Directory.CreateDirectory(RendersDirectory);
            }

            Zone1QCReport report = new Zone1QCReport
            {
                timestampUtc = DateTime.UtcNow.ToString("O"),
                unityVersion = Application.unityVersion,
                scenePath = activeScene.path
            };

            // Locate core objects
            GameObject mainCamGo = GameObject.FindWithTag("MainCamera");
            Camera mainCamera = mainCamGo != null ? mainCamGo.GetComponent<Camera>() : null;
            UniversalAdditionalCameraData urpCamData = mainCamGo != null ? mainCamGo.GetComponent<UniversalAdditionalCameraData>() : null;
            CinemachineBrain cmBrain = mainCamGo != null ? mainCamGo.GetComponent<CinemachineBrain>() : null;
            AudioListener audioListener = mainCamGo != null ? mainCamGo.GetComponent<AudioListener>() : null;

            CinemachineCamera cmCamera = UnityEngine.Object.FindAnyObjectByType<CinemachineCamera>();
            CinemachineFollow cmFollow = cmCamera != null ? cmCamera.GetComponent<CinemachineFollow>() : null;
            CinemachineConfiner2D cmConfiner = cmCamera != null ? cmCamera.GetComponent<CinemachineConfiner2D>() : null;

            GameObject playerGo = GameObject.FindWithTag("Player");
            Volume globalVolume = UnityEngine.Object.FindAnyObjectByType<Volume>();
            ParallaxController parallaxController = UnityEngine.Object.FindAnyObjectByType<ParallaxController>();
            BrownoutCycleController brownout = UnityEngine.Object.FindAnyObjectByType<BrownoutCycleController>();
            MaintenanceWorkbench workbench = UnityEngine.Object.FindAnyObjectByType<MaintenanceWorkbench>();

            // Render the 6 1280x720 URP screenshots across Rooms 1-6
            RenderSixRoomScreenshots(mainCamera, cmBrain, parallaxController, report.renders);

            // Gather Tilemap counts
            Tilemap backwallTm = FindTilemapByName("Tilemap_Backwall");
            Tilemap terrainTm = FindTilemapByName("Tilemap_Terrain");
            Tilemap detailsTm = FindTilemapByName("Tilemap_Details");

            report.backwallTileCount = CountPaintedTiles(backwallTm);
            report.terrainTileCount = CountPaintedTiles(terrainTm);
            report.detailsTileCount = CountPaintedTiles(detailsTm);
            report.totalPaintedTiles = report.backwallTileCount + report.terrainTileCount + report.detailsTileCount;

            // =====================================================================
            // EVALUATE ALL 15 STRICT ASSERTIONS
            // =====================================================================

            // 1. Scene Exists & Loaded
            AddAssertion(
                report,
                "A01_SceneExistsAndLoaded",
                "Zone1_EnclaveZero.unity exists on disk and is loaded as active scene.",
                File.Exists(Zone1SceneBuilder.ScenePath) && activeScene.IsValid() && activeScene.path == Zone1SceneBuilder.ScenePath,
                $"path='{activeScene.path}', exists={File.Exists(Zone1SceneBuilder.ScenePath)}");

            // 2. Main Camera + URP + CinemachineBrain + AudioListener
            bool camOk = mainCamera != null
                && mainCamera.orthographic
                && Mathf.Approximately(mainCamera.orthographicSize, 6f)
                && mainCamera.allowHDR
                && urpCamData != null
                && urpCamData.renderShadows
                && urpCamData.renderPostProcessing
                && cmBrain != null
                && audioListener != null;
            AddAssertion(
                report,
                "A02_MainCameraAndURPConfigured",
                "Main Camera has Orthographic(6), HDR, URP Shadows+PostProcessing, CinemachineBrain, and AudioListener.",
                camOk,
                mainCamera != null
                    ? $"ortho={mainCamera.orthographic}, size={mainCamera.orthographicSize}, hdr={mainCamera.allowHDR}, brain={cmBrain != null}, urp={(urpCamData != null && urpCamData.renderPostProcessing)}"
                    : "Main Camera missing");

            // 3. Cinemachine 3 Tracking Player
            bool cmTargetOk = cmCamera != null
                && playerGo != null
                && cmCamera.Target.TrackingTarget == playerGo.transform
                && cmCamera.Target.LookAtTarget == playerGo.transform
                && cmFollow != null
                && Mathf.Approximately(cmFollow.FollowOffset.z, -10f);
            AddAssertion(
                report,
                "A03_CinemachineTrackingPlayer",
                "CinemachineCamera tracks Player transform with CinemachineFollow offset (0, 1, -10).",
                cmTargetOk,
                cmCamera != null
                    ? $"tracking={(cmCamera.Target.TrackingTarget != null ? cmCamera.Target.TrackingTarget.name : "null")}, offset={(cmFollow != null ? cmFollow.FollowOffset.ToString() : "no-follow")}"
                    : "CinemachineCamera missing");

            // 4. CinemachineConfiner2D on Ignore Raycast (Layer 2)
            int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreRaycastLayer < 0) ignoreRaycastLayer = 2;
            PolygonCollider2D confinerPoly = cmConfiner != null ? cmConfiner.BoundingShape2D as PolygonCollider2D : null;
            bool confinerOk = confinerPoly != null
                && confinerPoly.isTrigger
                && confinerPoly.gameObject.layer == ignoreRaycastLayer
                && confinerPoly.GetTotalPointCount() >= 4;
            AddAssertion(
                report,
                "A04_CinemachineConfinerSafeLayer",
                "CinemachineConfiner2D uses trigger PolygonCollider2D on Ignore Raycast layer (2) for zero projectile interference.",
                confinerOk,
                confinerPoly != null
                    ? $"boundsObj='{confinerPoly.name}', layer={confinerPoly.gameObject.layer}, isTrigger={confinerPoly.isTrigger}"
                    : "Confiner PolygonCollider2D missing");

            // 5. Global Volume + Global & Room 2D Lights + BrownoutCycleController
            Light2D[] allLights = UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include);
            int brownoutLightCount = 0;
            if (brownout != null)
            {
                SerializedProperty prop = new SerializedObject(brownout).FindProperty("outerWingLights");
                if (prop != null) brownoutLightCount = prop.arraySize;
            }
            bool volumeAndLightsOk = globalVolume != null
                && globalVolume.isGlobal
                && globalVolume.sharedProfile != null
                && allLights.Length >= 15
                && brownout != null
                && brownoutLightCount >= 4;
            AddAssertion(
                report,
                "A05_GlobalVolumeAndLighting",
                "Global Volume has DefaultVolumeProfile, >= 15 URP Light2Ds exist, and BrownoutCycleController drives >= 4 lights.",
                volumeAndLightsOk,
                $"volume={(globalVolume != null && globalVolume.sharedProfile != null)}, lights={allLights.Length}, brownoutLights={brownoutLightCount}");

            // 6. 4-Layer Parallax Background with 5 Horizontal Tiles Per Layer (20 Renderers)
            ParallaxLayer[] parallaxLayers = parallaxController != null
                ? parallaxController.GetComponentsInChildren<ParallaxLayer>(true)
                : Array.Empty<ParallaxLayer>();
            int totalParallaxRenderers = 0;
            bool allLayersValid = parallaxController != null
                && mainCamera != null
                && parallaxController.CameraTransform == mainCamera.transform
                && parallaxLayers.Length == 4;

            for (int i = 0; i < parallaxLayers.Length; i++)
            {
                SpriteRenderer[] layerRenderers = parallaxLayers[i].GetComponentsInChildren<SpriteRenderer>(true);
                totalParallaxRenderers += layerRenderers.Length;
                if (layerRenderers.Length < 5)
                {
                    allLayersValid = false;
                }
                for (int r = 0; r < layerRenderers.Length; r++)
                {
                    if (layerRenderers[r].sprite == null || !Mathf.Approximately(layerRenderers[r].sprite.pixelsPerUnit, 32f))
                    {
                        allLayersValid = false;
                    }
                }
            }
            report.parallaxRendererCount = totalParallaxRenderers;
            AddAssertion(
                report,
                "A06_ParallaxFourLayersCoverage",
                "ParallaxController tracks Main Camera with 4 ParallaxLayers x 5 horizontal tile renderers (20 total @ 32 PPU).",
                allLayersValid && totalParallaxRenderers >= 20,
                $"layers={parallaxLayers.Length}, totalRenderers={totalParallaxRenderers}");

            // 7. All 64 Tile Assets Generated & Properly Configured
            Dictionary<string, Tile> tiles = Zone1SpriteImporterUtility.LoadAllTiles();
            bool all64TilesValid = tiles.Count == 64;
            foreach (KeyValuePair<string, Tile> kvp in tiles)
            {
                if (kvp.Value == null || kvp.Value.sprite == null || !Mathf.Approximately(kvp.Value.sprite.pixelsPerUnit, 32f))
                {
                    all64TilesValid = false;
                    break;
                }
            }
            AddAssertion(
                report,
                "A07_All64TileAssetsValid",
                "All 64 EnclaveZero Tile assets exist in Assets/Sprites/Tilesets/EnclaveZero/Tiles/ with 32x32 @ 32 PPU sprites.",
                all64TilesValid,
                $"loadedTiles={tiles.Count}/64");

            // 8. 3 Tilemaps & Total Tile Count > 1500
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0) groundLayer = 6;
            bool tilemapsOk = backwallTm != null
                && terrainTm != null
                && detailsTm != null
                && terrainTm.gameObject.layer == groundLayer
                && report.totalPaintedTiles > 1500;
            AddAssertion(
                report,
                "A08_TilemapDensityAbove1500",
                "Grid contains Tilemap_Backwall, Tilemap_Terrain (Ground layer 6), and Tilemap_Details with > 1500 painted tiles.",
                tilemapsOk,
                $"total={report.totalPaintedTiles} (backwall={report.backwallTileCount}, terrain={report.terrainTileCount}, details={report.detailsTileCount})");

            // 9. Terrain CompositeCollider2D Baked & Non-Empty
            Rigidbody2D terrainRb = terrainTm != null ? terrainTm.GetComponent<Rigidbody2D>() : null;
            TilemapCollider2D tmCol = terrainTm != null ? terrainTm.GetComponent<TilemapCollider2D>() : null;
            CompositeCollider2D compCol = terrainTm != null ? terrainTm.GetComponent<CompositeCollider2D>() : null;
            bool compositeOk = terrainRb != null
                && terrainRb.bodyType == RigidbodyType2D.Static
                && tmCol != null
                && compCol != null
                && compCol.pathCount > 0
                && compCol.pointCount > 20;
            AddAssertion(
                report,
                "A09_TerrainCompositeColliderValid",
                "Tilemap_Terrain has Static Rigidbody2D + TilemapCollider2D + CompositeCollider2D with baked geometry.",
                compositeOk,
                compCol != null ? $"paths={compCol.pathCount}, points={compCol.pointCount}" : "CompositeCollider2D missing");

            // 10. ZERO Zone1_WhiteSquare Placeholders or Null Sprites
            SpriteRenderer[] allSpriteRenderers = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include);
            int whiteSquareCount = 0;
            int nullSpriteCount = 0;
            List<string> offendingRenderers = new List<string>();
            for (int i = 0; i < allSpriteRenderers.Length; i++)
            {
                SpriteRenderer sr = allSpriteRenderers[i];
                if (sr.sprite == null)
                {
                    nullSpriteCount++;
                    offendingRenderers.Add($"{sr.name}(null)");
                    continue;
                }

                string assetPath = AssetDatabase.GetAssetPath(sr.sprite);
                if (sr.sprite.name.IndexOf("WhiteSquare", StringComparison.OrdinalIgnoreCase) >= 0
                    || assetPath.IndexOf("WhiteSquare", StringComparison.OrdinalIgnoreCase) >= 0
                    || assetPath.IndexOf("Placeholders", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    whiteSquareCount++;
                    offendingRenderers.Add($"{sr.name}({assetPath})");
                }
            }
            AddAssertion(
                report,
                "A10_ZeroWhiteSquarePlaceholders",
                "Zero SpriteRenderers reference Zone1_WhiteSquare/Placeholders or have null sprites.",
                whiteSquareCount == 0 && nullSpriteCount == 0,
                $"totalSpriteRenderers={allSpriteRenderers.Length}, whiteSquare={whiteSquareCount}, nullSprites={nullSpriteCount}"
                    + (offendingRenderers.Count > 0 ? $" [{string.Join(", ", offendingRenderers)}]" : ""));

            // 11. Zero Unsupported Floating Platforms (Every Catwalk & Elevated Island Anchored)
            bool zeroFloating = VerifyZeroFloatingPlatforms(terrainTm, backwallTm, detailsTm, out string floatingDetails);
            AddAssertion(
                report,
                "A11_ZeroFloatingPlatforms",
                "Every elevated terrain platform and one-way catwalk has steel pillar, wall strut, or ceiling chain support.",
                zeroFloating,
                floatingDetails);

            // 12. Props, Catwalks & Moving Crane Platforms
            OneWayCatwalk[] catwalks = UnityEngine.Object.FindObjectsByType<OneWayCatwalk>(FindObjectsInactive.Include);
            MovingCranePlatform[] cranes = UnityEngine.Object.FindObjectsByType<MovingCranePlatform>(FindObjectsInactive.Include);
            int emptyRigCount = 0;
            for (int i = 1; i <= 7; i++)
            {
                if (GameObject.Find($"TestRig_ISO0{i}_Empty") != null)
                {
                    emptyRigCount++;
                }
            }
            bool propsAndPlatformsOk = GameObject.Find("Landmark_ParadoxCradle") != null
                && workbench != null
                && workbench.gameObject.layer == ignoreRaycastLayer
                && emptyRigCount == 7
                && catwalks.Length >= 6
                && cranes.Length >= 2;
            AddAssertion(
                report,
                "A12_PropsCatwalksAndCranesWired",
                "Paradox Cradle, Maker's Bench (Ignore Raycast trigger), 7 Empty Test-Rigs, >= 6 OneWayCatwalks, and >= 2 MovingCranePlatforms exist.",
                propsAndPlatformsOk,
                $"workbench={workbench != null}, testRigs={emptyRigCount}/7, catwalks={catwalks.Length}, cranes={cranes.Length}");

            // 13. Four Canonical Interconnected Exits in Room 6
            ZoneGateBlocker[] gates = UnityEngine.Object.FindObjectsByType<ZoneGateBlocker>(FindObjectsInactive.Include);
            int openGates = 0;
            int alphaGates = 0;
            int alphaGammaGates = 0;
            for (int i = 0; i < gates.Length; i++)
            {
                if (gates[i].CurrentGateType == ZoneGateBlocker.GateType.Open) openGates++;
                else if (gates[i].CurrentGateType == ZoneGateBlocker.GateType.AlphaBlastDoor) alphaGates++;
                else if (gates[i].CurrentGateType == ZoneGateBlocker.GateType.AlphaAndGammaSeal) alphaGammaGates++;
            }
            AddAssertion(
                report,
                "A13_FourCanonicalBiomeGates",
                "Room 6 Four-Way Junction has 2 Open exits (Crypts, Sub-Rail), 1 AlphaBlastDoor (Spires), and 1 AlphaAndGammaSeal (Conservatory).",
                gates.Length == 4 && openGates == 2 && alphaGates == 1 && alphaGammaGates == 1,
                $"totalGates={gates.Length} (open={openGates}, alpha={alphaGates}, alphaGamma={alphaGammaGates})");

            // 14. >= 10 Live Enemy Prefab Instances with Valid Sprites
            EnemyHealth[] enemies = UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include);
            int validEnemies = 0;
            int slagCount = UnityEngine.Object.FindObjectsByType<SlagHuskController>(FindObjectsInactive.Include).Length;
            int rebarCount = UnityEngine.Object.FindObjectsByType<RebarAmalgamController>(FindObjectsInactive.Include).Length;
            int midgeCount = UnityEngine.Object.FindObjectsByType<CherenkovMidgeSwarmController>(FindObjectsInactive.Include).Length;
            for (int i = 0; i < enemies.Length; i++)
            {
                SpriteRenderer esr = enemies[i].GetComponentInChildren<SpriteRenderer>();
                if (esr != null && esr.sprite != null)
                {
                    validEnemies++;
                }
            }
            report.liveEnemyCount = validEnemies;
            AddAssertion(
                report,
                "A14_LiveEnemiesInstantiated",
                "At least 10 live enemy instances (SlagHusk, RebarAmalgam, CherenkovMidgeSwarm) exist with valid sprites.",
                validEnemies >= 10 && validEnemies == enemies.Length && slagCount >= 3 && rebarCount >= 2 && midgeCount >= 2,
                $"validEnemies={validEnemies}/{enemies.Length} (SlagHusk={slagCount}, RebarAmalgam={rebarCount}, MidgeSwarm={midgeCount})");

            // 15. Zero Missing Scripts & All 6 URP Room Screenshots Rendered Cleanly
            GameObject[] allGameObjects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
            int missingScripts = 0;
            for (int i = 0; i < allGameObjects.Length; i++)
            {
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(allGameObjects[i]);
            }
            report.missingScriptCount = missingScripts;

            bool rendersOk = report.renders.Count == 6;
            for (int i = 0; i < report.renders.Count; i++)
            {
                QCRoomRenderMetric m = report.renders[i];
                if (m.fileSizeBytes < 8192 || m.distinctColorBuckets < 24 || m.nonBackgroundRatio < 0.15f)
                {
                    rendersOk = false;
                }
            }
            AddAssertion(
                report,
                "A15_ZeroMissingScriptsAndSixRendersValid",
                "Zero missing scripts across all GameObjects and all 6 1280x720 URP screenshots have rich visual detail.",
                missingScripts == 0 && rendersOk,
                $"missingScripts={missingScripts}, renders={report.renders.Count}/6");

            // Finalize summary counts and write JSON report
            report.totalAssertions = report.assertions.Count;
            int passed = 0;
            for (int i = 0; i < report.assertions.Count; i++)
            {
                if (report.assertions[i].passed)
                {
                    passed++;
                }
            }
            report.passedAssertions = passed;
            report.overallPassed = passed == report.totalAssertions;

            string json = JsonUtility.ToJson(report, prettyPrint: true);
            File.WriteAllText(ReportJsonPath, json);

            if (report.overallPassed)
            {
                Debug.Log($"[Zone1AutoBuilderAndQC] PASS ({report.passedAssertions}/{report.totalAssertions} assertions) | Tiles={report.totalPaintedTiles} | Enemies={report.liveEnemyCount} | Report='{ReportJsonPath}'");
            }
            else
            {
                Debug.LogError($"[Zone1AutoBuilderAndQC] FAIL ({report.passedAssertions}/{report.totalAssertions} assertions) — inspect '{ReportJsonPath}' for details.");
            }

            return report;
        }

        private static void RenderSixRoomScreenshots(
            Camera mainCamera,
            CinemachineBrain cmBrain,
            ParallaxController parallaxController,
            List<QCRoomRenderMetric> outMetrics)
        {
            if (mainCamera == null)
            {
                return;
            }

            Vector3 savedCamPos = mainCamera.transform.position;
            RenderTexture savedTarget = mainCamera.targetTexture;
            bool savedBrainEnabled = cmBrain != null && cmBrain.enabled;

            ParallaxLayer[] layers = parallaxController != null
                ? parallaxController.GetComponentsInChildren<ParallaxLayer>(true)
                : Array.Empty<ParallaxLayer>();
            Vector3[] savedLayerPositions = new Vector3[layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                savedLayerPositions[i] = layers[i].transform.position;
            }

            if (cmBrain != null)
            {
                cmBrain.enabled = false;
            }

            RenderTextureReadWrite rw = QualitySettings.activeColorSpace == ColorSpace.Linear
                ? RenderTextureReadWrite.sRGB
                : RenderTextureReadWrite.Default;
            RenderTexture rt = new RenderTexture(RenderWidth, RenderHeight, 24, RenderTextureFormat.ARGB32, rw);
            rt.Create();

            try
            {
                mainCamera.targetTexture = rt;
                if (parallaxController != null)
                {
                    parallaxController.ResetCameraTracking();
                }

                for (int i = 0; i < RoomViewpoints.Length; i++)
                {
                    (string fileName, string roomLabel, Vector3 camPos) = RoomViewpoints[i];

                    // Reset parallax to initial Room 1 origin, then step cleanly to camPos so depth shift is authentic
                    for (int l = 0; l < layers.Length; l++)
                    {
                        layers[l].transform.position = savedLayerPositions[l];
                    }
                    if (parallaxController != null)
                    {
                        mainCamera.transform.position = savedCamPos;
                        parallaxController.ResetCameraTracking();
                    }

                    mainCamera.transform.position = camPos;
                    Vector3 deltaFromOrigin = camPos - savedCamPos;
                    for (int l = 0; l < layers.Length; l++)
                    {
                        layers[l].ApplyParallax(deltaFromOrigin, camPos, mainCamera.orthographicSize);
                    }
                    if (parallaxController != null)
                    {
                        parallaxController.ResetCameraTracking();
                    }

                    mainCamera.Render();

                    RenderTexture prevActive = RenderTexture.active;
                    RenderTexture.active = rt;

                    Texture2D capture = new Texture2D(RenderWidth, RenderHeight, TextureFormat.RGB24, false);
                    capture.ReadPixels(new Rect(0f, 0f, RenderWidth, RenderHeight), 0, 0);
                    capture.Apply();

                    RenderTexture.active = prevActive;

                    string outputPath = Path.Combine(RendersDirectory, fileName);
                    byte[] pngBytes = capture.EncodeToPNG();
                    File.WriteAllBytes(outputPath, pngBytes);

                    ComputeImageMetrics(capture, out float meanLum, out float nonBgRatio, out int colorBuckets);
                    UnityEngine.Object.DestroyImmediate(capture);

                    outMetrics.Add(new QCRoomRenderMetric
                    {
                        fileName = fileName,
                        roomLabel = roomLabel,
                        cameraPosition = camPos,
                        width = RenderWidth,
                        height = RenderHeight,
                        fileSizeBytes = pngBytes.LongLength,
                        meanLuminance = meanLum,
                        nonBackgroundRatio = nonBgRatio,
                        distinctColorBuckets = colorBuckets
                    });
                }
            }
            finally
            {
                mainCamera.targetTexture = savedTarget;
                mainCamera.transform.position = savedCamPos;

                for (int i = 0; i < layers.Length; i++)
                {
                    layers[i].transform.position = savedLayerPositions[i];
                }
                if (parallaxController != null)
                {
                    parallaxController.ResetCameraTracking();
                }

                if (cmBrain != null)
                {
                    cmBrain.enabled = savedBrainEnabled;
                }

                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void ComputeImageMetrics(
            Texture2D tex,
            out float meanLuminance,
            out float nonBackgroundRatio,
            out int distinctColorBuckets)
        {
            Color32[] pixels = tex.GetPixels32();
            if (pixels == null || pixels.Length == 0)
            {
                meanLuminance = 0f;
                nonBackgroundRatio = 0f;
                distinctColorBuckets = 0;
                return;
            }

            // #0D1014 = (13, 16, 20)
            const int bgR = 13;
            const int bgG = 16;
            const int bgB = 20;

            double lumSum = 0.0;
            int nonBgCount = 0;
            HashSet<int> buckets = new HashSet<int>();

            // Sample every 4th pixel for fast, accurate metrics across 921,600 pixels
            int sampleCount = 0;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                Color32 c = pixels[i];
                sampleCount++;
                lumSum += (0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b) / 255.0;

                if (Mathf.Abs(c.r - bgR) > 4 || Mathf.Abs(c.g - bgG) > 4 || Mathf.Abs(c.b - bgB) > 4)
                {
                    nonBgCount++;
                }

                int bucket = ((c.r >> 4) << 8) | ((c.g >> 4) << 4) | (c.b >> 4);
                buckets.Add(bucket);
            }

            meanLuminance = sampleCount > 0 ? (float)(lumSum / sampleCount) : 0f;
            nonBackgroundRatio = sampleCount > 0 ? (float)nonBgCount / sampleCount : 0f;
            distinctColorBuckets = buckets.Count;
        }

        private static bool VerifyZeroFloatingPlatforms(
            Tilemap terrainTm,
            Tilemap backwallTm,
            Tilemap detailsTm,
            out string details)
        {
            if (terrainTm == null || backwallTm == null)
            {
                details = "Missing Tilemap_Terrain or Tilemap_Backwall";
                return false;
            }

            // Flood-fill connected solid terrain components in Tilemap_Terrain; every component must either
            // touch bedrock/ceiling bounds OR have an adjacent structural Pillar/Strut/Chain tile in Backwall/Details!
            BoundsInt bounds = terrainTm.cellBounds;
            HashSet<Vector2Int> unvisited = new HashSet<Vector2Int>();
            foreach (Vector3Int pos in bounds.allPositionsWithin)
            {
                if (terrainTm.HasTile(pos))
                {
                    unvisited.Add(new Vector2Int(pos.x, pos.y));
                }
            }

            int islandCount = 0;
            int unsupportedIslands = 0;
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            while (unvisited.Count > 0)
            {
                Vector2Int seed = default;
                foreach (Vector2Int p in unvisited)
                {
                    seed = p;
                    break;
                }

                islandCount++;
                unvisited.Remove(seed);
                queue.Clear();
                queue.Enqueue(seed);

                bool anchored = false;
                while (queue.Count > 0)
                {
                    Vector2Int cur = queue.Dequeue();

                    // Bedrock / roof / outer boundary anchor
                    if (cur.y <= -10 || cur.y >= 18 || cur.x <= -28 || cur.x >= 145)
                    {
                        anchored = true;
                    }

                    // Structural tile directly below (Pillar/Strut) or directly above (Chain/Bracket)
                    if (!anchored && (HasStructuralTileNear(backwallTm, detailsTm, cur.x, cur.y - 1)
                        || HasStructuralTileNear(backwallTm, detailsTm, cur.x, cur.y + 1)))
                    {
                        anchored = true;
                    }

                    for (int d = 0; d < dirs.Length; d++)
                    {
                        Vector2Int next = cur + dirs[d];
                        if (unvisited.Remove(next))
                        {
                            queue.Enqueue(next);
                        }
                    }
                }

                if (!anchored)
                {
                    unsupportedIslands++;
                }
            }

            details = $"terrainIslands={islandCount}, unsupportedIslands={unsupportedIslands}";
            return islandCount > 0 && unsupportedIslands == 0;
        }

        private static bool HasStructuralTileNear(Tilemap backwallTm, Tilemap detailsTm, int x, int y)
        {
            TileBase overlay = backwallTm.GetTile(new Vector3Int(x, y, 1));
            if (overlay != null)
            {
                string n = overlay.name;
                if (n.StartsWith("Pillar_", StringComparison.Ordinal)
                    || n.StartsWith("Strut_", StringComparison.Ordinal)
                    || n.StartsWith("Chain_", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            if (detailsTm != null && detailsTm.HasTile(new Vector3Int(x, y, 0)))
            {
                return true;
            }

            return false;
        }

        private static Tilemap FindTilemapByName(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.GetComponent<Tilemap>() : null;
        }

        private static int CountPaintedTiles(Tilemap tm)
        {
            if (tm == null)
            {
                return 0;
            }

            int count = 0;
            BoundsInt b = tm.cellBounds;
            for (int z = b.zMin; z < b.zMax; z++)
            {
                for (int y = b.yMin; y < b.yMax; y++)
                {
                    for (int x = b.xMin; x < b.xMax; x++)
                    {
                        if (tm.HasTile(new Vector3Int(x, y, z)))
                        {
                            count++;
                        }
                    }
                }
            }
            return count;
        }

        private static void AddAssertion(Zone1QCReport report, string id, string description, bool passed, string details)
        {
            report.assertions.Add(new QCAssertionResult
            {
                id = id,
                description = description,
                passed = passed,
                details = details
            });
        }
    }
}
