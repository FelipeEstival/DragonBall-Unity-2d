using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DragonBall.Combat;
using DragonBall.Core;

namespace DragonBall.UI
{
    /// <summary>
    /// Controla uma barra de vida em pixel art baseada em múltiplos sprites (ex: 6 estados, cheia até vazia).
    /// Totalmente orientada a eventos: escuta apenas <see cref="HealthSystem.OnHealthChanged"/> sem polling em Update.
    /// Inclui micro-interações de combate (UI shake, flash de dano, punch sutil e pulso em estado crítico).
    /// </summary>
    public class SpriteLifeBarUI : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private HealthSystem targetHealth;
        [Tooltip("Tag usada para localizar o alvo automaticamente se Target Health estiver vazio (ex: Player ou Enemy).")]
        [SerializeField] private string autoFindTag = string.Empty;
        [SerializeField] private Image barImage;
        [Tooltip("Imagem opcional sobreposta para efeito de 'dano atrasado' (rastro suave do estágio anterior ao perder vida).")]
        [SerializeField] private Image delayedDrainImage;
        [SerializeField] private Text statusLabel;
        [SerializeField] private string fighterDisplayName = "GOKU";

        [Header("Sprites da Barra (Cheia -> Vazia)")]
        [Tooltip("Ordem: índice 0 = vida 100% cheia até o último índice = vida 0% vazia (6 estados nos novos assets).")]
        [SerializeField] private Sprite[] healthStageSprites;

        [Header("Feedback Visual ao Sofrer Dano")]
        [SerializeField] private bool enableDamagePunch = true;
        [SerializeField, Range(1f, 1.15f)] private float punchScale = 1.045f;
        [SerializeField, Min(0.05f)] private float punchDuration = 0.16f;
        [SerializeField] private bool enableDamageShake = true;
        [SerializeField] private Vector2 shakeMagnitude = new Vector2(8f, 3.5f);
        [SerializeField, Min(0.05f)] private float shakeDuration = 0.18f;
        [SerializeField] private bool enableDamageFlash = true;
        [SerializeField] private Color damageFlashColor = new Color(1f, 0.55f, 0.55f, 1f);

        [Header("Pulso de Vida Crítica (Último Estágio Vivo)")]
        [SerializeField] private bool enableCriticalPulse = true;
        [SerializeField, Range(1f, 1.08f)] private float criticalPulseScale = 1.028f;
        [SerializeField, Min(0.5f)] private float criticalPulseFrequency = 2.2f;
        [SerializeField] private Color criticalPulseTint = new Color(1f, 0.72f, 0.72f, 1f);

        [Header("Drenagem Suave (Dano Atrasado)")]
        [SerializeField] private Color delayedDrainColor = new Color(1f, 0.85f, 0.45f, 0.65f);
        [SerializeField, Min(0f)] private float delayedDrainHold = 0.08f;
        [SerializeField, Min(0.05f)] private float delayedDrainDuration = 0.28f;
        [SerializeField, Min(0.05f)] private float labelRollDuration = 0.20f;

        private float lastKnownHealth = -1f;
        private float displayedHealth = -1f;
        private int lastStageIndex = -1;
        private bool isCriticalState;
        private bool isSubscribed;
        private bool hasCachedBaseState;

        private Vector3 originalScale = Vector3.one;
        private Vector2 originalAnchoredPosition;
        private Color originalColor = Color.white;

        private Coroutine damageFeedbackRoutine;
        private Coroutine criticalPulseRoutine;
        private Coroutine delayedDrainRoutine;
        private Coroutine labelRollRoutine;

        private void Awake()
        {
            if (barImage == null)
            {
                barImage = GetComponent<Image>();
            }

            CacheBaseVisualState();
            ResolveStageBossNameIfEnemy();
        }

        private void OnEnable()
        {
            CacheBaseVisualState();
            ResolveTargetIfNeeded();
            ResolveStageBossNameIfEnemy();
            Subscribe();
            RefreshImmediate();
        }

