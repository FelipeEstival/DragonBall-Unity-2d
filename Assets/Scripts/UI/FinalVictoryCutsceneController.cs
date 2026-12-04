using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using DragonBall.Core;

namespace DragonBall.UI
{
    /// <summary>
    /// Controla a Cutscene Final de Vitória após derrotar o Freeza na última fase:
    /// 1. Oculta o HUD de combate e faz fade suave para o fundo estrelado escuro;
    /// 2. Exibe as 7 Esferas do Dragão em arco centralizado (surgimento progressivo,
    ///    flutuação suave e brilho pulsante) junto ao texto:
    ///    "7 esferas coletadas, hora de voltar para casa" (visível por ~3.5s);
    /// 3. Faz fade-out das esferas e do texto, exibindo o Título do Jogo centralizado
    ///    com fade-in e leve scale-up;
    /// 4. Exibe o botão "Voltar ao Menu", resetando o estado da partida ao clicar.
    /// </summary>
    public class FinalVictoryCutsceneController : MonoBehaviour
    {
        private const string FinalMessageText = "7 esferas coletadas, hora de voltar para casa";
        private const string ReturnButtonText = "Voltar ao Menu";

        [Header("Assets da Cutscene (Pixel Art / Point)")]
        [Tooltip("Frames animados do fundo estrelado (gerados de fundo-CENAFINAL.gif).")]
        [SerializeField] private Sprite[] backgroundFrames;
        [Tooltip("Sprite estático de fallback (fundo-CENAFINAL.gif).")]
        [SerializeField] private Sprite fallbackBackgroundSprite;
        [Tooltip("Os 7 sprites das Esferas do Dragão (1 a 7 estrelas) de 7-ESFERAS.png.")]
        [SerializeField] private Sprite[] dragonBallSprites;
        [Tooltip("Sprite de brilho atrás das Esferas do Dragão (ESFERA-BRILHO.png).")]
        [SerializeField] private Sprite dragonBallGlowSprite;
        [Tooltip("Sprite completo do Título do Jogo (MENU-LOGO-DB_Full).")]
        [SerializeField] private Sprite gameTitleSprite;
        [Tooltip("Fonte pixel art utilizada nos textos e botão.")]
        [SerializeField] private Font pixelFont;

        [Header("Navegação")]
        [SerializeField] private string menuSceneName = "MainMenu";
        [SerializeField] private int canvasSortingOrder = 500;

        [Header("Tempos da Sequência")]
        [SerializeField, Min(0f)] private float delayBeforeStart = 0.55f;
        [SerializeField, Min(0.1f)] private float backgroundFadeInDuration = 0.85f;
        [SerializeField, Min(1f)] private float backgroundAnimationFps = 7f;
        [SerializeField, Min(0.05f)] private float ballStaggerDelay = 0.14f;
        [SerializeField, Min(0.1f)] private float ballPopDuration = 0.42f;
        [SerializeField, Min(0.1f)] private float messageFadeInDuration = 0.75f;
        [SerializeField, Min(1f)] private float dragonBallsHoldDuration = 3.5f;
        [SerializeField, Min(0.1f)] private float dragonBallsFadeOutDuration = 0.85f;
        [SerializeField, Min(0.1f)] private float titleFadeInDuration = 1.0f;
        [SerializeField, Min(0f)] private float delayBeforeReturnButton = 0.4f;
        [SerializeField, Min(0.1f)] private float buttonFadeInDuration = 0.55f;
        [SerializeField, Min(0.1f)] private float exitFadeOutDuration = 0.45f;

        private static readonly Color32 AccentGold = new Color32(255, 214, 0, 255);
        private static readonly Color32 MessageColor = new Color32(255, 244, 210, 255);
        private static readonly Color32 OutlineDark = new Color32(8, 16, 48, 255);
        private static readonly Color32 ButtonNormalBg = new Color32(6, 18, 52, 238);
        private static readonly Color32 ButtonHoverBg = new Color32(18, 46, 114, 250);

        private bool isPlaying;
        private bool canConfirmReturn;
        private bool isReturningToMenu;
        private float buttonInputReadyRealtime;

        private Coroutine sequenceRoutine;
        private Coroutine backgroundAnimRoutine;
        private Coroutine ballsFloatRoutine;
        private Coroutine titleFloatRoutine;

