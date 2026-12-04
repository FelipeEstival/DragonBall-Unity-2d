using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using DragonBall.Enemy;
using DragonBall.Player;

namespace DragonBall.Core
{
    /// <summary>
    /// Máquina de estados oficial do fluxo da partida.
    /// </summary>
    public enum MatchFlowState
    {
        WaitingToStart,
        Intro,
        Fighting,
        MatchEnd
    }

    /// <summary>
    /// Gerencia o fluxo completo de início da partida e visibilidade do HUD:
    /// 1. WaitingToStart: trava controles/IA, mantém HUD 100% oculto e exibe "APERTE QUALQUER TECLA PARA COMEÇAR" pulsando;
    /// 2. Intro: esconde o prompt suavemente, executa o Teleporte do Goku sincronizado com 'SOM DE TELEPORTE' e o impacto "LUTEM!";
    /// 3. Fighting: exibe o HUD com fade-in + slide-in (~0.25s), libera controles e ativa a IA inimiga;
    /// 4. MatchEnd: estado final sincronizado com MatchEndManager.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MatchIntroManager : MonoBehaviour
    {
        [Header("Referências do Goku")]
        [Tooltip("GameObject raiz do Goku na cena.")]
        [SerializeField] private GameObject gokuRoot;
        [SerializeField] private SpriteRenderer gokuSpriteRenderer;
        [SerializeField] private Animator gokuAnimator;
        [SerializeField] private GokuController gokuController;
        [SerializeField] private PlayerInputHandler gokuInputHandler;

        [Header("Referências do Inimigo (Opcional)")]
        [Tooltip("IA do inimigo que aguardará o fim do 'LUTEM!' para agir.")]
        [SerializeField] private GinyuAI enemyAI;

        [Header("UI - Tela de Espera ('Aperte para Começar')")]
        [SerializeField] private bool waitForStartInput = true;
        [SerializeField] private RectTransform startPromptPanel;
        [SerializeField] private CanvasGroup startPromptCanvasGroup;
        [SerializeField] private Button startPromptButton;
        [SerializeField, Min(0.05f)] private float promptFadeOutDuration = 0.22f;
        [SerializeField, Min(0.5f)] private float promptPulseFrequency = 1.6f;

        [Header("UI - HUD de Combate (Oculto até Fighting)")]
        [SerializeField] private RectTransform combatHudRoot;
        [SerializeField] private CanvasGroup combatHudCanvasGroup;
        [SerializeField, Min(0.05f)] private float hudRevealDuration = 0.26f;
        [SerializeField] private float hudSlideOffsetY = 24f;

        [Header("UI - Título 'LUTEM!'")]
        [Tooltip("RectTransform do objeto 'LUTEM!' no Canvas.")]
        [SerializeField] private RectTransform lutemBanner;
        [Tooltip("CanvasGroup do objeto 'LUTEM!' para controlar o fade-in / fade-out.")]
        [SerializeField] private CanvasGroup lutemCanvasGroup;

        [Header("Áudio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip teleportSfx;
        [Tooltip("Ponto inicial (em segundos) do áudio de teleporte para cortar o silêncio da ponta.")]
        [SerializeField, Min(0f)] private float teleportStartOffset = 0.7f;
        [SerializeField] private AudioClip lutemSfx;

        [Header("Configuração do Teleporte")]
        [SerializeField] private bool playOnStart = true;
        [Tooltip("Pausa inicial antes de o Goku aparecer com o teleporte.")]
        [SerializeField, Min(0f)] private float delayBeforeTeleport = 0.22f;
        [Tooltip("Nome do parâmetro Trigger no Animator do Goku para iniciar o teleporte.")]
        [SerializeField] private string teleportTriggerName = "TeleportIntro";
        [Tooltip("Nome do estado no Animator do Goku que reproduz o Animation Clip de teleporte.")]
        [SerializeField] private string teleportStateName = "Goku_Teleport";
        [Tooltip("Duração de segurança caso o estado do Animator não seja encontrado.")]
        [SerializeField, Min(0.1f)] private float teleportFallbackDuration = 0.68f;
        [Tooltip("Breve pausa entre o fim do teleporte e a entrada do título 'LUTEM!'.")]
        [SerializeField, Min(0f)] private float delayAfterTeleport = 0.10f;

        [Header("Animação de Impacto do 'LUTEM!'")]
        [SerializeField, Min(1f)] private float lutemStartScale = 2.4f;
        [SerializeField, Range(0.7f, 1.0f)] private float lutemPunchSquashScale = 0.90f;
        [SerializeField, Min(0.05f)] private float lutemSlamDuration = 0.20f;
        [SerializeField, Min(0.03f)] private float lutemSettleDuration = 0.09f;
        [SerializeField, Min(0.1f)] private float lutemHoldDuration = 0.72f;
        [SerializeField, Min(0.05f)] private float lutemFadeOutDuration = 0.24f;
        [SerializeField, Min(0.5f)] private float lutemExitScale = 1.25f;

        [Header("Eventos (Inspector)")]
        [SerializeField] private UnityEvent onMatchStartUnityEvent;

        private Coroutine flowRoutine;
        private Coroutine promptPulseRoutine;
        private Coroutine hudRevealRoutine;

        private Vector3 lutemBaseScale = Vector3.one;
        private Vector3 startPromptBaseScale = Vector3.one;
        private Vector2 combatHudBaseAnchoredPos;
        private float inputReadyRealtime;

        public MatchFlowState CurrentState { get; private set; } = MatchFlowState.WaitingToStart;
        public string TeleportTriggerName => teleportTriggerName;
        public string TeleportStateName => teleportStateName;
        public float TeleportFallbackDuration => teleportFallbackDuration;
        public AudioClip TeleportSfx => teleportSfx;
        public float TeleportStartOffset => teleportStartOffset;

        /// <summary>Indica se a sequência de introdução ainda está em andamento.</summary>
        public bool IsIntroPlaying => CurrentState == MatchFlowState.WaitingToStart || CurrentState == MatchFlowState.Intro;

        /// <summary>Indica se a partida já foi liberada após o fim do 'LUTEM!'.</summary>
        public bool HasMatchStarted => CurrentState == MatchFlowState.Fighting;

        /// <summary>Disparado sempre que a máquina de estados da partida muda.</summary>
        public event Action<MatchFlowState> OnStateChanged;

        /// <summary>Disparado no momento em que a introdução começa (controles travados).</summary>
        public event Action OnIntroStarted;

        /// <summary>Disparado quando o 'LUTEM!' termina e os controles são liberados.</summary>
        public event Action OnMatchStart;

        private void Awake()
        {
            Time.timeScale = 1f;
            ResolveReferences();
            ResolveDefaultAudioClips();

            if (lutemBanner != null)
            {
                lutemBaseScale = lutemBanner.localScale;
            }

            if (startPromptPanel != null)
            {
                startPromptBaseScale = startPromptPanel.localScale;
            }

            if (combatHudRoot != null)
            {
                combatHudBaseAnchoredPos = combatHudRoot.anchoredPosition;
            }

            if (playOnStart)
            {
                PrepareInitialLockedState();
            }
        }

        private void OnEnable()
        {
            if (startPromptButton != null)
            {
                startPromptButton.onClick.RemoveListener(BeginIntroFromPrompt);
                startPromptButton.onClick.AddListener(BeginIntroFromPrompt);
            }
        }

        private void Start()
        {
            if (!playOnStart)
            {
                return;
            }

            if (waitForStartInput)
            {
                EnterWaitingToStartState();
            }
            else
            {
                StartIntroSequence();
            }
        }

        private void OnDisable()
        {
            if (startPromptButton != null)
            {
                startPromptButton.onClick.RemoveListener(BeginIntroFromPrompt);
            }

            StopPromptPulse();
        }

        private void Update()
        {
            if (CurrentState != MatchFlowState.WaitingToStart || GameSettings.IsGamePaused)
            {
                return;
            }

            if (Time.realtimeSinceStartup < inputReadyRealtime)
            {
                return;
            }

            if (WasAnyStartInputPressed())
            {
                BeginIntroFromPrompt();
            }
        }

        public void BeginIntroFromPrompt()
        {
            if (CurrentState != MatchFlowState.WaitingToStart)
            {
                return;
            }

            if (flowRoutine != null)
            {
                StopCoroutine(flowRoutine);
            }

            StopPromptPulse();
            flowRoutine = StartCoroutine(PlayTransitionAndIntroRoutine());
        }

        public void StartIntroSequence()
        {
            if (flowRoutine != null)
            {
                StopCoroutine(flowRoutine);
            }

            StopPromptPulse();
            PrepareInitialLockedState();
            HideStartPromptImmediate();
            flowRoutine = StartCoroutine(PlayMatchIntroRoutine());
        }

        public void NotifyMatchEnded()
        {
            SetState(MatchFlowState.MatchEnd);
            SetFightersLocked(true);
        }

        public void HideCombatHud()
        {
            HideCombatHudImmediate();
        }

        private void EnterWaitingToStartState()
        {
            PrepareInitialLockedState();
            SetState(MatchFlowState.WaitingToStart);
            inputReadyRealtime = Time.realtimeSinceStartup + 0.15f;

            if (startPromptPanel != null)
            {
                startPromptPanel.gameObject.SetActive(true);
                startPromptPanel.localScale = startPromptBaseScale;
            }

            if (startPromptCanvasGroup != null)
            {
                startPromptCanvasGroup.alpha = 1f;
                startPromptCanvasGroup.interactable = true;
                startPromptCanvasGroup.blocksRaycasts = true;
            }

            StopPromptPulse();
            if (startPromptPanel != null && isActiveAndEnabled)
            {
                promptPulseRoutine = StartCoroutine(PulseStartPromptRoutine());
            }
        }

        private void PrepareInitialLockedState()
        {
            SetFightersLocked(true);

            if (gokuSpriteRenderer != null)
            {
                gokuSpriteRenderer.enabled = false;
            }

            HideCombatHudImmediate();

            if (lutemCanvasGroup != null)
            {
                lutemCanvasGroup.alpha = 0f;
                lutemCanvasGroup.interactable = false;
                lutemCanvasGroup.blocksRaycasts = false;
            }

            if (lutemBanner != null)
            {
                lutemBanner.localScale = lutemBaseScale * lutemStartScale;
                lutemBanner.gameObject.SetActive(false);
            }
        }

        private IEnumerator PlayTransitionAndIntroRoutine()
        {
            SetState(MatchFlowState.Intro);
            yield return StartCoroutine(FadeOutStartPromptRoutine());
            yield return StartCoroutine(PlayMatchIntroRoutine());
        }

        private IEnumerator PlayMatchIntroRoutine()
        {
            SetState(MatchFlowState.Intro);
            HideCombatHudImmediate();
            OnIntroStarted?.Invoke();

            if (delayBeforeTeleport > 0f)
            {
                yield return new WaitForSecondsRealtime(delayBeforeTeleport);
            }

            // 1. Goku surge com o Teletransporte + 'SOM DE TELEPORTE' sincronizado
            yield return StartCoroutine(PlayGokuTeleportRoutine());

            if (delayAfterTeleport > 0f)
            {
                yield return new WaitForSecondsRealtime(delayAfterTeleport);
            }

            // 2. Título "LUTEM!" entra com zoom/punch de impacto, segura e faz fade-out
            yield return StartCoroutine(PlayLutemBannerRoutine());

            // 3. Transiciona para Fighting: revela HUD suavemente e libera controles + IA
            SetState(MatchFlowState.Fighting);
            RevealCombatHudAnimated();
            SetFightersLocked(false);

            flowRoutine = null;
            OnMatchStart?.Invoke();
            onMatchStartUnityEvent?.Invoke();
        }

        private IEnumerator PulseStartPromptRoutine()
        {
            float phase = 0f;
            while (CurrentState == MatchFlowState.WaitingToStart)
            {
                phase += Time.unscaledDeltaTime * promptPulseFrequency * Mathf.PI * 2f;
                float wave = 0.5f - 0.5f * Mathf.Cos(phase);

                if (startPromptCanvasGroup != null)
                {
                    startPromptCanvasGroup.alpha = Mathf.Lerp(0.62f, 1f, wave);
                }

                if (startPromptPanel != null)
                {
                    startPromptPanel.localScale = startPromptBaseScale * Mathf.Lerp(0.985f, 1.035f, wave);
                }

                yield return null;
            }

            promptPulseRoutine = null;
        }

        private IEnumerator FadeOutStartPromptRoutine()
        {
            if (startPromptPanel == null)
            {
                yield break;
            }

            if (startPromptCanvasGroup != null)
            {
                startPromptCanvasGroup.interactable = false;
                startPromptCanvasGroup.blocksRaycasts = false;
            }

            float startAlpha = startPromptCanvasGroup != null ? startPromptCanvasGroup.alpha : 1f;
            Vector3 initialScale = startPromptPanel.localScale;
            float elapsed = 0f;

            while (elapsed < promptFadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / promptFadeOutDuration);
                float eased = 1f - (1f - t) * (1f - t);

                if (startPromptCanvasGroup != null)
                {
                    startPromptCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, eased);
                }

                startPromptPanel.localScale = Vector3.Lerp(initialScale, startPromptBaseScale * 1.12f, eased);
                yield return null;
            }

            HideStartPromptImmediate();
        }

        private void HideStartPromptImmediate()
        {
            if (startPromptCanvasGroup != null)
            {
                startPromptCanvasGroup.alpha = 0f;
                startPromptCanvasGroup.interactable = false;
                startPromptCanvasGroup.blocksRaycasts = false;
            }

            if (startPromptPanel != null)
            {
                startPromptPanel.localScale = startPromptBaseScale;
                startPromptPanel.gameObject.SetActive(false);
            }
        }

        private void HideCombatHudImmediate()
        {
            if (hudRevealRoutine != null)
            {
                StopCoroutine(hudRevealRoutine);
                hudRevealRoutine = null;
            }

            if (combatHudCanvasGroup != null)
            {
                combatHudCanvasGroup.alpha = 0f;
                combatHudCanvasGroup.interactable = false;
                combatHudCanvasGroup.blocksRaycasts = false;
            }

            if (combatHudRoot != null)
            {
                combatHudRoot.anchoredPosition = combatHudBaseAnchoredPos;
                combatHudRoot.gameObject.SetActive(false);
            }
        }

        private void RevealCombatHudAnimated()
        {
            if (combatHudRoot == null)
            {
                return;
            }

            if (hudRevealRoutine != null)
            {
                StopCoroutine(hudRevealRoutine);
            }

            combatHudRoot.gameObject.SetActive(true);
            hudRevealRoutine = StartCoroutine(HudRevealRoutine());
        }

        private IEnumerator HudRevealRoutine()
        {
            Vector2 startPos = combatHudBaseAnchoredPos + new Vector2(0f, hudSlideOffsetY);
            combatHudRoot.anchoredPosition = startPos;

            if (combatHudCanvasGroup != null)
            {
                combatHudCanvasGroup.alpha = 0f;
                combatHudCanvasGroup.interactable = false;
                combatHudCanvasGroup.blocksRaycasts = false;
            }

            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, hudRevealDuration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                combatHudRoot.anchoredPosition = Vector2.Lerp(startPos, combatHudBaseAnchoredPos, eased);
                if (combatHudCanvasGroup != null)
                {
                    combatHudCanvasGroup.alpha = eased;
                }

                yield return null;
            }

            combatHudRoot.anchoredPosition = combatHudBaseAnchoredPos;
            if (combatHudCanvasGroup != null)
            {
                combatHudCanvasGroup.alpha = 1f;
            }

            hudRevealRoutine = null;
        }

