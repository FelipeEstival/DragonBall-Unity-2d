#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using DragonBall.Combat;
using DragonBall.Core;
using DragonBall.Enemy;
using DragonBall.Player;
using DragonBall.UI;

namespace DragonBall.EditorTools
{
    /// <summary>
    /// Utilitário de Editor (1 clique) para configurar a cena base de Namekusei, fatiar sprites de combate do Goku,
    /// gerar Animation Clips com Animation Events, reconstruir o Animator, criar ScriptableObjects AttackData,
    /// criar Prefabs de Ki Blast / Kamehameha e conectar tudo no Inspector.
    /// Menu:
    /// - Tools -> Dragon Ball -> Setup Namek Base Scene
    /// - Tools -> Dragon Ball -> Setup Goku Combat System
    /// - Tools -> Dragon Ball -> Rebuild Goku Animator
    /// </summary>
    [InitializeOnLoad]
    public static class DragonBallSceneSetup
    {
        private const string GokuSheetPath = "Assets/Sprites/GOKU-SPRITES.png";
        private const string GinyuSheetPath = "Assets/Sprites/Ginyu sprites.png";
        private const string PlayerLifeBarSheetPath = "Assets/Sprites/NOVOS/VIDA_ATUALIZADA.png";
        private const string EnemyLifeBarSheetPath = "Assets/Sprites/NOVOS/VIDA-INIMIGO-ATUALIZADO.png";
        private const string KiBarSheetPath = "Assets/Sprites/NOVOS/KI-ATUALIZADO.png";
        private const string CommandsSpritePath = "Assets/Sprites/NOVOS/COMANDOS-ATUALIZADOS copiar.png";
        private const float HudPixelsPerUnit = 100f;
        private const string StartTextTexturePath = "Assets/Sprites/START-TEXT.png";
        private const string VictoryTextTexturePath = "Assets/Sprites/VITORIA TEXT.png";
        private const string DefeatTextTexturePath = "Assets/Sprites/DERROTA_TEXT.png";
        private const string DragonBallSpritePath = "Assets/Sprites/ESFERA-DRAGAO.png";
        private const string DragonBallGlowSpritePath = "Assets/Sprites/ESFERA-BRILHO.png";
        private const string NamekBgPath = "Assets/Sprites/NAMEKUZEI-BACKGROUND.jpg";
        private const string GroundSpritePath = "Assets/Sprites/NOVOS/CHAO-NAMEKUZEI.png";
        private const string PixelFontPath = "Assets/Fonts/PressStart2P-Regular.ttf";

        private const string AnimationsFolder = "Assets/Animations/Goku";
        private const string AnimatorControllerPath = "Assets/Animations/Goku/Goku.controller";
        private const string GinyuAnimationsFolder = "Assets/Animations/Ginyu";
        private const string GinyuAnimatorControllerPath = "Assets/Animations/Ginyu/Ginyu.controller";
        private const string AttacksDataFolder = "Assets/Data/Attacks";
        private const string CombatPrefabsFolder = "Assets/Prefabs/Combat";

        private const string KiBlastPrefabPath = CombatPrefabsFolder + "/KiBlastPrefab.prefab";
        private const string KamehamehaPrefabPath = CombatPrefabsFolder + "/KamehamehaBeamPrefab.prefab";

        static DragonBallSceneSetup()
        {
            EditorApplication.delayCall += EnsureCombatSetupAutomaticallyOnce;
        }

        /// <summary>
        /// Verifica automaticamente ao abrir o projeto se os assets de combate do Goku ou do Capitão Ginyu
        /// ainda não foram configurados. Se já estiver tudo salvo, não altera nada no seu projeto.
        /// </summary>
        private static void EnsureCombatSetupAutomaticallyOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
            {
                return;
            }

            bool gokuAssetsMissing =
                !File.Exists($"{AttacksDataFolder}/Attack_Combo1_Jab.asset") ||
                !File.Exists(KiBlastPrefabPath) ||
                !File.Exists(KamehamehaPrefabPath) ||
                !File.Exists($"{AnimationsFolder}/Goku_Attack1.anim");

            GameObject gokuObj = GameObject.Find("Goku");
            bool gokuMissingCombat = gokuObj != null && gokuObj.GetComponent<GokuCombatController>() == null;

            if (gokuAssetsMissing || gokuMissingCombat)
            {
                SetupGokuCombatSystem();
            }

            bool ginyuAssetsMissing =
                !File.Exists(GinyuAnimatorControllerPath) ||
                !File.Exists($"{GinyuAnimationsFolder}/Ginyu_Attack.anim");

            bool ginyuMissingInScene = GameObject.Find("CaptainGinyu") == null && gokuObj != null;

            if (ginyuAssetsMissing || ginyuMissingInScene)
            {
                SetupCaptainGinyuEnemy();
            }
            else
            {
                // Atualiza a vida padrão do Capitão Ginyu (150 -> 300) se ainda estiver no valor legado
                GameObject existingGinyu = GameObject.Find("CaptainGinyu");
                HealthSystem existingGinyuHealth = existingGinyu != null ? existingGinyu.GetComponent<HealthSystem>() : null;
                if (existingGinyuHealth != null)
                {
                    SerializedObject ginyuHealthSo = new SerializedObject(existingGinyuHealth);
                    SerializedProperty maxHpProp = ginyuHealthSo.FindProperty("maxHealth");
                    if (maxHpProp != null && Mathf.Approximately(maxHpProp.floatValue, 150f))
                    {
                        maxHpProp.floatValue = 300f;
                        ginyuHealthSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                        EditorSceneManager.SaveOpenScenes();
                    }
                }
            }

            if (gokuObj != null && IsCombatHudOutdated())
            {
                SetupCombatHUD();
            }

            bool teleportAnimMissing = !File.Exists($"{AnimationsFolder}/Goku_Teleport.anim");
            if (teleportAnimMissing)
            {
                AnimatorController rebuiltController = RebuildGokuAnimator();
                if (gokuObj != null)
                {
                    Animator gokuAnim = gokuObj.GetComponentInChildren<Animator>();
                    if (gokuAnim != null)
                    {
                        gokuAnim.runtimeAnimatorController = rebuiltController;
                        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                        EditorSceneManager.SaveOpenScenes();
                    }
                }
            }

            if (gokuObj != null && IsMatchIntroMissing())
            {
                SetupMatchIntro();
            }

            if (gokuObj != null && IsMatchEndMissing())
            {
                SetupMatchEnd();
            }

            if (gokuObj != null && Object.FindFirstObjectByType<PauseMenuController>() == null)
            {
                SetupPauseMenu();
            }

            // Garante Câmera 2D dinâmica + Screen Shake e margem segura no fundo de Namekusei
            if (gokuObj != null)
            {
                EnsureDynamicCameraAndStagePolish(gokuObj);
            }

            // Garante combo completo de 3 hits no Goku (Jab -> Cruzado -> Chute Giratório) com buffer responsivo
            if (gokuObj != null)
            {
                GokuCombatController combat = gokuObj.GetComponent<GokuCombatController>();
                if (combat != null)
                {
                    SerializedObject combatSo = new SerializedObject(combat);
                    SerializedProperty comboProp = combatSo.FindProperty("groundComboAttacks");
                    AttackData combo1 = AssetDatabase.LoadAssetAtPath<AttackData>($"{AttacksDataFolder}/Attack_Combo1_Jab.asset");
                    AttackData combo2 = AssetDatabase.LoadAssetAtPath<AttackData>($"{AttacksDataFolder}/Attack_Combo2_Cross.asset");
                    AttackData combo3 = AssetDatabase.LoadAssetAtPath<AttackData>($"{AttacksDataFolder}/Attack_Combo3_Kick.asset");

                    if (combo1 != null && combo2 != null && combo3 != null && comboProp.arraySize < 3)
                    {
                        comboProp.arraySize = 3;
                        comboProp.GetArrayElementAtIndex(0).objectReferenceValue = combo1;
                        comboProp.GetArrayElementAtIndex(1).objectReferenceValue = combo2;
                        comboProp.GetArrayElementAtIndex(2).objectReferenceValue = combo3;
                        combatSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                        EditorSceneManager.SaveOpenScenes();
                    }
                }
            }
        }

        private static void EnsureDynamicCameraAndStagePolish(GameObject gokuObj)
        {
            bool dirty = false;
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.GetComponent<CameraController2D>() == null)
            {
                CameraController2D camCtrl = mainCam.gameObject.AddComponent<CameraController2D>();
                GameObject ginyuObj = GameObject.Find("CaptainGinyu");
                SerializedObject camSo = new SerializedObject(camCtrl);
                camSo.FindProperty("playerTarget").objectReferenceValue = gokuObj != null ? gokuObj.transform : null;
                camSo.FindProperty("enemyTarget").objectReferenceValue = ginyuObj != null ? ginyuObj.transform : null;
                camSo.ApplyModifiedPropertiesWithoutUndo();
                dirty = true;
            }

            // Garante margem extra de fundo para que Screen Shake forte de KO nunca revele bordas pretas
            GameObject bgObj = GameObject.Find("NamekBackground");
            if (bgObj != null && bgObj.transform.localScale.x < 2.58f)
            {
                bgObj.transform.localScale = new Vector3(2.62f, 2.62f, 1f);
                dirty = true;
            }

            // Garante que o Capitão Ginyu mantenha perseguição ativa em toda a arena
            GameObject ginyu = GameObject.Find("CaptainGinyu");
            if (ginyu != null)
            {
                GinyuAI ai = ginyu.GetComponent<GinyuAI>();
                if (ai != null)
                {
                    SerializedObject aiSo = new SerializedObject(ai);
                    SerializedProperty detProp = aiSo.FindProperty("detectionRange");
                    if (detProp != null && detProp.floatValue < 18f)
                    {
                        detProp.floatValue = 22f;
                        aiSo.FindProperty("loseInterestRange").floatValue = 26f;
                        aiSo.ApplyModifiedPropertiesWithoutUndo();
                        dirty = true;
                    }
                }
            }