        private GameObject cutsceneCanvasObj;
        private CanvasGroup rootGroup;
        private Image backgroundImage;
        private CanvasGroup ballsStageGroup;
        private CanvasGroup messageGroup;
        private RectTransform titleRect;
        private CanvasGroup titleGroup;
        private CanvasGroup returnButtonGroup;
        private Button returnButton;
        private Image fadeOutOverlay;

        private readonly List<RectTransform> ballRects = new List<RectTransform>(7);
        private readonly List<CanvasGroup> ballGroups = new List<CanvasGroup>(7);
        private readonly List<RectTransform> ballGlowRects = new List<RectTransform>(7);
        private readonly List<Image> ballGlowImages = new List<Image>(7);
        private readonly List<Vector2> ballBasePositions = new List<Vector2>(7);
        private RectTransform centralAuraRect;
        private Image centralAuraImage;

        public bool IsPlaying => isPlaying;

        private void OnDestroy()
        {
            StopAllCutsceneCoroutines();
            if (cutsceneCanvasObj != null)
            {
                Destroy(cutsceneCanvasObj);
                cutsceneCanvasObj = null;
            }
        }

        private void Update()
        {
            if (!canConfirmReturn || isReturningToMenu)
            {
                return;
            }

            if (Time.realtimeSinceStartup < buttonInputReadyRealtime)
            {
                return;
            }

            if (WasConfirmKeyPressed())
            {
                OnReturnToMenuClicked();
            }
        }

        /// <summary>
        /// Inicia a Cutscene Final de Vitória após derrotar o Freeza.
        /// </summary>
        public void PlayCutscene()
        {
            if (isPlaying)
            {
                return;
            }

            isPlaying = true;
            isReturningToMenu = false;
            canConfirmReturn = false;

            ResolveFallbackAssetsIfNeeded();
            BuildCutsceneUI();

            StopAllCutsceneCoroutines();
            sequenceRoutine = StartCoroutine(PlayCutsceneSequenceRoutine());
        }

        private IEnumerator PlayCutsceneSequenceRoutine()
        {
            // 1. PREPARAÇÃO: pequena pausa para o jogador absorver o KO do Freeza
            if (delayBeforeStart > 0f)
            {
                yield return new WaitForSecondsRealtime(delayBeforeStart);
            }

            // Oculta todo o HUD de combate e elementos auxiliares
            HideGameplayHud();

            // Transição musical suave para clima emocional de retorno para casa
            if (SoundManager.HasInstance)
            {
                SoundManager.Instance.PlayPreFightMusic(1.2f);
            }

            // Ativa o canvas da cutscene e inicia a animação do fundo estrelado
            cutsceneCanvasObj.SetActive(true);
            StartBackgroundAnimationIfAvailable();

            // Fade-in suave para o fundo estrelado / overlay escuro
            yield return StartCoroutine(FadeCanvasGroup(rootGroup, 0f, 1f, backgroundFadeInDuration));

            yield return new WaitForSecondsRealtime(0.25f);

            // 2. AS 7 ESFERAS DO DRAGÃO + TEXTO
            ballsStageGroup.gameObject.SetActive(true);
            ballsStageGroup.alpha = 1f;

            // Inicia a flutuação suave e brilho pulsante em loop
            ballsFloatRoutine = StartCoroutine(AnimateDragonBallsLoopRoutine());

            // Surgimento progressivo das 7 esferas (da esquerda para a direita / 1★ a 7★)
            int count = ballRects.Count;
            for (int i = 0; i < count; i++)
            {
                StartCoroutine(PopSingleDragonBallRoutine(i));
                if (i < count - 1)
                {
                    yield return new WaitForSecondsRealtime(ballStaggerDelay);
                }
            }

            // Aguarda a última esfera concluir o pop-in
            yield return new WaitForSecondsRealtime(ballPopDuration);

            // Fade-in suave do texto exato
            if (messageGroup != null)
            {
                messageGroup.gameObject.SetActive(true);
                yield return StartCoroutine(FadeCanvasGroup(messageGroup, 0f, 1f, messageFadeInDuration));
            }

            // Mantém as 7 esferas + texto visíveis por ~3.5 segundos
            yield return new WaitForSecondsRealtime(dragonBallsHoldDuration);

            // 3. FADE-OUT DAS ESFERAS E TEXTO -> TÍTULO DO JOGO
            yield return StartCoroutine(FadeCanvasGroup(ballsStageGroup, ballsStageGroup.alpha, 0f, dragonBallsFadeOutDuration));

            if (ballsFloatRoutine != null)
            {
                StopCoroutine(ballsFloatRoutine);
                ballsFloatRoutine = null;
            }
            ballsStageGroup.gameObject.SetActive(false);

            yield return new WaitForSecondsRealtime(0.2f);

            // Exibe o Título do Jogo centralizado com fade-in + leve scale-up
            if (titleRect != null && titleGroup != null)
            {
                titleRect.gameObject.SetActive(true);
                yield return StartCoroutine(AnimateTitleEntranceRoutine());
                titleFloatRoutine = StartCoroutine(AnimateTitleIdleFloatRoutine());
            }

            // 4. BOTÃO "VOLTAR AO MENU"
            if (delayBeforeReturnButton > 0f)
            {
                yield return new WaitForSecondsRealtime(delayBeforeReturnButton);
            }

            if (returnButtonGroup != null && returnButton != null)
            {
                returnButtonGroup.gameObject.SetActive(true);
                returnButtonGroup.interactable = false;
                returnButtonGroup.blocksRaycasts = false;

                yield return StartCoroutine(FadeCanvasGroup(returnButtonGroup, 0f, 1f, buttonFadeInDuration));

                returnButtonGroup.interactable = true;
                returnButtonGroup.blocksRaycasts = true;
                canConfirmReturn = true;
                buttonInputReadyRealtime = Time.realtimeSinceStartup + 0.2f;

                EnsureEventSystemAndFocusButton();
            }
        }

