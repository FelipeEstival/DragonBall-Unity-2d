using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DragonBall.Combat;

namespace DragonBall.UI
{
    /// <summary>
    /// Barra de Ki desacoplada para o HUD do Goku.
    /// Escuta os eventos de KiSystem para atualizar os sprites de estágio (NOVO-KI.png) ou preenchimento,
    /// piscando quando faltar Ki.
    /// </summary>
    public class KiBarUI : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private KiSystem targetKi;
        [SerializeField] private Image fillImage;
        [SerializeField] private Text kiLabel;

        [Header("Sprites da Barra (Cheio -> Vazio)")]
        [Tooltip("Ordem: índice 0 = Ki cheio (NOVO-KI_0) até o último índice = Ki vazio (NOVO-KI_7).")]
        [SerializeField] private Sprite[] kiStageSprites;

        [Header("Visual")]
        [SerializeField] private Color normalFillColor = Color.white;
        [SerializeField] private Color insufficientFlashColor = new Color(1f, 0.45f, 0.35f, 1f);
        [SerializeField, Min(1f)] private float smoothSpeed = 12f;

        private float displayedNormalized = 1f;
        private float targetNormalized = 1f;
        private Coroutine flashRoutine;

        private bool HasSpriteStages => kiStageSprites != null && kiStageSprites.Length > 0;

        private void Awake()
        {
            if (fillImage == null)
            {
                fillImage = GetComponent<Image>();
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
            if (targetKi == null)
            {
                ResolveTargetIfNeeded();
                Subscribe();
            }

            RefreshImmediate();
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (fillImage != null)
            {
                fillImage.color = normalFillColor;
            }
        }

        private void Update()
        {
            if (fillImage == null || Mathf.Approximately(displayedNormalized, targetNormalized))
            {
                return;
            }

            displayedNormalized = Mathf.MoveTowards(displayedNormalized, targetNormalized, smoothSpeed * Time.unscaledDeltaTime);
            ApplyVisualFill(displayedNormalized);
        }

        private void ResolveTargetIfNeeded()
        {
            if (targetKi != null)
            {
                return;
            }

            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                targetKi = player.GetComponent<KiSystem>() ?? player.GetComponentInChildren<KiSystem>();
            }
        }

        private void Subscribe()
        {
            if (targetKi != null)
            {
                targetKi.OnKiChanged += HandleKiChanged;
                targetKi.OnInsufficientKi += HandleInsufficientKi;
            }
        }

        private void Unsubscribe()
        {
            if (targetKi != null)
            {
                targetKi.OnKiChanged -= HandleKiChanged;
                targetKi.OnInsufficientKi -= HandleInsufficientKi;
            }
        }

        private void RefreshImmediate()
        {
            if (targetKi == null)
            {
                return;
            }

            targetNormalized = targetKi.NormalizedKi;
            displayedNormalized = targetNormalized;

            if (fillImage != null)
            {
                fillImage.color = normalFillColor;
                ApplyVisualFill(displayedNormalized);
            }

            UpdateLabel(targetKi.CurrentKi, targetKi.MaxKi);
        }

        private void ApplyVisualFill(float normalized)
        {
            if (fillImage == null)
            {
                return;
            }

            if (HasSpriteStages)
            {
                int stageIndex = CalculateStageIndex(normalized, kiStageSprites.Length);
                Sprite stageSprite = kiStageSprites[stageIndex];
                if (stageSprite != null && fillImage.sprite != stageSprite)
                {
                    fillImage.sprite = stageSprite;
                }
            }
            else
            {
                fillImage.fillAmount = normalized;
            }
        }

        private static int CalculateStageIndex(float normalizedKi, int stageCount)
        {
            if (stageCount <= 1)
            {
                return 0;
            }

            if (normalizedKi <= 0.001f)
            {
                return stageCount - 1;
            }

            float ratio = Mathf.Clamp01(normalizedKi);
            int nonEmptyStages = stageCount - 1;
            int reversed = Mathf.CeilToInt(ratio * nonEmptyStages);
            int index = nonEmptyStages - reversed;
            return Mathf.Clamp(index, 0, nonEmptyStages - 1);
        }

        private void HandleKiChanged(float currentKi, float maxKi)
        {
            targetNormalized = maxKi > 0f ? Mathf.Clamp01(currentKi / maxKi) : 0f;
            UpdateLabel(currentKi, maxKi);
        }

        private void HandleInsufficientKi(float _)
        {
            if (fillImage == null || !isActiveAndEnabled)
            {
                return;
            }

            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
            }
            flashRoutine = StartCoroutine(InsufficientKiFlashRoutine());
        }

        private void UpdateLabel(float currentKi, float maxKi)
        {
            if (kiLabel != null)
            {
                kiLabel.text = $"KI  {Mathf.FloorToInt(currentKi)}/{Mathf.FloorToInt(maxKi)}";
            }
        }

        private IEnumerator InsufficientKiFlashRoutine()
        {
            fillImage.color = insufficientFlashColor;
            yield return new WaitForSecondsRealtime(0.16f);
            fillImage.color = normalFillColor;
            flashRoutine = null;
        }
    }
}
