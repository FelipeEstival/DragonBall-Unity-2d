using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DragonBall.Combat;
using DragonBall.Enemy;
using DragonBall.Player;
using DragonBall.UI;

namespace DragonBall.Core
{
    /// <summary>
    /// Gerencia o fim de partida (Match End) de forma totalmente nativa na Unity (Coroutines + CanvasGroup):
    /// 1. Escuta automaticamente o HealthSystem do Goku e do Inimigo;
    /// 2. Trava imediatamente os controles do jogador, cancela ataques ativos e paralisa a IA inimiga;
    /// 3. Em DERROTA: escurece o fundo e exibe "DERROTADO!" descendo de cima com impacto e fade-in;
    /// 4. Em VITÓRIA: executa a animação de teleporte do Goku sincronizada com 'SOM DE TELEPORTE',
    ///    exibe "VITÓRIA!" com zoom/punch e revela a Esfera do Dragão com brilho giratório e flutuação;
    /// 5. Exibe os botões de ação ("Jogar Novamente" / "Próxima Fase", "Batalha Final" ou "Menu").
    /// </summary>
    public class MatchEndManager : MonoBehaviour
    {
        [Header("Lutadores e Sistemas de Vida")]
        [Tooltip("Se ativo, escuta automaticamente OnDeath do playerHealth e enemyHealth.")]
        [SerializeField] private bool autoListenToHealthEvents = true;
        [SerializeField] private HealthSystem playerHealth;
        [SerializeField] private HealthSystem enemyHealth;
        [SerializeField] private GokuController gokuController;
        [SerializeField] private PlayerInputHandler gokuInputHandler;
        [SerializeField] private GokuCombatController gokuCombatController;
        [SerializeField] private SpriteRenderer gokuSpriteRenderer;
        [SerializeField] private Animator gokuAnimator;
        [SerializeField] private GinyuAI enemyAI;

        [Header("Teleporte do Goku na Vitória")]
        [SerializeField] private bool playVictoryTeleport = true;
        [SerializeField, Min(0f)] private float delayBeforeVictoryTeleport = 0.35f;
        [SerializeField] private string teleportTriggerName = "TeleportIntro";
        [SerializeField] private string teleportStateName = "Goku_Teleport";
        [SerializeField, Min(0.1f)] private float teleportFallbackDuration = 0.68f;
        [SerializeField] private bool hideGokuAfterVictoryTeleport = true;

        [Header("Cutscene Final (Derrotar Freeza)")]
        [Tooltip("Controlador da cutscene final exibida automaticamente ao vencer a Fase Final.")]
        [SerializeField] private FinalVictoryCutsceneController finalVictoryCutscene;

        [Header("UI - Container Raiz e Fundo Escurecido")]
        [Tooltip("GameObject raiz do painel de fim de partida (começa desativado na cena).")]
        [SerializeField] private GameObject matchEndRoot;
        [Tooltip("Painel preto translúcido que escurece suavemente o fundo.")]
        [SerializeField] private CanvasGroup darkBackdropGroup;

        [Header("UI - Vitória e Esfera do Dragão")]
        [SerializeField] private RectTransform victoryBanner;
        [SerializeField] private CanvasGroup victoryCanvasGroup;
        [Tooltip("Container da recompensa da Esfera do Dragão (esfera + brilho + texto).")]
        [SerializeField] private RectTransform dragonBallContainer;
        [SerializeField] private CanvasGroup dragonBallCanvasGroup;
        [Tooltip("Imagem de brilho/aura atrás da Esfera (gira e pulsa continuamente).")]
        [SerializeField] private RectTransform dragonBallGlow;
        [Tooltip("Imagem da Esfera do Dragão (flutua suavemente em destaque).")]
        [SerializeField] private RectTransform dragonBallIcon;
        [SerializeField] private Text dragonBallRewardLabel;

        [Header("UI - Derrota")]
        [SerializeField] private RectTransform defeatBanner;
        [SerializeField] private CanvasGroup defeatCanvasGroup;