            if (dirty)
            {
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                EditorSceneManager.SaveOpenScenes();
            }
        }

        private readonly struct SpriteSliceDefinition
        {
            public readonly string Name;
            public readonly Rect Rect;
            public readonly SpriteAlignment Alignment;
            public readonly Vector2 Pivot;

            public SpriteSliceDefinition(string name, float x, float y, float width, float height, bool centerPivot = false)
            {
                Name = name;
                Rect = new Rect(x, y, width, height);
                Alignment = centerPivot ? SpriteAlignment.Center : SpriteAlignment.BottomCenter;
                Pivot = centerPivot ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 0f);
            }
        }

        // Coordenadas pixel-exatas (Y bottom-up da Unity, textura 1086x3042) dos ataques do Goku Base + projéteis
        private static readonly SpriteSliceDefinition[] CombatSpriteSlices =
        {
            // Combo Hit 1: Soco Jab (Linha 5, frames 0-2)
            new SpriteSliceDefinition("Goku_Combo1_0", 68, 2549, 34, 52),
            new SpriteSliceDefinition("Goku_Combo1_1", 116, 2549, 34, 48),
            new SpriteSliceDefinition("Goku_Combo1_2", 165, 2549, 46, 47),

            // Combo Hit 2: Cruzado (Linha 5, frames 3-5)
            new SpriteSliceDefinition("Goku_Combo2_0", 217, 2549, 39, 48),
            new SpriteSliceDefinition("Goku_Combo2_1", 265, 2549, 43, 48),
            new SpriteSliceDefinition("Goku_Combo2_2", 319, 2549, 35, 53),

            // Combo Hit 3: Chute Giratório Finalizador (Linha 6, frames 6-9)
            new SpriteSliceDefinition("Goku_Combo3_0", 367, 2462, 28, 50),
            new SpriteSliceDefinition("Goku_Combo3_1", 404, 2468, 48, 44),
            new SpriteSliceDefinition("Goku_Combo3_2", 460, 2468, 48, 45),
            new SpriteSliceDefinition("Goku_Combo3_3", 519, 2466, 31, 51),

            // Chute Aéreo / Air Kick (Linha 6, frames 3-5)
            new SpriteSliceDefinition("Goku_AirKick_0", 210, 2468, 42, 44),
            new SpriteSliceDefinition("Goku_AirKick_1", 259, 2468, 45, 42),
            new SpriteSliceDefinition("Goku_AirKick_2", 318, 2463, 34, 48),

            // Ki Blast - Goku Base (Linha 9, poses limpas sem o projétil colado na mão)
            new SpriteSliceDefinition("Goku_KiBlast_0", 68, 2188, 32, 50),
            new SpriteSliceDefinition("Goku_KiBlast_1", 120, 2188, 47, 50),
            new SpriteSliceDefinition("Goku_KiBlast_2", 186, 2188, 42, 49),
            new SpriteSliceDefinition("Goku_KiBlast_3", 333, 2188, 40, 49),

            // Kamehameha - Goku Base (Linha 7, frames 0-5)
            new SpriteSliceDefinition("Goku_Kamehameha_0", 68, 2380, 34, 49),
            new SpriteSliceDefinition("Goku_Kamehameha_1", 116, 2380, 31, 49),
            new SpriteSliceDefinition("Goku_Kamehameha_2", 161, 2380, 31, 52),
            new SpriteSliceDefinition("Goku_Kamehameha_3", 206, 2380, 35, 50),
            new SpriteSliceDefinition("Goku_Kamehameha_4", 251, 2380, 37, 48),
            new SpriteSliceDefinition("Goku_Kamehameha_5", 296, 2380, 38, 48),

            // Dano Recebido / Hurt (Linha 8, frames 0-2)
            new SpriteSliceDefinition("Goku_Hurt_0", 68, 2284, 31, 49),
            new SpriteSliceDefinition("Goku_Hurt_1", 110, 2284, 42, 40),
            new SpriteSliceDefinition("Goku_Hurt_2", 159, 2284, 47, 48),

            // Teletransporte / Instant Transmission (3º frame com linhas verticais de aparição)
            new SpriteSliceDefinition("Goku_Teleport_2", 659, 2787, 27, 51),

            // Projéteis (Pivot centralizado para alinhar com FirePoint e Collider)
            new SpriteSliceDefinition("Goku_KiBlast_Projectile", 292, 2205, 27, 19, centerPivot: true),
            new SpriteSliceDefinition("Goku_Kamehameha_Beam", 451, 1908, 380, 128, centerPivot: true)
        };

        // Coordenadas pixel-exatas (Y bottom-up da Unity, textura 475x561) do Capitão Ginyu
        private static readonly SpriteSliceDefinition[] GinyuSpriteSlices =
        {
            // Idle (postura de combate + guarda)
            new SpriteSliceDefinition("Ginyu_Idle_0", 3, 415, 26, 39),
            new SpriteSliceDefinition("Ginyu_Idle_1", 3, 309, 24, 39),

            // Movimentação / Perseguição (avanço com linhas de velocidade)
            new SpriteSliceDefinition("Ginyu_Move_0", 39, 415, 30, 39),
            new SpriteSliceDefinition("Ginyu_Move_1", 79, 415, 32, 38),

            // Ataque Corpo a Corpo (soco duplo + chute rápido)
            new SpriteSliceDefinition("Ginyu_Attack_0", 3, 367, 32, 38),
            new SpriteSliceDefinition("Ginyu_Attack_1", 45, 367, 32, 38),
            new SpriteSliceDefinition("Ginyu_Attack_2", 218, 367, 38, 38),
            new SpriteSliceDefinition("Ginyu_Attack_3", 266, 367, 39, 38),

            // Reação ao Dano (Hurt / Atordoado)
            new SpriteSliceDefinition("Ginyu_Hurt_0", 155, 309, 28, 38),
            new SpriteSliceDefinition("Ginyu_Hurt_1", 193, 309, 32, 32),
            new SpriteSliceDefinition("Ginyu_Stun_0", 270, 309, 25, 46),

            // Derrota / Morte (caído no chão)
            new SpriteSliceDefinition("Ginyu_Death_0", 340, 309, 42, 18)
        };

        [MenuItem("Tools/Dragon Ball/Setup Namek Base Scene")]
        public static void SetupNamekBaseScene()
        {
            EnsureCombatSpritesSliced();
            AnimatorController controller = RebuildGokuAnimator();

            Sprite[] gokuSprites = AssetDatabase.LoadAllAssetsAtPath(GokuSheetPath).OfType<Sprite>().ToArray();
            Sprite bgSprite = AssetDatabase.LoadAllAssetsAtPath(NamekBgPath).OfType<Sprite>().FirstOrDefault();
            Sprite groundSprite = AssetDatabase.LoadAllAssetsAtPath(GroundSpritePath).OfType<Sprite>().FirstOrDefault();

            Sprite idleSprite = gokuSprites.FirstOrDefault(s => s.name == "Goku_Idle_0") ?? gokuSprites.FirstOrDefault();

            // 1. Main Camera (2D Side View)
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.orthographic = true;
                mainCam.orthographicSize = 5f;
                mainCam.transform.position = new Vector3(0f, 0f, -10f);
            }

            // 2. Background (margem extra para Screen Shake forte nunca mostrar borda preta)
            GameObject bgObj = GameObject.Find("NamekBackground") ?? new GameObject("NamekBackground");
            bgObj.transform.position = new Vector3(0f, 0.3f, 10f);
            bgObj.transform.localScale = new Vector3(2.62f, 2.62f, 1f);
            SpriteRenderer bgRenderer = GetOrAdd<SpriteRenderer>(bgObj);
            bgRenderer.sprite = bgSprite;
            bgRenderer.sortingOrder = -10;

            // 3. Visual & Physical Ground aligned to Namek floor (3 Simple tiles for guaranteed rendering)
            GameObject groundObj = GameObject.Find("Ground") ?? new GameObject("Ground");
            groundObj.transform.position = new Vector3(0f, -3.65f, 0f);
            groundObj.transform.localScale = Vector3.one;
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer != -1)
            {
                groundObj.layer = groundLayer;
            }
            TrySetTag(groundObj, "Ground");

            SpriteRenderer legacyGroundRenderer = groundObj.GetComponent<SpriteRenderer>();
            if (legacyGroundRenderer != null)
            {
                Object.DestroyImmediate(legacyGroundRenderer);
            }

            const float groundTileScale = 1.05f;
            const float groundTileOffsetY = -0.6f;
            float tileWidth = (groundSprite != null ? groundSprite.bounds.size.x : 19.2f) * groundTileScale;
            string[] tileNames = { "GroundTile_Left", "GroundTile_Center", "GroundTile_Right" };
            for (int i = 0; i < tileNames.Length; i++)
            {
                Transform child = groundObj.transform.Find(tileNames[i]);
                GameObject tileObj = child != null ? child.gameObject : new GameObject(tileNames[i]);
                tileObj.transform.SetParent(groundObj.transform);
                tileObj.transform.localPosition = new Vector3((i - 1) * tileWidth, groundTileOffsetY, 0f);
                tileObj.transform.localScale = new Vector3(groundTileScale, groundTileScale, 1f);
                if (groundLayer != -1)
                {
                    tileObj.layer = groundLayer;
                }

                SpriteRenderer tileRenderer = GetOrAdd<SpriteRenderer>(tileObj);
                tileRenderer.sprite = groundSprite;
                tileRenderer.drawMode = SpriteDrawMode.Simple;
                tileRenderer.sortingOrder = 0;
            }

            BoxCollider2D groundCollider = GetOrAdd<BoxCollider2D>(groundObj);
            groundCollider.size = new Vector2(22f, 2.15f);
            groundCollider.offset = new Vector2(0f, -0.325f);

            // 4. Goku Player (Movimentação)
            GameObject gokuObj = GameObject.Find("Goku") ?? new GameObject("Goku");
            gokuObj.transform.position = new Vector3(-3f, -2.9f, 0f);
            gokuObj.transform.localScale = Vector3.one;
            TrySetTag(gokuObj, "Player");
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer != -1)
            {
                gokuObj.layer = playerLayer;
            }

            SpriteRenderer gokuRenderer = GetOrAdd<SpriteRenderer>(gokuObj);
            gokuRenderer.sprite = idleSprite;
            gokuRenderer.sortingOrder = 10;

            Rigidbody2D rb = GetOrAdd<Rigidbody2D>(gokuObj);
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 3.5f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            CapsuleCollider2D capsule = GetOrAdd<CapsuleCollider2D>(gokuObj);
            capsule.size = new Vector2(0.85f, 1.95f);
            capsule.offset = new Vector2(0f, 0.975f);

            Animator anim = GetOrAdd<Animator>(gokuObj);
            anim.runtimeAnimatorController = controller;

            Transform groundCheck = EnsureChildTransform(gokuObj.transform, "GroundCheck", Vector3.zero);

            GetOrAdd<PlayerInputHandler>(gokuObj);
            GokuController gokuController = GetOrAdd<GokuController>(gokuObj);

            SerializedObject so = new SerializedObject(gokuController);
            so.FindProperty("body").objectReferenceValue = rb;
            so.FindProperty("spriteRenderer").objectReferenceValue = gokuRenderer;
            so.FindProperty("animator").objectReferenceValue = anim;
            so.FindProperty("groundCheckPoint").objectReferenceValue = groundCheck;
            if (groundLayer != -1)
            {
                so.FindProperty("groundLayer").intValue = 1 << groundLayer;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // 5. Sistema de Combate completo + Capitão Ginyu + HUD + Introdução e Fim de Partida
            ConfigureGokuCombatOnScene(gokuObj, controller, idleSprite);
            SetupCaptainGinyuEnemy();
            SetupCombatHUD();
            SetupMatchIntro();
            SetupMatchEnd();
            SetupPauseMenu();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] Cena base de Namekusei, Goku, Capitão Ginyu e HUD configurados com sucesso!");
        }

        // Coordenadas pixel-exatas (Y bottom-up da Unity, textura 501x1051) das novas barras de vida (6 estados: 100% -> 0%)
        private static readonly SpriteSliceDefinition[] PlayerLifeBarSlices =
        {
            new SpriteSliceDefinition("VIDA_ATUALIZADA_0", 0, 889, 501, 162, centerPivot: true),
            new SpriteSliceDefinition("VIDA_ATUALIZADA_1", 0, 711, 501, 162, centerPivot: true),
            new SpriteSliceDefinition("VIDA_ATUALIZADA_2", 0, 533, 501, 163, centerPivot: true),
            new SpriteSliceDefinition("VIDA_ATUALIZADA_3", 0, 356, 501, 162, centerPivot: true),
            new SpriteSliceDefinition("VIDA_ATUALIZADA_4", 0, 178, 501, 162, centerPivot: true),
            new SpriteSliceDefinition("VIDA_ATUALIZADA_5", 0, 0, 501, 163, centerPivot: true)
        };

        private static readonly SpriteSliceDefinition[] EnemyLifeBarSlices =
        {
            new SpriteSliceDefinition("VIDA-INIMIGO-ATUALIZADO_0", 0, 889, 501, 162, centerPivot: true),
            new SpriteSliceDefinition("VIDA-INIMIGO-ATUALIZADO_1", 0, 711, 501, 162, centerPivot: true),
            new SpriteSliceDefinition("VIDA-INIMIGO-ATUALIZADO_2", 0, 533, 501, 163, centerPivot: true),
            new SpriteSliceDefinition("VIDA-INIMIGO-ATUALIZADO_3", 0, 356, 501, 162, centerPivot: true),
            new SpriteSliceDefinition("VIDA-INIMIGO-ATUALIZADO_4", 0, 178, 501, 162, centerPivot: true),
            new SpriteSliceDefinition("VIDA-INIMIGO-ATUALIZADO_5", 0, 0, 501, 163, centerPivot: true)
        };

        // Coordenadas pixel-exatas (Y bottom-up da Unity, textura 1161x878) da barra de Ki em grade 2x3 (6 estados)
        private static readonly SpriteSliceDefinition[] KiBarSlices =
        {
            new SpriteSliceDefinition("KI-ATUALIZADO_0", 0, 665, 509, 213, centerPivot: true),   // 100% (col esq, linha 0)
            new SpriteSliceDefinition("KI-ATUALIZADO_1", 652, 665, 509, 213, centerPivot: true), //  40% (col dir, linha 0)
            new SpriteSliceDefinition("KI-ATUALIZADO_2", 0, 332, 509, 214, centerPivot: true),   //  80% (col esq, linha 1)
            new SpriteSliceDefinition("KI-ATUALIZADO_3", 652, 332, 509, 213, centerPivot: true), //  20% (col dir, linha 1)
            new SpriteSliceDefinition("KI-ATUALIZADO_4", 0, 0, 509, 213, centerPivot: true),     //  60% (col esq, linha 2)
            new SpriteSliceDefinition("KI-ATUALIZADO_5", 652, 0, 509, 213, centerPivot: true)    //   0% (col dir, linha 2)
        };

        private static bool IsCombatHudOutdated()
        {
            GameObject canvasObj = GameObject.Find("CombatHUDCanvas");
            if (canvasObj == null || GameObject.Find("SpecialCommandsHint") != null)
            {
                return true;
            }

            Transform hudGroupTf = canvasObj.transform.Find("CombatHUDGroup");
            if (hudGroupTf == null || hudGroupTf.GetComponent<CanvasGroup>() == null)
            {
                return true;
            }

            Transform playerLifeTf = hudGroupTf.Find("HUD_Player/PlayerHealthBar");
            Image playerLifeImg = playerLifeTf != null ? playerLifeTf.GetComponent<Image>() : null;
            RectTransform playerLifeRt = playerLifeTf as RectTransform;
            if (playerLifeImg == null || playerLifeImg.sprite == null || playerLifeImg.sprite.name != "VIDA_ATUALIZADA_0"
                || playerLifeRt == null || playerLifeRt.sizeDelta.x < 520f
                || playerLifeTf.Find("DelayedDrainImage") == null)
            {
                return true;
            }

            Transform enemyLifeTf = hudGroupTf.Find("HUD_Enemy/EnemyHealthBar");
            Image enemyLifeImg = enemyLifeTf != null ? enemyLifeTf.GetComponent<Image>() : null;
            RectTransform enemyLifeRt = enemyLifeTf as RectTransform;
            if (enemyLifeImg == null || enemyLifeImg.sprite == null || enemyLifeImg.sprite.name != "VIDA-INIMIGO-ATUALIZADO_0"
                || enemyLifeRt == null || enemyLifeRt.sizeDelta.x < 520f
                || enemyLifeTf.Find("DelayedDrainImage") == null)
            {
                return true;
            }

            Transform playerKiTf = hudGroupTf.Find("HUD_Player/PlayerKiBar");
            Image playerKiImg = playerKiTf != null ? playerKiTf.GetComponent<Image>() : null;
            RectTransform playerKiRt = playerKiTf as RectTransform;
            if (playerKiImg == null || playerKiImg.sprite == null || playerKiImg.sprite.name != "KI-ATUALIZADO_0"
                || playerKiRt == null || playerKiRt.sizeDelta.x > 200f)
            {
                return true;
            }

            Transform commandsTf = hudGroupTf.Find("HUD_CommandsHint");
            Image commandsImg = commandsTf != null ? commandsTf.GetComponent<Image>() : null;
            if (commandsImg == null || commandsImg.sprite == null || commandsImg.sprite.texture == null
                || commandsImg.sprite.texture.name != "COMANDOS-ATUALIZADOS copiar")
            {
                return true;
            }

            return false;
        }

        private static void EnsureAllHudSpritesImported()
        {
            EnsureHudSpriteSheetImport(PlayerLifeBarSheetPath, HudPixelsPerUnit, PlayerLifeBarSlices);
            EnsureHudSpriteSheetImport(EnemyLifeBarSheetPath, HudPixelsPerUnit, EnemyLifeBarSlices);
            EnsureHudSpriteSheetImport(KiBarSheetPath, HudPixelsPerUnit, KiBarSlices);
            EnsureHudSingleSpriteImport(CommandsSpritePath, HudPixelsPerUnit);
        }

        private static void EnsureHudSpriteSheetImport(string sheetPath, float pixelsPerUnit, SpriteSliceDefinition[] slices)
        {
            if (!File.Exists(sheetPath))
            {
                Debug.LogWarning($"[DragonBallSceneSetup] Arquivo de HUD não encontrado em '{sheetPath}'.");
                return;
            }

            TextureImporter importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceUpdate);
                importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogError($"[DragonBallSceneSetup] TextureImporter indisponível para '{sheetPath}'.");
                    return;
                }
            }

            bool importerChanged = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importerChanged = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Multiple)
            {
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importerChanged = true;
            }

            if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit))
            {
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importerChanged = true;
            }

            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                importerChanged = true;
            }

            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importerChanged = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                importerChanged = true;
            }

            // Reimporta primeiro as propriedades do TextureImporter antes de aplicar o DataProvider,
            // evitando que dataProvider.Apply() sobrescreva spriteImportMode/filterMode/compression.
            if (importerChanged)
            {
                importer.SaveAndReimport();
            }

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
            {
                return;
            }

            dataProvider.InitSpriteEditorDataProvider();

            List<SpriteRect> spriteRects = dataProvider.GetSpriteRects().ToList();
            ISpriteNameFileIdDataProvider nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            List<SpriteNameFileIdPair> nameFileIdPairs = nameFileIdProvider != null
                ? nameFileIdProvider.GetNameFileIdPairs().ToList()
                : new List<SpriteNameFileIdPair>();

            bool slicesModified = false;
            foreach (SpriteSliceDefinition def in slices)
            {
                bool alreadyExists = spriteRects.Any(r => r.name == def.Name);
                if (alreadyExists)
                {
                    continue;
                }

                GUID newGuid = GUID.Generate();
                SpriteRect newRect = new SpriteRect
                {
                    name = def.Name,
                    spriteID = newGuid,
                    rect = def.Rect,
                    alignment = def.Alignment,
                    pivot = def.Pivot
                };

                spriteRects.Add(newRect);
                nameFileIdPairs.Add(new SpriteNameFileIdPair(def.Name, newGuid));
                slicesModified = true;
            }

            if (slicesModified)
            {
                dataProvider.SetSpriteRects(spriteRects.ToArray());
                if (nameFileIdProvider != null)
                {
                    nameFileIdProvider.SetNameFileIdPairs(nameFileIdPairs);
                }
                dataProvider.Apply();
                importer.SaveAndReimport();
            }

            if (importerChanged || slicesModified)
            {
                Debug.Log($"[DragonBallSceneSetup] Sprite sheet de HUD configurada em pixel art (Point/Uncompressed/Multiple): '{sheetPath}'.");
            }
        }

        private static void EnsureHudSingleSpriteImport(string assetPath, float pixelsPerUnit)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[DragonBallSceneSetup] Sprite de HUD não encontrado em '{assetPath}'.");
                return;
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                {
                    return;
                }
            }

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }

            if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit))
            {
                importer.spritePixelsPerUnit = pixelsPerUnit;
                changed = true;
            }

            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                changed = true;
            }

            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
                Debug.Log($"[DragonBallSceneSetup] Sprite único de HUD configurado em pixel art (Point/Uncompressed/Single): '{assetPath}'.");
            }
        }

        private static Sprite[] LoadOrderedSprites(string sheetPath, params string[] orderedNames)
        {
            Dictionary<string, Sprite> map = AssetDatabase
                .LoadAllAssetsAtPath(sheetPath)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());

            Sprite[] stages = new Sprite[orderedNames.Length];
            for (int i = 0; i < orderedNames.Length; i++)
            {
                map.TryGetValue(orderedNames[i], out stages[i]);
            }

            if (stages.Length == 0 || stages[0] == null)
            {
                Debug.LogWarning($"[DragonBallSceneSetup] Sprites de '{sheetPath}' não encontrados. Verifique se o arquivo está em Sprite Mode = Multiple.");
            }

            return stages;
        }

        [MenuItem("Tools/Dragon Ball/Setup Pause Menu (In-Game)")]
        public static void SetupPauseMenu()
        {
            EnsureEventSystemExists();

            PauseMenuController controller = Object.FindFirstObjectByType<PauseMenuController>();
            if (controller == null)
            {
                GameObject pauseObj = GameObject.Find("PauseMenuManager") ?? new GameObject("PauseMenuManager");
                controller = GetOrAdd<PauseMenuController>(pauseObj);
            }

            Font pixelFont = AssetDatabase.LoadAssetAtPath<Font>(PixelFontPath);
            if (pixelFont == null)
            {
                string[] fontGuids = AssetDatabase.FindAssets("PressStart2P t:Font");
                if (fontGuids.Length > 0)
                {
                    pixelFont = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(fontGuids[0]));
                }
            }

            SerializedObject so = new SerializedObject(controller);
            SerializedProperty sceneProp = so.FindProperty("mainMenuSceneName");
            if (sceneProp != null && string.IsNullOrEmpty(sceneProp.stringValue))
            {
                sceneProp.stringValue = "MainMenu";
            }

            SerializedProperty fontProp = so.FindProperty("pixelFont");
            if (fontProp != null && pixelFont != null)
            {
                fontProp.objectReferenceValue = pixelFont;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] Menu de Pausa / Opções in-game (PauseMenuManager) configurado com sucesso!");
        }

        [MenuItem("Tools/Dragon Ball/Setup Combat HUD (Life-bar & Comandos)")]
        public static void SetupCombatHUD()
        {
            // Garante configuração Pixel Art (Point, Uncompressed, PPU consistente) e fatiamento correto de todos os 4 novos assets
            EnsureAllHudSpritesImported();

            // Vida do Jogador (Goku): 6 estados verticais topo -> base (100% -> 0%)
            Sprite[] playerLifeStages = LoadOrderedSprites(
                PlayerLifeBarSheetPath,
                "VIDA_ATUALIZADA_0",
                "VIDA_ATUALIZADA_1",
                "VIDA_ATUALIZADA_2",
                "VIDA_ATUALIZADA_3",
                "VIDA_ATUALIZADA_4",
                "VIDA_ATUALIZADA_5"
            );

            // Vida do Inimigo (Ginyu): 6 estados verticais espelhados topo -> base (100% -> 0%)
            Sprite[] enemyLifeStages = LoadOrderedSprites(
                EnemyLifeBarSheetPath,
                "VIDA-INIMIGO-ATUALIZADO_0",
                "VIDA-INIMIGO-ATUALIZADO_1",
                "VIDA-INIMIGO-ATUALIZADO_2",
                "VIDA-INIMIGO-ATUALIZADO_3",
                "VIDA-INIMIGO-ATUALIZADO_4",
                "VIDA-INIMIGO-ATUALIZADO_5"
            );

            // Barra de Ki: grade 2x3 — coluna esquerda (100%, 80%, 60%) seguida da coluna direita (40%, 20%, 0%)
            Sprite[] kiStages = LoadOrderedSprites(
                KiBarSheetPath,
                "KI-ATUALIZADO_0",
                "KI-ATUALIZADO_2",
                "KI-ATUALIZADO_4",
                "KI-ATUALIZADO_1",
                "KI-ATUALIZADO_3",
                "KI-ATUALIZADO_5"
            );

            Sprite commandsSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CommandsSpritePath)
                ?? AssetDatabase.LoadAllAssetsAtPath(CommandsSpritePath).OfType<Sprite>().FirstOrDefault();

            Sprite builtinUiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd")
                ?? AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Reconstrói o Canvas HUD limpo para evitar duplicações
            GameObject existingCanvas = GameObject.Find("CombatHUDCanvas");
            if (existingCanvas != null)
            {
                Object.DestroyImmediate(existingCanvas);
            }

            int uiLayer = LayerMask.NameToLayer("UI");
            GameObject canvasObj = new GameObject("CombatHUDCanvas");
            if (uiLayer != -1)
            {
                canvasObj.layer = uiLayer;
            }

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            GameObject gokuObj = GameObject.Find("Goku");
            GameObject ginyuObj = GameObject.Find("CaptainGinyu");

            HealthSystem gokuHealth = gokuObj != null ? gokuObj.GetComponent<HealthSystem>() : null;
            KiSystem gokuKi = gokuObj != null ? gokuObj.GetComponent<KiSystem>() : null;
            HealthSystem ginyuHealth = ginyuObj != null ? ginyuObj.GetComponent<HealthSystem>() : null;

            // Grupo raiz do HUD de Combate (inicia 100% oculto durante WaitingToStart e Intro; revelado no Fighting)
            GameObject hudGroupObj = new GameObject("CombatHUDGroup", typeof(RectTransform), typeof(CanvasGroup));
            hudGroupObj.transform.SetParent(canvasObj.transform, false);
            if (uiLayer != -1)
            {
                hudGroupObj.layer = uiLayer;
            }

            RectTransform hudGroupRt = hudGroupObj.GetComponent<RectTransform>();
            hudGroupRt.anchorMin = Vector2.zero;
            hudGroupRt.anchorMax = Vector2.one;
            hudGroupRt.offsetMin = Vector2.zero;
            hudGroupRt.offsetMax = Vector2.zero;

            CanvasGroup hudGroupCg = hudGroupObj.GetComponent<CanvasGroup>();
            hudGroupCg.alpha = 1f;
            hudGroupCg.interactable = false;
            hudGroupCg.blocksRaycasts = false;

            // --- 1. HUD do Jogador / Goku (Canto Superior Esquerdo, simétrico ao Inimigo) ---
            RectTransform playerPanel = CreateHudContainer(
                hudGroupObj.transform,
                "HUD_Player",
                anchorMin: new Vector2(0f, 1f),
                anchorMax: new Vector2(0f, 1f),
                pivot: new Vector2(0f, 1f),
                anchoredPos: new Vector2(28f, -18f),
                size: new Vector2(580f, 240f),
                uiLayer
            );

            // Barra de Vida do Goku (501x162 -> proporção 3.093:1 -> 560x181)
            CreateSpriteLifeBar(
                playerPanel,
                "PlayerHealthBar",
                playerLifeStages,
                gokuHealth,
                autoFindTag: "Player",
                displayName: "GOKU",
                label: null,
                anchoredPos: new Vector2(0f, -6f),
                size: new Vector2(560f, 181f),
                anchorTopLeft: true,
                uiLayer,
                out SpriteLifeBarUI playerLifeBarUI
            );

            // Nome + HP alinhado acima da trilha da barra (à direita do retrato do Goku, sem sobreposição)
            Text playerNameText = CreateHudText(
                playerPanel,
                "PlayerNameLabel",
                "GOKU   100/100",
                builtinFont,
                fontSize: 24,
                alignment: TextAnchor.MiddleLeft,
                color: new Color(1f, 0.92f, 0.45f, 1f),
                anchoredPos: new Vector2(162f, -4f),
                size: new Vector2(380f, 32f),
                anchorTopLeft: true,
                uiLayer
            );
            AssignStatusLabel(playerLifeBarUI, playerNameText);

            // Barra de Ki/Stamina compacta (509x213 -> proporção 2.390:1 -> 180x75) logo abaixo da vida do Goku
            CreateKiBar(
                playerPanel,
                gokuKi,
                kiStages,
                builtinFont,
                anchoredPos: new Vector2(158f, -152f),
                size: new Vector2(180f, 75f),
                uiLayer
            );

            // --- 2. HUD do Inimigo / Capitão Ginyu (Canto Superior Direito, espelho simétrico do Goku) ---
            RectTransform enemyPanel = CreateHudContainer(
                hudGroupObj.transform,
                "HUD_Enemy",
                anchorMin: new Vector2(1f, 1f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(1f, 1f),
                anchoredPos: new Vector2(-28f, -18f),
                size: new Vector2(580f, 194f),
                uiLayer
            );

            // Barra de Vida do Inimigo (501x162 espelhada -> 560x181)
            CreateSpriteLifeBar(
                enemyPanel,
                "EnemyHealthBar",
                enemyLifeStages,
                ginyuHealth,
                autoFindTag: "Enemy",
                displayName: "CAPITÃO GINYU",
                label: null,
                anchoredPos: new Vector2(0f, -6f),
                size: new Vector2(560f, 181f),
                anchorTopLeft: false,
                uiLayer,
                out SpriteLifeBarUI enemyLifeBarUI
            );

            // Nome + HP alinhado à direita acima da trilha da barra (à esquerda do emblema de espadas)
            Text enemyNameText = CreateHudText(
                enemyPanel,
                "EnemyNameLabel",
                "CAPITÃO GINYU   300/300",
                builtinFont,
                fontSize: 24,
                alignment: TextAnchor.MiddleRight,
                color: new Color(0.88f, 0.68f, 1f, 1f),
                anchoredPos: new Vector2(-162f, -4f),
                size: new Vector2(380f, 32f),
                anchorTopLeft: false,
                uiLayer
            );
            AssignStatusLabel(enemyLifeBarUI, enemyNameText);

            // --- 3. Painel Visual de Comandos (Canto Inferior Esquerdo, dentro do CombatHUDGroup) ---
            CreateCommandsPanel(hudGroupObj.transform, commandsSprite, uiLayer);

            // Garante que o banner "LUTEM!" e o MatchIntroManager continuem vinculados ao novo Canvas
            if (Object.FindFirstObjectByType<MatchIntroManager>() != null || File.Exists(StartTextTexturePath))
            {
                SetupMatchIntroInternal(canvasObj.transform, uiLayer);
            }

            // Garante que o painel de fim de partida (Vitória/Derrota/Esfera) continue vinculado ao novo Canvas
            if (Object.FindFirstObjectByType<MatchEndManager>() != null || File.Exists(VictoryTextTexturePath))
            {
                SetupMatchEndInternal(canvasObj.transform, builtinUiSprite, builtinFont, uiLayer);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] HUD de Combate atualizado com VIDA_ATUALIZADA, VIDA-INIMIGO-ATUALIZADO, KI-ATUALIZADO e COMANDOS-ATUALIZADOS!");
        }

        private static bool IsMatchIntroMissing()
        {
            MatchIntroManager introManager = Object.FindFirstObjectByType<MatchIntroManager>();
            if (introManager == null)
            {
                return true;
            }

            GameObject canvasObj = GameObject.Find("CombatHUDCanvas");
            if (canvasObj == null
                || canvasObj.transform.Find("LutemBanner") == null
                || canvasObj.transform.Find("StartPromptPanel") == null)
            {
                return true;
            }

            return false;
        }

        [MenuItem("Tools/Dragon Ball/Setup Match Intro (Teleporte & LUTEM)")]
        public static void SetupMatchIntro()
        {
            if (!File.Exists($"{AnimationsFolder}/Goku_Teleport.anim"))
            {
                AnimatorController rebuiltController = RebuildGokuAnimator();
                GameObject goku = GameObject.Find("Goku");
                if (goku != null)
                {
                    Animator gokuAnim = goku.GetComponentInChildren<Animator>();
                    if (gokuAnim != null)
                    {
                        gokuAnim.runtimeAnimatorController = rebuiltController;
                    }
                }
            }

            GameObject canvasObj = GameObject.Find("CombatHUDCanvas");
            if (canvasObj == null)
            {
                SetupCombatHUD();
                return;
            }

            int uiLayer = LayerMask.NameToLayer("UI");
            SetupMatchIntroInternal(canvasObj.transform, uiLayer);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] Match Intro (Teleporte do Goku + Título 'LUTEM!') configurada com sucesso!");
        }

        private static void SetupMatchIntroInternal(Transform canvasTransform, int uiLayer)
        {
            EnsureEventSystemExists();

            Sprite builtinUiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd")
                ?? AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. Cria ou recria o prompt "APERTE QUALQUER TECLA PARA COMEÇAR" (Estado WaitingToStart)
            Transform existingPrompt = canvasTransform.Find("StartPromptPanel");
            if (existingPrompt != null)
            {
                Object.DestroyImmediate(existingPrompt.gameObject);
            }

            GameObject promptObj = new GameObject(
                "StartPromptPanel",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(Outline),
                typeof(CanvasGroup)
            );
            promptObj.transform.SetParent(canvasTransform, false);
            if (uiLayer != -1)
            {
                promptObj.layer = uiLayer;
            }

            RectTransform promptRt = promptObj.GetComponent<RectTransform>();
            promptRt.anchorMin = new Vector2(0.5f, 0.5f);
            promptRt.anchorMax = new Vector2(0.5f, 0.5f);
            promptRt.pivot = new Vector2(0.5f, 0.5f);
            promptRt.anchoredPosition = new Vector2(0f, -45f);
            promptRt.sizeDelta = new Vector2(780f, 114f);

            Image promptBg = promptObj.GetComponent<Image>();
            promptBg.sprite = builtinUiSprite;
            promptBg.type = Image.Type.Sliced;
            promptBg.color = new Color(0.05f, 0.08f, 0.16f, 0.88f);
            promptBg.raycastTarget = true;

            Outline promptBorder = promptObj.GetComponent<Outline>();
            promptBorder.effectColor = new Color(1f, 0.78f, 0.16f, 1f);
            promptBorder.effectDistance = new Vector2(3f, -3f);

            Button promptButton = promptObj.GetComponent<Button>();
            ColorBlock promptColors = promptButton.colors;
            promptColors.normalColor = Color.white;
            promptColors.highlightedColor = new Color(1.08f, 1.05f, 0.96f, 1f);
            promptColors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            promptColors.selectedColor = promptColors.highlightedColor;
            promptButton.colors = promptColors;

            CanvasGroup promptGroup = promptObj.GetComponent<CanvasGroup>();
            promptGroup.alpha = 1f;
            promptGroup.interactable = true;
            promptGroup.blocksRaycasts = true;

            GameObject promptTitleObj = new GameObject("PromptTitle", typeof(RectTransform), typeof(Text), typeof(Outline));
            promptTitleObj.transform.SetParent(promptObj.transform, false);
            if (uiLayer != -1) promptTitleObj.layer = uiLayer;

            RectTransform promptTitleRt = promptTitleObj.GetComponent<RectTransform>();
            promptTitleRt.anchorMin = new Vector2(0f, 0.36f);
            promptTitleRt.anchorMax = new Vector2(1f, 1f);
            promptTitleRt.offsetMin = new Vector2(16f, 0f);
            promptTitleRt.offsetMax = new Vector2(-16f, -6f);

            Text promptTitle = promptTitleObj.GetComponent<Text>();
            promptTitle.text = "APERTE QUALQUER TECLA PARA COMEÇAR";
            promptTitle.font = builtinFont;
            promptTitle.fontSize = 30;
            promptTitle.fontStyle = FontStyle.Bold;
            promptTitle.alignment = TextAnchor.MiddleCenter;
            promptTitle.color = new Color(1f, 0.92f, 0.36f, 1f);
            promptTitle.raycastTarget = false;

            Outline titleOutline = promptTitleObj.GetComponent<Outline>();
            titleOutline.effectColor = new Color(0f, 0f, 0f, 0.98f);
            titleOutline.effectDistance = new Vector2(2.2f, -2.2f);

            GameObject promptSubObj = new GameObject("PromptSubtitle", typeof(RectTransform), typeof(Text), typeof(Outline));
            promptSubObj.transform.SetParent(promptObj.transform, false);
            if (uiLayer != -1) promptSubObj.layer = uiLayer;

            RectTransform promptSubRt = promptSubObj.GetComponent<RectTransform>();
            promptSubRt.anchorMin = new Vector2(0f, 0f);
            promptSubRt.anchorMax = new Vector2(1f, 0.42f);
            promptSubRt.offsetMin = new Vector2(16f, 6f);
            promptSubRt.offsetMax = new Vector2(-16f, 0f);

            Text promptSub = promptSubObj.GetComponent<Text>();
            promptSub.text = "WASD: Mover / Pular   •   J: Combo   •   K: Ki Blast   •   H: Comandos";
            promptSub.font = builtinFont;
            promptSub.fontSize = 17;
            promptSub.fontStyle = FontStyle.Bold;
            promptSub.alignment = TextAnchor.MiddleCenter;
            promptSub.color = new Color(0.92f, 0.96f, 1f, 0.94f);
            promptSub.raycastTarget = false;

            Outline subOutline = promptSubObj.GetComponent<Outline>();
            subOutline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            subOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Começa oculto na Scene View durante edição (MatchIntroManager ativa em WaitingToStart no Play)
            promptObj.SetActive(false);

            // 2. Cria ou recria o objeto de UI "LutemBanner" no centro do Canvas usando START-TEXT.png
            Transform existingBanner = canvasTransform.Find("LutemBanner");
            if (existingBanner != null)
            {
                Object.DestroyImmediate(existingBanner.gameObject);
            }

            Texture2D startTextTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(StartTextTexturePath);

            GameObject bannerObj = new GameObject("LutemBanner", typeof(RectTransform), typeof(RawImage), typeof(CanvasGroup));
            bannerObj.transform.SetParent(canvasTransform, false);
            if (uiLayer != -1)
            {
                bannerObj.layer = uiLayer;
            }

            RectTransform bannerRt = bannerObj.GetComponent<RectTransform>();
            bannerRt.anchorMin = new Vector2(0.5f, 0.5f);
            bannerRt.anchorMax = new Vector2(0.5f, 0.5f);
            bannerRt.pivot = new Vector2(0.5f, 0.5f);
            bannerRt.anchoredPosition = new Vector2(0f, 40f);
            // START-TEXT.png tem proporção 1823x1072 (~1.70:1)
            bannerRt.sizeDelta = new Vector2(680f, 400f);

            RawImage rawImg = bannerObj.GetComponent<RawImage>();
            rawImg.texture = startTextTexture;
            rawImg.uvRect = new Rect(0f, 0f, 1f, 1f);
            rawImg.raycastTarget = false;

            CanvasGroup bannerGroup = bannerObj.GetComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.interactable = false;
            bannerGroup.blocksRaycasts = false;

            // Começa desativado na cena para não poluir a Scene View durante edição
            bannerObj.SetActive(false);

            // 3. Cria ou atualiza o GameObject MatchIntroManager e conecta todas as referências no Inspector
            GameObject managerObj = GameObject.Find("MatchIntroManager") ?? new GameObject("MatchIntroManager");
            AudioSource audioSource = GetOrAdd<AudioSource>(managerObj);
            audioSource.playOnAwake = false;

            MatchIntroManager introManager = GetOrAdd<MatchIntroManager>(managerObj);

            GameObject gokuObj = GameObject.Find("Goku");
            GameObject ginyuObj = GameObject.Find("CaptainGinyu");
            Transform combatHudTf = canvasTransform.Find("CombatHUDGroup");

            SerializedObject so = new SerializedObject(introManager);
            so.FindProperty("gokuRoot").objectReferenceValue = gokuObj;
            so.FindProperty("gokuSpriteRenderer").objectReferenceValue = gokuObj != null ? gokuObj.GetComponentInChildren<SpriteRenderer>() : null;
            so.FindProperty("gokuAnimator").objectReferenceValue = gokuObj != null ? gokuObj.GetComponentInChildren<Animator>() : null;
            so.FindProperty("gokuController").objectReferenceValue = gokuObj != null ? gokuObj.GetComponent<GokuController>() : null;
            so.FindProperty("gokuInputHandler").objectReferenceValue = gokuObj != null ? gokuObj.GetComponent<PlayerInputHandler>() : null;
            so.FindProperty("enemyAI").objectReferenceValue = ginyuObj != null ? ginyuObj.GetComponent<GinyuAI>() : null;
            so.FindProperty("waitForStartInput").boolValue = true;
            so.FindProperty("startPromptPanel").objectReferenceValue = promptRt;
            so.FindProperty("startPromptCanvasGroup").objectReferenceValue = promptGroup;
            so.FindProperty("startPromptButton").objectReferenceValue = promptButton;
            so.FindProperty("combatHudRoot").objectReferenceValue = combatHudTf as RectTransform;
            so.FindProperty("combatHudCanvasGroup").objectReferenceValue = combatHudTf != null ? combatHudTf.GetComponent<CanvasGroup>() : null;
            so.FindProperty("lutemBanner").objectReferenceValue = bannerRt;
            so.FindProperty("lutemCanvasGroup").objectReferenceValue = bannerGroup;
            so.FindProperty("audioSource").objectReferenceValue = audioSource;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool IsMatchEndMissing()
        {
            if (Object.FindFirstObjectByType<MatchEndManager>() == null)
            {
                return true;
            }

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                return true;
            }

            GameObject canvasObj = GameObject.Find("CombatHUDCanvas");
            if (canvasObj == null || canvasObj.transform.Find("MatchEndPanel") == null)
            {
                return true;
            }

            return false;
        }

        [MenuItem("Tools/Dragon Ball/Setup Match End (Vitória, Derrota & Esfera)")]
        public static void SetupMatchEnd()
        {
            EnsureSingleSpriteImport(DragonBallSpritePath, FilterMode.Point);
            EnsureSingleSpriteImport(DragonBallGlowSpritePath, FilterMode.Bilinear);

            GameObject canvasObj = GameObject.Find("CombatHUDCanvas");
            if (canvasObj == null)
            {
                SetupCombatHUD();
                return;
            }

            Sprite builtinUiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd")
                ?? AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            int uiLayer = LayerMask.NameToLayer("UI");

            SetupMatchEndInternal(canvasObj.transform, builtinUiSprite, builtinFont, uiLayer);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] Match End (Vitória, Esfera do Dragão, Derrota e Botões) configurado com sucesso!");
        }

        private static void SetupMatchEndInternal(Transform canvasTransform, Sprite uiSprite, Font font, int uiLayer)
        {
            EnsureSingleSpriteImport(DragonBallSpritePath, FilterMode.Point);
            EnsureSingleSpriteImport(DragonBallGlowSpritePath, FilterMode.Bilinear);
            EnsureEventSystemExists();

            Transform existingPanel = canvasTransform.Find("MatchEndPanel");
            if (existingPanel != null)
            {
                Object.DestroyImmediate(existingPanel.gameObject);
            }

            Texture2D victoryTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(VictoryTextTexturePath);
            Texture2D defeatTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(DefeatTextTexturePath);
            Sprite dragonBallSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DragonBallSpritePath);
            Sprite glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DragonBallGlowSpritePath);

            // 1. Container raiz tela cheia (começa desativado na cena)
            GameObject rootObj = new GameObject("MatchEndPanel", typeof(RectTransform));
            rootObj.transform.SetParent(canvasTransform, false);
            if (uiLayer != -1) rootObj.layer = uiLayer;

            RectTransform rootRt = rootObj.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // 2. Fundo preto translúcido (CanvasGroup controla fade-in suave)
            GameObject backdropObj = new GameObject("DarkBackdrop", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            backdropObj.transform.SetParent(rootObj.transform, false);
            if (uiLayer != -1) backdropObj.layer = uiLayer;

            RectTransform backdropRt = backdropObj.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;

            Image backdropImg = backdropObj.GetComponent<Image>();
            backdropImg.color = Color.black;
            backdropImg.raycastTarget = true;

            CanvasGroup backdropGroup = backdropObj.GetComponent<CanvasGroup>();
            backdropGroup.alpha = 0f;
            backdropGroup.interactable = false;
            backdropGroup.blocksRaycasts = false;

            // 3. Título "VITÓRIA!" (VITORIA TEXT.png, 1823x1072 -> proporção ~1.70:1)
            (RectTransform victoryRt, CanvasGroup victoryGroup) = CreateEndBanner(
                rootObj.transform,
                "VictoryBanner",
                victoryTexture,
                anchoredPos: new Vector2(0f, 185f),
                size: new Vector2(680f, 400f),
                uiLayer
            );

            // 4. Título "DERROTADO!" (DERROTA_TEXT.png, 1766x1072 -> proporção ~1.65:1)
            (RectTransform defeatRt, CanvasGroup defeatGroup) = CreateEndBanner(
                rootObj.transform,
                "DefeatBanner",
                defeatTexture,
                anchoredPos: new Vector2(0f, 70f),
                size: new Vector2(660f, 400f),
                uiLayer
            );

            // 5. Recompensa da Esfera do Dragão (Brilho giratório + Esfera flutuante + Legenda)
            GameObject rewardObj = new GameObject("DragonBallReward", typeof(RectTransform), typeof(CanvasGroup));
            rewardObj.transform.SetParent(rootObj.transform, false);
            if (uiLayer != -1) rewardObj.layer = uiLayer;

            RectTransform rewardRt = rewardObj.GetComponent<RectTransform>();
            rewardRt.anchorMin = new Vector2(0.5f, 0.5f);
            rewardRt.anchorMax = new Vector2(0.5f, 0.5f);
            rewardRt.pivot = new Vector2(0.5f, 0.5f);
            rewardRt.anchoredPosition = new Vector2(0f, -55f);
            rewardRt.sizeDelta = new Vector2(460f, 240f);

            CanvasGroup rewardGroup = rewardObj.GetComponent<CanvasGroup>();
            rewardGroup.alpha = 0f;
            rewardGroup.interactable = false;
            rewardGroup.blocksRaycasts = false;

            // Brilho dourado atrás da esfera
            GameObject glowObj = new GameObject("DragonBallGlow", typeof(RectTransform), typeof(Image));
            glowObj.transform.SetParent(rewardObj.transform, false);
            if (uiLayer != -1) glowObj.layer = uiLayer;

            RectTransform glowRt = glowObj.GetComponent<RectTransform>();
            glowRt.anchorMin = new Vector2(0.5f, 0.5f);
            glowRt.anchorMax = new Vector2(0.5f, 0.5f);
            glowRt.pivot = new Vector2(0.5f, 0.5f);
            glowRt.anchoredPosition = new Vector2(0f, 22f);
            glowRt.sizeDelta = new Vector2(230f, 230f);

            Image glowImg = glowObj.GetComponent<Image>();
            glowImg.sprite = glowSprite;
            glowImg.preserveAspect = true;
            glowImg.color = new Color(1f, 0.92f, 0.45f, 0.9f);
            glowImg.raycastTarget = false;

            // Esfera do Dragão (4 Estrelas)
            GameObject ballObj = new GameObject("DragonBallIcon", typeof(RectTransform), typeof(Image));
            ballObj.transform.SetParent(rewardObj.transform, false);
            if (uiLayer != -1) ballObj.layer = uiLayer;

            RectTransform ballRt = ballObj.GetComponent<RectTransform>();
            ballRt.anchorMin = new Vector2(0.5f, 0.5f);
            ballRt.anchorMax = new Vector2(0.5f, 0.5f);
            ballRt.pivot = new Vector2(0.5f, 0.5f);
            ballRt.anchoredPosition = new Vector2(0f, 22f);
            ballRt.sizeDelta = new Vector2(124f, 124f);

            Image ballImg = ballObj.GetComponent<Image>();
            ballImg.sprite = dragonBallSprite;
            ballImg.preserveAspect = true;
            ballImg.color = Color.white;
            ballImg.raycastTarget = false;

            // Legenda da recompensa
            GameObject rewardTextObj = new GameObject("RewardLabel", typeof(RectTransform), typeof(Text), typeof(Outline));
            rewardTextObj.transform.SetParent(rewardObj.transform, false);
            if (uiLayer != -1) rewardTextObj.layer = uiLayer;

            RectTransform rewardTextRt = rewardTextObj.GetComponent<RectTransform>();
            rewardTextRt.anchorMin = new Vector2(0.5f, 0f);
            rewardTextRt.anchorMax = new Vector2(0.5f, 0f);
            rewardTextRt.pivot = new Vector2(0.5f, 0f);
            rewardTextRt.anchoredPosition = new Vector2(0f, 0f);
            rewardTextRt.sizeDelta = new Vector2(460f, 40f);

            Text rewardLabel = rewardTextObj.GetComponent<Text>();
            rewardLabel.text = "ESFERA DO DRAGÃO OBTIDA!";
            rewardLabel.font = font;
            rewardLabel.fontSize = 26;
            rewardLabel.fontStyle = FontStyle.Bold;
            rewardLabel.alignment = TextAnchor.MiddleCenter;
            rewardLabel.color = new Color(1f, 0.88f, 0.28f, 1f);
            rewardLabel.raycastTarget = false;

            Outline rewardOutline = rewardTextObj.GetComponent<Outline>();
            rewardOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            rewardOutline.effectDistance = new Vector2(2f, -2f);

            rewardObj.SetActive(false);

            // 6. Botões de Ação ("JOGAR NOVAMENTE" e "MENU" / "PRÓXIMA FASE")
            GameObject buttonsObj = new GameObject("EndButtons", typeof(RectTransform), typeof(CanvasGroup));
            buttonsObj.transform.SetParent(rootObj.transform, false);
            if (uiLayer != -1) buttonsObj.layer = uiLayer;

            RectTransform buttonsRt = buttonsObj.GetComponent<RectTransform>();
            buttonsRt.anchorMin = new Vector2(0.5f, 0.5f);
            buttonsRt.anchorMax = new Vector2(0.5f, 0.5f);
            buttonsRt.pivot = new Vector2(0.5f, 0.5f);
            buttonsRt.anchoredPosition = new Vector2(0f, -255f);
            buttonsRt.sizeDelta = new Vector2(560f, 76f);

            CanvasGroup buttonsGroup = buttonsObj.GetComponent<CanvasGroup>();
            buttonsGroup.alpha = 0f;
            buttonsGroup.interactable = false;
            buttonsGroup.blocksRaycasts = false;

            (Button playAgainBtn, _) = CreateActionButton(
                buttonsObj.transform,
                "PlayAgainButton",
                "JOGAR NOVAMENTE",
                uiSprite,
                font,
                anchoredPos: new Vector2(-145f, 0f),
                size: new Vector2(260f, 64f),
                normalColor: new Color(0.95f, 0.45f, 0.08f, 1f),
                highlightedColor: new Color(1f, 0.60f, 0.16f, 1f),
                uiLayer
            );

            (Button secondaryBtn, Text secondaryLabel) = CreateActionButton(
                buttonsObj.transform,
                "SecondaryActionButton",
                "MENU",
                uiSprite,
                font,
                anchoredPos: new Vector2(145f, 0f),
                size: new Vector2(240f, 64f),
                normalColor: new Color(0.14f, 0.42f, 0.85f, 1f),
                highlightedColor: new Color(0.24f, 0.56f, 1f, 1f),
                uiLayer
            );

            buttonsObj.SetActive(false);

            // Painel inteiro começa desativado na cena
            rootObj.SetActive(false);

            // 7. Cria/atualiza o MatchEndManager na cena e conecta todas as referências no Inspector
            GameObject managerObj = GameObject.Find("MatchEndManager") ?? new GameObject("MatchEndManager");
            AudioSource audioSource = GetOrAdd<AudioSource>(managerObj);
            audioSource.playOnAwake = false;

            MatchEndManager endManager = GetOrAdd<MatchEndManager>(managerObj);

            GameObject gokuObj = GameObject.Find("Goku");
            GameObject ginyuObj = GameObject.Find("CaptainGinyu");

            SerializedObject so = new SerializedObject(endManager);
            so.FindProperty("autoListenToHealthEvents").boolValue = true;
            so.FindProperty("playerHealth").objectReferenceValue = gokuObj != null ? gokuObj.GetComponent<HealthSystem>() : null;
            so.FindProperty("enemyHealth").objectReferenceValue = ginyuObj != null ? ginyuObj.GetComponent<HealthSystem>() : null;
            so.FindProperty("gokuController").objectReferenceValue = gokuObj != null ? gokuObj.GetComponent<GokuController>() : null;
            so.FindProperty("gokuInputHandler").objectReferenceValue = gokuObj != null ? gokuObj.GetComponent<PlayerInputHandler>() : null;
            so.FindProperty("gokuCombatController").objectReferenceValue = gokuObj != null ? gokuObj.GetComponent<GokuCombatController>() : null;
            so.FindProperty("enemyAI").objectReferenceValue = ginyuObj != null ? ginyuObj.GetComponent<GinyuAI>() : null;

            so.FindProperty("matchEndRoot").objectReferenceValue = rootObj;
            so.FindProperty("darkBackdropGroup").objectReferenceValue = backdropGroup;
            so.FindProperty("victoryBanner").objectReferenceValue = victoryRt;
            so.FindProperty("victoryCanvasGroup").objectReferenceValue = victoryGroup;
            so.FindProperty("dragonBallContainer").objectReferenceValue = rewardRt;
            so.FindProperty("dragonBallCanvasGroup").objectReferenceValue = rewardGroup;
            so.FindProperty("dragonBallGlow").objectReferenceValue = glowRt;
            so.FindProperty("dragonBallIcon").objectReferenceValue = ballRt;
            so.FindProperty("dragonBallRewardLabel").objectReferenceValue = rewardLabel;
            so.FindProperty("defeatBanner").objectReferenceValue = defeatRt;
            so.FindProperty("defeatCanvasGroup").objectReferenceValue = defeatGroup;
            so.FindProperty("buttonsContainer").objectReferenceValue = buttonsRt;
            so.FindProperty("buttonsCanvasGroup").objectReferenceValue = buttonsGroup;
            so.FindProperty("playAgainButton").objectReferenceValue = playAgainBtn;
            so.FindProperty("secondaryActionButton").objectReferenceValue = secondaryBtn;
            so.FindProperty("secondaryActionLabel").objectReferenceValue = secondaryLabel;
            so.FindProperty("audioSource").objectReferenceValue = audioSource;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static (RectTransform rt, CanvasGroup group) CreateEndBanner(
            Transform parent,
            string name,
            Texture2D texture,
            Vector2 anchoredPos,
            Vector2 size,
            int uiLayer)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(CanvasGroup));
            obj.transform.SetParent(parent, false);
            if (uiLayer != -1) obj.layer = uiLayer;

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            RawImage rawImg = obj.GetComponent<RawImage>();
            rawImg.texture = texture;
            rawImg.uvRect = new Rect(0f, 0f, 1f, 1f);
            rawImg.raycastTarget = false;

            CanvasGroup group = obj.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            obj.SetActive(false);
            return (rt, group);
        }

        private static (Button button, Text label) CreateActionButton(
            Transform parent,
            string name,
            string labelText,
            Sprite uiSprite,
            Font font,
            Vector2 anchoredPos,
            Vector2 size,
            Color normalColor,
            Color highlightedColor,
            int uiLayer)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnObj.transform.SetParent(parent, false);
            if (uiLayer != -1) btnObj.layer = uiLayer;

            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = btnObj.GetComponent<Image>();
            img.sprite = uiSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            Outline borderOutline = btnObj.GetComponent<Outline>();
            borderOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            borderOutline.effectDistance = new Vector2(2f, -2f);

            Button btn = btnObj.GetComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = normalColor;
            colors.highlightedColor = highlightedColor;
            colors.pressedColor = new Color(normalColor.r * 0.78f, normalColor.g * 0.78f, normalColor.b * 0.78f, 1f);
            colors.selectedColor = highlightedColor;
            colors.colorMultiplier = 1f;
            btn.colors = colors;

            GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
            txtObj.transform.SetParent(btnObj.transform, false);
            if (uiLayer != -1) txtObj.layer = uiLayer;

            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            Text txt = txtObj.GetComponent<Text>();
            txt.text = labelText;
            txt.font = font;
            txt.fontSize = 22;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.raycastTarget = false;

            Outline txtOutline = txtObj.GetComponent<Outline>();
            txtOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            txtOutline.effectDistance = new Vector2(1.5f, -1.5f);

            return (btn, txt);
        }

        private static void EnsureEventSystemExists()
        {
            EventSystem existing = Object.FindFirstObjectByType<EventSystem>();
            if (existing != null)
            {
                return;
            }

            GameObject esObj = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<InputSystemUIInputModule>();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
        }

        private static void EnsureSingleSpriteImport(string assetPath, FilterMode filterMode)
        {
            if (!File.Exists(assetPath))
            {
                return;
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }

            if (importer.filterMode != filterMode)
            {
                importer.filterMode = filterMode;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static RectTransform CreateHudContainer(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            int uiLayer)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            if (uiLayer != -1)
            {
                obj.layer = uiLayer;
            }

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Text CreateHudText(
            Transform parent,
            string name,
            string content,
            Font font,
            int fontSize,
            TextAnchor alignment,
            Color color,
            Vector2 anchoredPos,
            Vector2 size,
            bool anchorTopLeft,
            int uiLayer)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            obj.transform.SetParent(parent, false);
            if (uiLayer != -1)
            {
                obj.layer = uiLayer;
            }

            RectTransform rt = obj.GetComponent<RectTransform>();
            Vector2 anchor = anchorTopLeft ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Text txt = obj.GetComponent<Text>();
            txt.text = content;
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = alignment;
            txt.color = color;
            txt.raycastTarget = false;

            Outline outline = obj.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            return txt;
        }

        private static void AssignStatusLabel(SpriteLifeBarUI lifeBarUI, Text label)
        {
            if (lifeBarUI == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(lifeBarUI);
            so.FindProperty("statusLabel").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateSpriteLifeBar(
            Transform parent,
            string name,
            Sprite[] lifeStages,
            HealthSystem targetHealth,
            string autoFindTag,
            string displayName,
            Text label,
            Vector2 anchoredPos,
            Vector2 size,
            bool anchorTopLeft,
            int uiLayer,
            out SpriteLifeBarUI lifeBarUI)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(SpriteLifeBarUI));
            obj.transform.SetParent(parent, false);
            if (uiLayer != -1)
            {
                obj.layer = uiLayer;
            }

            RectTransform rt = obj.GetComponent<RectTransform>();
            Vector2 anchor = anchorTopLeft ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = obj.GetComponent<Image>();
            img.sprite = lifeStages != null && lifeStages.Length > 0 ? lifeStages[0] : null;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;

            // Camada filha sobreposta para efeito de "dano atrasado" (rastro suave ao trocar de estágio)
            GameObject drainObj = new GameObject("DelayedDrainImage", typeof(RectTransform), typeof(Image));
            drainObj.transform.SetParent(obj.transform, false);
            if (uiLayer != -1)
            {
                drainObj.layer = uiLayer;
            }

            RectTransform drainRt = drainObj.GetComponent<RectTransform>();
            drainRt.anchorMin = Vector2.zero;
            drainRt.anchorMax = Vector2.one;
            drainRt.offsetMin = Vector2.zero;
            drainRt.offsetMax = Vector2.zero;

            Image drainImg = drainObj.GetComponent<Image>();
            drainImg.sprite = img.sprite;
            drainImg.type = Image.Type.Simple;
            drainImg.preserveAspect = true;
            drainImg.color = new Color(1f, 0.85f, 0.45f, 0f);
            drainImg.raycastTarget = false;
            drainImg.enabled = false;

            lifeBarUI = obj.GetComponent<SpriteLifeBarUI>();
            SerializedObject so = new SerializedObject(lifeBarUI);
            so.FindProperty("targetHealth").objectReferenceValue = targetHealth;
            so.FindProperty("autoFindTag").stringValue = autoFindTag;
            so.FindProperty("barImage").objectReferenceValue = img;
            so.FindProperty("delayedDrainImage").objectReferenceValue = drainImg;
            so.FindProperty("statusLabel").objectReferenceValue = label;
            so.FindProperty("fighterDisplayName").stringValue = displayName;

            SerializedProperty stagesProp = so.FindProperty("healthStageSprites");
            stagesProp.arraySize = lifeStages.Length;
            for (int i = 0; i < lifeStages.Length; i++)
            {
                stagesProp.GetArrayElementAtIndex(i).objectReferenceValue = lifeStages[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateKiBar(
            Transform parent,
            KiSystem gokuKi,
            Sprite[] kiStages,
            Font font,
            Vector2 anchoredPos,
            Vector2 size,
            int uiLayer)
        {
            GameObject barObj = new GameObject("PlayerKiBar", typeof(RectTransform), typeof(Image), typeof(KiBarUI));
            barObj.transform.SetParent(parent, false);
            if (uiLayer != -1)
            {
                barObj.layer = uiLayer;
            }

            RectTransform barRt = barObj.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.pivot = new Vector2(0f, 1f);
            barRt.anchoredPosition = anchoredPos;
            barRt.sizeDelta = size;

            Image barImg = barObj.GetComponent<Image>();
            barImg.sprite = kiStages != null && kiStages.Length > 0 ? kiStages[0] : null;
            barImg.type = Image.Type.Simple;
            barImg.preserveAspect = true;
            barImg.color = Color.white;
            barImg.raycastTarget = false;

            // Posicionado ao lado direito dos segmentos para manter a arte em pixel art totalmente desobstruída
            Text kiLabel = CreateHudText(
                barObj.transform,
                "PlayerKiLabel",
                "KI 100/100",
                font,
                fontSize: 16,
                alignment: TextAnchor.MiddleLeft,
                color: new Color(1f, 0.88f, 0.38f, 1f),
                anchoredPos: new Vector2(size.x + 8f, -Mathf.Round(size.y * 0.42f)),
                size: new Vector2(112f, 24f),
                anchorTopLeft: true,
                uiLayer
            );

            KiBarUI kiBarUI = barObj.GetComponent<KiBarUI>();
            SerializedObject so = new SerializedObject(kiBarUI);
            so.FindProperty("targetKi").objectReferenceValue = gokuKi;
            so.FindProperty("fillImage").objectReferenceValue = barImg;
            so.FindProperty("kiLabel").objectReferenceValue = kiLabel;
            so.FindProperty("normalFillColor").colorValue = Color.white;
            so.FindProperty("insufficientFlashColor").colorValue = new Color(1f, 0.45f, 0.35f, 1f);

            SerializedProperty stagesProp = so.FindProperty("kiStageSprites");
            stagesProp.arraySize = kiStages.Length;
            for (int i = 0; i < kiStages.Length; i++)
            {
                stagesProp.GetArrayElementAtIndex(i).objectReferenceValue = kiStages[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateCommandsPanel(
            Transform canvasTransform,
            Sprite commandsSprite,
            int uiLayer)
        {
            // Arte COMANDOS-ATUALIZADOS copiar.png (430x147 -> proporção 2.925:1 -> 380x130) já possui moldura própria
            GameObject panelObj = new GameObject("HUD_CommandsHint", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(CommandsHintUI));
            panelObj.transform.SetParent(canvasTransform, false);
            if (uiLayer != -1)
            {
                panelObj.layer = uiLayer;
            }

            RectTransform panelRt = panelObj.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 0f);
            panelRt.anchorMax = new Vector2(0f, 0f);
            panelRt.pivot = new Vector2(0f, 0f);
            panelRt.anchoredPosition = new Vector2(28f, 22f);
            panelRt.sizeDelta = new Vector2(380f, 130f);

            Image panelImg = panelObj.GetComponent<Image>();
            panelImg.sprite = commandsSprite;
            panelImg.type = Image.Type.Simple;
            panelImg.preserveAspect = true;
            panelImg.color = Color.white;
            panelImg.raycastTarget = false;

            CommandsHintUI hintUI = panelObj.GetComponent<CommandsHintUI>();
            SerializedObject hintSo = new SerializedObject(hintUI);
            hintSo.FindProperty("canvasGroup").objectReferenceValue = panelObj.GetComponent<CanvasGroup>();
            hintSo.FindProperty("startVisible").boolValue = true;
            hintSo.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Dragon Ball/Setup Captain Ginyu Enemy")]
        public static void SetupCaptainGinyuEnemy()
        {
            EnsureGinyuSpritesSliced();
            AnimatorController ginyuController = RebuildGinyuAnimator();

            Dictionary<string, Sprite> ginyuSprites = AssetDatabase
                .LoadAllAssetsAtPath(GinyuSheetPath)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());

            Sprite idleSprite = ginyuSprites.TryGetValue("Ginyu_Idle_0", out Sprite s0)
                ? s0
                : ginyuSprites.Values.FirstOrDefault();

            // Remove o boneco provisório TrainingDummy caso ainda esteja na cena
            GameObject oldDummy = GameObject.Find("TrainingDummy");
            if (oldDummy != null)
            {
                Object.DestroyImmediate(oldDummy);
            }

            // Garante que o Goku possua HealthSystem + Hurtbox na Layer Player para receber dano do Ginyu
            GameObject gokuObj = GameObject.Find("Goku");
            if (gokuObj != null)
            {
                EnsureGokuHealthAndHurtbox(gokuObj);
            }

            int enemyLayer = LayerMask.NameToLayer("Enemy");
            int playerLayer = LayerMask.NameToLayer("Player");

            GameObject ginyuObj = GameObject.Find("CaptainGinyu") ?? new GameObject("CaptainGinyu");
            ginyuObj.transform.position = new Vector3(3.8f, -2.9f, 0f);
            ginyuObj.transform.localScale = Vector3.one;
            TrySetTag(ginyuObj, "Enemy");
            if (enemyLayer != -1)
            {
                ginyuObj.layer = enemyLayer;
            }

            SpriteRenderer sr = GetOrAdd<SpriteRenderer>(ginyuObj);
            sr.sprite = idleSprite;
            sr.flipX = true;
            sr.color = Color.white;
            sr.sortingOrder = 10;

            Rigidbody2D rb = GetOrAdd<Rigidbody2D>(ginyuObj);
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 3.5f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            CapsuleCollider2D capsule = GetOrAdd<CapsuleCollider2D>(ginyuObj);
            capsule.size = new Vector2(0.95f, 2.0f);
            capsule.offset = new Vector2(0f, 1.0f);

            Animator anim = GetOrAdd<Animator>(ginyuObj);
            anim.runtimeAnimatorController = ginyuController;

            // Remove FighterHealth legado se existir e usa HealthSystem
            FighterHealth legacyHealth = ginyuObj.GetComponent<FighterHealth>();
            if (legacyHealth != null)
            {
                Object.DestroyImmediate(legacyHealth);
            }

            HealthSystem health = GetOrAdd<HealthSystem>(ginyuObj);
            SerializedObject healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = 300f;
            healthSo.FindProperty("invulnerabilityDuration").floatValue = 0.08f;
            healthSo.FindProperty("destroyOnDeath").boolValue = false;
            healthSo.FindProperty("body").objectReferenceValue = rb;
            healthSo.FindProperty("spriteRenderer").objectReferenceValue = sr;
            healthSo.FindProperty("animator").objectReferenceValue = anim;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            Transform attackPoint = EnsureChildTransform(ginyuObj.transform, "AttackPoint", new Vector3(-0.75f, 1.0f, 0f));

            EnemyCombat enemyCombat = GetOrAdd<EnemyCombat>(ginyuObj);
            SerializedObject combatSo = new SerializedObject(enemyCombat);
            combatSo.FindProperty("animator").objectReferenceValue = anim;
            combatSo.FindProperty("body").objectReferenceValue = rb;
            combatSo.FindProperty("attackPoint").objectReferenceValue = attackPoint;
            combatSo.FindProperty("attackDamage").floatValue = 12f;
            combatSo.FindProperty("knockbackForce").vector2Value = new Vector2(6f, 2.2f);
            combatSo.FindProperty("hitstunDuration").floatValue = 0.25f;
            combatSo.FindProperty("attackCooldown").floatValue = 1.35f;
            combatSo.FindProperty("hitboxSize").vector2Value = new Vector2(1.25f, 1.05f);
            if (playerLayer != -1)
            {
                combatSo.FindProperty("playerLayer").intValue = 1 << playerLayer;
            }
            combatSo.ApplyModifiedPropertiesWithoutUndo();

            GinyuAI ai = GetOrAdd<GinyuAI>(ginyuObj);
            SerializedObject aiSo = new SerializedObject(ai);
            aiSo.FindProperty("body").objectReferenceValue = rb;
            aiSo.FindProperty("spriteRenderer").objectReferenceValue = sr;
            aiSo.FindProperty("animator").objectReferenceValue = anim;
            aiSo.FindProperty("healthSystem").objectReferenceValue = health;
            aiSo.FindProperty("enemyCombat").objectReferenceValue = enemyCombat;
            if (gokuObj != null)
            {
                aiSo.FindProperty("target").objectReferenceValue = gokuObj.transform;
            }
            aiSo.ApplyModifiedPropertiesWithoutUndo();

            // Hurtbox filha dedicada na Layer Enemy
            Transform hurtboxTf = EnsureChildTransform(ginyuObj.transform, "Hurtbox", new Vector3(0f, 1.0f, 0f));
            if (enemyLayer != -1)
            {
                hurtboxTf.gameObject.layer = enemyLayer;
            }
            BoxCollider2D hurtCol = GetOrAdd<BoxCollider2D>(hurtboxTf.gameObject);
            hurtCol.isTrigger = true;
            hurtCol.size = new Vector2(1.05f, 2.0f);
            GetOrAdd<Hurtbox2D>(hurtboxTf.gameObject);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] Capitão Ginyu fatiado, animado e configurado na cena com sucesso!");
        }

        [MenuItem("Tools/Dragon Ball/Rebuild Ginyu Animator")]
        public static AnimatorController RebuildGinyuAnimator()
        {
            EnsureGinyuSpritesSliced();
            EnsureFolderExists(GinyuAnimationsFolder);

            Dictionary<string, Sprite> spriteMap = AssetDatabase
                .LoadAllAssetsAtPath(GinyuSheetPath)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());

            AnimationClip idleClip = CreateSpriteClip(
                $"{GinyuAnimationsFolder}/Ginyu_Idle.anim",
                GetSprites(spriteMap, "Ginyu_Idle_0", "Ginyu_Idle_1"),
                frameRate: 4f,
                loop: true
            );

            AnimationClip walkClip = CreateSpriteClip(
                $"{GinyuAnimationsFolder}/Ginyu_Walk.anim",
                GetSprites(spriteMap, "Ginyu_Move_0", "Ginyu_Move_1"),
                frameRate: 8f,
                loop: true
            );

            AnimationClip attackClip = CreateSpriteClip(
                $"{GinyuAnimationsFolder}/Ginyu_Attack.anim",
                GetSprites(spriteMap, "Ginyu_Attack_0", "Ginyu_Attack_1", "Ginyu_Attack_2", "Ginyu_Attack_3"),
                frameRate: 10f,
                loop: false,
                events: new[]
                {
                    MakeAnimEvent(1f / 10f, nameof(EnemyCombat.AnimEvent_EnableHitbox)),
                    MakeAnimEvent(3f / 10f, nameof(EnemyCombat.AnimEvent_DisableHitbox)),
                    MakeAnimEvent(3.95f / 10f, nameof(EnemyCombat.AnimEvent_EndAttack))
                }
            );

            AnimationClip hurtClip = CreateSpriteClip(
                $"{GinyuAnimationsFolder}/Ginyu_Hurt.anim",
                GetSprites(spriteMap, "Ginyu_Hurt_0", "Ginyu_Hurt_1", "Ginyu_Stun_0"),
                frameRate: 8f,
                loop: false
            );

            AnimationClip deathClip = CreateSpriteClip(
                $"{GinyuAnimationsFolder}/Ginyu_Death.anim",
                GetSprites(spriteMap, "Ginyu_Hurt_0", "Ginyu_Hurt_1", "Ginyu_Death_0"),
                frameRate: 6f,
                loop: false
            );

            if (File.Exists(GinyuAnimatorControllerPath))
            {
                AssetDatabase.DeleteAsset(GinyuAnimatorControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(GinyuAnimatorControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsAttacking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idleState = sm.AddState("Idle", new Vector3(240f, 80f, 0f));
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState walkState = sm.AddState("Walk", new Vector3(520f, 80f, 0f));
            walkState.motion = walkClip;

            AnimatorState attackState = sm.AddState("Attack", new Vector3(240f, 220f, 0f));
            attackState.motion = attackClip;

            AnimatorState hurtState = sm.AddState("Hurt", new Vector3(520f, 220f, 0f));
            hurtState.motion = hurtClip;

            AnimatorState deathState = sm.AddState("Death", new Vector3(780f, 220f, 0f));
            deathState.motion = deathClip;

            // Idle <-> Walk (histerese 0.09/0.11 evita deadzone exata em 0.1)
            AddInstantTransition(idleState, walkState,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Greater, 0.09f));
            AddInstantTransition(walkState, idleState,
                ("Speed", AnimatorConditionMode.Less, 0.11f));

            // Any State -> Attack / Hurt / Death
            AddAnyStateTransition(sm, attackState, canTransitionToSelf: false,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("Attack", AnimatorConditionMode.If, 0f));

            AddAnyStateTransition(sm, hurtState, canTransitionToSelf: true,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("Hurt", AnimatorConditionMode.If, 0f));

            AddAnyStateTransition(sm, deathState, canTransitionToSelf: false,
                ("Die", AnimatorConditionMode.If, 0f));

            // Retorno de Attack -> Idle / Walk
            AddInstantTransition(attackState, idleState,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("IsAttacking", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Less, 0.11f));
            AddInstantTransition(attackState, walkState,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("IsAttacking", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Greater, 0.09f));

            // Retorno de Hurt -> Idle / Walk após concluir animação
            AddExitTimeTransition(hurtState, idleState, 0.95f,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Less, 0.11f));
            AddExitTimeTransition(hurtState, walkState, 0.95f,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Greater, 0.09f));

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return controller;
        }

        private static void EnsureGinyuSpritesSliced()
        {
            EnsureSpritesSlicedOnSheet(GinyuSheetPath, 18f, GinyuSpriteSlices);
        }

        private static void EnsureGokuHealthAndHurtbox(GameObject gokuObj)
        {
            FighterHealth legacyHealth = gokuObj.GetComponent<FighterHealth>();
            if (legacyHealth != null)
            {
                Object.DestroyImmediate(legacyHealth);
            }

            HealthSystem gokuHealth = GetOrAdd<HealthSystem>(gokuObj);
            SerializedObject healthSo = new SerializedObject(gokuHealth);
            healthSo.FindProperty("maxHealth").floatValue = 100f;
            healthSo.FindProperty("invulnerabilityDuration").floatValue = 0.25f;
            healthSo.FindProperty("destroyOnDeath").boolValue = false;
            healthSo.FindProperty("body").objectReferenceValue = gokuObj.GetComponent<Rigidbody2D>();
            healthSo.FindProperty("spriteRenderer").objectReferenceValue = gokuObj.GetComponentInChildren<SpriteRenderer>();
            healthSo.FindProperty("animator").objectReferenceValue = gokuObj.GetComponentInChildren<Animator>();
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            GokuCombatController combat = gokuObj.GetComponent<GokuCombatController>();
            if (combat != null)
            {
                SerializedObject combatSo = new SerializedObject(combat);
                combatSo.FindProperty("healthSystem").objectReferenceValue = gokuHealth;
                combatSo.ApplyModifiedPropertiesWithoutUndo();
            }

            int playerLayer = LayerMask.NameToLayer("Player");
            Transform hurtboxTf = EnsureChildTransform(gokuObj.transform, "Hurtbox", new Vector3(0f, 0.975f, 0f));
            if (playerLayer != -1)
            {
                hurtboxTf.gameObject.layer = playerLayer;
            }
            BoxCollider2D hurtCol = GetOrAdd<BoxCollider2D>(hurtboxTf.gameObject);
            hurtCol.isTrigger = true;
            hurtCol.size = new Vector2(0.95f, 1.95f);
            GetOrAdd<Hurtbox2D>(hurtboxTf.gameObject);
        }

        [MenuItem("Tools/Dragon Ball/Setup Goku Combat System")]
        public static void SetupGokuCombatSystem()
        {
            EnsureCombatSpritesSliced();
            AnimatorController controller = RebuildGokuAnimator();

            GameObject gokuObj = GameObject.Find("Goku");
            if (gokuObj == null)
            {
                Debug.LogWarning("[DragonBallSceneSetup] GameObject 'Goku' não encontrado na cena atual. Executando Setup Namek Base Scene...");
                SetupNamekBaseScene();
                return;
            }

            Sprite[] gokuSprites = AssetDatabase.LoadAllAssetsAtPath(GokuSheetPath).OfType<Sprite>().ToArray();
            Sprite idleSprite = gokuSprites.FirstOrDefault(s => s.name == "Goku_Idle_0") ?? gokuSprites.FirstOrDefault();

            ConfigureGokuCombatOnScene(gokuObj, controller, idleSprite);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] Sprites fatiados, AttackData criados, Prefabs gerados e GokuCombatController configurado na cena!");
        }

        [MenuItem("Tools/Dragon Ball/Rebuild Goku Animator")]
        public static AnimatorController RebuildGokuAnimator()
        {
            EnsureCombatSpritesSliced();
            EnsureFolderExists(AnimationsFolder);

            Dictionary<string, Sprite> spriteMap = AssetDatabase
                .LoadAllAssetsAtPath(GokuSheetPath)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());

            // --- Locomoção ---
            AnimationClip idleClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Idle.anim",
                GetSprites(spriteMap, "Goku_Idle_0", "Goku_Idle_1", "Goku_Idle_2", "Goku_Idle_1"),
                frameRate: 6f,
                loop: true
            );

            AnimationClip runClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Run.anim",
                GetSprites(spriteMap, "Goku_Run_0", "Goku_Run_1", "Goku_Run_2", "Goku_Run_1"),
                frameRate: 10f,
                loop: true
            );

            AnimationClip jumpClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Jump.anim",
                GetSprites(spriteMap, "Goku_Jump_0", "Goku_Jump_1"),
                frameRate: 8f,
                loop: false
            );

            AnimationClip fallClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Fall.anim",
                GetSprites(spriteMap, "Goku_Fall_0"),
                frameRate: 6f,
                loop: true
            );

            // --- Combate (com Animation Events embutidos nos frames ativos) ---
            AnimationClip attack1Clip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Attack1.anim",
                GetSprites(spriteMap, "Goku_Combo1_0", "Goku_Combo1_1", "Goku_Combo1_2"),
                frameRate: 14f,
                loop: false,
                events: new[]
                {
                    MakeAnimEvent(1f / 14f, nameof(GokuCombatController.AnimEvent_EnableHitbox)),
                    MakeAnimEvent(2f / 14f, nameof(GokuCombatController.AnimEvent_DisableHitbox)),
                    MakeAnimEvent(2f / 14f, nameof(GokuCombatController.AnimEvent_OpenComboWindow)),
                    MakeAnimEvent(2.95f / 14f, nameof(GokuCombatController.AnimEvent_EndAttack))
                }
            );

            AnimationClip attack2Clip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Attack2.anim",
                GetSprites(spriteMap, "Goku_Combo2_0", "Goku_Combo2_1", "Goku_Combo2_2"),
                frameRate: 14f,
                loop: false,
                events: new[]
                {
                    MakeAnimEvent(1f / 14f, nameof(GokuCombatController.AnimEvent_EnableHitbox)),
                    MakeAnimEvent(2f / 14f, nameof(GokuCombatController.AnimEvent_DisableHitbox)),
                    MakeAnimEvent(2f / 14f, nameof(GokuCombatController.AnimEvent_OpenComboWindow)),
                    MakeAnimEvent(2.95f / 14f, nameof(GokuCombatController.AnimEvent_EndAttack))
                }
            );

            AnimationClip attack3Clip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Attack3.anim",
                GetSprites(spriteMap, "Goku_Combo3_0", "Goku_Combo3_1", "Goku_Combo3_2", "Goku_Combo3_3"),
                frameRate: 14f,
                loop: false,
                events: new[]
                {
                    MakeAnimEvent(1f / 14f, nameof(GokuCombatController.AnimEvent_EnableHitbox)),
                    MakeAnimEvent(3f / 14f, nameof(GokuCombatController.AnimEvent_DisableHitbox)),
                    MakeAnimEvent(3.95f / 14f, nameof(GokuCombatController.AnimEvent_EndAttack))
                }
            );

            AnimationClip airKickClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_AirKick.anim",
                GetSprites(spriteMap, "Goku_AirKick_0", "Goku_AirKick_1", "Goku_AirKick_2"),
                frameRate: 12f,
                loop: false,
                events: new[]
                {
                    MakeAnimEvent(0.5f / 12f, nameof(GokuCombatController.AnimEvent_EnableHitbox)),
                    MakeAnimEvent(2f / 12f, nameof(GokuCombatController.AnimEvent_DisableHitbox)),
                    MakeAnimEvent(2.95f / 12f, nameof(GokuCombatController.AnimEvent_EndAttack))
                }
            );

            AnimationClip kiBlastClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_KiBlast.anim",
                GetSprites(spriteMap, "Goku_KiBlast_0", "Goku_KiBlast_1", "Goku_KiBlast_2", "Goku_KiBlast_3"),
                frameRate: 14f,
                loop: false,
                events: new[]
                {
                    MakeAnimEvent(2f / 14f, nameof(GokuCombatController.AnimEvent_SpawnProjectile)),
                    MakeAnimEvent(3.95f / 14f, nameof(GokuCombatController.AnimEvent_EndAttack))
                }
            );

            AnimationClip kamehamehaClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Kamehameha.anim",
                GetSprites(
                    spriteMap,
                    "Goku_Kamehameha_0",
                    "Goku_Kamehameha_1",
                    "Goku_Kamehameha_2",
                    "Goku_Kamehameha_3",
                    "Goku_Kamehameha_4",
                    "Goku_Kamehameha_5",
                    "Goku_Kamehameha_5",
                    "Goku_Kamehameha_5"
                ),
                frameRate: 10f,
                loop: false,
                events: new[]
                {
                    MakeAnimEvent(5f / 10f, nameof(GokuCombatController.AnimEvent_SpawnProjectile)),
                    MakeAnimEvent(7.95f / 10f, nameof(GokuCombatController.AnimEvent_EndAttack))
                }
            );

            AnimationClip hurtClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Hurt.anim",
                GetSprites(spriteMap, "Goku_Hurt_0", "Goku_Hurt_1", "Goku_Hurt_2"),
                frameRate: 10f,
                loop: false
            );

            // Teletransporte de entrada na arena (Loop Time = false):
            // Linhas de velocidade -> Materialização com raios brancos -> Pose com dedos na testa
            AnimationClip teleportClip = CreateSpriteClip(
                $"{AnimationsFolder}/Goku_Teleport.anim",
                GetSprites(
                    spriteMap,
                    "Goku_Teleport_2",
                    "Goku_Teleport_2",
                    "Goku_Teleport_1",
                    "Goku_Teleport_1",
                    "Goku_Teleport_0",
                    "Goku_Teleport_0",
                    "Goku_Teleport_0",
                    "Goku_Teleport_0"
                ),
                frameRate: 12f,
                loop: false
            );

            if (File.Exists(AnimatorControllerPath))
            {
                AssetDatabase.DeleteAsset(AnimatorControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorControllerPath);

            // Parâmetros de locomoção
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalVelocity", AnimatorControllerParameterType.Float);

            // Parâmetros de combate e introdução
            controller.AddParameter("IsAttacking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("ComboStep", AnimatorControllerParameterType.Int);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("AirAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("KiBlast", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Special", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("TeleportIntro", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idleState = sm.AddState("Idle", new Vector3(260f, 80f, 0f));
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState runState = sm.AddState("Run", new Vector3(540f, 80f, 0f));
            runState.motion = runClip;

            AnimatorState jumpState = sm.AddState("Jump", new Vector3(260f, -60f, 0f));
            jumpState.motion = jumpClip;

            AnimatorState fallState = sm.AddState("Fall", new Vector3(540f, -60f, 0f));
            fallState.motion = fallClip;

            AnimatorState attack1State = sm.AddState("Goku_Attack1", new Vector3(120f, 240f, 0f));
            attack1State.motion = attack1Clip;

            AnimatorState attack2State = sm.AddState("Goku_Attack2", new Vector3(360f, 240f, 0f));
            attack2State.motion = attack2Clip;

            AnimatorState attack3State = sm.AddState("Goku_Attack3", new Vector3(600f, 240f, 0f));
            attack3State.motion = attack3Clip;

            AnimatorState airKickState = sm.AddState("Goku_AirKick", new Vector3(120f, 340f, 0f));
            airKickState.motion = airKickClip;

            AnimatorState kiBlastState = sm.AddState("Goku_KiBlast", new Vector3(360f, 340f, 0f));
            kiBlastState.motion = kiBlastClip;

            AnimatorState kamehamehaState = sm.AddState("Goku_Kamehameha", new Vector3(600f, 340f, 0f));
            kamehamehaState.motion = kamehamehaClip;

            AnimatorState hurtState = sm.AddState("Goku_Hurt", new Vector3(840f, 240f, 0f));
            hurtState.motion = hurtClip;

            AnimatorState teleportState = sm.AddState("Goku_Teleport", new Vector3(20f, 80f, 0f));
            teleportState.motion = teleportClip;

            // --- Transições de Locomoção ---
            AddInstantTransition(idleState, runState, ("Speed", AnimatorConditionMode.Greater, 0.1f));
            AddInstantTransition(runState, idleState, ("Speed", AnimatorConditionMode.Less, 0.1f));

            AddInstantTransition(idleState, jumpState, ("IsGrounded", AnimatorConditionMode.IfNot, 0f), ("VerticalVelocity", AnimatorConditionMode.Greater, 0.1f));
            AddInstantTransition(runState, jumpState, ("IsGrounded", AnimatorConditionMode.IfNot, 0f), ("VerticalVelocity", AnimatorConditionMode.Greater, 0.1f));
            AddInstantTransition(idleState, fallState, ("IsGrounded", AnimatorConditionMode.IfNot, 0f), ("VerticalVelocity", AnimatorConditionMode.Less, -0.1f));
            AddInstantTransition(runState, fallState, ("IsGrounded", AnimatorConditionMode.IfNot, 0f), ("VerticalVelocity", AnimatorConditionMode.Less, -0.1f));

            AddInstantTransition(jumpState, fallState, ("VerticalVelocity", AnimatorConditionMode.Less, -0.1f));

            AddInstantTransition(jumpState, idleState, ("IsGrounded", AnimatorConditionMode.If, 0f), ("Speed", AnimatorConditionMode.Less, 0.1f));
            AddInstantTransition(jumpState, runState, ("IsGrounded", AnimatorConditionMode.If, 0f), ("Speed", AnimatorConditionMode.Greater, 0.1f));
            AddInstantTransition(fallState, idleState, ("IsGrounded", AnimatorConditionMode.If, 0f), ("Speed", AnimatorConditionMode.Less, 0.1f));
            AddInstantTransition(fallState, runState, ("IsGrounded", AnimatorConditionMode.If, 0f), ("Speed", AnimatorConditionMode.Greater, 0.1f));

            // --- Transições de Combate (Any State -> Ataques) ---
            AddAnyStateTransition(sm, attack1State, canTransitionToSelf: false,
                ("Attack", AnimatorConditionMode.If, 0f),
                ("ComboStep", AnimatorConditionMode.Equals, 1f));

            AddAnyStateTransition(sm, attack2State, canTransitionToSelf: false,
                ("Attack", AnimatorConditionMode.If, 0f),
                ("ComboStep", AnimatorConditionMode.Equals, 2f));

            AddAnyStateTransition(sm, attack3State, canTransitionToSelf: false,
                ("Attack", AnimatorConditionMode.If, 0f),
                ("ComboStep", AnimatorConditionMode.Equals, 3f));

            AddAnyStateTransition(sm, airKickState, canTransitionToSelf: false,
                ("AirAttack", AnimatorConditionMode.If, 0f));

            AddAnyStateTransition(sm, kiBlastState, canTransitionToSelf: false,
                ("KiBlast", AnimatorConditionMode.If, 0f));

            AddAnyStateTransition(sm, kamehamehaState, canTransitionToSelf: false,
                ("Special", AnimatorConditionMode.If, 0f));

            AddAnyStateTransition(sm, hurtState, canTransitionToSelf: true,
                ("Hurt", AnimatorConditionMode.If, 0f));

            AddAnyStateTransition(sm, teleportState, canTransitionToSelf: false,
                ("TeleportIntro", AnimatorConditionMode.If, 0f));

            // --- Retorno dos estados de combate para Idle / Run / Fall ---
            AnimatorState[] attackStates =
            {
                attack1State,
                attack2State,
                attack3State,
                airKickState,
                kiBlastState,
                kamehamehaState
            };

            foreach (AnimatorState attackState in attackStates)
            {
                AddInstantTransition(attackState, idleState,
                    ("IsAttacking", AnimatorConditionMode.IfNot, 0f),
                    ("IsGrounded", AnimatorConditionMode.If, 0f),
                    ("Speed", AnimatorConditionMode.Less, 0.1f));

                AddInstantTransition(attackState, runState,
                    ("IsAttacking", AnimatorConditionMode.IfNot, 0f),
                    ("IsGrounded", AnimatorConditionMode.If, 0f),
                    ("Speed", AnimatorConditionMode.Greater, 0.1f));

                AddInstantTransition(attackState, fallState,
                    ("IsAttacking", AnimatorConditionMode.IfNot, 0f),
                    ("IsGrounded", AnimatorConditionMode.IfNot, 0f));
            }

            // Retorno de Hurt por Exit Time
            AddExitTimeTransition(hurtState, idleState, 0.95f, ("IsGrounded", AnimatorConditionMode.If, 0f));
            AddExitTimeTransition(hurtState, fallState, 0.95f, ("IsGrounded", AnimatorConditionMode.IfNot, 0f));

            // Retorno automático do Teletransporte de introdução para Idle ao terminar (sem loop)
            AddExitTimeTransition(teleportState, idleState, 0.98f);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return controller;
        }

        /// <summary>
        /// Fatia automaticamente os sprites de ataque e projéteis em GOKU-SPRITES.png preservando os sprites existentes.
        /// </summary>
        private static void EnsureCombatSpritesSliced()
        {
            EnsureSpritesSlicedOnSheet(GokuSheetPath, 24f, CombatSpriteSlices);
        }

        private static void EnsureSpritesSlicedOnSheet(string sheetPath, float pixelsPerUnit, SpriteSliceDefinition[] slices)
        {
            TextureImporter importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[DragonBallSceneSetup] Textura não encontrada em '{sheetPath}'.");
                return;
            }

            bool importerChanged = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importerChanged = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Multiple)
            {
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importerChanged = true;
            }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit))
            {
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importerChanged = true;
            }
            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                importerChanged = true;
            }

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
            {
                Debug.LogError("[DragonBallSceneSetup] ISpriteEditorDataProvider indisponível. Verifique o pacote com.unity.2d.sprite.");
                return;
            }

            dataProvider.InitSpriteEditorDataProvider();

            List<SpriteRect> spriteRects = dataProvider.GetSpriteRects().ToList();
            ISpriteNameFileIdDataProvider nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            List<SpriteNameFileIdPair> nameFileIdPairs = nameFileIdProvider != null
                ? nameFileIdProvider.GetNameFileIdPairs().ToList()
                : new List<SpriteNameFileIdPair>();

            bool modified = importerChanged;

            foreach (SpriteSliceDefinition def in slices)
            {
                SpriteRect existing = spriteRects.FirstOrDefault(r => r.name == def.Name);
                if (existing != null)
                {
                    if (existing.rect != def.Rect || existing.alignment != def.Alignment || existing.pivot != def.Pivot)
                    {
                        existing.rect = def.Rect;
                        existing.alignment = def.Alignment;
                        existing.pivot = def.Pivot;
                        modified = true;
                    }
                    continue;
                }

                GUID newGuid = GUID.Generate();
                SpriteRect newRect = new SpriteRect
                {
                    name = def.Name,
                    spriteID = newGuid,
                    rect = def.Rect,
                    alignment = def.Alignment,
                    pivot = def.Pivot
                };

                spriteRects.Add(newRect);
                nameFileIdPairs.Add(new SpriteNameFileIdPair(def.Name, newGuid));
                modified = true;
            }

            if (modified)
            {
                dataProvider.SetSpriteRects(spriteRects.ToArray());
                if (nameFileIdProvider != null)
                {
                    nameFileIdProvider.SetNameFileIdPairs(nameFileIdPairs);
                }
                dataProvider.Apply();
                importer.SaveAndReimport();
                Debug.Log($"[DragonBallSceneSetup] Sprites fatiados automaticamente em '{sheetPath}'.");
            }
        }

        private static void ConfigureGokuCombatOnScene(GameObject gokuObj, AnimatorController controller, Sprite fallbackSprite)
        {
            Dictionary<string, Sprite> spriteMap = AssetDatabase
                .LoadAllAssetsAtPath(GokuSheetPath)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());

            // 1. Cria Prefabs de projéteis
            EnsureFolderExists(CombatPrefabsFolder);
            KiProjectile kiBlastPrefab = CreateOrUpdateProjectilePrefab(
                KiBlastPrefabPath,
                "KiBlastPrefab",
                spriteMap.TryGetValue("Goku_KiBlast_Projectile", out Sprite kiSprite) ? kiSprite : null,
                localScale: new Vector3(1.15f, 1.15f, 1f),
                useBoxCollider: false,
                colliderSize: new Vector2(0.85f, 0.65f),
                circleRadius: 0.42f
            );

            KiProjectile kamehamehaPrefab = CreateOrUpdateProjectilePrefab(
                KamehamehaPrefabPath,
                "KamehamehaBeamPrefab",
                spriteMap.TryGetValue("Goku_Kamehameha_Beam", out Sprite beamSprite) ? beamSprite : null,
                localScale: new Vector3(0.45f, 0.45f, 1f),
                useBoxCollider: true,
                colliderSize: new Vector2(14.5f, 3.2f),
                circleRadius: 0.5f
            );

            // 2. Cria ScriptableObjects AttackData
            EnsureFolderExists(AttacksDataFolder);
            AttackData combo1 = CreateOrUpdateAttackData($"{AttacksDataFolder}/Attack_Combo1_Jab.asset", data =>
            {
                data.attackName = "Soco Jab";
                data.category = AttackCategory.MeleeGround;
                data.animatorTrigger = "Attack";
                data.animatorStateName = "Goku_Attack1";
                data.damage = 8f;
                data.knockbackForce = new Vector2(3f, 0.6f);
                data.hitstunDuration = 0.2f;
                data.hitstopDuration = 0.04f;
                data.forwardLungeSpeed = 2.8f;
                data.hitboxShape = HitboxShape.Box;
                data.hitboxOffset = new Vector2(0.3f, 0f);
                data.hitboxSize = new Vector2(1.1f, 0.9f);
                data.kiCost = 0f;
                data.kiGainOnHit = 6f;
                data.cooldown = 0f;
                data.totalDuration = 0.32f;
                data.fallbackComboWindowNormalized = 0.5f;
                data.lockMovement = true;
                data.suspendGravity = false;
            });

            AttackData combo2 = CreateOrUpdateAttackData($"{AttacksDataFolder}/Attack_Combo2_Cross.asset", data =>
            {
                data.attackName = "Soco Cruzado";
                data.category = AttackCategory.MeleeGround;
                data.animatorTrigger = "Attack";
                data.animatorStateName = "Goku_Attack2";
                data.damage = 10f;
                data.knockbackForce = new Vector2(4.2f, 1.0f);
                data.hitstunDuration = 0.22f;
                data.hitstopDuration = 0.05f;
                data.forwardLungeSpeed = 3.2f;
                data.hitboxShape = HitboxShape.Box;
                data.hitboxOffset = new Vector2(0.35f, 0.05f);
                data.hitboxSize = new Vector2(1.2f, 0.95f);
                data.kiCost = 0f;
                data.kiGainOnHit = 8f;
                data.cooldown = 0f;
                data.totalDuration = 0.34f;
                data.fallbackComboWindowNormalized = 0.5f;
                data.lockMovement = true;
                data.suspendGravity = false;
            });

            AttackData combo3 = CreateOrUpdateAttackData($"{AttacksDataFolder}/Attack_Combo3_Kick.asset", data =>
            {
                data.attackName = "Chute Giratório Finalizador";
                data.category = AttackCategory.MeleeGround;
                data.animatorTrigger = "Attack";
                data.animatorStateName = "Goku_Attack3";
                data.damage = 18f;
                data.knockbackForce = new Vector2(10.5f, 4.5f);
                data.hitstunDuration = 0.35f;
                data.hitstopDuration = 0.085f;
                data.forwardLungeSpeed = 4.2f;
                data.hitboxShape = HitboxShape.Box;
                data.hitboxOffset = new Vector2(0.45f, 0.1f);
                data.hitboxSize = new Vector2(1.45f, 1.1f);
                data.kiCost = 0f;
                data.kiGainOnHit = 12f;
                data.cooldown = 0f;
                data.totalDuration = 0.42f;
                data.fallbackComboWindowNormalized = 0.7f;
                data.lockMovement = true;
                data.suspendGravity = false;
            });

            AttackData airKick = CreateOrUpdateAttackData($"{AttacksDataFolder}/Attack_AirKick.asset", data =>
            {
                data.attackName = "Chute Aéreo";
                data.category = AttackCategory.MeleeAir;
                data.animatorTrigger = "AirAttack";
                data.animatorStateName = "Goku_AirKick";
                data.damage = 12f;
                data.knockbackForce = new Vector2(6.5f, -2.0f);
                data.hitstunDuration = 0.25f;
                data.hitstopDuration = 0.055f;
                data.forwardLungeSpeed = 2.0f;
                data.hitboxShape = HitboxShape.Circle;
                data.hitboxOffset = new Vector2(0.4f, -0.15f);
                data.hitboxRadius = 0.75f;
                data.kiCost = 0f;
                data.kiGainOnHit = 8f;
                data.cooldown = 0.15f;
                data.totalDuration = 0.36f;
                data.lockMovement = false;
                data.suspendGravity = false;
            });

            AttackData kiBlast = CreateOrUpdateAttackData($"{AttacksDataFolder}/Attack_KiBlast.asset", data =>
            {
                data.attackName = "Ki Blast";
                data.category = AttackCategory.KiBlast;
                data.animatorTrigger = "KiBlast";
                data.animatorStateName = "Goku_KiBlast";
                data.damage = 12f;
                data.knockbackForce = new Vector2(5.5f, 1.2f);
                data.hitstunDuration = 0.2f;
                data.hitstopDuration = 0.035f;
                data.forwardLungeSpeed = 0f;
                data.projectilePrefab = kiBlastPrefab;
                data.projectileSpeed = 17f;
                data.projectileLifetime = 1.6f;
                data.projectilePiercing = false;
                data.projectileSpawnOffset = Vector2.zero;
                data.kiCost = 15f;
                data.kiGainOnHit = 0f;
                data.cooldown = 0.32f;
                data.totalDuration = 0.40f;
                data.lockMovement = true;
                data.suspendGravity = false;
            });

            AttackData kamehameha = CreateOrUpdateAttackData($"{AttacksDataFolder}/Attack_Kamehameha.asset", data =>
            {
                data.attackName = "Kamehameha";
                data.category = AttackCategory.SpecialBeam;
                data.animatorTrigger = "Special";
                data.animatorStateName = "Goku_Kamehameha";
                data.damage = 45f;
                data.knockbackForce = new Vector2(14f, 5f);
                data.hitstunDuration = 0.5f;
                data.hitstopDuration = 0.11f;
                data.forwardLungeSpeed = 0f;
                data.projectilePrefab = kamehamehaPrefab;
                data.projectileSpeed = 20f;
                data.projectileLifetime = 1.4f;
                data.projectilePiercing = true;
                data.projectileSpawnOffset = new Vector2(2.8f, 0f);
                data.kiCost = 50f;
                data.kiGainOnHit = 0f;
                data.cooldown = 2.5f;
                data.totalDuration = 0.92f;
                data.lockMovement = true;
                data.suspendGravity = true;
            });

            // 3. Conecta componentes e pontos de origem no Goku
            Animator anim = GetOrAdd<Animator>(gokuObj);
            anim.runtimeAnimatorController = controller;

            GokuController gokuController = GetOrAdd<GokuController>(gokuObj);
            KiSystem kiSystem = GetOrAdd<KiSystem>(gokuObj);
            HitstopController hitstopController = GetOrAdd<HitstopController>(gokuObj);
            EnsureGokuHealthAndHurtbox(gokuObj);
            HealthSystem gokuHealth = GetOrAdd<HealthSystem>(gokuObj);
            GokuCombatController combatController = GetOrAdd<GokuCombatController>(gokuObj);

            Transform attackPoint = EnsureChildTransform(gokuObj.transform, "AttackPoint", new Vector3(0.65f, 1.0f, 0f));
            Transform firePoint = EnsureChildTransform(gokuObj.transform, "FirePoint", new Vector3(0.85f, 1.05f, 0f));

            int enemyLayer = LayerMask.NameToLayer("Enemy");

            SerializedObject combatSo = new SerializedObject(combatController);
            combatSo.FindProperty("gokuController").objectReferenceValue = gokuController;
            combatSo.FindProperty("kiSystem").objectReferenceValue = kiSystem;
            combatSo.FindProperty("hitstopController").objectReferenceValue = hitstopController;
            combatSo.FindProperty("healthSystem").objectReferenceValue = gokuHealth;
            combatSo.FindProperty("attackPoint").objectReferenceValue = attackPoint;
            combatSo.FindProperty("firePoint").objectReferenceValue = firePoint;

            SerializedProperty comboProp = combatSo.FindProperty("groundComboAttacks");
            comboProp.arraySize = 3;
            comboProp.GetArrayElementAtIndex(0).objectReferenceValue = combo1;
            comboProp.GetArrayElementAtIndex(1).objectReferenceValue = combo2;
            comboProp.GetArrayElementAtIndex(2).objectReferenceValue = combo3;

            combatSo.FindProperty("airAttack").objectReferenceValue = airKick;
            combatSo.FindProperty("kiBlastAttack").objectReferenceValue = kiBlast;
            combatSo.FindProperty("specialAttack").objectReferenceValue = null;

            if (enemyLayer != -1)
            {
                combatSo.FindProperty("enemyLayer").intValue = 1 << enemyLayer;
            }
            combatSo.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.SaveAssets();
        }

        private static KiProjectile CreateOrUpdateProjectilePrefab(
            string prefabPath,
            string objectName,
            Sprite sprite,
            Vector3 localScale,
            bool useBoxCollider,
            Vector2 colliderSize,
            float circleRadius)
        {
            GameObject tempObj = new GameObject(objectName);
            tempObj.transform.localScale = localScale;

            SpriteRenderer sr = tempObj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 12;

            Rigidbody2D rb = tempObj.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            if (useBoxCollider)
            {
                BoxCollider2D box = tempObj.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = colliderSize;
            }
            else
            {
                CircleCollider2D circle = tempObj.AddComponent<CircleCollider2D>();
                circle.isTrigger = true;
                circle.radius = circleRadius;
            }

            KiProjectile projectile = tempObj.AddComponent<KiProjectile>();
            int groundLayer = LayerMask.NameToLayer("Ground");
            SerializedObject projSo = new SerializedObject(projectile);
            projSo.FindProperty("spriteRenderer").objectReferenceValue = sr;
            if (groundLayer != -1)
            {
                projSo.FindProperty("obstacleLayer").intValue = 1 << groundLayer;
            }
            projSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(tempObj, prefabPath);
            Object.DestroyImmediate(tempObj);

            return AssetDatabase.LoadAssetAtPath<KiProjectile>(prefabPath);
        }

        private static AttackData CreateOrUpdateAttackData(string assetPath, System.Action<AttackData> configure)
        {
            AttackData asset = AssetDatabase.LoadAssetAtPath<AttackData>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<AttackData>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            configure(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Sprite[] GetSprites(Dictionary<string, Sprite> map, params string[] names)
        {
            List<Sprite> list = new List<Sprite>();
            foreach (string name in names)
            {
                if (map.TryGetValue(name, out Sprite sprite))
                {
                    list.Add(sprite);
                }
            }
            return list.ToArray();
        }

        private static AnimationClip CreateSpriteClip(
            string path,
            Sprite[] sprites,
            float frameRate,
            bool loop,
            AnimationEvent[] events = null)
        {
            AnimationClip clip = new AnimationClip { frameRate = frameRate };
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (sprites != null && sprites.Length > 0)
            {
                EditorCurveBinding binding = new EditorCurveBinding
                {
                    type = typeof(SpriteRenderer),
                    path = string.Empty,
                    propertyName = "m_Sprite"
                };

                int keyCount = sprites.Length > 1 ? sprites.Length + 1 : 1;
                ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[keyCount];
                for (int i = 0; i < sprites.Length; i++)
                {
                    keys[i] = new ObjectReferenceKeyframe
                    {
                        time = i / frameRate,
                        value = sprites[i]
                    };
                }

                if (keyCount > sprites.Length)
                {
                    keys[sprites.Length] = new ObjectReferenceKeyframe
                    {
                        time = sprites.Length / frameRate,
                        value = loop ? sprites[0] : sprites[sprites.Length - 1]
                    };
                }

                AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            }

            if (events != null && events.Length > 0)
            {
                AnimationUtility.SetAnimationEvents(clip, events);
            }

            if (File.Exists(path))
            {
                AssetDatabase.DeleteAsset(path);
            }

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static AnimationEvent MakeAnimEvent(float time, string functionName)
        {
            return new AnimationEvent
            {
                time = time,
                functionName = functionName
            };
        }

        private static void AddInstantTransition(
            AnimatorState from,
            AnimatorState to,
            params (string param, AnimatorConditionMode mode, float threshold)[] conditions)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.hasFixedDuration = true;

            foreach (var (param, mode, threshold) in conditions)
            {
                t.AddCondition(mode, threshold, param);
            }
        }

        private static void AddExitTimeTransition(
            AnimatorState from,
            AnimatorState to,
            float exitTime,
            params (string param, AnimatorConditionMode mode, float threshold)[] conditions)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = 0f;
            t.hasFixedDuration = true;

            foreach (var (param, mode, threshold) in conditions)
            {
                t.AddCondition(mode, threshold, param);
            }
        }

        private static void AddAnyStateTransition(
            AnimatorStateMachine sm,
            AnimatorState to,
            bool canTransitionToSelf,
            params (string param, AnimatorConditionMode mode, float threshold)[] conditions)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.hasFixedDuration = true;
            t.canTransitionToSelf = canTransitionToSelf;

            foreach (var (param, mode, threshold) in conditions)
            {
                t.AddCondition(mode, threshold, param);
            }
        }

        private static Transform EnsureChildTransform(Transform parent, string childName, Vector3 localPosition)
        {
            Transform child = parent.Find(childName);
            if (child == null)
            {
                GameObject obj = new GameObject(childName);
                obj.transform.SetParent(parent);
                child = obj.transform;
            }
            child.localPosition = localPosition;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;
            return child;
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
                AssetDatabase.Refresh();
            }
        }

        private static T GetOrAdd<T>(GameObject obj) where T : Component
        {
            T comp = obj.GetComponent<T>();
            return comp != null ? comp : obj.AddComponent<T>();
        }

        private static void TrySetTag(GameObject obj, string tag)
        {
            try
            {
                obj.tag = tag;
            }
            catch
            {
                Debug.LogWarning($"[DragonBallSceneSetup] Tag '{tag}' not registered in TagManager yet.", obj);
            }
        }
    }
}
#endif