        private IEnumerator PlayGokuTeleportRoutine()
        {
            if (gokuAnimator == null || gokuAnimator.runtimeAnimatorController == null)
            {
                if (gokuSpriteRenderer != null)
                {
                    gokuSpriteRenderer.enabled = true;
                }
                PlayClipIfAssigned(teleportSfx, teleportStartOffset);
                yield return new WaitForSeconds(teleportFallbackDuration);
                yield break;
            }

            int stateHash = Animator.StringToHash(teleportStateName);
            bool hasState = gokuAnimator.HasState(0, stateHash);
            bool hasTrigger = HasAnimatorParameter(gokuAnimator, teleportTriggerName, AnimatorControllerParameterType.Trigger);

            // Inicia o frame 0 da animação de teleporte e dispara o som cortado no exato mesmo frame
            if (hasState)
            {
                gokuAnimator.Play(stateHash, 0, 0f);
                gokuAnimator.Update(0f);
            }
            else if (hasTrigger)
            {
                gokuAnimator.ResetTrigger(teleportTriggerName);
                gokuAnimator.SetTrigger(teleportTriggerName);
                gokuAnimator.Update(0f);
            }
            else
            {
                if (gokuSpriteRenderer != null)
                {
                    gokuSpriteRenderer.enabled = true;
                }
                PlayClipIfAssigned(teleportSfx, teleportStartOffset);
                yield return new WaitForSeconds(teleportFallbackDuration);
                yield break;
            }

            if (gokuSpriteRenderer != null)
            {
                gokuSpriteRenderer.enabled = true;
            }
            PlayClipIfAssigned(teleportSfx, teleportStartOffset);

            // Aguarda o Animator entrar no estado de teleporte (até 0.25s de tolerância)
            float waitEnterTimer = 0f;
            while (waitEnterTimer < 0.25f)
            {
                AnimatorStateInfo info = gokuAnimator.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash == stateHash || info.IsName(teleportStateName))
                {
                    break;
                }

                waitEnterTimer += Time.deltaTime;
                yield return null;
            }