        private IEnumerator PopSingleDragonBallRoutine(int index)
        {
            if (index < 0 || index >= ballRects.Count)
            {
                yield break;
            }

            RectTransform rt = ballRects[index];
            CanvasGroup cg = ballGroups[index];
            if (rt == null || cg == null)
            {
                yield break;
            }

            rt.gameObject.SetActive(true);
            rt.localScale = Vector3.zero;
            cg.alpha = 0f;

            float elapsed = 0f;
            while (elapsed < ballPopDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / ballPopDuration);
                float scale = EaseOutBack(t, 1.45f);
                rt.localScale = Vector3.one * Mathf.Max(0f, scale);
                cg.alpha = Mathf.Clamp01(t * 1.9f);
                yield return null;
            }

            rt.localScale = Vector3.one;
            cg.alpha = 1f;
        }

        private IEnumerator AnimateDragonBallsLoopRoutine()
        {
            float t = 0f;
            while (true)
            {
                t += Time.unscaledDeltaTime;

                if (centralAuraRect != null && centralAuraImage != null)
                {
                    centralAuraRect.Rotate(0f, 0f, -14f * Time.unscaledDeltaTime);
                    float auraPulse = 0.92f + 0.14f * Mathf.Sin(t * 2.2f);
                    centralAuraRect.localScale = Vector3.one * auraPulse;
                    Color c = centralAuraImage.color;
                    c.a = 0.24f + 0.14f * (0.5f + 0.5f * Mathf.Sin(t * 2.6f));
                    centralAuraImage.color = c;
                }

                for (int i = 0; i < ballRects.Count; i++)
                {
                    RectTransform rt = ballRects[i];
                    if (rt == null)
                    {
                        continue;
                    }

                    float phase = i * 0.65f;
                    float floatY = Mathf.Sin(t * 2.5f + phase) * 9f;
                    rt.anchoredPosition = ballBasePositions[i] + new Vector2(0f, floatY);

                    if (i < ballGlowRects.Count && ballGlowRects[i] != null)
                    {
                        ballGlowRects[i].Rotate(0f, 0f, (i % 2 == 0 ? -36f : 36f) * Time.unscaledDeltaTime);
                        float pulse = 0.88f + 0.18f * (0.5f + 0.5f * Mathf.Sin(t * 3.4f + phase));
                        ballGlowRects[i].localScale = Vector3.one * pulse;
                    }

                    if (i < ballGlowImages.Count && ballGlowImages[i] != null)
                    {
                        Color gc = ballGlowImages[i].color;
                        gc.a = 0.42f + 0.34f * (0.5f + 0.5f * Mathf.Sin(t * 3.4f + phase));
                        ballGlowImages[i].color = gc;
                    }
                }

                yield return null;
            }
        }

        private IEnumerator AnimateTitleEntranceRoutine()
        {
            Vector3 startScale = Vector3.one * 0.82f;
            Vector3 endScale = Vector3.one;
            titleRect.localScale = startScale;
            titleGroup.alpha = 0f;

            float elapsed = 0f;
            while (elapsed < titleFadeInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / titleFadeInDuration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                titleRect.localScale = Vector3.LerpUnclamped(startScale, endScale, eased);
                titleGroup.alpha = Mathf.Clamp01(eased * 1.1f);
                yield return null;
            }

            titleRect.localScale = endScale;
            titleGroup.alpha = 1f;
        }

