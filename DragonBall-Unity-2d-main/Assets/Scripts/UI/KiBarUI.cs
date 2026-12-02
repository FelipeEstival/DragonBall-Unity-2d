using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DragonBall.Combat;
using DragonBall.Core;

namespace DragonBall.UI
{
    /// <summary>
    /// Controla a barra de Ki em pixel art do Goku (6 estados: 100% até 0%, ícone de raio e segmentos).
    /// Totalmente orientada a eventos: escuta apenas <see cref="KiSystem.OnKiChanged"/> e
    /// <see cref="KiSystem.OnInsufficientKi"/>, sem polling em Update.
    /// Inclui destaque/pulso sutil ao atingir 100% de Ki e flash + micro-shake ao tentar usar golpe sem energia.
    /// </summary>
    public class KiBarUI : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private KiSystem targetKi;
        [SerializeField] private Image fillImage;
        [SerializeField] private Text kiLabel;

        [Header("Sprites da Barra (Cheio -> Vazio)")]
        [Tooltip("Ordem: índice 0 = Ki 100% cheio até o último índice = Ki 0% vazio (6 estágios em KI-ATUALIZADO.png).")]
        [SerializeField] private Sprite[] kiStageSprites;

        [Header("Visual e Feedback de Falta de Ki")]
        [SerializeField] private Color normalFillColor = Color.white;
        [SerializeField] private Color insufficientFlashColor = new Color(1f, 0.45f, 0.35f, 1f);
        [SerializeField, Min(0.05f)] private float insufficientFeedbackDuration = 0.18f;
        [SerializeField, Min(0f)] private float insufficientShakeAmplitude = 5.5f;

        [Header("Destaque de Ki Cheio (100%)")]
        [SerializeField] private bool enableFullKiPulse = true;
        [SerializeField, Range(1f, 1.08f)] private float fullKiPulseScale = 1.032f;
        [SerializeField, Min(0.5f)] private float fullKiPulseFrequency = 1.85f;
        [SerializeField] private Color fullKiPulseTint = new Color(1f, 0.96f, 0.72f, 1f);
        [SerializeField, Range(1f, 1.12f)] private float fullKiReachedPopScale = 1.06f;

        private bool isSubscribed;
        private bool hasCachedBaseState;
        private bool isFullKi;
        private bool wasFullKi = true;

        private Vector3 originalScale = Vector3.one;
        private Vector2 originalAnchoredPosition;

        private Coroutine insufficientFeedbackRoutine;
        private Coroutine fullKiPulseRoutine;
        private Coroutine fullKiPopRoutine;

        private bool HasSpriteStages => kiStageSprites != null && kiStageSprites.Length > 0;

        private void Awake()
        {
            if (fillImage == null)
            {
                fillImage = GetComponent<Image>();
            }

            CacheBaseVisualState();
        }

        private void OnEnable()
        {
            CacheBaseVisualState();
            ResolveTargetIfNeeded();
            Subscribe();
            RefreshImmediate();
        }

        private void Start()
        {
            if (targetKi == null)
            {
                ResolveTargetIfNeeded();
            }

            if (!isSubscribed)
            {
                Subscribe();
            }

            RefreshImmediate();
        }

        private void OnDisable()
        {
            Unsubscribe();
            StopAllFeedbackRoutines();
            ResetVisualsToRest();
        }

        /// <summary>
        /// Conecta outro sistema de Ki dinamicamente em runtime.
        /// </summary>
        public void BindTarget(KiSystem newTarget)
        {
            Unsubscribe();
            targetKi = newTarget;
            Subscribe();
            RefreshImmediate();
        }

