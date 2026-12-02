using System.Collections;
using UnityEngine;
using DragonBall.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DragonBall.UI
{
    /// <summary>
    /// Exibe o painel visual de comandos em pixel art (WASD, J, K) de forma limpa no HUD
    /// e permite mostrar/ocultar suavemente com a tecla H.
    /// Compatível com o Novo Input System e com o Input Manager clássico.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class CommandsHintUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private bool startVisible = true;
        [SerializeField, Min(1f)] private float fadeSpeed = 8f;

        private bool isVisible;
        private Coroutine fadeRoutine;

        public bool IsVisible => isVisible;

        private void Awake()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            SetVisible(startVisible, immediate: true);
        }

        private void OnDisable()
        {
            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }
        }

        private void Update()
        {
            if (GameSettings.IsGamePaused)
            {
                return;
            }

            if (WasTogglePressed())
            {
                SetVisible(!isVisible, immediate: false);
            }
        }

        /// <summary>
        /// Define a visibilidade do guia de comandos (com transição suave ou imediata).
        /// </summary>
        public void SetVisible(bool visible, bool immediate = false)
        {
            isVisible = visible;
            float targetAlpha = isVisible ? 1f : 0f;

            if (canvasGroup == null)
            {
                return;
            }

            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }

            if (immediate || !isActiveAndEnabled)
            {
                canvasGroup.alpha = targetAlpha;
                return;
            }

            fadeRoutine = StartCoroutine(FadeToAlphaRoutine(targetAlpha));
        }

        private IEnumerator FadeToAlphaRoutine(float targetAlpha)
        {
            while (canvasGroup != null && !Mathf.Approximately(canvasGroup.alpha, targetAlpha))
            {
                canvasGroup.alpha = Mathf.MoveTowards(
                    canvasGroup.alpha,
                    targetAlpha,
                    fadeSpeed * Time.unscaledDeltaTime
                );
                yield return null;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = targetAlpha;
            }

            fadeRoutine = null;
        }

        private static bool WasTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.hKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.H);
#else
            return false;
#endif
        }
    }
}
