using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>
/// Slices Zone 1 4-frame enemy sprite sheets via Unity 6 ISpriteEditorDataProvider (64 PPU)
/// and builds canonical Zone 1 ScriptableObject configs and prefabs in
/// Assets/Configs/Enemies/Zone1/ and Assets/Prefabs/Enemies/Zone1/.
/// </summary>
public static class Zone1EnemyPrefabBuilder
{
    const string ConfigRoot = "Assets/Configs/Enemies/Zone1";
    const string PrefabRoot = "Assets/Prefabs/Enemies/Zone1";
    const string PlayerRefPath = "Assets/Configs/PlayerReference.asset";
    const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
    const string HitFlashMatPath = "Assets/Materials/HitFlash.mat";

    const string SlagHuskSheetPath = "Assets/Sprites/Enemies/SlagHusk/SlagHusk_Sheet.png";
    const string RebarAmalgamSheetPath = "Assets/Sprites/Enemies/RebarAmalgam/RebarAmalgam_Sheet.png";
    const string MidgeSwarmSheetPath = "Assets/Sprites/Enemies/CherenkovMidgeSwarm/CherenkovMidgeSwarm_Sheet.png";
    const string IonizingPuddleSpritePath = "Assets/Sprites/Enemies/SlagHusk/IonizingPuddle_Sprite.png";
    const string RebarShockwaveSpritePath = "Assets/Sprites/Enemies/RebarAmalgam/RebarShockwave_Sprite.png";

    static readonly Color AmberLymphColor = new Color(0.910f, 0.604f, 0.235f, 1f);   // #E89A3C
    static readonly Color MoltenOrangeColor = new Color(1.000f, 0.471f, 0.157f, 1f); // #FF7828
    static readonly Color CherenkovCyanColor = new Color(0.231f, 0.941f, 1.000f, 1f); // #3BF0FF

    [MenuItem("Isotope/Build Zone 1 Enemy Prefabs")]
    public static void BuildAll()
    {
        EnsureFolder(ConfigRoot);
        EnsureFolder(PrefabRoot);

        // Slice all enemy sheets and hazard sprites at 64 PPU first
        Sprite[] slagFrames = ConfigureAndSliceEnemySheet(SlagHuskSheetPath, 96, 96, 4, 64f);
        Sprite[] rebarFrames = ConfigureAndSliceEnemySheet(RebarAmalgamSheetPath, 160, 160, 4, 64f);
        Sprite[] midgeFrames = ConfigureAndSliceEnemySheet(MidgeSwarmSheetPath, 96, 96, 4, 64f);
        Sprite puddleSprite = ConfigureSingleSprite(IonizingPuddleSpritePath, 64f);
        Sprite shockwaveSprite = ConfigureSingleSprite(RebarShockwaveSpritePath, 64f);

        PlayerReferenceSO playerRef = AssetDatabase.LoadAssetAtPath<PlayerReferenceSO>(PlayerRefPath);
        Material hitFlashMat = AssetDatabase.LoadAssetAtPath<Material>(HitFlashMatPath);
        Material urpLitSpriteMat = ResolveUrpLitSpriteMaterial();

        LayerMask groundMask = LayerMask.GetMask("Ground", "Default");
        LayerMask blockerMask = LayerMask.GetMask("Ground");

        // Supporting hazard prefabs (using bespoke painted sprites, zero 1x1 white placeholders)
        IonizingPuddle puddlePrefab = BuildIonizingPuddlePrefab(puddleSprite, urpLitSpriteMat);
        RebarShockwave shockwavePrefab = BuildRebarShockwavePrefab(shockwaveSprite, urpLitSpriteMat);

        BuildSlagHusk(playerRef, groundMask, blockerMask, puddlePrefab, slagFrames, urpLitSpriteMat, hitFlashMat);
        BuildRebarAmalgam(playerRef, groundMask, blockerMask, shockwavePrefab, rebarFrames, urpLitSpriteMat, hitFlashMat);
        BuildCherenkovMidgeSwarm(playerRef, blockerMask, midgeFrames, urpLitSpriteMat, hitFlashMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Zone1EnemyPrefabBuilder] Sliced 64-PPU sprite sheets and built Zone 1 configs & prefabs successfully.");
    }

