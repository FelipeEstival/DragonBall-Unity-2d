using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DragonBall.Combat;

namespace DragonBall.UI
{
    /// <summary>
    /// Barra de Ki desacoplada para o HUD do Goku.
    /// Escuta os eventos de KiSystem para atualizar o preenchimento e piscar quando faltar Ki.
    /// </summary>
    public class KiBarUI : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private KiSystem targetKi;
        [SerializeField] private Image fillImage;
        [SerializeField] private Text kiLabel;

        [Header("Visual")]
        [SerializeField] private Color normalFillColor = new Color(0.15f, 0.78f, 1f, 1f);
        [SerializeField] private Color insufficientFlashColor = new Color(1f, 0.35f, 0.25f, 1f);
        [SerializeField, Min(1f)] private float smoothSpeed = 12f;

        private float displayedNormalized = 1f;
        private float targetNormalized = 1f;
        private Coroutine flashRoutine;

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
            if (fillImage == null)
            {
                return;
            }

            displayedNormalized = Mathf.MoveTowards(displayedNormalized, targetNormalized, smoothSpeed * Time.unscaledDeltaTime);
            fillImage.fillAmount = displayedNormalized;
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
                fillImage.fillAmount = displayedNormalized;
            }

            UpdateLabel(targetKi.CurrentKi, targetKi.MaxKi);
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