        [Header("UI - Botões de Ação e Cenas")]
        [SerializeField] private RectTransform buttonsContainer;
        [SerializeField] private CanvasGroup buttonsCanvasGroup;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Button secondaryActionButton;
        [SerializeField] private Text secondaryActionLabel;
        [Tooltip("Nome da próxima cena em Build Settings ao clicar no botão secundário após Vitória (deixe vazio para seguir a ordem automática do Build Settings).")]
        [SerializeField] private string nextSceneName = string.Empty;
        [Tooltip("Nome da cena de Menu em Build Settings.")]
        [SerializeField] private string menuSceneName = "MainMenu";

        [Header("Áudio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip teleportSfx;
        [SerializeField] private AudioClip victorySfx;
        [SerializeField] private AudioClip dragonBallSfx;
        [SerializeField] private AudioClip defeatSfx;

        [Header("Tempos e Animações")]
        [Tooltip("Pausa breve após o golpe final (ou após o teleporte) antes do banner surgir.")]
        [SerializeField, Min(0f)] private float delayBeforeScreen = 0.25f;
        [SerializeField, Range(0f, 1f)] private float victoryBackdropAlpha = 0.58f;
        [SerializeField, Range(0f, 1f)] private float defeatBackdropAlpha = 0.74f;
        [SerializeField, Min(0.1f)] private float backdropFadeDuration = 0.45f;

        [Header("Animação - Vitória & Esfera")]
        [SerializeField, Min(1f)] private float victoryStartScale = 2.3f;
        [SerializeField, Range(0.75f, 1f)] private float victorySquashScale = 0.90f;
        [SerializeField, Min(0.05f)] private float victorySlamDuration = 0.22f;
        [SerializeField, Min(0.04f)] private float victorySettleDuration = 0.10f;
        [SerializeField, Min(0f)] private float delayBeforeDragonBall = 0.28f;
        [SerializeField, Min(0.1f)] private float dragonBallPopDuration = 0.38f;
        [SerializeField] private float glowRotationSpeed = 38f;
        [SerializeField] private float dragonBallFloatAmplitude = 10f;
        [SerializeField] private float dragonBallFloatFrequency = 2.6f;

        [Header("Animação - Derrota")]
        [SerializeField] private float defeatDropOffsetY = 140f;
        [SerializeField, Min(0.1f)] private float defeatEnterDuration = 0.65f;

        [Header("Botões")]
        [SerializeField, Min(0f)] private float delayBeforeButtons = 0.40f;
        [SerializeField, Min(0.08f)] private float buttonsFadeDuration = 0.30f;

        [Header("Eventos (Inspector)")]
        [SerializeField] private UnityEvent onVictoryUnityEvent;
        [SerializeField] private UnityEvent onDefeatUnityEvent;

        private Coroutine endSequenceRoutine;
        private Coroutine dragonBallLoopRoutine;
        private MatchIntroManager matchIntroManager;

        private Vector3 victoryBaseScale = Vector3.one;
        private Vector3 defeatBaseScale = Vector3.one;
        private Vector2 defeatBaseAnchoredPos;
        private Vector3 dragonBallContainerBaseScale = Vector3.one;
        private Vector2 dragonBallIconBasePos;
        private Vector3 dragonBallGlowBaseScale = Vector3.one;

        public bool HasMatchEnded { get; private set; }
        public bool PlayerWon { get; private set; }

        public event Action OnVictory;
        public event Action OnDefeat;
        public event Action OnMatchEndSequenceFinished;

        private void Awake()
        {
            ResolveReferences();
            ResolveDefaultAudioClips();
            CacheBaseTransforms();
            ResetAndHideAllUI();
        }

        private void OnEnable()
        {
            SubscribeEvents();
            BindButtons();
        }

        private void Start()
        {
            ResolveReferences();
            ResolveDefaultAudioClips();
            UnsubscribeEvents();
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            UnbindButtons();
        }

        public void TriggerVictory()
        {
            if (HasMatchEnded)
            {
                return;
            }

            HasMatchEnded = true;
            PlayerWon = true;

            LockAllFightersImmediately();
            OnVictory?.Invoke();
            onVictoryUnityEvent?.Invoke();

            if (ShouldPlayFinalVictoryCutscene())
            {
                if (finalVictoryCutscene == null)
                {
                    finalVictoryCutscene = FindFirstObjectByType<FinalVictoryCutsceneController>();
                }
                if (finalVictoryCutscene == null)
                {
                    finalVictoryCutscene = gameObject.AddComponent<FinalVictoryCutsceneController>();
                }

                ResetAndHideAllUI();
                finalVictoryCutscene.PlayCutscene();
                return;
            }

            StartSequence(PlayVictoryRoutine());
        }

        public void TriggerDefeat()
        {
            if (HasMatchEnded)
            {
                return;
            }

            HasMatchEnded = true;
            PlayerWon = false;

            LockAllFightersImmediately();
            OnDefeat?.Invoke();
            onDefeatUnityEvent?.Invoke();

            StartSequence(PlayDefeatRoutine());
        }

        public void RestartMatch()
        {
            Time.timeScale = 1f;
            Scene current = SceneManager.GetActiveScene();
            SceneManager.LoadScene(current.buildIndex);
        }

        public void GoToMenuOrNextScene()
        {
            Time.timeScale = 1f;

            if (PlayerWon)
            {
                if (!string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
                {
                    SceneManager.LoadScene(nextSceneName);
                    return;
                }

                int nextIndex = SceneManager.GetActiveScene().buildIndex + 1;
                if (nextIndex > 0 && nextIndex < SceneManager.sceneCountInBuildSettings)
                {
                    SceneManager.LoadScene(nextIndex);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(menuSceneName) && Application.CanStreamedLevelBeLoaded(menuSceneName))
            {
                SceneManager.LoadScene(menuSceneName);
                return;
            }

            if (SceneManager.sceneCountInBuildSettings > 0)
            {
                SceneManager.LoadScene(0);
                return;
            }

            RestartMatch();
        }

        private void StartSequence(IEnumerator routine)
        {
            if (endSequenceRoutine != null)
            {
                StopCoroutine(endSequenceRoutine);
            }

            if (dragonBallLoopRoutine != null)
            {
                StopCoroutine(dragonBallLoopRoutine);
                dragonBallLoopRoutine = null;
            }

            endSequenceRoutine = StartCoroutine(routine);
        }

        private IEnumerator PlayVictoryRoutine()
        {
            // 1. Executa a animação de teleporte do Goku sincronizada com 'SOM DE TELEPORTE' ao derrotar o inimigo
            if (playVictoryTeleport)
            {
                if (delayBeforeVictoryTeleport > 0f)
                {
                    yield return new WaitForSecondsRealtime(delayBeforeVictoryTeleport);
                }

                yield return StartCoroutine(PlayGokuVictoryTeleportRoutine());
            }

            if (delayBeforeScreen > 0f)
            {
                yield return new WaitForSecondsRealtime(delayBeforeScreen);
            }

            PrepareRootForShow();
            ConfigureSecondaryButtonLabel(isVictory: true);

            // 2. Escurece levemente o fundo para destacar o título dourado e a Esfera do Dragão
            yield return StartCoroutine(FadeCanvasGroupRoutine(darkBackdropGroup, 0f, victoryBackdropAlpha, backdropFadeDuration));

            // 3. Título "VITÓRIA!" entra com efeito de zoom/punch de impacto
            if (victoryBanner != null)
            {
                victoryBanner.gameObject.SetActive(true);
                PlayClipIfAssigned(victorySfx);

                float elapsed = 0f;
                while (elapsed < victorySlamDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / victorySlamDuration);
                    float eased = t * t * t;

                    victoryBanner.localScale = victoryBaseScale * Mathf.Lerp(victoryStartScale, victorySquashScale, eased);
                    if (victoryCanvasGroup != null)
                    {
                        victoryCanvasGroup.alpha = Mathf.Clamp01(t * 2.2f);
                    }
                    yield return null;
                }

                elapsed = 0f;
                while (elapsed < victorySettleDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / victorySettleDuration);
                    float eased = 1f - Mathf.Pow(1f - t, 2f);

                    victoryBanner.localScale = victoryBaseScale * Mathf.Lerp(victorySquashScale, 1f, eased);
                    if (victoryCanvasGroup != null)
                    {
                        victoryCanvasGroup.alpha = 1f;
                    }
                    yield return null;
                }

                victoryBanner.localScale = victoryBaseScale;
                if (victoryCanvasGroup != null)
                {
                    victoryCanvasGroup.alpha = 1f;
                }
            }

            // 4. Recompensa: Esfera do Dragão surge crescendo com overshoot + brilho girando + flutuação
            if (delayBeforeDragonBall > 0f)
            {
                yield return new WaitForSecondsRealtime(delayBeforeDragonBall);
            }

            if (dragonBallContainer != null)
            {
                dragonBallContainer.gameObject.SetActive(true);
                dragonBallContainer.localScale = Vector3.zero;
                if (dragonBallCanvasGroup != null)
                {
                    dragonBallCanvasGroup.alpha = 0f;
                }

                PlayClipIfAssigned(dragonBallSfx);

                float elapsed = 0f;
                while (elapsed < dragonBallPopDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / dragonBallPopDuration);
                    float scaleFactor = EvaluateEaseOutBack(t);

                    dragonBallContainer.localScale = dragonBallContainerBaseScale * Mathf.Max(0f, scaleFactor);
                    if (dragonBallCanvasGroup != null)
                    {
                        dragonBallCanvasGroup.alpha = Mathf.Clamp01(t * 1.8f);
                    }
                    yield return null;
                }

                dragonBallContainer.localScale = dragonBallContainerBaseScale;
                if (dragonBallCanvasGroup != null)
                {
                    dragonBallCanvasGroup.alpha = 1f;
                }

                dragonBallLoopRoutine = StartCoroutine(AnimateDragonBallLoopRoutine());
            }

            // 5. Exibe os botões de ação após a animação principal concluir
            if (delayBeforeButtons > 0f)
            {
                yield return new WaitForSecondsRealtime(delayBeforeButtons);
            }

            yield return StartCoroutine(ShowButtonsRoutine());

            endSequenceRoutine = null;
            OnMatchEndSequenceFinished?.Invoke();
        }

        private IEnumerator PlayGokuVictoryTeleportRoutine()
        {
            ResolveReferences();
            ResolveDefaultAudioClips();

            AudioClip clipToPlay = teleportSfx != null
                ? teleportSfx
                : (matchIntroManager != null ? matchIntroManager.TeleportSfx : null);

            string stateName = matchIntroManager != null && !string.IsNullOrEmpty(matchIntroManager.TeleportStateName)
                ? matchIntroManager.TeleportStateName
                : teleportStateName;

            string triggerName = matchIntroManager != null && !string.IsNullOrEmpty(matchIntroManager.TeleportTriggerName)
                ? matchIntroManager.TeleportTriggerName
                : teleportTriggerName;

            float fallbackDuration = matchIntroManager != null
                ? matchIntroManager.TeleportFallbackDuration
                : teleportFallbackDuration;

            if (gokuAnimator == null || gokuAnimator.runtimeAnimatorController == null)
            {
                PlayClipIfAssigned(clipToPlay);
                yield return new WaitForSecondsRealtime(fallbackDuration);
                if (hideGokuAfterVictoryTeleport && gokuSpriteRenderer != null)
                {
                    gokuSpriteRenderer.enabled = false;
                }
                yield break;
            }

            int stateHash = Animator.StringToHash(stateName);
            bool hasState = gokuAnimator.HasState(0, stateHash);
            bool hasTrigger = HasAnimatorParameter(gokuAnimator, triggerName, AnimatorControllerParameterType.Trigger);

            if (hasState)
            {
                gokuAnimator.Play(stateHash, 0, 0f);
                gokuAnimator.Update(0f);
            }
            else if (hasTrigger)
            {
                gokuAnimator.ResetTrigger(triggerName);
                gokuAnimator.SetTrigger(triggerName);
                gokuAnimator.Update(0f);
            }
            else
            {
                PlayClipIfAssigned(clipToPlay);
                yield return new WaitForSecondsRealtime(fallbackDuration);
                if (hideGokuAfterVictoryTeleport && gokuSpriteRenderer != null)
                {
                    gokuSpriteRenderer.enabled = false;
                }
                yield break;
            }

            PlayClipIfAssigned(clipToPlay);

            float waitEnterTimer = 0f;
            while (waitEnterTimer < 0.25f)
            {
                AnimatorStateInfo info = gokuAnimator.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash == stateHash || info.IsName(stateName))
                {
                    break;
                }

                waitEnterTimer += Time.unscaledDeltaTime;
                yield return null;
            }

            float elapsed = 0f;
            float maxWait = Mathf.Max(fallbackDuration + 0.5f, 1.5f);
            while (elapsed < maxWait)
            {
                AnimatorStateInfo info = gokuAnimator.GetCurrentAnimatorStateInfo(0);
                bool isInTeleport = info.shortNameHash == stateHash || info.IsName(stateName);

                if (!isInTeleport || info.normalizedTime >= 0.98f)
                {
                    break;
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (hideGokuAfterVictoryTeleport && gokuSpriteRenderer != null)
            {
                gokuSpriteRenderer.enabled = false;
            }
        }

        private IEnumerator PlayDefeatRoutine()
        {
            if (delayBeforeScreen > 0f)
            {
                yield return new WaitForSecondsRealtime(delayBeforeScreen);
            }

            PrepareRootForShow();
            ConfigureSecondaryButtonLabel(isVictory: false);

            yield return StartCoroutine(FadeCanvasGroupRoutine(darkBackdropGroup, 0f, defeatBackdropAlpha, backdropFadeDuration + 0.15f));

            if (defeatBanner != null)
            {
                defeatBanner.gameObject.SetActive(true);
                PlayClipIfAssigned(defeatSfx);

                Vector2 startPos = defeatBaseAnchoredPos + new Vector2(0f, defeatDropOffsetY);
                defeatBanner.anchoredPosition = startPos;
                defeatBanner.localScale = defeatBaseScale * 1.06f;

                float elapsed = 0f;
                while (elapsed < defeatEnterDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / defeatEnterDuration);
                    float posEase = 1f - Mathf.Pow(1f - t, 3f);

                    defeatBanner.anchoredPosition = Vector2.Lerp(startPos, defeatBaseAnchoredPos, posEase);
                    defeatBanner.localScale = defeatBaseScale * Mathf.Lerp(1.06f, 1f, posEase);

                    if (defeatCanvasGroup != null)
                    {
                        defeatCanvasGroup.alpha = Mathf.Clamp01(t * 1.35f);
                    }

                    yield return null;
                }

                float thudDuration = 0.10f;
                elapsed = 0f;
                while (elapsed < thudDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / thudDuration);
                    float wave = Mathf.Sin(t * Mathf.PI);
                    defeatBanner.anchoredPosition = defeatBaseAnchoredPos + new Vector2(0f, -6f * wave);
                    yield return null;
                }

                defeatBanner.anchoredPosition = defeatBaseAnchoredPos;
                defeatBanner.localScale = defeatBaseScale;
                if (defeatCanvasGroup != null)
                {
                    defeatCanvasGroup.alpha = 1f;
                }
            }

            if (delayBeforeButtons > 0f)
            {
                yield return new WaitForSecondsRealtime(delayBeforeButtons);
            }

            yield return StartCoroutine(ShowButtonsRoutine());

            endSequenceRoutine = null;
            OnMatchEndSequenceFinished?.Invoke();
        }

