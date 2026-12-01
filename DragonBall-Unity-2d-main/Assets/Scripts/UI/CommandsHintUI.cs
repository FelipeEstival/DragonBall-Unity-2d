using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DragonBall.UI
{
    /// <summary>
    /// Exibe a lista visual de comandos (COMANDOS-NOVO.png) no HUD e permite mostrar/ocultar com a tecla H.
    /// Compatível com o Novo Input System e com o Input Manager clássico.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class CommandsHintUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private bool startVisible = true;
        [SerializeField, Min(1f)] private float fadeSpeed = 8f;

        private bool isVisible;

        private void Awake()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            isVisible = startVisible;
            canvasGroup.alpha = isVisible ? 1f : 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        private void Update()
        {
            if (WasTogglePressed())
            {
                isVisible = !isVisible;
            }

            float targetAlpha = isVisible ? 1f : 0f;
            if (!Mathf.Approximately(canvasGroup.alpha, targetAlpha))
            {
                canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, targetAlpha, fadeSpeed * Time.unscaledDeltaTime);
            }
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
