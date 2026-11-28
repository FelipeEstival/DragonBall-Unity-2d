using System;
using System.Collections;
using UnityEngine;

namespace DragonBall.Combat
{
    /// <summary>
    /// Sistema de vida reutilizável e desacoplado para qualquer lutador (Goku, Capitão Ginyu, chefes, etc.).
    /// Implementa IDamageable, controla i-frames, knockback, hitstun, feedback visual de dano e morte.
    /// Exposição de eventos C# pronta para conectar barras de vida na UI sem acoplamento.
    /// </summary>
    public class HealthSystem : MonoBehaviour, IDamageable
    {
        [Header("Configuração de Vida")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float invulnerabilityDuration = 0.12f;
        [SerializeField] private bool destroyOnDeath = false;
        [SerializeField, Min(0f)] private float destroyDelay = 2.0f;

        [Header("Reação Física e Visual (Hurt / Death)")]
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.3f, 0.3f, 1f);
        [SerializeField, Min(0.02f)] private float hitFlashDuration = 0.12f;

        [Header("Parâmetros Opcionais do Animator")]
        [SerializeField] private string hurtTriggerParam = "Hurt";
        [SerializeField] private string isDeadBoolParam = "IsDead";
        [SerializeField] private string dieTriggerParam = "Die";

        private float invulnerabilityTimer;
        private float hitstunTimer;
        private Color originalSpriteColor = Color.white;
        private Coroutine flashRoutine;
        private bool isDead;

        private int hurtTriggerHash;
        private int isDeadBoolHash;
        private int dieTriggerHash;
        private bool hasHurtTrigger;
        private bool hasIsDeadBool;
        private bool hasDieTrigger;

        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public float NormalizedHealth => maxHealth > 0f ? CurrentHealth / maxHealth : 0f;
        public bool IsAlive => !isDead && CurrentHealth > 0f;
        public bool IsDead => isDead;
        public bool IsInvulnerable => invulnerabilityTimer > 0f;
        public bool IsInHitstun => !isDead && hitstunTimer > 0f;

        /// <summary>Evento para UI futura: (vidaAtual, vidaMaxima).</summary>
        public event Action<float, float> OnHealthChanged;

        /// <summary>Evento disparado sempre que um golpe válido causa dano.</summary>
        public event Action<DamageInfo> OnDamaged;

        /// <summary>Evento disparado exatamente uma vez quando a vida chega a zero.</summary>
        public event Action OnDeath;

        protected virtual void Awake()
        {
            if (body == null)
            {
                body = GetComponent<Rigidbody2D>();
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (spriteRenderer != null)
            {
                originalSpriteColor = spriteRenderer.color;
            }

            CurrentHealth = maxHealth;
            isDead = false;
            CacheAnimatorParameters();
        }

        protected virtual void Start()
        {
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        protected virtual void Update()
        {
            if (invulnerabilityTimer > 0f)
            {
                invulnerabilityTimer -= Time.deltaTime;
            }

            if (hitstunTimer > 0f)
            {
                hitstunTimer -= Time.deltaTime;
            }
        }

        protected virtual void OnDisable()
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalSpriteColor;
            }
        }

        /// <summary>
        /// Sobrecarga simplificada para aplicar dano direto sem montar DamageInfo manualmente.
        /// </summary>
        public bool TakeDamage(
            float amount,
            Vector2 knockback = default,
            float hitstunDuration = 0.22f,
            GameObject source = null,
            string attackName = "Attack")
        {
            DamageInfo info = new DamageInfo(
                amount,
                knockback,
                hitstunDuration,
                0f,
                transform.position,
                source,
                attackName
            );
            return TakeDamage(info);
        }

        /// <summary>
        /// Recebe dano via contrato IDamageable (compatível com golpes corpo a corpo e Ki Blasts).
        /// </summary>
        public bool TakeDamage(DamageInfo damageInfo)
        {
            if (!IsAlive || invulnerabilityTimer > 0f)
            {
                return false;
            }

            float finalDamage = Mathf.Max(0f, damageInfo.Damage);
            CurrentHealth = Mathf.Max(0f, CurrentHealth - finalDamage);
            invulnerabilityTimer = invulnerabilityDuration;

            // Aplica knockback direto no Rigidbody2D dinâmico
            if (body != null && body.bodyType == RigidbodyType2D.Dynamic && damageInfo.Knockback != Vector2.zero)
            {
                body.linearVelocity = damageInfo.Knockback;
            }

            TriggerHitFlash();
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (CurrentHealth <= 0f)
            {
                OnDamaged?.Invoke(damageInfo);
                Die();
            }
            else
            {
                hitstunTimer = Mathf.Max(hitstunTimer, damageInfo.HitstunDuration);
                if (hasHurtTrigger && animator != null)
                {
                    animator.SetTrigger(hurtTriggerHash);
                }
                OnDamaged?.Invoke(damageInfo);
            }

            return true;
        }

        /// <summary>
        /// Recupera vida (ex: Semente dos Deuses) e notifica a UI via OnHealthChanged.
        /// </summary>
        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f)
            {
                return;
            }

            float previous = CurrentHealth;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            if (!Mathf.Approximately(previous, CurrentHealth))
            {
                OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
            }
        }

        /// <summary>
        /// Executa a rotina de derrota/morte uma única vez.
        /// </summary>
        public void Die()
        {
            if (isDead)
            {
                return;
            }

            isDead = true;
            CurrentHealth = 0f;
            hitstunTimer = 0f;
            invulnerabilityTimer = 0f;

            if (animator != null)
            {
                if (hasIsDeadBool)
                {
                    animator.SetBool(isDeadBoolHash, true);
                }

                if (hasDieTrigger)
                {
                    animator.SetTrigger(dieTriggerHash);
                }
            }

            OnDeath?.Invoke();

            if (destroyOnDeath)
            {
                Destroy(gameObject, destroyDelay);
            }
        }

        private void TriggerHitFlash()
        {
            if (spriteRenderer == null || !isActiveAndEnabled)
            {
                return;
            }

            if (flashRoutine != null)
            {
                StopCoroutine(flashRoutine);
            }
            flashRoutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            spriteRenderer.color = hitFlashColor;
            yield return new WaitForSecondsRealtime(hitFlashDuration);
            spriteRenderer.color = originalSpriteColor;
            flashRoutine = null;
        }

        private void CacheAnimatorParameters()
        {
            hurtTriggerHash = Animator.StringToHash(hurtTriggerParam);
            isDeadBoolHash = Animator.StringToHash(isDeadBoolParam);
            dieTriggerHash = Animator.StringToHash(dieTriggerParam);

            hasHurtTrigger = false;
            hasIsDeadBool = false;
            hasDieTrigger = false;

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.nameHash == hurtTriggerHash && param.type == AnimatorControllerParameterType.Trigger)
                {
                    hasHurtTrigger = true;
                }
                else if (param.nameHash == isDeadBoolHash && param.type == AnimatorControllerParameterType.Bool)
                {
                    hasIsDeadBool = true;
                }
                else if (param.nameHash == dieTriggerHash && param.type == AnimatorControllerParameterType.Trigger)
                {
                    hasDieTrigger = true;
                }
            }
        }
    }
}