        private IEnumerator AnimateTitleIdleFloatRoutine()
        {
            Vector2 basePos = titleRect.anchoredPosition;
            float t = 0f;
            while (titleRect != null)
            {
                t += Time.unscaledDeltaTime;
                float offsetY = Mathf.Sin(t * 1.6f) * 6f;
                titleRect.anchoredPosition = basePos + new Vector2(0f, offsetY);
                yield return null;
            }
        }

        private void StartBackgroundAnimationIfAvailable()
        {
            if (backgroundImage == null)
            {
                return;
            }

            if (backgroundFrames != null && backgroundFrames.Length > 1)
            {
                backgroundImage.sprite = backgroundFrames[0];
                backgroundAnimRoutine = StartCoroutine(AnimateBackgroundFramesRoutine());
            }
            else if (backgroundFrames != null && backgroundFrames.Length == 1 && backgroundFrames[0] != null)
            {
                backgroundImage.sprite = backgroundFrames[0];
            }
            else if (fallbackBackgroundSprite != null)
            {
                backgroundImage.sprite = fallbackBackgroundSprite;
            }
        }

        private IEnumerator AnimateBackgroundFramesRoutine()
        {
            int frameIndex = 0;
            float frameInterval = 1f / Mathf.Max(1f, backgroundAnimationFps);
            float timer = 0f;

            while (backgroundImage != null && backgroundFrames != null && backgroundFrames.Length > 0)
            {
                timer += Time.unscaledDeltaTime;
                if (timer >= frameInterval)
                {
                    timer -= frameInterval;
                    frameIndex = (frameIndex + 1) % backgroundFrames.Length;
                    if (backgroundFrames[frameIndex] != null)
                    {
                        backgroundImage.sprite = backgroundFrames[frameIndex];
                    }
                }
                yield return null;
            }
        }

        private void OnReturnToMenuClicked()
        {
            if (isReturningToMenu)
            {
                return;
            }

            isReturningToMenu = true;
            canConfirmReturn = false;

            if (returnButtonGroup != null)
            {
                returnButtonGroup.interactable = false;
                returnButtonGroup.blocksRaycasts = false;
            }

            if (SoundManager.HasInstance)
            {
                SoundManager.Instance.PlayMenuConfirm();
            }

            StartCoroutine(ReturnToMainMenuRoutine());
        }

        private IEnumerator ReturnToMainMenuRoutine()
        {
            if (fadeOutOverlay != null)
            {
                fadeOutOverlay.gameObject.SetActive(true);
                fadeOutOverlay.raycastTarget = true;

                float elapsed = 0f;
                while (elapsed < exitFadeOutDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float a = Mathf.Clamp01(elapsed / exitFadeOutDuration);
                    fadeOutOverlay.color = new Color(0f, 0f, 0f, a);
                    yield return null;
                }

                fadeOutOverlay.color = Color.black;
            }

            // Reseta completamente o estado da run/tempo/áudio/EventSystem antes de carregar o Menu Principal
            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            StopAllCutsceneCoroutines();

            if (!string.IsNullOrEmpty(menuSceneName) && Application.CanStreamedLevelBeLoaded(menuSceneName))
            {
                SceneManager.LoadScene(menuSceneName);
            }
            else if (SceneManager.sceneCountInBuildSettings > 0)
            {
                SceneManager.LoadScene(0);
            }
        }

        private void HideGameplayHud()
        {
            MatchIntroManager intro = FindFirstObjectByType<MatchIntroManager>();
            if (intro != null)
            {
                intro.NotifyMatchEnded();
                intro.HideCombatHud();
            }

            CommandsHintUI commandsHint = FindFirstObjectByType<CommandsHintUI>();
            if (commandsHint != null)
            {
                commandsHint.gameObject.SetActive(false);
            }

            // Garante ocultação de containers padrão do HUD de combate caso o MatchIntroManager não tenha referência
            GameObject combatHud = GameObject.Find("CombatHUDGroup");
            if (combatHud != null)
            {
                combatHud.SetActive(false);
            }
        }