        /// <summary>
        /// Mapeia proporcionalmente (currentKi / maxKi) para os 6 sprites (0 = cheio, último = vazio).
        /// Regras garantidas:
        /// - 0 (ou menor) sempre exibe o estado vazio;
        /// - Qualquer valor acima de 0 nunca exibe a barra vazia;
        /// - 100% (currentKi >= maxKi) sempre exibe o estado cheio.
        /// </summary>
        public static int CalculateStageIndex(float currentKi, float maxKi, int stageCount)
        {
            if (stageCount <= 1)
            {
                return 0;
            }

            if (currentKi <= 0f || maxKi <= 0f)
            {
                return stageCount - 1;
            }

            float ratio = Mathf.Clamp01(currentKi / maxKi);
            if (ratio >= 1f)
            {
                return 0;
            }

            int maxNonEmptyIndex = stageCount - 2;
            int proportionalIndex = Mathf.RoundToInt((1f - ratio) * (stageCount - 1));
            return Mathf.Clamp(proportionalIndex, 0, maxNonEmptyIndex);
        }

        private void CacheBaseVisualState()
        {
            if (hasCachedBaseState || fillImage == null)
            {
                return;
            }

            RectTransform rt = fillImage.rectTransform;
            originalScale = rt.localScale;
            originalAnchoredPosition = rt.anchoredPosition;
            hasCachedBaseState = true;
        }

        private void ResolveTargetIfNeeded()
        {
            if (targetKi != null)
            {
                return;
            }

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                return;
            }