        private void Start()
        {
            // Garante sincronização mesmo se o alvo só concluir inicialização no Awake/Start
            if (targetHealth == null)
            {
                ResolveTargetIfNeeded();
            }

            ResolveStageBossNameIfEnemy();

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
        /// Conecta dinamicamente outro lutador em runtime (ex: troca de inimigo/chefe).
        /// </summary>
        public void BindTarget(HealthSystem newTarget, string displayName = null)
        {
            Unsubscribe();
            targetHealth = newTarget;
            if (!string.IsNullOrEmpty(displayName))
            {
                fighterDisplayName = displayName;
            }
            else
            {
                ResolveStageBossNameIfEnemy();
            }

            lastKnownHealth = -1f;
            Subscribe();
            RefreshImmediate();
        }

        /// <summary>
        /// Mapeia proporcionalmente (currentHealth / maxHealth) para os estágios configurados (0 = cheia, último = vazia).
        /// Regras garantidas:
        /// - 0 (ou menor) sempre retorna o último índice (vazia);
        /// - Qualquer valor acima de 0 (mesmo 1 de HP) nunca retorna a barra vazia;
        /// - 100% (currentHealth >= maxHealth) sempre retorna o índice 0 (cheia).
        /// </summary>
        public static int CalculateStageIndex(float currentHealth, float maxHealth, int stageCount)
        {
            if (stageCount <= 1)
            {
                return 0;
            }

            if (currentHealth <= 0f || maxHealth <= 0f)
            {
                return stageCount - 1;
            }

            float ratio = Mathf.Clamp01(currentHealth / maxHealth);
            if (ratio >= 1f)
            {
                return 0;
            }

            int maxNonEmptyIndex = stageCount - 2;
            int proportionalIndex = Mathf.RoundToInt((1f - ratio) * (stageCount - 1));
            return Mathf.Clamp(proportionalIndex, 0, maxNonEmptyIndex);
        }

        private void ResolveStageBossNameIfEnemy()
        {
            bool isEnemyBar =
                string.Equals(autoFindTag, "Enemy", StringComparison.OrdinalIgnoreCase) ||
                (targetHealth != null && targetHealth.CompareTag("Enemy")) ||
                (targetHealth == null && !string.Equals(fighterDisplayName, "GOKU", StringComparison.OrdinalIgnoreCase));

            if (!isEnemyBar)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            string sceneName = activeScene.name != null ? activeScene.name.Trim() : string.Empty;

            if (sceneName.Equals("Fase1", StringComparison.OrdinalIgnoreCase))
            {
                fighterDisplayName = "GULDO";
            }
            else if (sceneName.Equals("Fase2", StringComparison.OrdinalIgnoreCase))
            {
                fighterDisplayName = "RECOOME";
            }
            else if (sceneName.Equals("Fase3", StringComparison.OrdinalIgnoreCase))
            {
                fighterDisplayName = "JEICE";
            }
            else if (sceneName.Equals("Fase4", StringComparison.OrdinalIgnoreCase))
            {
                fighterDisplayName = "BURTER";
            }
            else if (sceneName.Equals("Fase5", StringComparison.OrdinalIgnoreCase))
            {
                fighterDisplayName = "CAPITÃO GINYU";
            }
            else if (sceneName.Equals("Fase FInal", StringComparison.OrdinalIgnoreCase) ||
                     sceneName.Equals("FaseFinal", StringComparison.OrdinalIgnoreCase) ||
                     sceneName.Equals("Fase Final", StringComparison.OrdinalIgnoreCase))
            {
                fighterDisplayName = "FREEZA";
            }
            else
            {
                switch (activeScene.buildIndex)
                {
                    case 1: fighterDisplayName = "GULDO"; break;
                    case 2: fighterDisplayName = "RECOOME"; break;
                    case 3: fighterDisplayName = "JEICE"; break;
                    case 4: fighterDisplayName = "BURTER"; break;
                    case 5: fighterDisplayName = "CAPITÃO GINYU"; break;
                    case 6: fighterDisplayName = "FREEZA"; break;
                }
            }
        }

        private void CacheBaseVisualState()
        {
            if (hasCachedBaseState || barImage == null)
            {
                return;
            }

            RectTransform rt = barImage.rectTransform;
            originalScale = rt.localScale;
            originalAnchoredPosition = rt.anchoredPosition;
            originalColor = barImage.color;
            hasCachedBaseState = true;
        }

        private void ResolveTargetIfNeeded()
        {
            if (targetHealth != null || string.IsNullOrEmpty(autoFindTag))
            {
                return;
            }

            GameObject found = GameObject.FindGameObjectWithTag(autoFindTag);
            if (found == null)
            {
                return;
            }

            HealthSystem direct = found.GetComponent<HealthSystem>();
            targetHealth = direct != null ? direct : found.GetComponentInChildren<HealthSystem>();
        }

        private void Subscribe()
        {
            if (targetHealth == null || isSubscribed)
            {
                return;
            }

            targetHealth.OnHealthChanged += HandleHealthChanged;
            isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (targetHealth != null && isSubscribed)
            {
                targetHealth.OnHealthChanged -= HandleHealthChanged;
            }

            isSubscribed = false;
        }

        private void RefreshImmediate()
        {
            if (targetHealth == null)
            {
                return;
            }

            lastKnownHealth = targetHealth.CurrentHealth;
            displayedHealth = targetHealth.CurrentHealth;
            lastStageIndex = -1;
            HideDelayedDrainImmediate();
            UpdateVisuals(targetHealth.CurrentHealth, targetHealth.MaxHealth, tookDamage: false);
        }

        private void HandleHealthChanged(float currentHealth, float maxHealth)
        {
            bool tookDamage = lastKnownHealth >= 0f && currentHealth < lastKnownHealth;
            lastKnownHealth = currentHealth;
            UpdateVisuals(currentHealth, maxHealth, tookDamage);
        }

        private void UpdateVisuals(float currentHealth, float maxHealth, bool tookDamage)
        {
            int stageIndex = 0;
            int stageCount = healthStageSprites != null ? healthStageSprites.Length : 0;

            if (barImage != null && stageCount > 0)
            {
                stageIndex = CalculateStageIndex(currentHealth, maxHealth, stageCount);
                Sprite targetSprite = healthStageSprites[stageIndex];

                // Efeito de dano atrasado: preserva brevemente o sprite do estágio anterior drenando suavemente
                if (tookDamage && lastStageIndex >= 0 && stageIndex > lastStageIndex
                    && delayedDrainImage != null && isActiveAndEnabled
                    && lastStageIndex < stageCount && healthStageSprites[lastStageIndex] != null)
                {
                    StartDelayedDrain(healthStageSprites[lastStageIndex]);
                }

                if (targetSprite != null && barImage.sprite != targetSprite)
                {
                    barImage.sprite = targetSprite;
                }

                lastStageIndex = stageIndex;
            }

            if (statusLabel != null)
            {
                if (tookDamage && isActiveAndEnabled && displayedHealth >= 0f && currentHealth > 0f)
                {
                    if (labelRollRoutine != null)
                    {
                        StopCoroutine(labelRollRoutine);
                    }
                    labelRollRoutine = StartCoroutine(RollStatusLabelRoutine(displayedHealth, currentHealth, maxHealth));
                }
                else
                {
                    if (labelRollRoutine != null)
                    {
                        StopCoroutine(labelRollRoutine);
                        labelRollRoutine = null;
                    }
                    displayedHealth = currentHealth;
                    WriteStatusLabel(currentHealth, maxHealth);
                }
            }

            bool nowCritical = enableCriticalPulse
                && stageCount >= 2
                && currentHealth > 0f
                && stageIndex == stageCount - 2;

            UpdateCriticalPulseState(nowCritical);

            if (tookDamage && barImage != null && isActiveAndEnabled
                && (enableDamagePunch || enableDamageShake || enableDamageFlash))
            {
                if (damageFeedbackRoutine != null)
                {
                    StopCoroutine(damageFeedbackRoutine);
                }

                damageFeedbackRoutine = StartCoroutine(DamageFeedbackRoutine());
            }
        }

        private void UpdateCriticalPulseState(bool shouldPulse)
        {
            isCriticalState = shouldPulse;

            if (shouldPulse && barImage != null && isActiveAndEnabled)
            {
                if (criticalPulseRoutine == null)
                {
                    criticalPulseRoutine = StartCoroutine(CriticalPulseRoutine());
                }
            }
            else if (criticalPulseRoutine != null)
            {
                StopCoroutine(criticalPulseRoutine);
                criticalPulseRoutine = null;

                if (damageFeedbackRoutine == null)
                {
                    ResetVisualsToRest();
                }
            }
        }

        private IEnumerator DamageFeedbackRoutine()
        {
            RectTransform rt = barImage.rectTransform;
            float totalDuration = Mathf.Max(
                enableDamagePunch ? punchDuration : 0f,
                enableDamageShake ? shakeDuration : 0f,
                enableDamageFlash ? 0.14f : 0f
            );

            if (totalDuration <= 0f)
            {
                damageFeedbackRoutine = null;
                yield break;
            }

            float elapsed = 0f;
            float seed = Time.unscaledTime * 7.3f;

            while (elapsed < totalDuration)
            {
                elapsed += Time.unscaledDeltaTime;

                // 1. UI Shake amortecido com senoides em frequências incommensuráveis (sem ruído áspero)
                if (enableDamageShake && shakeDuration > 0f)
                {
                    float shakeT = Mathf.Clamp01(elapsed / shakeDuration);
                    float decay = (1f - shakeT) * (1f - shakeT);
                    float waveX = 0.65f * Mathf.Sin(elapsed * 58f + seed) + 0.35f * Mathf.Sin(elapsed * 97f);
                    float waveY = 0.65f * Mathf.Cos(elapsed * 51f + seed) + 0.35f * Mathf.Sin(elapsed * 83f);
                    rt.anchoredPosition = originalAnchoredPosition + new Vector2(
                        waveX * shakeMagnitude.x * decay,
                        waveY * shakeMagnitude.y * decay
                    );
                }

                // 2. Micro scale punch com Ease-Out quadrático
                if (enableDamagePunch && punchDuration > 0f)
                {
                    float punchT = Mathf.Clamp01(elapsed / punchDuration);
                    float eased = 1f - (1f - punchT) * (1f - punchT);
                    rt.localScale = Vector3.Lerp(originalScale * punchScale, originalScale, eased);
                }

                // 3. Flash rápido de cor no impacto (retorna suavemente à cor base)
                if (enableDamageFlash)
                {
                    float flashT = Mathf.Clamp01(elapsed / 0.14f);
                    barImage.color = Color.Lerp(damageFlashColor, originalColor, flashT);
                }

                yield return null;
            }

            rt.anchoredPosition = originalAnchoredPosition;
            rt.localScale = originalScale;
            barImage.color = originalColor;
            damageFeedbackRoutine = null;
        }

        private IEnumerator CriticalPulseRoutine()
        {
            RectTransform rt = barImage.rectTransform;
            float phase = 0f;

            while (isCriticalState && barImage != null)
            {
                if (GameSettings.IsGamePaused)
                {
                    yield return null;
                    continue;
                }

                phase += Time.unscaledDeltaTime * criticalPulseFrequency * Mathf.PI * 2f;

                // Enquanto o feedback de dano está tocando, não disputa escala/cor
                if (damageFeedbackRoutine == null)
                {
                    float wave = 0.5f - 0.5f * Mathf.Cos(phase); // 0 -> 1 -> 0 suave
                    rt.localScale = Vector3.Lerp(originalScale, originalScale * criticalPulseScale, wave);
                    barImage.color = Color.Lerp(originalColor, criticalPulseTint, wave);
                }

                yield return null;
            }

            if (barImage != null && damageFeedbackRoutine == null)
            {
                rt.localScale = originalScale;
                barImage.color = originalColor;
            }

            criticalPulseRoutine = null;
        }

        private void StartDelayedDrain(Sprite previousStageSprite)
        {
            if (delayedDrainRoutine != null)
            {
                StopCoroutine(delayedDrainRoutine);
            }

            delayedDrainRoutine = StartCoroutine(DelayedDrainRoutine(previousStageSprite));
        }

        private IEnumerator DelayedDrainRoutine(Sprite previousStageSprite)
        {
            delayedDrainImage.sprite = previousStageSprite;
            delayedDrainImage.color = delayedDrainColor;
            delayedDrainImage.enabled = true;

            if (delayedDrainHold > 0f)
            {
                yield return new WaitForSecondsRealtime(delayedDrainHold);
            }

            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, delayedDrainDuration);
            Color endColor = new Color(delayedDrainColor.r, delayedDrainColor.g, delayedDrainColor.b, 0f);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - (1f - t) * (1f - t);
                delayedDrainImage.color = Color.Lerp(delayedDrainColor, endColor, eased);
                yield return null;
            }