        private IEnumerator AnimateDragonBallLoopRoutine()
        {
            float time = 0f;
            while (true)
            {
                time += Time.unscaledDeltaTime;

                if (dragonBallGlow != null)
                {
                    dragonBallGlow.Rotate(0f, 0f, -glowRotationSpeed * Time.unscaledDeltaTime);
                    float pulse = 1f + 0.09f * Mathf.Sin(time * 3.4f);
                    dragonBallGlow.localScale = dragonBallGlowBaseScale * pulse;
                }

                if (dragonBallIcon != null)
                {
                    float offsetY = Mathf.Sin(time * dragonBallFloatFrequency) * dragonBallFloatAmplitude;
                    dragonBallIcon.anchoredPosition = dragonBallIconBasePos + new Vector2(0f, offsetY);

                    float tilt = Mathf.Sin(time * 1.9f) * 4f;
                    dragonBallIcon.localRotation = Quaternion.Euler(0f, 0f, tilt);
                }

                yield return null;
            }
        }

        private IEnumerator ShowButtonsRoutine()
        {
            if (buttonsContainer == null)
            {
                yield break;
            }

            buttonsContainer.gameObject.SetActive(true);

            if (buttonsCanvasGroup != null)
            {
                buttonsCanvasGroup.interactable = false;
                buttonsCanvasGroup.blocksRaycasts = false;
                yield return StartCoroutine(FadeCanvasGroupRoutine(buttonsCanvasGroup, 0f, 1f, buttonsFadeDuration));
                buttonsCanvasGroup.interactable = true;
                buttonsCanvasGroup.blocksRaycasts = true;
            }

            if (playAgainButton != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(playAgainButton.gameObject);
            }
        }