    /// <summary>
    /// Configures a horizontal multi-frame sprite sheet at 64 PPU and slices exact frameCount rects
    /// with center pivot (0.5, 0.5) using Unity 6's ISpriteEditorDataProvider API.
    /// </summary>
    public static Sprite[] ConfigureAndSliceEnemySheet(
        string assetPath,
        int frameWidth,
        int frameHeight,
        int frameCount,
        float ppu = 64f)
    {
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"[Zone1EnemyPrefabBuilder] Could not get TextureImporter at '{assetPath}'.");
            return Array.Empty<Sprite>();
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = ppu;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (dataProvider != null)
        {
            dataProvider.InitSpriteEditorDataProvider();

            SpriteRect[] existingRects = dataProvider.GetSpriteRects();
            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            var rects = new SpriteRect[frameCount];

            for (int i = 0; i < frameCount; i++)
            {
                string sliceName = $"{baseName}_{i}";
                GUID spriteGuid = GUID.Generate();

                if (existingRects != null)
                {
                    for (int e = 0; e < existingRects.Length; e++)
                    {
                        if (existingRects[e].name == sliceName)
                        {
                            spriteGuid = existingRects[e].spriteID;
                            break;
                        }
                    }
                }

                rects[i] = new SpriteRect
                {
                    name = sliceName,
                    spriteID = spriteGuid,
                    rect = new Rect(i * frameWidth, 0f, frameWidth, frameHeight),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2(0.5f, 0.5f),
                    border = Vector4.zero
                };
            }

            dataProvider.SetSpriteRects(rects);

            var nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                var existingPairs = new List<SpriteNameFileIdPair>(nameFileIdProvider.GetNameFileIdPairs());
                var updatedPairs = new List<SpriteNameFileIdPair>(frameCount);

                for (int i = 0; i < frameCount; i++)
                {
                    SpriteNameFileIdPair match = null;
                    for (int p = 0; p < existingPairs.Count; p++)
                    {
                        if (existingPairs[p].name == rects[i].name)
                        {
                            match = existingPairs[p];
                            break;
                        }
                    }

                    if (match != null)
                    {
                        match.SetFileGUID(rects[i].spriteID);
                        updatedPairs.Add(match);
                    }
                    else
                    {
                        updatedPairs.Add(new SpriteNameFileIdPair(rects[i].name, rects[i].spriteID));
                    }
                }

                nameFileIdProvider.SetNameFileIdPairs(updatedPairs);
            }