        private void BuildCutsceneUI()
        {
            if (cutsceneCanvasObj != null)
            {
                Destroy(cutsceneCanvasObj);
                cutsceneCanvasObj = null;
            }

            ballRects.Clear();
            ballGroups.Clear();
            ballGlowRects.Clear();
            ballGlowImages.Clear();
            ballBasePositions.Clear();

            int uiLayer = LayerMask.NameToLayer("UI");

            cutsceneCanvasObj = new GameObject("FinalVictoryCutsceneCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (uiLayer != -1) cutsceneCanvasObj.layer = uiLayer;

            Canvas canvas = cutsceneCanvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = canvasSortingOrder;

            CanvasScaler scaler = cutsceneCanvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Container raiz com CanvasGroup para o fade-in inicial
            GameObject rootObj = CreateUIObject("CutsceneRoot", cutsceneCanvasObj.transform, uiLayer);
            StretchFull(rootObj.GetComponent<RectTransform>());
            rootGroup = rootObj.AddComponent<CanvasGroup>();
            rootGroup.alpha = 0f;

            // Base preta sólida para cobrir qualquer borda de proporção da tela
            Image solidBlack = rootObj.AddComponent<Image>();
            solidBlack.color = Color.black;
            solidBlack.raycastTarget = true;

            // Fundo estrelado animado (fundo-CENAFINAL) ocupando a tela inteira sem distorcer (AspectEnvelope)
            GameObject bgObj = CreateUIObject("StarfieldBackground", rootObj.transform, uiLayer);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            StretchFull(bgRt);
            backgroundImage = bgObj.AddComponent<Image>();
            backgroundImage.color = Color.white;
            backgroundImage.preserveAspect = false;
            backgroundImage.raycastTarget = false;
            if (fallbackBackgroundSprite != null)
            {
                backgroundImage.sprite = fallbackBackgroundSprite;
            }

            AspectRatioFitter bgFitter = bgObj.AddComponent<AspectRatioFitter>();
            bgFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            bgFitter.aspectRatio = 960f / 384f;

            // Overlay escuro sutil para leitura nítida das Esferas, texto e logo
            GameObject scrimObj = CreateUIObject("DarkAtmosphericOverlay", rootObj.transform, uiLayer);
            StretchFull(scrimObj.GetComponent<RectTransform>());
            Image scrimImg = scrimObj.AddComponent<Image>();
            scrimImg.color = new Color(0.01f, 0.02f, 0.06f, 0.32f);
            scrimImg.raycastTarget = false;

            // =================================================================
            // ETAPA 2: 7 ESFERAS DO DRAGÃO EM ARCO + TEXTO
            // =================================================================
            GameObject ballsStageObj = CreateUIObject("DragonBallsStage", rootObj.transform, uiLayer);
            StretchFull(ballsStageObj.GetComponent<RectTransform>());
            ballsStageGroup = ballsStageObj.AddComponent<CanvasGroup>();
            ballsStageGroup.alpha = 0f;
            ballsStageObj.SetActive(false);

            // Aura central suave girando atrás do arco das 7 esferas
            if (dragonBallGlowSprite != null)
            {
                GameObject auraObj = CreateUIObject("CentralDragonBallAura", ballsStageObj.transform, uiLayer);
                centralAuraRect = auraObj.GetComponent<RectTransform>();
                centralAuraRect.anchorMin = new Vector2(0.5f, 0.5f);
                centralAuraRect.anchorMax = new Vector2(0.5f, 0.5f);
                centralAuraRect.pivot = new Vector2(0.5f, 0.5f);
                centralAuraRect.anchoredPosition = new Vector2(0f, 80f);
                centralAuraRect.sizeDelta = new Vector2(640f, 640f);

                centralAuraImage = auraObj.AddComponent<Image>();
                centralAuraImage.sprite = dragonBallGlowSprite;
                centralAuraImage.color = new Color(1f, 0.85f, 0.25f, 0.28f);
                centralAuraImage.preserveAspect = true;
                centralAuraImage.raycastTarget = false;
            }

            // Cria as 7 Esferas do Dragão em arco harmônico centralizado
            int totalBalls = (dragonBallSprites != null && dragonBallSprites.Length > 0) ? dragonBallSprites.Length : 7;
            float spacingX = 165f;
            float arcBaseY = 45f;
            float arcHeight = 95f;
            float ballSize = 128f;

            for (int i = 0; i < totalBalls; i++)
            {
                float normalized = totalBalls > 1 ? ((float)i / (totalBalls - 1)) * 2f - 1f : 0f; // -1 .. +1
                float posX = normalized * spacingX * 3f;
                float posY = arcBaseY + (1f - normalized * normalized) * arcHeight;
                Vector2 basePos = new Vector2(posX, posY);

                GameObject slotObj = CreateUIObject($"DragonBall_{i + 1}Star", ballsStageObj.transform, uiLayer);
                RectTransform slotRt = slotObj.GetComponent<RectTransform>();
                slotRt.anchorMin = new Vector2(0.5f, 0.5f);
                slotRt.anchorMax = new Vector2(0.5f, 0.5f);
                slotRt.pivot = new Vector2(0.5f, 0.5f);
                slotRt.anchoredPosition = basePos;
                slotRt.sizeDelta = new Vector2(ballSize, ballSize);

                CanvasGroup slotCg = slotObj.AddComponent<CanvasGroup>();
                slotCg.alpha = 0f;

                // Brilho individual pulsante atrás de cada esfera
                RectTransform glowRt = null;
                Image glowImg = null;
                if (dragonBallGlowSprite != null)
                {
                    GameObject glowObj = CreateUIObject("Glow", slotObj.transform, uiLayer);
                    glowRt = glowObj.GetComponent<RectTransform>();
                    glowRt.anchorMin = new Vector2(0.5f, 0.5f);
                    glowRt.anchorMax = new Vector2(0.5f, 0.5f);
                    glowRt.pivot = new Vector2(0.5f, 0.5f);
                    glowRt.anchoredPosition = Vector2.zero;
                    glowRt.sizeDelta = new Vector2(ballSize * 1.55f, ballSize * 1.55f);

                    glowImg = glowObj.AddComponent<Image>();
                    glowImg.sprite = dragonBallGlowSprite;
                    glowImg.color = new Color(1f, 0.9f, 0.35f, 0.65f);
                    glowImg.preserveAspect = true;
                    glowImg.raycastTarget = false;
                }

                // Sprite da Esfera (1★ .. 7★)
                GameObject iconObj = CreateUIObject("Sprite", slotObj.transform, uiLayer);
                RectTransform iconRt = iconObj.GetComponent<RectTransform>();
                StretchFull(iconRt);
                Image iconImg = iconObj.AddComponent<Image>();
                if (dragonBallSprites != null && i < dragonBallSprites.Length && dragonBallSprites[i] != null)
                {
                    iconImg.sprite = dragonBallSprites[i];
                }
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                slotObj.SetActive(false);

                ballRects.Add(slotRt);
                ballGroups.Add(slotCg);
                ballGlowRects.Add(glowRt);
                ballGlowImages.Add(glowImg);
                ballBasePositions.Add(basePos);
            }

            // Texto exato abaixo das 7 esferas
            GameObject msgObj = CreateUIObject("FinalVictoryMessage", ballsStageObj.transform, uiLayer);
            RectTransform msgRt = msgObj.GetComponent<RectTransform>();
            msgRt.anchorMin = new Vector2(0.5f, 0.5f);
            msgRt.anchorMax = new Vector2(0.5f, 0.5f);
            msgRt.pivot = new Vector2(0.5f, 0.5f);
            msgRt.anchoredPosition = new Vector2(0f, -155f);
            msgRt.sizeDelta = new Vector2(1560f, 120f);

            messageGroup = msgObj.AddComponent<CanvasGroup>();
            messageGroup.alpha = 0f;

            Text msgText = msgObj.AddComponent<Text>();
            msgText.text = FinalMessageText;
            msgText.font = ResolveFont();
            msgText.fontSize = 30;
            msgText.fontStyle = FontStyle.Normal;
            msgText.alignment = TextAnchor.MiddleCenter;
            msgText.color = MessageColor;
            msgText.horizontalOverflow = HorizontalWrapMode.Wrap;
            msgText.verticalOverflow = VerticalWrapMode.Overflow;
            msgText.lineSpacing = 1.35f;
            msgText.raycastTarget = false;
            ApplyPixelOutlineAndShadow(msgObj, 3f);
            msgObj.SetActive(false);

            // =================================================================
            // ETAPA 3: TÍTULO DO JOGO CENTRALIZADO
            // =================================================================
            GameObject titleObj = CreateUIObject("GameTitleLogo", rootObj.transform, uiLayer);
            titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.5f, 0.5f);
            titleRect.anchorMax = new Vector2(0.5f, 0.5f);
            titleRect.pivot = new Vector2(0.5f, 0.5f);
            titleRect.anchoredPosition = new Vector2(0f, 75f);
            titleRect.sizeDelta = new Vector2(760f, 576f);

            titleGroup = titleObj.AddComponent<CanvasGroup>();
            titleGroup.alpha = 0f;

            Image titleImg = titleObj.AddComponent<Image>();
            titleImg.sprite = gameTitleSprite;
            titleImg.preserveAspect = true;
            titleImg.raycastTarget = false;
            titleObj.SetActive(false);

            // =================================================================
            // ETAPA 4: BOTÃO "VOLTAR AO MENU"
            // =================================================================
            GameObject btnObj = CreateUIObject("ReturnToMenuButton", rootObj.transform, uiLayer);
            RectTransform btnRt = btnObj.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0.5f);
            btnRt.anchorMax = new Vector2(0.5f, 0.5f);
            btnRt.pivot = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = new Vector2(0f, -310f);
            btnRt.sizeDelta = new Vector2(460f, 82f);