            // Aguarda o clip concluir com teto de segurança
            float elapsed = 0f;
            float maxWait = Mathf.Max(teleportFallbackDuration + 0.5f, 1.5f);
            while (elapsed < maxWait)
            {
                AnimatorStateInfo info = gokuAnimator.GetCurrentAnimatorStateInfo(0);
                bool isInTeleport = info.shortNameHash == stateHash || info.IsName(teleportStateName);

                if (!isInTeleport || info.normalizedTime >= 0.98f)
                {
                    break;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private IEnumerator PlayLutemBannerRoutine()
        {
            if (lutemBanner == null)
            {
                yield break;
            }

            lutemBanner.gameObject.SetActive(true);
            PlayClipIfAssigned(lutemSfx);

            float elapsed = 0f;
            while (elapsed < lutemSlamDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / lutemSlamDuration);
                float eased = t * t * t;

                float currentScale = Mathf.Lerp(lutemStartScale, lutemPunchSquashScale, eased);
                lutemBanner.localScale = lutemBaseScale * currentScale;

                if (lutemCanvasGroup != null)
                {
                    lutemCanvasGroup.alpha = Mathf.Clamp01(t * 2.2f);
                }

                yield return null;
            }

            CameraController2D.RequestShake(0.32f);

            elapsed = 0f;
            while (elapsed < lutemSettleDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / lutemSettleDuration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);

                float currentScale = Mathf.Lerp(lutemPunchSquashScale, 1f, eased);
                lutemBanner.localScale = lutemBaseScale * currentScale;

                if (lutemCanvasGroup != null)
                {
                    lutemCanvasGroup.alpha = 1f;
                }

                yield return null;
            }

            lutemBanner.localScale = lutemBaseScale;
            if (lutemCanvasGroup != null)
            {
                lutemCanvasGroup.alpha = 1f;
            }

            if (lutemHoldDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(lutemHoldDuration);
            }

            elapsed = 0f;
            while (elapsed < lutemFadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / lutemFadeOutDuration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);

                lutemBanner.localScale = lutemBaseScale * Mathf.Lerp(1f, lutemExitScale, eased);
                if (lutemCanvasGroup != null)
                {
                    lutemCanvasGroup.alpha = 1f - t;
                }

                yield return null;
            }

