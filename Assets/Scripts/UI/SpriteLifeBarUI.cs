using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DragonBall.Combat;

namespace DragonBall.UI
{
    /// <summary>
    /// Controla uma barra de vida baseada em múltiplos sprites (ex: life-bar_0 cheia até life-bar_5 vazia).
    /// Totalmente desacoplado do combate: escuta apenas os eventos do HealthSystem.
    /// </summary>
    public class SpriteLifeBarUI : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private HealthSystem targetHealth;
        [Tooltip("Tag usada para localizar o alvo automaticamente se Target Health estiver vazio (ex: Player ou Enemy).")]
        [SerializeField] private string autoFindTag = string.Empty;
        [SerializeField] private Image barImage;
        [SerializeField] private Text statusLabel;
        [SerializeField] private string fighterDisplayName = "GOKU";

        [Header("Sprites da Barra (Cheia -> Vazia)")]
        [Tooltip("Ordem: índice 0 = vida cheia (life-bar_0) até o último índice = vida vazia (life-bar_5).")]
        [SerializeField] private Sprite[] healthStageSprites;

        [Header("Feedback Visual ao Sofrer Dano")]
        [SerializeField] private bool enableDamagePunch = true;
        [SerializeField, Range(1f, 1.25f)] private float punchScale = 1.07f;
        [SerializeField, Min(0.05f)] private float punchDuration = 0.14f;

        private float lastKnownHealth = -1f;
        private Vector3 originalScale = Vector3.one;
        private Coroutine punchRoutine;

        private void Awake()
        {
            if (barImage == null)
            {
                barImage = GetComponent<Image>();
            }

            if (barImage != null)
            {
                originalScale = barImage.rectTransform.localScale;
            }
        }

        private void OnEnable()
        {
            ResolveTargetIfNeeded();
            Subscribe();
            RefreshImmediate();
        }

        private void Start()
        {
            // Garante sincronização mesmo que o alvo só inicialize no Awake/Start
            if (targetHealth == null)
            {
                ResolveTargetIfNeeded();
                Subscribe();
            }

            RefreshImmediate();
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (barImage != null)
            {
                barImage.rectTransform.localScale = originalScale;
            }
        }

        /// <summary>
        /// Permite conectar outro lutador dinamicamente em runtime (ex: troca de inimigo/chefe).
        /// </summary>
        public void BindTarget(HealthSystem newTarget, string displayName = null)
        {
            Unsubscribe();
            targetHealth = newTarget;
            if (!string.IsNullOrEmpty(displayName))
            {
                fighterDisplayName = displayName;
            }
            lastKnownHealth = -1f;
            Subscribe();
            RefreshImmediate();
        }

        private void ResolveTargetIfNeeded()
        {
            if (targetHealth != null || string.IsNullOrEmpty(autoFindTag))
            {
                return;
            }

            GameObject found = GameObject.FindGameObjectWithTag(autoFindTag);
            if (found != null)
            {
                targetHealth = found.GetComponent<HealthSystem>()
                    ?? found.GetComponentInChildren<HealthSystem>();
            }
        }

        private void Subscribe()
        {
            if (targetHealth != null)
            {
                targetHealth.OnHealthChanged += HandleHealthChanged;
            }
        }

        private void Unsubscribe()
        {
            if (targetHealth != null)
            {
                targetHealth.OnHealthChanged -= HandleHealthChanged;
            }
        }

        private void RefreshImmediate()
        {
            if (targetHealth == null)
            {
                return;
            }

            lastKnownHealth = targetHealth.CurrentHealth;
            UpdateVisuals(targetHealth.CurrentHealth, targetHealth.MaxHealth, playPunch: false);
        }

        private void HandleHealthChanged(float currentHealth, float maxHealth)
        {
            bool tookDamage = lastKnownHealth >= 0f && currentHealth < lastKnownHealth;
            lastKnownHealth = currentHealth;
            UpdateVisuals(currentHealth, maxHealth, playPunch: tookDamage);
        }

        private void UpdateVisuals(float currentHealth, float maxHealth, bool playPunch)
        {
            if (barImage != null && healthStageSprites != null && healthStageSprites.Length > 0)
            {
                int stageIndex = CalculateStageIndex(currentHealth, maxHealth, healthStageSprites.Length);
                if (healthStageSprites[stageIndex] != null)
                {
                    barImage.sprite = healthStageSprites[stageIndex];
                }
            }

            if (statusLabel != null)
            {
                int cur = Mathf.CeilToInt(Mathf.Max(0f, currentHealth));
                int max = Mathf.CeilToInt(Mathf.Max(1f, maxHealth));
                statusLabel.text = $"{fighterDisplayName}   {cur}/{max}";
            }

            if (playPunch && enableDamagePunch && barImage != null && isActiveAndEnabled)
            {
                if (punchRoutine != null)
                {
                    StopCoroutine(punchRoutine);
                }
                punchRoutine = StartCoroutine(DamagePunchRoutine());
            }
        }

        /// <summary>
        /// Mapeia a vida normalizada para os sprites (0 = cheia, último = vazia).
        /// Nunca mostra a barra vazia enquanto ainda restar pelo menos 1 de vida.
        /// </summary>
        private static int CalculateStageIndex(float currentHealth, float maxHealth, int stageCount)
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
            int aliveStages = stageCount - 1; // Ex: 5 estágios vivos (índices 0..4) + 1 vazio (índice 5)
            int reversed = Mathf.CeilToInt(ratio * aliveStages); // 1..aliveStages
            int index = aliveStages - reversed; // 0 (cheia) .. aliveStages-1 (crítica)
            return Mathf.Clamp(index, 0, aliveStages - 1);
        }

        private IEnumerator DamagePunchRoutine()
        {
            RectTransform rt = barImage.rectTransform;
            rt.localScale = originalScale * punchScale;

            float elapsed = 0f;
            while (elapsed < punchDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / punchDuration);
                rt.localScale = Vector3.Lerp(originalScale * punchScale, originalScale, t);
                yield return null;
            }

            rt.localScale = originalScale;
            punchRoutine = null;
        }
    }
}