            returnButtonGroup = btnObj.AddComponent<CanvasGroup>();
            returnButtonGroup.alpha = 0f;
            returnButtonGroup.interactable = false;
            returnButtonGroup.blocksRaycasts = false;

            Image btnBg = btnObj.AddComponent<Image>();
            btnBg.color = ButtonNormalBg;
            btnBg.raycastTarget = true;

            // Borda dourada pixel art de 4px em volta do botão
            CreateBorderEdge(btnObj.transform, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 4f), uiLayer);
            CreateBorderEdge(btnObj.transform, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), uiLayer);
            CreateBorderEdge(btnObj.transform, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), uiLayer);
            CreateBorderEdge(btnObj.transform, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(4f, 0f), uiLayer);

            returnButton = btnObj.AddComponent<Button>();
            returnButton.targetGraphic = btnBg;
            ColorBlock colors = returnButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            colors.selectedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            returnButton.colors = colors;
            returnButton.onClick.AddListener(OnReturnToMenuClicked);

            // Efeito visual adicional ao passar o mouse
            EventTrigger hoverTrigger = btnObj.AddComponent<EventTrigger>();
            EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ => { btnBg.color = ButtonHoverBg; });
            hoverTrigger.triggers.Add(enterEntry);

            EventTrigger.Entry exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ => { btnBg.color = ButtonNormalBg; });
            hoverTrigger.triggers.Add(exitEntry);

            GameObject btnLabelObj = CreateUIObject("Label", btnObj.transform, uiLayer);
            StretchFull(btnLabelObj.GetComponent<RectTransform>());
            Text btnLabel = btnLabelObj.AddComponent<Text>();
            btnLabel.text = ReturnButtonText;
            btnLabel.font = ResolveFont();
            btnLabel.fontSize = 24;
            btnLabel.alignment = TextAnchor.MiddleCenter;
            btnLabel.color = AccentGold;
            btnLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            btnLabel.raycastTarget = false;
            ApplyPixelOutlineAndShadow(btnLabelObj, 2.5f);

            btnObj.SetActive(false);

            // Overlay preto de saída (acima de tudo)
            GameObject fadeObj = CreateUIObject("ExitFadeOverlay", cutsceneCanvasObj.transform, uiLayer);
            StretchFull(fadeObj.GetComponent<RectTransform>());
            fadeOutOverlay = fadeObj.AddComponent<Image>();
            fadeOutOverlay.color = new Color(0f, 0f, 0f, 0f);
            fadeOutOverlay.raycastTarget = false;
            fadeObj.SetActive(false);

            cutsceneCanvasObj.SetActive(false);
        }

        private void EnsureEventSystemAndFocusButton()
        {
            EventSystem es = EventSystem.current;
            if (es == null)
            {
                es = FindFirstObjectByType<EventSystem>();
            }

            if (es == null)
            {
                GameObject esObj = new GameObject("CutsceneEventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                esObj.AddComponent<StandaloneInputModule>();
#endif
                es = esObj.GetComponent<EventSystem>();
            }

            if (es != null && returnButton != null)
            {
                es.SetSelectedGameObject(null);
                es.SetSelectedGameObject(returnButton.gameObject);
            }
        }

        private void StopAllCutsceneCoroutines()
        {
            if (sequenceRoutine != null) { StopCoroutine(sequenceRoutine); sequenceRoutine = null; }
            if (backgroundAnimRoutine != null) { StopCoroutine(backgroundAnimRoutine); backgroundAnimRoutine = null; }
            if (ballsFloatRoutine != null) { StopCoroutine(ballsFloatRoutine); ballsFloatRoutine = null; }
            if (titleFloatRoutine != null) { StopCoroutine(titleFloatRoutine); titleFloatRoutine = null; }
        }

        private Font ResolveFont()
        {
            if (pixelFont != null)
            {
                return pixelFont;
            }

            pixelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (pixelFont == null)
            {
                pixelFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return pixelFont;
        }

        private void ResolveFallbackAssetsIfNeeded()
        {
#if UNITY_EDITOR
            if (pixelFont == null)
            {
                pixelFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/PressStart2P-Regular.ttf");
            }

            if (fallbackBackgroundSprite == null)
            {
                fallbackBackgroundSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/fundo-CENAFINAL.gif");
            }

            if (backgroundFrames == null || backgroundFrames.Length == 0)
            {
                backgroundFrames = LoadSubSpritesAtPath("Assets/Sprites/fundo-CENAFINAL-frames.png", "FundoCenaFinal_");
            }

            if (dragonBallSprites == null || dragonBallSprites.Length < 7)
            {
                Object[] allBalls = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/7-ESFERAS.png");
                List<Sprite> ordered = new List<Sprite>(7);
                string[] names =
                {
                    "Esfera_1Estrela", "Esfera_2Estrelas", "Esfera_3Estrelas",
                    "Esfera_4Estrelas", "Esfera_5Estrelas", "Esfera_6Estrelas", "Esfera_7Estrelas"
                };
                for (int n = 0; n < names.Length; n++)
                {
                    for (int a = 0; a < allBalls.Length; a++)
                    {
                        if (allBalls[a] is Sprite sp && sp.name == names[n])
                        {
                            ordered.Add(sp);
                            break;
                        }
                    }
                }
                if (ordered.Count > 0)
                {
                    dragonBallSprites = ordered.ToArray();
                }
            }

            if (dragonBallGlowSprite == null)
            {
                dragonBallGlowSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/ESFERA-BRILHO.png");
            }

            if (gameTitleSprite == null)
            {
                Object[] logoAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/MENU-LOGO-DB.png");
                Sprite fallbackLogo = null;
                for (int i = 0; i < logoAssets.Length; i++)
                {
                    if (logoAssets[i] is Sprite sp)
                    {
                        if (sp.name == "MENU-LOGO-DB_Full")
                        {
                            gameTitleSprite = sp;
                            break;
                        }
                        if (sp.name == "MENU-LOGO-DB_0")
                        {
                            fallbackLogo = sp;
                        }
                    }
                }
                if (gameTitleSprite == null)
                {
                    gameTitleSprite = fallbackLogo;
                }
            }
#endif
        }

#if UNITY_EDITOR
        private static Sprite[] LoadSubSpritesAtPath(string assetPath, string prefix)
        {
            Object[] all = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(assetPath);
            List<Sprite> list = new List<Sprite>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is Sprite sp && sp.name.StartsWith(prefix))
                {
                    list.Add(sp);
                }
            }
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list.ToArray();
        }