            HideDelayedDrainImmediate();
            delayedDrainRoutine = null;
        }

        private IEnumerator RollStatusLabelRoutine(float fromHealth, float toHealth, float maxHealth)
        {
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, labelRollDuration);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - (1f - t) * (1f - t);
                displayedHealth = Mathf.Lerp(fromHealth, toHealth, eased);
                WriteStatusLabel(displayedHealth, maxHealth);
                yield return null;
            }

            displayedHealth = toHealth;
            WriteStatusLabel(toHealth, maxHealth);
            labelRollRoutine = null;
        }

        private void WriteStatusLabel(float currentHealth, float maxHealth)
        {
            if (statusLabel == null)
            {
                return;
            }

            int cur = Mathf.CeilToInt(Mathf.Max(0f, currentHealth));
            int max = Mathf.CeilToInt(Mathf.Max(1f, maxHealth));
            statusLabel.text = $"{fighterDisplayName}   {cur}/{max}";
        }

        private void HideDelayedDrainImmediate()
        {
            if (delayedDrainImage != null)
            {
                delayedDrainImage.color = new Color(delayedDrainColor.r, delayedDrainColor.g, delayedDrainColor.b, 0f);
                delayedDrainImage.enabled = false;
            }
        }

        private void StopAllFeedbackRoutines()
        {
            if (damageFeedbackRoutine != null)
            {
                StopCoroutine(damageFeedbackRoutine);
                damageFeedbackRoutine = null;
            }

            if (criticalPulseRoutine != null)
            {
                StopCoroutine(criticalPulseRoutine);
                criticalPulseRoutine = null;
            }

            if (delayedDrainRoutine != null)
            {
                StopCoroutine(delayedDrainRoutine);
                delayedDrainRoutine = null;
            }

            if (labelRollRoutine != null)
            {
                StopCoroutine(labelRollRoutine);
                labelRollRoutine = null;
            }

            isCriticalState = false;
            HideDelayedDrainImmediate();
        }

        private void ResetVisualsToRest()
        {
            if (barImage == null || !hasCachedBaseState)
            {
                return;
            }

            RectTransform rt = barImage.rectTransform;
            rt.anchoredPosition = originalAnchoredPosition;
            rt.localScale = originalScale;
            barImage.color = originalColor;
        }
    }
}