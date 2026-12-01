using System.Collections;
using UnityEngine;

namespace DragonBall.Combat
{
    /// <summary>
    /// Controla pausas curtas de impacto (hitstop / freeze frames) típicas de jogos de luta 2D.
    /// Protege contra empilhamento de coroutines e sempre restaura o Time.timeScale ao desativar.
    /// </summary>
    public class HitstopController : MonoBehaviour
    {
        private static HitstopController instance;

        [SerializeField, Range(0f, 0.2f)] private float frozenTimeScale = 0.02f;

        private Coroutine activeRoutine;
        private float stopEndRealtime;
        private float previousTimeScale = 1f;
        private bool isFrozen;

        private void Awake()
        {
            if (instance == null)
            {
                instance = this;
            }
        }

        private void OnDisable()
        {
            RestoreTimeScale();
        }

        private void OnDestroy()
        {
            RestoreTimeScale();
            if (instance == this)
            {
                instance = null;
            }
        }

        /// <summary>
        /// Solicita um hitstop de forma estática (utilizado por projéteis ou sistemas sem referência direta).
        /// </summary>
        public static void RequestHitstop(float duration)
        {
            if (duration <= 0f)
            {
                return;
            }

            if (instance != null)
            {
                instance.TriggerHitstop(duration);
            }
        }

        /// <summary>
        /// Executa ou estende uma pausa de impacto usando tempo real (unscaled).
        /// </summary>
        public void TriggerHitstop(float duration)
        {
            if (duration <= 0f || !isActiveAndEnabled)
            {
                return;
            }

            float targetEndTime = Time.realtimeSinceStartup + duration;
            if (targetEndTime > stopEndRealtime)
            {
                stopEndRealtime = targetEndTime;
            }

            if (activeRoutine == null)
            {
                activeRoutine = StartCoroutine(HitstopRoutine());
            }
        }

        private IEnumerator HitstopRoutine()
        {
            if (!isFrozen)
            {
                previousTimeScale = Time.timeScale > 0.05f ? Time.timeScale : 1f;
                Time.timeScale = frozenTimeScale;
                isFrozen = true;
            }

            while (Time.realtimeSinceStartup < stopEndRealtime)
            {
                yield return null;
            }

            RestoreTimeScale();
            activeRoutine = null;
        }

        private void RestoreTimeScale()
        {
            if (!isFrozen)
            {
                return;
            }

            Time.timeScale = previousTimeScale > 0.05f ? previousTimeScale : 1f;
            isFrozen = false;
            stopEndRealtime = 0f;
        }
    }
}