#endif

        private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
        {
            if (group == null)
            {
                yield break;
            }

            group.alpha = from;
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.01f, duration);

            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeDuration);
                float smooth = t * t * (3f - 2f * t);
                group.alpha = Mathf.Lerp(from, to, smooth);
                yield return null;
            }

            group.alpha = to;
        }

        private static float EaseOutBack(float t, float overshoot)
        {
            float c1 = overshoot;
            float c3 = c1 + 1f;
            float p = t - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }

        private static bool WasConfirmKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            {
                return true;
            }
            Gamepad gp = Gamepad.current;
            if (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame))
            {
                return true;
            }
            return false;
#else
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
#endif
        }

        private static GameObject CreateUIObject(string name, Transform parent, int layer)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            if (layer != -1) obj.layer = layer;
            return obj;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
        }

        private static void CreateBorderEdge(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 sizeDelta,
            int layer)
        {
            GameObject edge = CreateUIObject(name, parent, layer);
            RectTransform rt = edge.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = sizeDelta;

            Image img = edge.AddComponent<Image>();
            img.color = AccentGold;
            img.raycastTarget = false;
        }

        private static void ApplyPixelOutlineAndShadow(GameObject obj, float distance)
        {
            Outline outline = obj.AddComponent<Outline>();
            outline.effectColor = OutlineDark;
            outline.effectDistance = new Vector2(distance, -distance);
            outline.useGraphicAlpha = true;

            Shadow shadow = obj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(distance * 1.4f, -distance * 1.4f);
            shadow.useGraphicAlpha = true;
        }
    }
}