            if (lutemCanvasGroup != null)
            {
                lutemCanvasGroup.alpha = 0f;
            }

            lutemBanner.localScale = lutemBaseScale;
            lutemBanner.gameObject.SetActive(false);
        }

        private void SetState(MatchFlowState newState)
        {
            if (CurrentState == newState)
            {
                return;
            }

            CurrentState = newState;
            OnStateChanged?.Invoke(newState);
        }

        private void SetFightersLocked(bool locked)
        {
            if (gokuInputHandler != null)
            {
                gokuInputHandler.SetInputLocked(locked);
            }

            if (gokuController != null)
            {
                gokuController.SetExternalLock(locked, stopHorizontalVelocity: true);
            }

            if (enemyAI != null)
            {
                enemyAI.SetBehaviorLocked(locked);
            }
        }

        private void StopPromptPulse()
        {
            if (promptPulseRoutine != null)
            {
                StopCoroutine(promptPulseRoutine);
                promptPulseRoutine = null;
            }
        }

        private static bool WasAnyStartInputPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame)
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                return true;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame))
            {
                return true;
            }

            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.anyKeyDown || Input.GetMouseButtonDown(0);
#else
            return false;
#endif
        }

        private void ResolveReferences()
        {
            if (gokuRoot == null)
            {
                gokuRoot = GameObject.FindGameObjectWithTag("Player");
            }

            if (gokuRoot != null)
            {
                if (gokuSpriteRenderer == null)
                {
                    gokuSpriteRenderer = gokuRoot.GetComponentInChildren<SpriteRenderer>();
                }

                if (gokuAnimator == null)
                {
                    gokuAnimator = gokuRoot.GetComponentInChildren<Animator>();
                }

                if (gokuController == null)
                {
                    gokuController = gokuRoot.GetComponent<GokuController>();
                }

                if (gokuInputHandler == null)
                {
                    gokuInputHandler = gokuRoot.GetComponent<PlayerInputHandler>();
                }
            }

            if (enemyAI == null)
            {
                enemyAI = FindFirstObjectByType<GinyuAI>();
            }

            if (combatHudRoot == null)
            {
                GameObject canvasObj = GameObject.Find("CombatHUDCanvas");
                if (canvasObj != null)
                {
                    Transform hudGroup = canvasObj.transform.Find("CombatHUDGroup");
                    if (hudGroup != null)
                    {
                        combatHudRoot = hudGroup as RectTransform;
                    }
                }
            }

            if (combatHudRoot != null && combatHudCanvasGroup == null)
            {
                combatHudCanvasGroup = combatHudRoot.GetComponent<CanvasGroup>();
            }

            if (startPromptPanel != null && startPromptCanvasGroup == null)
            {
                startPromptCanvasGroup = startPromptPanel.GetComponent<CanvasGroup>();
            }

            if (startPromptPanel != null && startPromptButton == null)
            {
                startPromptButton = startPromptPanel.GetComponentInChildren<Button>();
            }

            if (lutemBanner != null && lutemCanvasGroup == null)
            {
                lutemCanvasGroup = lutemBanner.GetComponent<CanvasGroup>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }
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

        private void PlayClipIfAssigned(AudioClip clip, float startOffset = 0f)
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

            if (startOffset > 0f)
            {
                float safeTime = Mathf.Clamp(startOffset, 0f, Mathf.Max(0f, clip.length - 0.02f));
                audioSource.Stop();
                audioSource.clip = clip;
                audioSource.loop = false;
                audioSource.time = safeTime;
                audioSource.Play();
            }
            else
            {
                audioSource.PlayOneShot(clip);
            }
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