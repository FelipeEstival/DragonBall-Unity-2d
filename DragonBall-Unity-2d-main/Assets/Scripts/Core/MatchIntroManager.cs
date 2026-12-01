using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using DragonBall.Enemy;
using DragonBall.Player;

namespace DragonBall.Core
{
    /// <summary>
    /// Gerencia a sequência de introdução da partida (Match Intro):
    /// 1. Trava os controles do Goku e a IA do inimigo ao carregar a cena;
    /// 2. Mantém o Goku invisível até executar a animação de Teletransporte (Instant Transmission);
    /// 3. Exibe o título "LUTEM!" no centro do Canvas com efeito de impacto (zoom/punch + pausa + fade-out);
    /// 4. Libera os controles, ativa o inimigo e dispara o evento OnMatchStart.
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
        [Tooltip("IA do inimigo que também aguardará o fim do 'LUTEM!' para agir.")]
        [SerializeField] private GinyuAI enemyAI;

        [Header("UI - Título 'LUTEM!'")]
        [Tooltip("RectTransform do objeto 'LUTEM!' no Canvas.")]
        [SerializeField] private RectTransform lutemBanner;
        [Tooltip("CanvasGroup do objeto 'LUTEM!' para controlar o fade-in / fade-out.")]
        [SerializeField] private CanvasGroup lutemCanvasGroup;

