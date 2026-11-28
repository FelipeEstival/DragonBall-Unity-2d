using System;
using UnityEngine;

namespace DragonBall.Combat
{
    /// <summary>
    /// Gerencia a barra de Ki de um lutador de forma totalmente desacoplada do combate e da UI.
    /// Suporta consumo para ataques especiais, ganho ao acertar golpes corpo a corpo e regeneração passiva.
    /// </summary>
    public class KiSystem : MonoBehaviour
    {
        [Header("Configuração de Ki")]
        [SerializeField, Min(1f)] private float maxKi = 100f;
        [SerializeField, Min(0f)] private float startingKi = 100f;

        [Header("Regeneração Passiva")]
        [SerializeField] private bool enablePassiveRegen = true;
        [SerializeField, Min(0f)] private float passiveRegenPerSecond = 8f;
        [SerializeField, Min(0f)] private float regenDelayAfterSpend = 1.25f;

        private float regenDelayTimer;

        public float MaxKi => maxKi;
        public float CurrentKi { get; private set; }
        public float NormalizedKi => maxKi > 0f ? CurrentKi / maxKi : 0f;

        /// <summary>Disparado sempre que o Ki muda: (kiAtual, kiMaximo).</summary>
        public event Action<float, float> OnKiChanged;

        /// <summary>Disparado quando o jogador tenta usar uma habilidade sem Ki suficiente.</summary>
        public event Action<float> OnInsufficientKi;

        private void Awake()
        {
            CurrentKi = Mathf.Clamp(startingKi, 0f, maxKi);
        }

        private void Start()
        {
            OnKiChanged?.Invoke(CurrentKi, maxKi);
        }

        private void Update()
        {
            if (!enablePassiveRegen || CurrentKi >= maxKi)
            {
                return;
            }

            if (regenDelayTimer > 0f)
            {
                regenDelayTimer -= Time.deltaTime;
                return;
            }

            AddKi(passiveRegenPerSecond * Time.deltaTime);
        }

        public bool HasEnoughKi(float amount)
        {
            return amount <= 0f || CurrentKi >= amount;
        }

        /// <summary>
        /// Consome a quantidade solicitada de Ki se disponível. Retorna false se não houver Ki suficiente.
        /// </summary>
        public bool TryConsumeKi(float amount)
        {
            if (amount <= 0f)
            {
                return true;
            }

            if (CurrentKi < amount)
            {
                OnInsufficientKi?.Invoke(amount);
                return false;
            }

            CurrentKi = Mathf.Max(0f, CurrentKi - amount);
            regenDelayTimer = regenDelayAfterSpend;
            OnKiChanged?.Invoke(CurrentKi, maxKi);
            return true;
        }

        /// <summary>
        /// Adiciona Ki (ex: ao conectar golpes melee ou usar botão de recarregar Ki).
        /// </summary>
        public void AddKi(float amount)
        {
            if (amount <= 0f || Mathf.Approximately(CurrentKi, maxKi))
            {
                return;
            }

            float previous = CurrentKi;
            CurrentKi = Mathf.Min(maxKi, CurrentKi + amount);

            if (!Mathf.Approximately(previous, CurrentKi))
            {
                OnKiChanged?.Invoke(CurrentKi, maxKi);
            }
        }
    }
}