        private static IEnumerator FadeCanvasGroupRoutine(CanvasGroup group, float from, float to, float duration)
        {
            if (group == null)
            {
                yield break;
            }

            if (duration <= 0f)
            {
                group.alpha = to;
                yield break;
            }

            group.alpha = from;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                group.alpha = Mathf.Lerp(from, to, t);
                yield return null;
            }

            group.alpha = to;
        }

        private static float EvaluateEaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private void LockAllFightersImmediately()
        {
            if (matchIntroManager != null)
            {
                matchIntroManager.NotifyMatchEnded();
            }

            if (gokuInputHandler != null)
            {
                gokuInputHandler.SetInputLocked(true);
            }

            if (gokuCombatController != null)
            {
                gokuCombatController.ForceCancelAttack();
            }

            if (gokuController != null)
            {
                gokuController.SetExternalLock(true, stopHorizontalVelocity: true);
            }

            if (enemyAI != null)
            {
                enemyAI.SetBehaviorLocked(true);
            }
        }

        private void PrepareRootForShow()
        {
            ResetAndHideAllUI();

            if (matchEndRoot != null)
            {
                matchEndRoot.SetActive(true);
            }
        }

        private void ResetAndHideAllUI()
        {
            if (darkBackdropGroup != null)
            {
                darkBackdropGroup.alpha = 0f;
                darkBackdropGroup.interactable = false;
                darkBackdropGroup.blocksRaycasts = false;
            }

            if (victoryBanner != null)
            {
                victoryBanner.localScale = victoryBaseScale;
                victoryBanner.gameObject.SetActive(false);
            }

            if (victoryCanvasGroup != null)
            {
                victoryCanvasGroup.alpha = 0f;
            }

            if (dragonBallContainer != null)
            {
                dragonBallContainer.localScale = dragonBallContainerBaseScale;
                dragonBallContainer.gameObject.SetActive(false);
            }

            if (dragonBallCanvasGroup != null)
            {
                dragonBallCanvasGroup.alpha = 0f;
            }

            if (dragonBallIcon != null)
            {
                dragonBallIcon.anchoredPosition = dragonBallIconBasePos;
                dragonBallIcon.localRotation = Quaternion.identity;
            }

            if (dragonBallGlow != null)
            {
                dragonBallGlow.localScale = dragonBallGlowBaseScale;
                dragonBallGlow.localRotation = Quaternion.identity;
            }

            if (defeatBanner != null)
            {
                defeatBanner.anchoredPosition = defeatBaseAnchoredPos;
                defeatBanner.localScale = defeatBaseScale;
                defeatBanner.gameObject.SetActive(false);
            }

            if (defeatCanvasGroup != null)
            {
                defeatCanvasGroup.alpha = 0f;
            }

            if (buttonsCanvasGroup != null)
            {
                buttonsCanvasGroup.alpha = 0f;
                buttonsCanvasGroup.interactable = false;
                buttonsCanvasGroup.blocksRaycasts = false;
            }

            if (buttonsContainer != null)
            {
                buttonsContainer.gameObject.SetActive(false);
            }

            if (matchEndRoot != null)
            {
                matchEndRoot.SetActive(false);
            }
        }