        [Header("Áudio (Opcional)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip teleportSfx;
        [SerializeField] private AudioClip lutemSfx;

        [Header("Configuração do Teleporte")]
        [SerializeField] private bool playOnStart = true;
        [Tooltip("Pausa inicial antes de o Goku aparecer com o teleporte.")]
        [SerializeField, Min(0f)] private float delayBeforeTeleport = 0.30f;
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
        [SerializeField, Min(0.1f)] private float lutemHoldDuration = 0.80f;
        [SerializeField, Min(0.05f)] private float lutemFadeOutDuration = 0.26f;
        [SerializeField, Min(0.5f)] private float lutemExitScale = 1.25f;

        [Header("Eventos (Inspector)")]
        [SerializeField] private UnityEvent onMatchStartUnityEvent;

        private Coroutine introRoutine;
        private Vector3 lutemBaseScale = Vector3.one;

        /// <summary>Indica se a sequência de introdução ainda está em andamento.</summary>
        public bool IsIntroPlaying { get; private set; }

        /// <summary>Indica se a partida já foi liberada após o fim do 'LUTEM!'.</summary>
        public bool HasMatchStarted { get; private set; }

        /// <summary>Disparado no momento em que a introdução começa (controles travados).</summary>
        public event Action OnIntroStarted;

        /// <summary>Disparado quando o 'LUTEM!' termina e os controles são liberados.</summary>
        public event Action OnMatchStart;

        private void Awake()
        {
            ResolveReferences();

            if (lutemBanner != null)
            {
                lutemBaseScale = lutemBanner.localScale;
            }

            if (playOnStart)
            {
                PrepareInitialLockedState();
            }
        }

        private void Start()
        {
            if (playOnStart)
            {
                StartIntroSequence();
            }
        }

        /// <summary>
        /// Inicia (ou reinicia) a sequência de introdução da partida.
        /// </summary>
        public void StartIntroSequence()
        {
            if (introRoutine != null)
            {
                StopCoroutine(introRoutine);
            }

            PrepareInitialLockedState();
            introRoutine = StartCoroutine(PlayMatchIntroRoutine());
        }

        private void PrepareInitialLockedState()
        {
            IsIntroPlaying = true;
            HasMatchStarted = false;

            // 1. Trava controles do jogador e IA do inimigo imediatamente
            SetFightersLocked(true);

            // 2. Mantém o Goku invisível sem desativar o GameObject raiz (preserva inicialização do HUD)
            if (gokuSpriteRenderer != null)
            {
                gokuSpriteRenderer.enabled = false;
            }

            // 3. Garante que o título "LUTEM!" comece oculto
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

        private IEnumerator PlayMatchIntroRoutine()
        {
            OnIntroStarted?.Invoke();

            // Pausa breve de antecipação na arena vazia
            if (delayBeforeTeleport > 0f)
            {
                yield return new WaitForSeconds(delayBeforeTeleport);
            }

            // 1. Goku surge com o Teletransporte (Instant Transmission)
            yield return StartCoroutine(PlayGokuTeleportRoutine());

            if (delayAfterTeleport > 0f)
            {
                yield return new WaitForSeconds(delayAfterTeleport);
            }

            // 2. Título "LUTEM!" entra com zoom/punch de impacto, segura e faz fade-out
            yield return StartCoroutine(PlayLutemBannerRoutine());

            // 3. Libera controles, libera IA e dispara OnMatchStart
            SetFightersLocked(false);
            IsIntroPlaying = false;
            HasMatchStarted = true;
            introRoutine = null;

            OnMatchStart?.Invoke();
            onMatchStartUnityEvent?.Invoke();
        }

        private IEnumerator PlayGokuTeleportRoutine()
        {
            PlayClipIfAssigned(teleportSfx);

            if (gokuAnimator == null || gokuAnimator.runtimeAnimatorController == null)
            {
                if (gokuSpriteRenderer != null)
                {
                    gokuSpriteRenderer.enabled = true;
                }
                yield return new WaitForSeconds(teleportFallbackDuration);
                yield break;
            }

            int stateHash = Animator.StringToHash(teleportStateName);
            bool hasState = gokuAnimator.HasState(0, stateHash);
            bool hasTrigger = HasAnimatorParameter(gokuAnimator, teleportTriggerName, AnimatorControllerParameterType.Trigger);

            // Inicia o estado de teleporte e força Update(0f) ANTES de exibir o SpriteRenderer
            // para evitar qualquer "piscada" de 1 frame no sprite de Idle.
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
                yield return new WaitForSeconds(teleportFallbackDuration);
                yield break;
            }

            if (gokuSpriteRenderer != null)
            {
                gokuSpriteRenderer.enabled = true;
            }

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

            // Aguarda o clip concluir (sem loop) com teto de segurança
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

            // Fase A: Slam-in (vem grande com aceleração e bate na tela com squash)
            float elapsed = 0f;
            while (elapsed < lutemSlamDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / lutemSlamDuration);
                float eased = t * t * t; // Ease-In cúbico para sensação de impacto forte

                float currentScale = Mathf.Lerp(lutemStartScale, lutemPunchSquashScale, eased);
                lutemBanner.localScale = lutemBaseScale * currentScale;

                if (lutemCanvasGroup != null)
                {
                    lutemCanvasGroup.alpha = Mathf.Clamp01(t * 2.2f);
                }

                yield return null;
            }

            // Fase B: Rebote rápido do squash para a escala final (1.0)
            elapsed = 0f;
            while (elapsed < lutemSettleDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / lutemSettleDuration);
                float eased = 1f - Mathf.Pow(1f - t, 2f); // Ease-Out quadrático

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

            // Fase C: Pausa dramática na tela
            if (lutemHoldDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(lutemHoldDuration);
            }

            // Fase D: Desaparece com fade-out + leve expansão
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

        private void SetFightersLocked(bool locked)
        {
            if (gokuInputHandler != null)
            {
                gokuInputHandler.SetInputLocked(locked);
            }

            if (gokuController != null)
            {
                gokuController.SetMovementLocked(locked, stopHorizontalVelocity: true);
            }

            if (enemyAI != null)
            {
                enemyAI.SetBehaviorLocked(locked);
            }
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

            if (lutemBanner != null && lutemCanvasGroup == null)
            {
                lutemCanvasGroup = lutemBanner.GetComponent<CanvasGroup>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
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