            dataProvider.Apply();
        }

        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();

        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        var sprites = new List<Sprite>(frameCount);
        foreach (Object obj in subAssets)
        {
            if (obj is Sprite s)
                sprites.Add(s);
        }

        sprites.Sort((a, b) => a.rect.x.CompareTo(b.rect.x));
        return sprites.ToArray();
    }

    static Sprite ConfigureSingleSprite(string assetPath, float ppu = 64f)
    {
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            importer.SetTextureSettings(settings);

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    static void BuildSlagHusk(
        PlayerReferenceSO playerRef,
        LayerMask groundMask,
        LayerMask blockerMask,
        IonizingPuddle puddlePrefab,
        Sprite[] frames,
        Material litMat,
        Material hitFlashMat)
    {
        var combat = CreateOrLoadAsset<EnemyCombatConfig>($"{ConfigRoot}/SlagHusk_CombatConfig.asset");
        combat.maxHealth = 3f;
        combat.knockbackForceToPlayer = 14f;
        combat.knockbackResistance = 0.1f;
        combat.hitFlashDuration = 0.1f;
        EditorUtility.SetDirty(combat);

        var move = CreateOrLoadAsset<EnemyMovementConfig>($"{ConfigRoot}/SlagHusk_MovementConfig.asset");
        move.moveSpeed = 3.6f;
        move.patrolSpeedMultiplier = 0.5f;
        move.retreatSpeedMultiplier = 0.75f;
        move.flipDeadzone = 0.35f;
        move.groundCheckDistance = 0.55f;
        move.patrolWaitTime = 1.5f;
        move.minRigidbodyMass = 100f;
        EditorUtility.SetDirty(move);

        var perception = CreateOrLoadAsset<EnemyPerceptionConfig>($"{ConfigRoot}/SlagHusk_PerceptionConfig.asset");
        perception.detectionRadius = 9f;
        perception.attackRadius = 2.4f;
        perception.hearingRadius = 3.5f;
        perception.visionAngle = 140f;
        perception.memoryDuration = 2f;
        perception.retreatDistance = 0f;
        perception.visionBlockers = blockerMask;
        EditorUtility.SetDirty(perception);

        var root = new GameObject("SlagHusk");
        root.tag = "SmallEnemy";
        try
        {
            var sr = root.AddComponent<SpriteRenderer>();
            if (frames != null && frames.Length > 0)
                sr.sprite = frames[0];
            sr.color = Color.white;
            sr.sortingOrder = 4;
            if (litMat != null)
                sr.sharedMaterial = litMat;

            var rb = root.AddComponent<Rigidbody2D>();
            rb.mass = 100f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // 96x96 @ 64 PPU -> [-0.75, +0.75]. Sprite feet at y_img=91 -> y_local = -0.6875f.
            // offset.y (-0.1275) - size.y*0.5 (0.56) = -0.6875f (stands flush on Ground layer 6!)
            var col = root.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.88f, 1.12f);
            col.offset = new Vector2(0f, -0.1275f);

            root.AddComponent<Animator>();
            root.AddComponent<EnemyHealth>();
            root.AddComponent<EnemyPerception>();
            root.AddComponent<EnemyGroundMovement>();
            root.AddComponent<EnemyAnimatorBridge>();

            var hitFeedback = root.AddComponent<EnemyHitFeedback>();
            AssignHitFlashMaterial(hitFeedback, hitFlashMat);

            var sheetAnim = root.AddComponent<EnemySpriteSheetAnimator>();
            sheetAnim.ConfigureBindings(
                sr,
                frames,
                moveFrameRate: 8.5f,
                alternateIdle: false,
                windupIdx: 1,
                attackIdx: 2,
                recoveryIdx: 3,
                idleBreathing: true);

            var ionYield = root.AddComponent<IonYieldOnDeath>();
            ionYield.ApplyBindings(8f, playerRef);

            Transform eyePoint = CreateChild(root.transform, "EyePoint", new Vector3(0.15f, 0.22f, 0f));
            Transform groundCheck = CreateChild(root.transform, "GroundCheck", new Vector3(0.50f, -0.50f, 0f));
            Light2D lymphLight = CreateEnemyPointLight(
                root.transform,
                "AmberLymphLight2D",
                new Vector3(0.18f, 0.08f, 0f),
                AmberLymphColor,
                intensity: 0.55f,
                outerRadius: 2.4f,
                innerRadius: 0.3f);

            var controller = root.AddComponent<SlagHuskController>();
            controller.ApplyConfigBindings(
                move,
                combat,
                perception,
                playerRef,
                eyePoint,
                groundCheck,
                groundMask,
                blockerMask,
                sheetAnim,
                lymphLight);

            var so = new SerializedObject(controller);
            so.FindProperty("ionizingPuddlePrefab").objectReferenceValue = puddlePrefab;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/SlagHusk.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void BuildRebarAmalgam(
        PlayerReferenceSO playerRef,
        LayerMask groundMask,
        LayerMask blockerMask,
        RebarShockwave shockwavePrefab,
        Sprite[] frames,
        Material litMat,
        Material hitFlashMat)
    {
        var combat = CreateOrLoadAsset<EnemyCombatConfig>($"{ConfigRoot}/RebarAmalgam_CombatConfig.asset");
        combat.maxHealth = 8f;
        combat.knockbackForceToPlayer = 20f;
        combat.knockbackResistance = 0.75f;
        combat.hitFlashDuration = 0.1f;
        EditorUtility.SetDirty(combat);

        var move = CreateOrLoadAsset<EnemyMovementConfig>($"{ConfigRoot}/RebarAmalgam_MovementConfig.asset");
        move.moveSpeed = 1.65f;
        move.patrolSpeedMultiplier = 0.5f;
        move.retreatSpeedMultiplier = 0.6f;
        move.flipDeadzone = 0.5f;
        move.groundCheckDistance = 0.65f;
        move.patrolWaitTime = 2f;
        move.minRigidbodyMass = 250f;
        EditorUtility.SetDirty(move);

        var perception = CreateOrLoadAsset<EnemyPerceptionConfig>($"{ConfigRoot}/RebarAmalgam_PerceptionConfig.asset");
        perception.detectionRadius = 10f;
        perception.attackRadius = 2.2f;
        perception.hearingRadius = 3.5f;
        perception.visionAngle = 120f;
        perception.memoryDuration = 2.5f;
        perception.retreatDistance = 0f;
        perception.visionBlockers = blockerMask;
        EditorUtility.SetDirty(perception);

        var root = new GameObject("RebarAmalgam");
        root.tag = "SmallEnemy";
        try
        {
            var sr = root.AddComponent<SpriteRenderer>();
            if (frames != null && frames.Length > 0)
                sr.sprite = frames[0];
            sr.color = Color.white;
            sr.sortingOrder = 4;
            if (litMat != null)
                sr.sharedMaterial = litMat;

            var rb = root.AddComponent<Rigidbody2D>();
            rb.mass = 250f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // 160x160 @ 64 PPU -> [-1.25, +1.25]. Foundry boots at y_img=153 -> y_local = -1.15625f.
            // offset.y (-0.10625) - size.y*0.5 (1.05) = -1.15625f (stands flush on Ground layer 6!)
            var col = root.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.28f, 2.10f);
            col.offset = new Vector2(0.04f, -0.10625f);

            root.AddComponent<Animator>();
            root.AddComponent<EnemyHealth>();
            root.AddComponent<EnemyPerception>();
            root.AddComponent<EnemyGroundMovement>();
            root.AddComponent<EnemyAnimatorBridge>();

            var hitFeedback = root.AddComponent<EnemyHitFeedback>();
            AssignHitFlashMaterial(hitFeedback, hitFlashMat);

            var sheetAnim = root.AddComponent<EnemySpriteSheetAnimator>();
            sheetAnim.ConfigureBindings(
                sr,
                frames,
                moveFrameRate: 5.0f,
                alternateIdle: false,
                windupIdx: 2,
                attackIdx: 3,
                recoveryIdx: 3,
                idleBreathing: true);

            var ionYield = root.AddComponent<IonYieldOnDeath>();
            ionYield.ApplyBindings(22f, playerRef);

            Transform eyePoint = CreateChild(root.transform, "EyePoint", new Vector3(0.12f, 0.68f, 0f));
            Transform groundCheck = CreateChild(root.transform, "GroundCheck", new Vector3(0.74f, -0.90f, 0f));
            Transform slamOrigin = CreateChild(root.transform, "SlamOrigin", new Vector3(0.88f, -0.72f, 0f));
            Light2D moltenLight = CreateEnemyPointLight(
                root.transform,
                "MoltenRebarLight2D",
                new Vector3(0.15f, 0.15f, 0f),
                MoltenOrangeColor,
                intensity: 0.35f,
                outerRadius: 3.6f,
                innerRadius: 0.4f);

            var controller = root.AddComponent<RebarAmalgamController>();
            controller.ApplyConfigBindings(
                move,
                combat,
                perception,
                playerRef,
                eyePoint,
                groundCheck,
                groundMask,
                blockerMask,
                slamOrigin,
                sheetAnim,
                moltenLight);

            var so = new SerializedObject(controller);
            so.FindProperty("shockwavePrefab").objectReferenceValue = shockwavePrefab;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/RebarAmalgam.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void BuildCherenkovMidgeSwarm(
        PlayerReferenceSO playerRef,
        LayerMask blockerMask,
        Sprite[] frames,
        Material litMat,
        Material hitFlashMat)
    {
        var combat = CreateOrLoadAsset<EnemyCombatConfig>($"{ConfigRoot}/CherenkovMidgeSwarm_CombatConfig.asset");
        combat.maxHealth = 2.5f;
        combat.knockbackForceToPlayer = 0f;
        combat.knockbackResistance = 0f;
        combat.hitFlashDuration = 0.08f;
        EditorUtility.SetDirty(combat);

        var move = CreateOrLoadAsset<EnemyMovementConfig>($"{ConfigRoot}/CherenkovMidgeSwarm_MovementConfig.asset");
        move.moveSpeed = 3.2f;
        move.patrolSpeedMultiplier = 0.5f;
        move.retreatSpeedMultiplier = 0.8f;
        move.flipDeadzone = 0.2f;
        move.groundCheckDistance = 0f;
        move.patrolWaitTime = 0f;
        move.minRigidbodyMass = 10f;
        EditorUtility.SetDirty(move);

        var perception = CreateOrLoadAsset<EnemyPerceptionConfig>($"{ConfigRoot}/CherenkovMidgeSwarm_PerceptionConfig.asset");
        perception.detectionRadius = 11f;
        perception.attackRadius = 6.5f;
        perception.hearingRadius = 4f;
        perception.visionAngle = 360f;
        perception.memoryDuration = 2.5f;
        perception.retreatDistance = 0f;
        perception.visionBlockers = blockerMask;
        EditorUtility.SetDirty(perception);

        var root = new GameObject("CherenkovMidgeSwarm");
        root.tag = "SmallEnemy";
        try
        {
            var sr = root.AddComponent<SpriteRenderer>();
            if (frames != null && frames.Length > 0)
                sr.sprite = frames[0];
            sr.color = Color.white;
            sr.sortingOrder = 4;
            if (litMat != null)
                sr.sharedMaterial = litMat;

            var rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.mass = 10f;
            rb.freezeRotation = true;

            var col = root.AddComponent<CircleCollider2D>();
            col.radius = 0.55f;
            col.offset = Vector2.zero;
            col.isTrigger = true;

            root.AddComponent<Animator>();
            root.AddComponent<EnemyHealth>();
            root.AddComponent<EnemyPerception>();
            root.AddComponent<EnemyAnimatorBridge>();

            var hitFeedback = root.AddComponent<EnemyHitFeedback>();
            AssignHitFlashMaterial(hitFeedback, hitFlashMat);

            var sheetAnim = root.AddComponent<EnemySpriteSheetAnimator>();
            sheetAnim.ConfigureBindings(
                sr,
                frames,
                moveFrameRate: 9.0f,
                alternateIdle: true,
                windupIdx: 2,
                attackIdx: 3,
                recoveryIdx: 0,
                idleBreathing: true);

            var ionYield = root.AddComponent<IonYieldOnDeath>();
            ionYield.ApplyBindings(12f, playerRef);

            Transform eyePoint = CreateChild(root.transform, "EyePoint", Vector3.zero);
            Light2D cherenkovLight = CreateEnemyPointLight(
                root.transform,
                "CherenkovCoreLight2D",
                Vector3.zero,
                CherenkovCyanColor,
                intensity: 0.85f,
                outerRadius: 3.0f,
                innerRadius: 0.35f);

            var controller = root.AddComponent<CherenkovMidgeSwarmController>();
            controller.ApplyConfigBindings(
                move,
                combat,
                perception,
                playerRef,
                eyePoint,
                blockerMask,
                sheetAnim,
                cherenkovLight);

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/CherenkovMidgeSwarm.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static IonizingPuddle BuildIonizingPuddlePrefab(Sprite puddleSprite, Material litMat)
    {
        var go = new GameObject("IonizingPuddle");
        try
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = puddleSprite;
            sr.color = new Color(1f, 1f, 1f, 0.92f);
            sr.sortingOrder = -1;
            if (litMat != null)
                sr.sharedMaterial = litMat;

            // Matches 128x32 @ 64 PPU (2.0 x 0.5 world units) flat pool footprint
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.75f, 0.34f);
            col.offset = new Vector2(0f, -0.06f);

            Light2D light = CreateEnemyPointLight(
                go.transform,
                "PuddleGlowLight2D",
                new Vector3(0f, 0.05f, 0f),
                AmberLymphColor,
                intensity: 0.6f,
                outerRadius: 2.2f,
                innerRadius: 0.25f);

            var puddle = go.AddComponent<IonizingPuddle>();
            var so = new SerializedObject(puddle);
            so.FindProperty("puddleRenderer").objectReferenceValue = sr;
            so.FindProperty("puddleLight").objectReferenceValue = light;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabRoot}/IonizingPuddle.prefab");
            return prefab != null ? prefab.GetComponent<IonizingPuddle>() : null;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static RebarShockwave BuildRebarShockwavePrefab(Sprite shockwaveSprite, Material litMat)
    {
        var go = new GameObject("RebarShockwave");
        try
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = shockwaveSprite;
            sr.color = Color.white;
            sr.sortingOrder = 1;
            if (litMat != null)
                sr.sharedMaterial = litMat;

            // Matches 96x64 @ 64 PPU (1.5 x 1.0 world units) shockwave crest
            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.12f, 0.72f);
            col.offset = new Vector2(0.08f, -0.06f);

            CreateEnemyPointLight(
                go.transform,
                "ShockwaveLight2D",
                new Vector3(0.15f, -0.15f, 0f),
                MoltenOrangeColor,
                intensity: 0.85f,
                outerRadius: 2.0f,
                innerRadius: 0.25f);

            go.AddComponent<RebarShockwave>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabRoot}/RebarShockwave.prefab");
            return prefab != null ? prefab.GetComponent<RebarShockwave>() : null;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static Light2D CreateEnemyPointLight(
        Transform parent,
        string name,
        Vector3 localPos,
        Color color,
        float intensity,
        float outerRadius,
        float innerRadius)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightOuterRadius = outerRadius;
        light.pointLightInnerRadius = innerRadius;
        light.falloffIntensity = 0.55f;
        return light;
    }

    static void AssignHitFlashMaterial(EnemyHitFeedback hitFeedback, Material hitFlashMat)
    {
        if (hitFeedback == null || hitFlashMat == null)
            return;

        var so = new SerializedObject(hitFeedback);
        SerializedProperty prop = so.FindProperty("hitFlashMaterial");
        if (prop != null)
        {
            prop.objectReferenceValue = hitFlashMat;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static Material ResolveUrpLitSpriteMaterial()
    {
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab != null)
        {
            var playerSr = playerPrefab.GetComponent<SpriteRenderer>();
            if (playerSr != null && playerSr.sharedMaterial != null)
                return playerSr.sharedMaterial;
        }
        return null;
    }

    static T CreateOrLoadAsset<T>(string assetPath) where T : ScriptableObject
    {
        T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (existing != null)
            return existing;

        T created = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(created, assetPath);
        return created;
    }

    static Transform CreateChild(Transform parent, string name, Vector3 localPos)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = localPos;
        return child.transform;
    }

    static void EnsureFolder(string assetFolderPath)
    {
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetFolderPath);
        if (!Directory.Exists(fullPath))
            Directory.CreateDirectory(fullPath);
    }
}