        private void ConfigureSecondaryButtonLabel(bool isVictory)
        {
            if (secondaryActionLabel == null)
            {
                return;
            }

            secondaryActionLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

            if (!isVictory)
            {
                secondaryActionLabel.text = "MENU";
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            int currentBuildIndex = activeScene.buildIndex;
            bool hasCustomNext = !string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName);
            bool hasBuildIndexNext = currentBuildIndex >= 0 && currentBuildIndex + 1 < SceneManager.sceneCountInBuildSettings;

            if (!hasCustomNext && !hasBuildIndexNext)
            {
                secondaryActionLabel.text = "MENU";
                return;
            }

            secondaryActionLabel.text = IsNextSceneFinalBattle(activeScene)
                ? "BATALHA FINAL"
                : "PRÓXIMA FASE";
        }

        private bool IsNextSceneFinalBattle(Scene currentScene)
        {
            string currentName = currentScene.name != null ? currentScene.name.Trim() : string.Empty;
            if (currentName.Equals("Fase5", StringComparison.OrdinalIgnoreCase) ||
                currentName.Equals("Fase 5", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string targetNextName = nextSceneName;
            if (string.IsNullOrEmpty(targetNextName) &&
                currentScene.buildIndex >= 0 &&
                currentScene.buildIndex + 1 < SceneManager.sceneCountInBuildSettings)
            {
                string scenePath = SceneUtility.GetScenePathByBuildIndex(currentScene.buildIndex + 1);
                if (!string.IsNullOrEmpty(scenePath))
                {
                    targetNextName = Path.GetFileNameWithoutExtension(scenePath);
                }
            }

            if (!string.IsNullOrEmpty(targetNextName))
            {
                string trimmed = targetNextName.Trim();
                if (trimmed.Equals("Fase FInal", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("FaseFinal", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("Fase Final", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.IndexOf("Final", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    trimmed.IndexOf("Freeza", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    trimmed.IndexOf("Frieza", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return currentScene.buildIndex == 5;
        }

        private void CacheBaseTransforms()
        {
            if (victoryBanner != null)
            {
                victoryBaseScale = victoryBanner.localScale;
            }

            if (defeatBanner != null)
            {
                defeatBaseScale = defeatBanner.localScale;
                defeatBaseAnchoredPos = defeatBanner.anchoredPosition;
            }

            if (dragonBallContainer != null)
            {
                dragonBallContainerBaseScale = dragonBallContainer.localScale;
            }

            if (dragonBallIcon != null)
            {
                dragonBallIconBasePos = dragonBallIcon.anchoredPosition;
            }

            if (dragonBallGlow != null)
            {
                dragonBallGlowBaseScale = dragonBallGlow.localScale;
            }
        }

        private void ResolveReferences()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                if (playerHealth == null) playerHealth = playerObj.GetComponent<HealthSystem>();
                if (gokuController == null) gokuController = playerObj.GetComponent<GokuController>();
                if (gokuInputHandler == null) gokuInputHandler = playerObj.GetComponent<PlayerInputHandler>();
                if (gokuCombatController == null) gokuCombatController = playerObj.GetComponent<GokuCombatController>();
                if (gokuSpriteRenderer == null) gokuSpriteRenderer = playerObj.GetComponentInChildren<SpriteRenderer>();
                if (gokuAnimator == null) gokuAnimator = playerObj.GetComponentInChildren<Animator>();
            }

            GameObject enemyObj = GameObject.FindGameObjectWithTag("Enemy");
            if (enemyObj != null)
            {
                if (enemyHealth == null) enemyHealth = enemyObj.GetComponent<HealthSystem>();
                if (enemyAI == null) enemyAI = enemyObj.GetComponent<GinyuAI>();
            }
            else if (enemyAI == null)
            {
                enemyAI = FindFirstObjectByType<GinyuAI>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }

            if (matchIntroManager == null)
            {
                matchIntroManager = FindFirstObjectByType<MatchIntroManager>();
            }

            if (finalVictoryCutscene == null)
            {
                finalVictoryCutscene = FindFirstObjectByType<FinalVictoryCutsceneController>();
            }
        }

        private bool ShouldPlayFinalVictoryCutscene()
        {
            if (finalVictoryCutscene != null)
            {
                return true;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            string sceneName = activeScene.name != null ? activeScene.name.Trim() : string.Empty;
            if (!string.IsNullOrEmpty(sceneName))
            {
                if (sceneName.Equals("Fase Final", StringComparison.OrdinalIgnoreCase) ||
                    sceneName.Equals("Fase FInal", StringComparison.OrdinalIgnoreCase) ||
                    sceneName.Equals("FaseFinal", StringComparison.OrdinalIgnoreCase) ||
                    sceneName.IndexOf("Final", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Freeza", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    sceneName.IndexOf("Frieza", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return activeScene.buildIndex > 0 && activeScene.buildIndex == SceneManager.sceneCountInBuildSettings - 1 && SceneManager.sceneCountInBuildSettings >= 7;
        }

        private void ResolveDefaultAudioClips()
        {
            if (teleportSfx == null)
            {
                teleportSfx = Resources.Load<AudioClip>("SOM DE TELEPORTE");
#if UNITY_EDITOR
                if (teleportSfx == null)
                {
                    teleportSfx = FindProjectAudioClip("SOM DE TELEPORTE");
                }
#endif
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ResolveDefaultAudioClips();
        }

        private static AudioClip FindProjectAudioClip(string exactName)
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets($"{exactName} t:AudioClip");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]);
                AudioClip clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null && string.Equals(clip.name, exactName, StringComparison.OrdinalIgnoreCase))
                {
                    return clip;
                }
            }

            if (guids.Length > 0)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }

            return null;
        }
#endif

        private void SubscribeEvents()
        {
            if (!autoListenToHealthEvents)
            {
                return;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDeath += TriggerDefeat;
            }

            if (enemyHealth != null)
            {
                enemyHealth.OnDeath += TriggerVictory;
            }
        }

        private void UnsubscribeEvents()
        {
            if (playerHealth != null)
            {
                playerHealth.OnDeath -= TriggerDefeat;
            }

            if (enemyHealth != null)
            {
                enemyHealth.OnDeath -= TriggerVictory;
            }
        }

        private void BindButtons()
        {
            if (playAgainButton != null)
            {
                playAgainButton.onClick.RemoveListener(RestartMatch);
                playAgainButton.onClick.AddListener(RestartMatch);
            }

            if (secondaryActionButton != null)
            {
                secondaryActionButton.onClick.RemoveListener(GoToMenuOrNextScene);
                secondaryActionButton.onClick.AddListener(GoToMenuOrNextScene);
            }
        }

        private void UnbindButtons()
        {
            if (playAgainButton != null)
            {
                playAgainButton.onClick.RemoveListener(RestartMatch);
            }

            if (secondaryActionButton != null)
            {
                secondaryActionButton.onClick.RemoveListener(GoToMenuOrNextScene);
            }
        }

        private void PlayClipIfAssigned(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }

            float effectiveSfx = SoundManager.HasInstance
                ? SoundManager.Instance.EffectiveSfxVolume
                : GameSettings.MasterVolume * GameSettings.SfxVolume;
            audioSource.volume = Mathf.Clamp01(effectiveSfx);
            audioSource.PlayOneShot(clip);
        }

        private static bool HasAnimatorParameter(Animator anim, string paramName, AnimatorControllerParameterType type)
        {
            if (anim == null || string.IsNullOrEmpty(paramName))
            {
                return false;
            }

            foreach (AnimatorControllerParameter param in anim.parameters)
            {
                if (param.name == paramName && param.type == type)
                {
                    return true;
                }
            }

            return false;
        }
    }
}