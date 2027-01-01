using System;
using System.Collections.Generic;
using System.IO;
using Isotope.Player;
using Isotope.UI.HUD;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Isotope.Editor
{
    /// <summary>
    /// Programmatically populates Assets/Configs/UI/IsotopeHudSpriteLibrary.asset and constructs
    /// Assets/Prefabs/UI/IsotopeHUD.prefab matching the QC-certified 16:9 analog diegetic HUD mockup.
    /// </summary>
    public static class IsotopeHudPrefabBuilder
    {
        public const string LibraryAssetPath = "Assets/Configs/UI/IsotopeHudSpriteLibrary.asset";
        public const string HudPrefabPath    = "Assets/Prefabs/UI/IsotopeHUD.prefab";
        private const string PlayerRefPath   = "Assets/Configs/PlayerReference.asset";

        [MenuItem("Isotope/HUD/Build HUD Sprite Library & Prefab")]
        public static void BuildHudLibraryAndPrefab()
        {
            IsotopeHudSpriteImporter.ResliceAllHudSheets();
            IsotopeHudSpriteLibrary library = BuildOrUpdateSpriteLibrary();
            GameObject prefab = BuildHudPrefab(library);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[IsotopeHudPrefabBuilder] Built '{LibraryAssetPath}' and '{HudPrefabPath}' ({(prefab != null ? "OK" : "ERROR")}).");
        }

        [MenuItem("Isotope/HUD/Add HUD To Active Scene")]
        public static void AddHudToActiveScene()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            if (prefab == null)
            {
                BuildHudLibraryAndPrefab();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            }

            if (prefab == null)
            {
                Debug.LogError("[IsotopeHudPrefabBuilder] Could not load IsotopeHUD.prefab.");
                return;
            }

            IsotopeHudController existing = UnityEngine.Object.FindFirstObjectByType<IsotopeHudController>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                Debug.Log("[IsotopeHudPrefabBuilder] IsotopeHUD already exists in the active scene.");
                return;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "IsotopeHUD";

            // Ensure Player in active scene also has PlayerSurvivalTelemetry for full Lamp/Dread/Cradle support
            PlayerHealth playerHealth = UnityEngine.Object.FindFirstObjectByType<PlayerHealth>();
            if (playerHealth != null && playerHealth.GetComponent<PlayerSurvivalTelemetry>() == null)
            {
                playerHealth.gameObject.AddComponent<PlayerSurvivalTelemetry>();
                EditorUtility.SetDirty(playerHealth.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = instance;
            Debug.Log("[IsotopeHudPrefabBuilder] Added IsotopeHUD to active scene.");
        }

        private static IsotopeHudSpriteLibrary BuildOrUpdateSpriteLibrary()
        {
            EnsureFolderForAsset(LibraryAssetPath);

            IsotopeHudSpriteLibrary lib = AssetDatabase.LoadAssetAtPath<IsotopeHudSpriteLibrary>(LibraryAssetPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<IsotopeHudSpriteLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryAssetPath);
            }

            var protonMap = LoadSpritesByName(IsotopeHudSpriteImporter.ProtonSheetPath);
            var ionMap    = LoadSpritesByName(IsotopeHudSpriteImporter.IonSheetPath);
            var coreMap   = LoadSpritesByName(IsotopeHudSpriteImporter.CoresSheetPath);

            // Proton states & animations
            lib.protonActive            = GetSprite(protonMap, "Proton_Active");
            lib.protonStressed          = GetSprite(protonMap, "Proton_Stressed");
            lib.protonEmpty             = GetSprite(protonMap, "Proton_Empty");
            lib.protonDecayed           = GetSprite(protonMap, "Proton_Decayed");
            lib.protonCritical          = GetSprite(protonMap, "Proton_Critical");
            lib.protonCalibratedLattice = GetSprite(protonMap, "Proton_CalibratedLattice");
            lib.protonDecayBurst        = GetSprite(protonMap, "Proton_DecayBurst");

            lib.protonAddFrames = new[]
            {
                GetSprite(protonMap, "Proton_Add_0"),
                GetSprite(protonMap, "Proton_Add_1"),
                GetSprite(protonMap, "Proton_Add_2"),
                GetSprite(protonMap, "Proton_Add_3")
            };
            lib.protonDepleteFrames = new[]
            {
                GetSprite(protonMap, "Proton_Del_0"),
                GetSprite(protonMap, "Proton_Del_1"),
                GetSprite(protonMap, "Proton_Del_2"),
                GetSprite(protonMap, "Proton_Del_3")
            };

            // Ion Conductivity 4-frame animations
            lib.ionAddFrames = new[]
            {
                GetSprite(ionMap, "Ion_Add_0"),
                GetSprite(ionMap, "Ion_Add_1"),
                GetSprite(ionMap, "Ion_Add_2"),
                GetSprite(ionMap, "Ion_Add_3")
            };
            lib.ionDepleteFrames = new[]
            {
                GetSprite(ionMap, "Ion_Del_0"),
                GetSprite(ionMap, "Ion_Del_1"),
                GetSprite(ionMap, "Ion_Del_2"),
                GetSprite(ionMap, "Ion_Del_3")
            };

            // Cores, overlays, Arc Lamp & Dread gauges
            lib.coreNeutral        = GetSprite(coreMap, "Core_Neutral");
            lib.coreAlpha          = GetSprite(coreMap, "Core_Alpha");
            lib.coreCathode        = GetSprite(coreMap, "Core_Cathode");
            lib.coreGamma          = GetSprite(coreMap, "Core_Gamma");
            lib.coreIsotope        = GetSprite(coreMap, "Core_Isotope");
            lib.gammaLockBar       = GetSprite(coreMap, "Overlay_GammaLockBar");
            lib.reserveVialEmpty   = GetSprite(coreMap, "ReserveVial_Empty");
            lib.reserveVialCharged = GetSprite(coreMap, "ReserveVial_Charged");
            lib.bubblePipEmpty     = GetSprite(coreMap, "BubblePip_Empty");
            lib.bubblePipActive    = GetSprite(coreMap, "BubblePip_Active");
            lib.plumbGyroDial      = GetSprite(coreMap, "Dial_PlumbGyro");
            lib.dreadPodBackground = GetSprite(coreMap, "Pod_DreadGauges");
            lib.arcLampBlackout    = GetSprite(coreMap, "ArcLamp_Blackout");
            lib.arcLampLowAmber    = GetSprite(coreMap, "ArcLamp_LowAmber");
            lib.arcLampHighUV      = GetSprite(coreMap, "ArcLamp_HighUV");
            lib.arcLampCritical    = GetSprite(coreMap, "ArcLamp_Critical");
            lib.arcLampSiphonJolt  = GetSprite(coreMap, "ArcLamp_SiphonJolt");

            EditorUtility.SetDirty(lib);
            return lib;
        }

        private static GameObject BuildHudPrefab(IsotopeHudSpriteLibrary lib)
        {
            EnsureFolderForAsset(HudPrefabPath);
            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Sprite knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            PlayerReferenceSO playerRef = AssetDatabase.LoadAssetAtPath<PlayerReferenceSO>(PlayerRefPath);

            GameObject root = new GameObject("IsotopeHUD");
            try
            {
                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;

                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                root.AddComponent<GraphicRaycaster>();

                IsotopeHudController controller = root.AddComponent<IsotopeHudController>();
                NucleusHudView nucleusView = root.AddComponent<NucleusHudView>();
                ConductivityMeterView conductivityView = root.AddComponent<ConductivityMeterView>();
                CoreDialView coreDialView = root.AddComponent<CoreDialView>();
                SurvivalDreadPodView survivalView = root.AddComponent<SurvivalDreadPodView>();

                // Full-screen analog overlays (strictly non-blocking)
                Image jitterFlash = CreateStretchOverlay(root.transform, "NuclearJitterAmberFlash", new Color(1f, 0.70f, 0.28f, 0f));
                Image critVignette = CreateStretchOverlay(root.transform, "CriticalCohesionVignette", new Color(1f, 0.16f, 0.43f, 0f));

                // Shakeable HUD Root (Nuclear Jitter & Tap the Glass)
                RectTransform shakeRoot = CreateFullRect(root.transform, "HUD_ShakeRoot");

                // =============================================================
                // 1. TOP-LEFT PRIMARY REACTOR CLUSTER
                // =============================================================
                RectTransform topLeft = CreateAnchoredPanel(shakeRoot, "TopLeft_ReactorCluster",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -30f), new Vector2(760f, 260f));

                // 1A. Subatomic Core Dial (134x134)
                Image coreDialImg = CreateImage(topLeft, "CoreDialImage", lib.coreNeutral,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(134f, 134f));

                // Radial 5.0s Field Purge shutter overlay (uses built-in circular Knob.psd so Image.Type.Filled works cleanly!)
                Image purgeRadial = CreateImage(coreDialImg.transform, "FieldPurgeRadialOverlay", knobSprite,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
                purgeRadial.color = new Color(1f, 0.68f, 0.24f, 0.55f);
                purgeRadial.type = Image.Type.Filled;
                purgeRadial.fillMethod = Image.FillMethod.Radial360;
                purgeRadial.fillOrigin = (int)Image.Origin360.Top;
                purgeRadial.fillClockwise = true;
                purgeRadial.gameObject.SetActive(false);

                Text purgeTimerTxt = CreateText(coreDialImg.transform, "FieldPurgeTimer", "5.0s", uiFont, 22,
                    new Color(1f, 0.90f, 0.62f, 1f), TextAnchor.MiddleCenter,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90f, 34f));
                purgeTimerTxt.gameObject.SetActive(false);

                // Cathode -2P+ and Alpha -15% badges (lower-right corner of 134x134 Core Dial)
                GameObject cathodeBadge = CreateBadge(coreDialImg.transform, "Cathode2xBadge", "-2P+", uiFont,
                    new Color(0.20f, 0.05f, 0.09f, 0.95f), new Color(1f, 0.45f, 0.60f, 1f),
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 10f), new Vector2(54f, 22f));
                cathodeBadge.SetActive(false);

                GameObject alphaBadge = CreateBadge(coreDialImg.transform, "AlphaArmorBadge", "-15%", uiFont,
                    new Color(0.20f, 0.10f, 0.04f, 0.95f), new Color(1f, 0.70f, 0.28f, 1f),
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 10f), new Vector2(54f, 22f));
                alphaBadge.SetActive(false);

                // Stamped Core Nameplate directly below Dial
                GameObject plateBg = CreateBadge(topLeft, "CoreNameplate", "NEUTRAL", uiFont,
                    new Color(0.11f, 0.09f, 0.07f, 0.92f), new Color(1f, 0.88f, 0.64f, 1f),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(67f, -150f), new Vector2(142f, 26f));
                Text coreNameplateTxt = plateBg.GetComponentInChildren<Text>();

                // Isotope-Chamber Plasma Bubble Pips (3 max, hidden unless Isotope-Chamber active)
                RectTransform bubblesRoot = CreateAnchoredPanel(topLeft, "PlasmaBubblePips",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -172f), new Vector2(114f, 38f));
                Image[] bubblePips = new Image[3];
                for (int b = 0; b < 3; b++)
                {
                    bubblePips[b] = CreateImage(bubblesRoot, $"BubblePip_{b}", lib.bubblePipEmpty,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(b * 36f, 0f), new Vector2(34f, 68f));
                    bubblePips[b].preserveAspect = true;
                }
                bubblesRoot.gameObject.SetActive(false);

                // 1B. THE NUCLEUS (Auto-sizing HorizontalLayoutGroup for 5-10 Protons + Fusion Status / Gamma Lock-Bar beside it!)
                RectTransform nucleusRow = CreateAnchoredPanel(topLeft, "NucleusRow",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(148f, -4f), new Vector2(900f, 72f));
                HorizontalLayoutGroup rowLayout = nucleusRow.gameObject.AddComponent<HorizontalLayoutGroup>();
                rowLayout.spacing = 12f;
                rowLayout.childAlignment = TextAnchor.MiddleLeft;
                rowLayout.childControlWidth = false;
                rowLayout.childControlHeight = false;
                rowLayout.childForceExpandWidth = false;
                rowLayout.childForceExpandHeight = false;

                RectTransform nucleusRack = CreateAnchoredPanel(nucleusRow, "NucleusRack",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(340f, 72f));
                Image rackBg = nucleusRack.gameObject.AddComponent<Image>();
                rackBg.color = new Color(0.10f, 0.12f, 0.14f, 0.82f);
                rackBg.raycastTarget = false;
                HorizontalLayoutGroup rackLayout = nucleusRack.gameObject.AddComponent<HorizontalLayoutGroup>();
                rackLayout.padding = new RectOffset(8, 8, 6, 6);
                rackLayout.spacing = 4f;
                rackLayout.childAlignment = TextAnchor.MiddleLeft;
                rackLayout.childControlWidth = false;
                rackLayout.childControlHeight = false;
                rackLayout.childForceExpandWidth = false;
                rackLayout.childForceExpandHeight = false;
                ContentSizeFitter rackFitter = nucleusRack.gameObject.AddComponent<ContentSizeFitter>();
                rackFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                rackFitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

                Image[] protonSlots = new Image[PlayerHealth.AbsoluteMaxProtons];
                for (int i = 0; i < protonSlots.Length; i++)
                {
                    protonSlots[i] = CreateImage(nucleusRack, $"ProtonSlot_{i}", lib.protonActive,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
                    protonSlots[i].gameObject.SetActive(i < 5);
                }

                Image ghostProton = CreateImage(nucleusRack, "DriftGhostProton", lib.protonActive,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58f, 58f));
                ghostProton.gameObject.SetActive(false);

                // Calibrated Lattice is reparented directly onto the outermost active Proton slot by NucleusHudView
                Image latticeOverlay = CreateImage(protonSlots[0].transform, "CalibratedLatticeOverlay", lib.protonCalibratedLattice,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 70f));
                latticeOverlay.gameObject.SetActive(false);

                // Fusion Status Pill & Gamma Iron Lock-Bar automatically flow beside NucleusRack (scales cleanly 5->10 P+!)
                GameObject fusionPill = CreateBadge(nucleusRow, "FusionStatusPill", "FUSION [Q] 33%", uiFont,
                    new Color(0.06f, 0.11f, 0.15f, 0.92f), new Color(0.80f, 0.97f, 1f, 1f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(154f, 34f));
                Text fusionLabelTxt = fusionPill.GetComponentInChildren<Text>();
                Image fusionLed = CreateImage(fusionPill.transform, "FusionLED", knobSprite,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(10f, 10f));
                fusionLed.color = new Color(0f, 0.90f, 1f, 1f);

                Image gammaLockBar = CreateImage(nucleusRow, "GammaLockBar", lib.gammaLockBar,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 64f));
                gammaLockBar.preserveAspect = true;
                gammaLockBar.gameObject.SetActive(false);

                // 1C. CONDUCTIVITY METER (Vacuum-Tube Ion Bar + Anchor-Driven Fill + Auto-Flow Reserve Vials & % Readout)
                RectTransform ionGroup = CreateAnchoredPanel(topLeft, "ConductivityCluster",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(142f, -60f), new Vector2(580f, 185f));

                RectTransform ionRow = CreateAnchoredPanel(ionGroup, "ConductivityRow",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(580f, 188f));
                HorizontalLayoutGroup ionRowLayout = ionRow.gameObject.AddComponent<HorizontalLayoutGroup>();
                ionRowLayout.spacing = 6f;
                ionRowLayout.childAlignment = TextAnchor.MiddleLeft;
                ionRowLayout.childControlWidth = false;
                ionRowLayout.childControlHeight = false;
                ionRowLayout.childForceExpandWidth = false;
                ionRowLayout.childForceExpandHeight = false;

                Image ionTubeImg = CreateImage(ionRow, "ConductivityTubeImage", lib.ionAddFrames[0],
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(376f, 188f));

                // Anchor-driven live fill track (no null-sprite Image.Type.Filled issue!)
                RectTransform liveFillTrack = CreateAnchoredPanel(ionTubeImg.transform, "LiveFillTrack",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(280f, 54f));
                Image liveFill = CreateImage(liveFillTrack, "LiveFillOverlay", null,
                    Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                liveFill.color = new Color(0f, 0.85f, 1f, 0.24f);

                Image ionNeedleImg = CreateImage(ionTubeImg.transform, "IonNeedle", null,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(3f, 64f));
                ionNeedleImg.color = new Color(1f, 0.90f, 0.68f, 0.95f);

                // Reserve Capacitor Vials (2 max, automatically collapse when disabled so Ion % stays tucked neatly!)
                Image[] reserveVials = new Image[2];
                for (int r = 0; r < 2; r++)
                {
                    reserveVials[r] = CreateImage(ionRow, $"ReserveVial_{r}", lib.reserveVialEmpty,
                        new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 72f));
                    reserveVials[r].preserveAspect = true;
                }

                // Ion % Stamped Readout (flows cleanly beside tube or vials!)
                GameObject ionPctBadge = CreateBadge(ionRow, "IonPercentBadge", "0%", uiFont,
                    new Color(0.08f, 0.11f, 0.14f, 0.94f), new Color(0.84f, 0.98f, 1f, 1f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(64f, 32f));
                Text ionPctTxt = ionPctBadge.GetComponentInChildren<Text>();

                // Excited State Banner below tube (zero overlap!)
                GameObject excitedBanner = CreateBadge(ionGroup, "ExcitedBanner", "EXCITED +10% SPD/JMP • LEAKING", uiFont,
                    new Color(0.03f, 0.14f, 0.19f, 0.92f), new Color(0.65f, 0.97f, 1f, 1f),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(166f, -162f), new Vector2(310f, 26f));
                excitedBanner.SetActive(false);

                // =============================================================
                // 2. BOTTOM-LEFT SURVIVAL & DREAD POD
                // =============================================================
                RectTransform bottomLeft = CreateAnchoredPanel(shakeRoot, "BottomLeft_SurvivalDreadPod",
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 26f), new Vector2(540f, 170f));

                Image lampBatteryImg = CreateImage(bottomLeft, "ArcLampBattery", lib.arcLampLowAmber,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, -20f), new Vector2(174f, 174f));
                lampBatteryImg.preserveAspect = true;

                Text lampReadoutTxt = CreateText(bottomLeft, "ArcLampReadout", "ARC:LOW 100%", uiFont, 13,
                    new Color(1f, 0.78f, 0.44f, 1f), TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(8f, 118f), new Vector2(124f, 22f));

                Image[] spoolPips = new Image[3];
                for (int s = 0; s < 3; s++)
                {
                    spoolPips[s] = CreateImage(bottomLeft, $"DryCellSpool_{s}", knobSprite,
                        new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(138f + s * 12f, 125f), new Vector2(8f, 8f));
                    spoolPips[s].color = new Color(1f, 0.70f, 0.28f, 1f);
                }

                // Dual-Signature Dread Pod (needle-less face) + Live Rotating Brass Needles
                Image dreadPodBg = CreateImage(bottomLeft, "DreadPodBg", lib.dreadPodBackground,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(188f, -14f), new Vector2(186f, 186f));
                dreadPodBg.preserveAspect = true;

                RectTransform dbNeedle = CreateNeedle(dreadPodBg.transform, "AcousticNeedle", new Vector2(-37f, -11f), new Vector2(3f, 22f), new Color(1f, 0.88f, 0.65f, 1f));
                RectTransform emNeedle = CreateNeedle(dreadPodBg.transform, "EmNeedle", new Vector2(37f, -11f), new Vector2(3f, 22f), new Color(0.65f, 0.96f, 1f, 1f));

                GameObject stealthBadge = CreateBadge(bottomLeft, "IdleChokeBadge", "IDLE-CHOKE (5 dB)", uiFont,
                    new Color(0.05f, 0.16f, 0.10f, 0.92f), new Color(0.29f, 1f, 0.54f, 1f),
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(455f, 24f), new Vector2(148f, 26f));
                stealthBadge.SetActive(false);

                // =============================================================
                // 3. TOP-RIGHT CONTEXTUAL INSTRUMENTS
                // =============================================================
                RectTransform topRight = CreateAnchoredPanel(shakeRoot, "TopRight_ContextualInstruments",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -30f), new Vector2(300f, 320f));

                GameObject chronoRoot = CreateBadge(topRight, "ChronometerPod", "00:00.0 | 0 P-", uiFont,
                    new Color(0.11f, 0.10f, 0.08f, 0.90f), new Color(0.94f, 0.85f, 0.66f, 1f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-100f, -16f), new Vector2(200f, 28f));
                Text chronoTxt = chronoRoot.GetComponentInChildren<Text>();
                chronoRoot.SetActive(false);

                GameObject scrubberRoot = CreateBadge(topRight, "ScrubberPod", "D2O SCRUBBER 0% [R]", uiFont,
                    new Color(0.09f, 0.13f, 0.12f, 0.92f), new Color(1f, 0.70f, 0.28f, 1f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-105f, -54f), new Vector2(210f, 30f));
                Text scrubberTxt = scrubberRoot.GetComponentInChildren<Text>();
                scrubberRoot.SetActive(false);

                RectTransform plumbRoot = CreateAnchoredPanel(topRight, "PlumbGyroPod",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -76f), new Vector2(210f, 96f));
                Image plumbImg = CreateImage(plumbRoot, "PlumbGyroDial", lib.plumbGyroDial,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
                // Rotating brass plumb arm + glowing violet bob (centered pivot so 0 deg = down, 180 deg = ceiling!)
                RectTransform plumbPivot = CreateAnchoredPanel(plumbImg.transform, "PlumbPivot",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 52f));
                Image plumbRod = CreateImage(plumbPivot, "PlumbRod", null,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 44f));
                plumbRod.color = new Color(0.88f, 0.74f, 0.52f, 1f);
                Image plumbBob = CreateImage(plumbPivot, "PlumbBob", knobSprite,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(12f, 12f));
                plumbBob.color = new Color(0.68f, 0.44f, 1f, 1f);
                Text plumbTxt = CreateText(plumbRoot, "PlumbText", "1.0G DOWN", uiFont, 15,
                    new Color(0.84f, 0.72f, 1f, 1f), TextAnchor.MiddleRight,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-100f, 0f), new Vector2(110f, 28f));
                plumbRoot.gameObject.SetActive(false);

                GameObject tapeRoot = CreateBadge(topRight, "TapeDeckPod", "LOG 8-00 // DR. ARIS THORNE", uiFont,
                    new Color(0.08f, 0.11f, 0.09f, 0.92f), new Color(0.29f, 1f, 0.54f, 1f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-125f, -196f), new Vector2(250f, 32f));
                Text tapeTxt = tapeRoot.GetComponentInChildren<Text>();
                tapeRoot.SetActive(false);

                GameObject driftBanner = CreateBadge(topRight, "DriftPromptBanner", "RESONANCE DRIFT • [V] TAP GLASS", uiFont,
                    new Color(0.16f, 0.07f, 0.24f, 0.94f), new Color(0.89f, 0.80f, 1f, 1f),
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-135f, -238f), new Vector2(270f, 30f));
                driftBanner.SetActive(false);

                // =============================================================
                // 4. WIRE ALL SERIALIZED COMPONENT REFERENCES
                // =============================================================
                nucleusView.ConfigureReferences(lib, protonSlots, latticeOverlay, ghostProton, gammaLockBar, fusionPill, fusionLed, fusionLabelTxt);
                conductivityView.ConfigureReferences(lib, ionTubeImg, liveFill, ionNeedleImg.rectTransform, reserveVials, ionPctTxt, excitedBanner);
                coreDialView.ConfigureReferences(lib, coreDialImg, coreNameplateTxt, cathodeBadge, alphaBadge, purgeRadial, purgeTimerTxt, bubblesRoot.gameObject, bubblePips);
                survivalView.ConfigureReferences(lib, lampBatteryImg, lampReadoutTxt, spoolPips, dreadPodBg, dbNeedle, emNeedle, stealthBadge,
                    scrubberRoot, scrubberTxt, plumbRoot.gameObject, plumbImg, plumbPivot, plumbTxt, tapeRoot, tapeTxt, chronoRoot, chronoTxt, driftBanner);
                controller.ConfigureReferences(playerRef, nucleusView, conductivityView, coreDialView, survivalView, shakeRoot, jitterFlash, critVignette);

                return PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Dictionary<string, Sprite> LoadSpritesByName(string textureAssetPath)
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(textureAssetPath);
            if (all == null)
                return dict;

            foreach (UnityEngine.Object obj in all)
            {
                if (obj is Sprite sp)
                    dict[sp.name] = sp;
            }
            return dict;
        }

        private static Sprite GetSprite(Dictionary<string, Sprite> map, string name)
        {
            if (map.TryGetValue(name, out Sprite sp))
                return sp;
            Debug.LogWarning($"[IsotopeHudPrefabBuilder] Missing sliced sprite '{name}'.");
            return null;
        }

        private static RectTransform CreateFullRect(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static Image CreateStretchOverlay(Transform parent, string name, Color color)
        {
            RectTransform rt = CreateFullRect(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform CreateAnchoredPanel(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image CreateImage(
            Transform parent, string name, Sprite sprite,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size)
        {
            RectTransform rt = CreateAnchoredPanel(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        private static Text CreateText(
            Transform parent, string name, string content, Font font, int fontSize, Color color, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            RectTransform rt = CreateAnchoredPanel(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
            Text txt = rt.gameObject.AddComponent<Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }

        private static GameObject CreateBadge(
            Transform parent, string name, string label, Font font, Color bgColor, Color textColor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            RectTransform rt = CreateAnchoredPanel(parent, name,
                anchorMin, anchorMax, new Vector2(0.5f, 0.5f), pos, size);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.color = bgColor;
            bg.raycastTarget = false;

            CreateText(rt, "Label", label, font, 14, textColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return rt.gameObject;
        }

        private static RectTransform CreateNeedle(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Color color)
        {
            RectTransform rt = CreateAnchoredPanel(parent, name,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), anchoredPos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private static void EnsureFolderForAsset(string assetPath)
        {
            string dir = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            if (string.IsNullOrEmpty(dir) || AssetDatabase.IsValidFolder(dir))
                return;

            string[] parts = dir.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
