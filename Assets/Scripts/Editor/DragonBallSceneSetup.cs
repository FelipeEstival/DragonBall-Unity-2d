#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DragonBall.Combat;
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
        private const string LifeBarSheetPath = "Assets/Sprites/life-bar.png";
        private const string CommandsTexturePath = "Assets/Sprites/COMANDOS.png";
        private const string NamekBgPath = "Assets/Sprites/NAMEKUZEI-BACKGROUND.jpg";
        private const string GroundSpritePath = "Assets/Sprites/NOVO-CHAO-NAMEKUZEI.png";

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

            bool hudMissingInScene = GameObject.Find("CombatHUDCanvas") == null && gokuObj != null;
            bool hudHasOldSpecialHint = GameObject.Find("SpecialCommandsHint") != null;
            if (hudMissingInScene || hudHasOldSpecialHint)
            {
                SetupCombatHUD();
            }

            // Sincroniza Goku na cena caso ainda esteja com Kamehameha ou Combo multi-hit atribuídos
            if (gokuObj != null)
            {
                GokuCombatController combat = gokuObj.GetComponent<GokuCombatController>();
                if (combat != null)
                {
                    SerializedObject combatSo = new SerializedObject(combat);
                    SerializedProperty comboProp = combatSo.FindProperty("groundComboAttacks");
                    SerializedProperty specialProp = combatSo.FindProperty("specialAttack");
                    bool needsSimplify = comboProp.arraySize > 1 || specialProp.objectReferenceValue != null;
                    if (needsSimplify)
                    {
                        if (comboProp.arraySize > 1)
                        {
                            comboProp.arraySize = 1;
                        }
                        specialProp.objectReferenceValue = null;
                        combatSo.ApplyModifiedPropertiesWithoutUndo();
                        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                        EditorSceneManager.SaveOpenScenes();
                    }
                }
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

            // 2. Background
            GameObject bgObj = GameObject.Find("NamekBackground") ?? new GameObject("NamekBackground");
            bgObj.transform.position = new Vector3(0f, 0.3f, 10f);
            bgObj.transform.localScale = new Vector3(2.45f, 2.45f, 1f);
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

            float tileWidth = groundSprite != null ? groundSprite.bounds.size.x : 6.55f;
            string[] tileNames = { "GroundTile_Left", "GroundTile_Center", "GroundTile_Right" };
            for (int i = 0; i < tileNames.Length; i++)
            {
                Transform child = groundObj.transform.Find(tileNames[i]);
                GameObject tileObj = child != null ? child.gameObject : new GameObject(tileNames[i]);
                tileObj.transform.SetParent(groundObj.transform);
                tileObj.transform.localPosition = new Vector3((i - 1) * tileWidth, 0f, 0f);
                tileObj.transform.localScale = Vector3.one;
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

            // 5. Sistema de Combate completo + Capitão Ginyu + HUD (Life-bar & Comandos)
            ConfigureGokuCombatOnScene(gokuObj, controller, idleSprite);
            SetupCaptainGinyuEnemy();
            SetupCombatHUD();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] Cena base de Namekusei, Goku, Capitão Ginyu e HUD configurados com sucesso!");
        }

        [MenuItem("Tools/Dragon Ball/Setup Combat HUD (Life-bar & Comandos)")]
        public static void SetupCombatHUD()
        {
            // Carrega os 6 estágios já fatiados de life-bar.png (life-bar_0 cheia -> life-bar_5 vazia)
            Dictionary<string, Sprite> lifeBarMap = AssetDatabase
                .LoadAllAssetsAtPath(LifeBarSheetPath)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());

            Sprite[] lifeStages =
            {
                lifeBarMap.TryGetValue("life-bar_0", out Sprite s0) ? s0 : null,
                lifeBarMap.TryGetValue("life-bar_1", out Sprite s1) ? s1 : null,
                lifeBarMap.TryGetValue("life-bar_2", out Sprite s2) ? s2 : null,
                lifeBarMap.TryGetValue("life-bar_3", out Sprite s3) ? s3 : null,
                lifeBarMap.TryGetValue("life-bar_4", out Sprite s4) ? s4 : null,
                lifeBarMap.TryGetValue("life-bar_5", out Sprite s5) ? s5 : null
            };

            if (lifeStages[0] == null)
            {
                Debug.LogWarning($"[DragonBallSceneSetup] Sprites de '{LifeBarSheetPath}' não encontrados. Verifique se o arquivo está em Sprite Mode = Multiple.");
            }

            Texture2D commandsTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CommandsTexturePath);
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

            // --- 1. HUD do Goku (Canto Superior Esquerdo) ---
            RectTransform gokuPanel = CreateHudContainer(
                canvasObj.transform,
                "GokuHUD",
                anchorMin: new Vector2(0f, 1f),
                anchorMax: new Vector2(0f, 1f),
                pivot: new Vector2(0f, 1f),
                anchoredPos: new Vector2(36f, -26f),
                size: new Vector2(490f, 132f),
                uiLayer
            );

            Text gokuNameText = CreateHudText(
                gokuPanel,
                "GokuLabel",
                "GOKU   100/100",
                builtinFont,
                fontSize: 24,
                alignment: TextAnchor.MiddleLeft,
                color: new Color(1f, 0.92f, 0.45f, 1f),
                anchoredPos: new Vector2(14f, -4f),
                size: new Vector2(450f, 32f),
                anchorTopLeft: true,
                uiLayer
            );

            CreateSpriteLifeBar(
                gokuPanel,
                "GokuLifeBar",
                lifeStages,
                gokuHealth,
                autoFindTag: "Player",
                displayName: "GOKU",
                label: gokuNameText,
                anchoredPos: new Vector2(0f, -38f),
                size: new Vector2(470f, 64f),
                anchorTopLeft: true,
                uiLayer
            );

            // Barra de Ki logo abaixo da Life-bar do Goku
            CreateKiBar(
                gokuPanel,
                gokuKi,
                builtinUiSprite,
                builtinFont,
                anchoredPos: new Vector2(56f, -106f),
                size: new Vector2(360f, 18f),
                uiLayer
            );

            // --- 2. HUD do Capitão Ginyu (Canto Superior Direito) ---
            RectTransform ginyuPanel = CreateHudContainer(
                canvasObj.transform,
                "GinyuHUD",
                anchorMin: new Vector2(1f, 1f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(1f, 1f),
                anchoredPos: new Vector2(-36f, -26f),
                size: new Vector2(490f, 108f),
                uiLayer
            );

            Text ginyuNameText = CreateHudText(
                ginyuPanel,
                "GinyuLabel",
                "CAPITÃO GINYU   150/150",
                builtinFont,
                fontSize: 24,
                alignment: TextAnchor.MiddleRight,
                color: new Color(0.86f, 0.65f, 1f, 1f),
                anchoredPos: new Vector2(-14f, -4f),
                size: new Vector2(450f, 32f),
                anchorTopLeft: false,
                uiLayer
            );

            CreateSpriteLifeBar(
                ginyuPanel,
                "GinyuLifeBar",
                lifeStages,
                ginyuHealth,
                autoFindTag: "Enemy",
                displayName: "CAPITÃO GINYU",
                label: ginyuNameText,
                anchoredPos: new Vector2(0f, -38f),
                size: new Vector2(470f, 64f),
                anchorTopLeft: false,
                uiLayer
            );

            // --- 3. Lista Visual de Comandos (Canto Inferior Esquerdo usando COMANDOS.png) ---
            CreateCommandsPanel(canvasObj.transform, commandsTexture, builtinUiSprite, builtinFont, uiLayer);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[DragonBallSceneSetup] HUD de Combate (Life-bar do Goku/Ginyu, Barra de Ki e Lista de Comandos) configurado!");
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
            int uiLayer)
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
            img.preserveAspect = true;
            img.raycastTarget = false;

            SpriteLifeBarUI lifeBarUI = obj.GetComponent<SpriteLifeBarUI>();
            SerializedObject so = new SerializedObject(lifeBarUI);
            so.FindProperty("targetHealth").objectReferenceValue = targetHealth;
            so.FindProperty("autoFindTag").stringValue = autoFindTag;
            so.FindProperty("barImage").objectReferenceValue = img;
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
            Sprite uiSprite,
            Font font,
            Vector2 anchoredPos,
            Vector2 size,
            int uiLayer)
        {
            GameObject bgObj = new GameObject("GokuKiBar", typeof(RectTransform), typeof(Image), typeof(KiBarUI));
            bgObj.transform.SetParent(parent, false);
            if (uiLayer != -1)
            {
                bgObj.layer = uiLayer;
            }

            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 1f);
            bgRt.anchorMax = new Vector2(0f, 1f);
            bgRt.pivot = new Vector2(0f, 1f);
            bgRt.anchoredPosition = anchoredPos;
            bgRt.sizeDelta = size;

            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.sprite = uiSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.05f, 0.08f, 0.16f, 0.88f);
            bgImg.raycastTarget = false;

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(bgObj.transform, false);
            if (uiLayer != -1)
            {
                fillObj.layer = uiLayer;
            }

            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);

            Image fillImg = fillObj.GetComponent<Image>();
            fillImg.sprite = uiSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.color = new Color(0.15f, 0.78f, 1f, 1f);
            fillImg.raycastTarget = false;

            Text kiLabel = CreateHudText(
                bgObj.transform,
                "KiLabel",
                "KI  100/100",
                font,
                fontSize: 13,
                alignment: TextAnchor.MiddleCenter,
                color: Color.white,
                anchoredPos: Vector2.zero,
                size: size,
                anchorTopLeft: true,
                uiLayer
            );

            KiBarUI kiBarUI = bgObj.GetComponent<KiBarUI>();
            SerializedObject so = new SerializedObject(kiBarUI);
            so.FindProperty("targetKi").objectReferenceValue = gokuKi;
            so.FindProperty("fillImage").objectReferenceValue = fillImg;
            so.FindProperty("kiLabel").objectReferenceValue = kiLabel;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateCommandsPanel(
            Transform canvasTransform,
            Texture2D commandsTexture,
            Sprite uiSprite,
            Font font,
            int uiLayer)
        {
            GameObject panelObj = new GameObject("CommandsPanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(CommandsHintUI));
            panelObj.transform.SetParent(canvasTransform, false);
            if (uiLayer != -1)
            {
                panelObj.layer = uiLayer;
            }

            RectTransform panelRt = panelObj.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 0f);
            panelRt.anchorMax = new Vector2(0f, 0f);
            panelRt.pivot = new Vector2(0f, 0f);
            panelRt.anchoredPosition = new Vector2(24f, 18f);
            panelRt.sizeDelta = new Vector2(560f, 114f);

            Image panelBg = panelObj.GetComponent<Image>();
            panelBg.sprite = uiSprite;
            panelBg.type = Image.Type.Sliced;
            panelBg.color = new Color(0.05f, 0.08f, 0.14f, 0.65f);
            panelBg.raycastTarget = false;

            // Arte original COMANDOS.png recortada exatamente na região [W][A][S][D] Movimento  [K][J] Ataques
            if (commandsTexture != null)
            {
                GameObject imgObj = new GameObject("CommandsArtwork", typeof(RectTransform), typeof(RawImage));
                imgObj.transform.SetParent(panelObj.transform, false);
                if (uiLayer != -1)
                {
                    imgObj.layer = uiLayer;
                }

                RectTransform imgRt = imgObj.GetComponent<RectTransform>();
                imgRt.anchorMin = new Vector2(0.5f, 0.5f);
                imgRt.anchorMax = new Vector2(0.5f, 0.5f);
                imgRt.pivot = new Vector2(0.5f, 0.5f);
                imgRt.anchoredPosition = Vector2.zero;
                imgRt.sizeDelta = new Vector2(530f, 96f);

                RawImage rawImg = imgObj.GetComponent<RawImage>();
                rawImg.texture = commandsTexture;
                // Recorte proporcional exato da faixa de comandos (x=48..896, y=28..182 em 1920x1080)
                rawImg.uvRect = new Rect(48f / 1920f, 28f / 1080f, 848f / 1920f, 154f / 1080f);
                rawImg.raycastTarget = false;
            }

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
            healthSo.FindProperty("maxHealth").floatValue = 150f;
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
            combatSo.FindProperty("attackCooldown").floatValue = 1.25f;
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

            // Idle <-> Walk
            AddInstantTransition(idleState, walkState,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Greater, 0.1f));
            AddInstantTransition(walkState, idleState,
                ("Speed", AnimatorConditionMode.Less, 0.1f));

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
                ("Speed", AnimatorConditionMode.Less, 0.1f));
            AddInstantTransition(attackState, walkState,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("IsAttacking", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Greater, 0.1f));

            // Retorno de Hurt -> Idle / Walk após concluir animação
            AddExitTimeTransition(hurtState, idleState, 0.95f,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Less, 0.1f));
            AddExitTimeTransition(hurtState, walkState, 0.95f,
                ("IsDead", AnimatorConditionMode.IfNot, 0f),
                ("Speed", AnimatorConditionMode.Greater, 0.1f));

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

            if (File.Exists(AnimatorControllerPath))
            {
                AssetDatabase.DeleteAsset(AnimatorControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorControllerPath);

            // Parâmetros de locomoção
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("VerticalVelocity", AnimatorControllerParameterType.Float);

            // Parâmetros de combate
            controller.AddParameter("IsAttacking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("ComboStep", AnimatorControllerParameterType.Int);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("AirAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("KiBlast", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Special", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);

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
            comboProp.arraySize = 1;
            comboProp.GetArrayElementAtIndex(0).objectReferenceValue = combo1;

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