            KiSystem direct = player.GetComponent<KiSystem>();
            targetKi = direct != null ? direct : player.GetComponentInChildren<KiSystem>();
        }

        private void Subscribe()
        {
            if (targetKi == null || isSubscribed)
            {
                return;
            }

            targetKi.OnKiChanged += HandleKiChanged;
            targetKi.OnInsufficientKi += HandleInsufficientKi;
            isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (targetKi != null && isSubscribed)
            {
                targetKi.OnKiChanged -= HandleKiChanged;
                targetKi.OnInsufficientKi -= HandleInsufficientKi;
            }

            isSubscribed = false;
        }

        private void RefreshImmediate()
        {
            if (targetKi == null)
            {
                return;
            }

            wasFullKi = targetKi.MaxKi > 0f && targetKi.CurrentKi >= targetKi.MaxKi - 0.001f;
            ApplyKiVisuals(targetKi.CurrentKi, targetKi.MaxKi, allowReadyPop: false);
        }

        private void HandleKiChanged(float currentKi, float maxKi)
        {
            ApplyKiVisuals(currentKi, maxKi, allowReadyPop: true);
        }

        private void ApplyKiVisuals(float currentKi, float maxKi, bool allowReadyPop)
        {
            if (fillImage != null)
            {
                if (HasSpriteStages)
                {
                    int stageIndex = CalculateStageIndex(currentKi, maxKi, kiStageSprites.Length);
                    Sprite stageSprite = kiStageSprites[stageIndex];
                    if (stageSprite != null && fillImage.sprite != stageSprite)
                    {
                        fillImage.sprite = stageSprite;
                    }
                }
                else
                {
                    fillImage.fillAmount = maxKi > 0f ? Mathf.Clamp01(currentKi / maxKi) : 0f;
                }
            }

            UpdateLabel(currentKi, maxKi);

            bool nowFull = maxKi > 0f && currentKi >= maxKi - 0.001f;
            bool justReachedFull = allowReadyPop && nowFull && !wasFullKi;
            wasFullKi = nowFull;

            UpdateFullKiPulseState(enableFullKiPulse && nowFull, justReachedFull);
        }

        private void UpdateFullKiPulseState(bool shouldPulse, bool playReadyPop)
        {
            isFullKi = shouldPulse;

            if (playReadyPop && fillImage != null && isActiveAndEnabled)
            {
                if (fullKiPopRoutine != null)
                {
                    StopCoroutine(fullKiPopRoutine);
                }

                fullKiPopRoutine = StartCoroutine(FullKiReachedPopRoutine());
            }

            if (shouldPulse && fillImage != null && isActiveAndEnabled)
            {
                if (fullKiPulseRoutine == null)
                {
                    fullKiPulseRoutine = StartCoroutine(FullKiPulseRoutine());
                }
            }
            else if (fullKiPulseRoutine != null)
            {
                StopCoroutine(fullKiPulseRoutine);
                fullKiPulseRoutine = null;

                if (insufficientFeedbackRoutine == null && fullKiPopRoutine == null)
                {
                    ResetVisualsToRest();
                }
            }
        }

        private void HandleInsufficientKi(float _)
        {
            if (fillImage == null || !isActiveAndEnabled)
            {
                return;
            }

            if (insufficientFeedbackRoutine != null)
            {
                StopCoroutine(insufficientFeedbackRoutine);
            }

            insufficientFeedbackRoutine = StartCoroutine(InsufficientKiFeedbackRoutine());
        }

        private void UpdateLabel(float currentKi, float maxKi)
        {
            if (kiLabel != null)
            {
                int cur = Mathf.FloorToInt(Mathf.Max(0f, currentKi));
                int max = Mathf.FloorToInt(Mathf.Max(1f, maxKi));
                kiLabel.text = $"KI {cur}/{max}";
            }
        }

        private IEnumerator InsufficientKiFeedbackRoutine()
        {
            RectTransform rt = fillImage.rectTransform;
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, insufficientFeedbackDuration);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float decay = (1f - t) * (1f - t);

                float shakeX = Mathf.Sin(elapsed * 72f) * insufficientShakeAmplitude * decay;
                rt.anchoredPosition = originalAnchoredPosition + new Vector2(shakeX, 0f);
                fillImage.color = Color.Lerp(insufficientFlashColor, normalFillColor, t);

                yield return null;
            }

            rt.anchoredPosition = originalAnchoredPosition;
            fillImage.color = normalFillColor;
            insufficientFeedbackRoutine = null;
        }

        private IEnumerator FullKiReachedPopRoutine()
        {
            RectTransform rt = fillImage.rectTransform;
            const float popDuration = 0.16f;
            float elapsed = 0f;

            while (elapsed < popDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / popDuration);
                float eased = 1f - (1f - t) * (1f - t);

                if (insufficientFeedbackRoutine == null)
                {
                    rt.localScale = Vector3.Lerp(originalScale * fullKiReachedPopScale, originalScale, eased);
                    fillImage.color = Color.Lerp(fullKiPulseTint, normalFillColor, eased);
                }

                yield return null;
            }

            if (insufficientFeedbackRoutine == null)
            {
                rt.localScale = originalScale;
                fillImage.color = normalFillColor;
            }

            fullKiPopRoutine = null;
        }

        private IEnumerator FullKiPulseRoutine()
        {
            RectTransform rt = fillImage.rectTransform;
            float phase = 0f;

            while (isFullKi && fillImage != null)
            {
                if (GameSettings.IsGamePaused)
                {
                    yield return null;
                    continue;
                }

                phase += Time.unscaledDeltaTime * fullKiPulseFrequency * Mathf.PI * 2f;

                if (insufficientFeedbackRoutine == null && fullKiPopRoutine == null)
                {
                    float wave = 0.5f - 0.5f * Mathf.Cos(phase); // 0 -> 1 -> 0 suave
                    rt.localScale = Vector3.Lerp(originalScale, originalScale * fullKiPulseScale, wave);
                    fillImage.color = Color.Lerp(normalFillColor, fullKiPulseTint, wave);
                }

                yield return null;
            }

            if (fillImage != null && insufficientFeedbackRoutine == null && fullKiPopRoutine == null)
            {
                rt.localScale = originalScale;
                fillImage.color = normalFillColor;
            }

            fullKiPulseRoutine = null;
        }

        private void StopAllFeedbackRoutines()
        {
            if (insufficientFeedbackRoutine != null)
            {
                StopCoroutine(insufficientFeedbackRoutine);
                insufficientFeedbackRoutine = null;
            }

            if (fullKiPulseRoutine != null)
            {
                StopCoroutine(fullKiPulseRoutine);
                fullKiPulseRoutine = null;
            }

            if (fullKiPopRoutine != null)
            {
                StopCoroutine(fullKiPopRoutine);
                fullKiPopRoutine = null;
            }

            isFullKi = false;
        }

        private void ResetVisualsToRest()
        {
            if (fillImage == null || !hasCachedBaseState)
            {
                return;
            }

            RectTransform rt = fillImage.rectTransform;
            rt.anchoredPosition = originalAnchoredPosition;
            rt.localScale = originalScale;
            fillImage.color = normalFillColor;
        }
    }
}
