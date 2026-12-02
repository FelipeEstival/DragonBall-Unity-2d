using System;
using System.Collections.Generic;
using UnityEngine;
using DragonBall.Combat;
using DragonBall.Core;

namespace DragonBall.Enemy
{
    /// <summary>
    /// Módulo de combate desacoplado para inimigos 2D (Capitão Ginyu e futuros inimigos).
    /// Controla execução de ataques, cooldown, Hitbox via Physics2D (acionada por Animation Events),
    /// knockback, hitstop e cancelamento seguro ao sofrer dano ou morrer.
    /// </summary>
    public class EnemyCombat : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private Animator animator;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private Transform attackPoint;

        [Header("Atributos do Golpe")]
        [SerializeField] private string attackName = "Ginyu Rush";
        [SerializeField, Min(0f)] private float attackDamage = 12f;
        [SerializeField] private Vector2 knockbackForce = new Vector2(6f, 2.2f);
        [SerializeField, Min(0f)] private float hitstunDuration = 0.25f;
        [SerializeField, Range(0f, 0.2f)] private float hitstopDuration = 0.05f;
        [SerializeField, Range(0f, 1f)] private float hitScreenShakeTrauma = 0.34f;
        [SerializeField, Min(0f)] private float forwardLungeSpeed = 3.0f;

        [Header("Cooldown e Failsafe")]
        [SerializeField, Min(0.1f)] private float attackCooldown = 1.35f;
        [Tooltip("Duração máxima de segurança caso o Animation Event 'AnimEvent_EndAttack' não dispare.")]
        [SerializeField, Min(0.1f)] private float attackDurationFailsafe = 0.65f;

        [Header("Hitbox (Detecção de Dano no Player)")]
        [SerializeField] private HitboxShape hitboxShape = HitboxShape.Box;
        [SerializeField] private Vector2 hitboxOffset = new Vector2(0.35f, 0f);
        [SerializeField] private Vector2 hitboxSize = new Vector2(1.25f, 1.05f);
        [SerializeField, Min(0.05f)] private float hitboxRadius = 0.75f;
        [SerializeField] private LayerMask playerLayer;

        [Header("Parâmetros do Animator")]
        [SerializeField] private string attackTriggerParam = "Attack";
        [SerializeField] private string isAttackingParam = "IsAttacking";

        private Vector3 initialAttackPointLocalPos;
        private float initialAttackDamage;
        private float initialAttackCooldown;
        private bool hasInitializedBaseStats;
        private int currentFacingDirection = 1;
        private float nextAllowedAttackTime;
        private float attackElapsedTimer;
        private bool isAttacking;
        private bool isHitboxActive;
        private bool isDisabledByDeath;

        private int attackTriggerHash;
        private int isAttackingParamHash;
        private bool hasAttackTrigger;
        private bool hasIsAttackingParam;

        // Evita múltiplos acertos no mesmo ataque e evita alocação de GC
        private readonly HashSet<int> hitTargetsThisSwing = new HashSet<int>();
        private readonly Collider2D[] overlapResults = new Collider2D[8];
        private ContactFilter2D playerContactFilter;

        public float BaseAttackDamage => hasInitializedBaseStats ? initialAttackDamage : attackDamage;
        public float BaseAttackCooldown => hasInitializedBaseStats ? initialAttackCooldown : attackCooldown;
        public bool IsAttacking => isAttacking;
        public bool IsOnCooldown => Time.time < nextAllowedAttackTime;
        public bool CanAttack => !isDisabledByDeath && !isAttacking && !IsOnCooldown;

        public event Action OnAttackStarted;
        public event Action OnAttackFinished;

        private void Awake()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (body == null)
            {
                body = GetComponent<Rigidbody2D>();
            }

            if (attackPoint == null)
            {
                attackPoint = transform.Find("AttackPoint");
                if (attackPoint == null)
                {
                    GameObject ap = new GameObject("AttackPoint");
                    ap.transform.SetParent(transform);
                    ap.transform.localPosition = new Vector3(0.75f, 1.0f, 0f);
                    attackPoint = ap.transform;
                }
            }

            initialAttackPointLocalPos = attackPoint.localPosition;

            if (playerLayer.value == 0)
            {
                int resolvedPlayerLayer = LayerMask.NameToLayer("Player");
                if (resolvedPlayerLayer != -1)
                {
                    playerLayer = 1 << resolvedPlayerLayer;
                }
                else
                {
                    Debug.LogWarning("[EnemyCombat] Layer 'Player' não encontrada. Configure Player Layer no Inspector.", this);
                }
            }

            if (!hasInitializedBaseStats)
            {
                initialAttackDamage = attackDamage;
                initialAttackCooldown = attackCooldown;
                hasInitializedBaseStats = true;
            }

            ConfigureContactFilter();
            CacheAnimatorParameters();
        }

        private void Update()
        {
            if (!isAttacking)
            {
                return;
            }

            attackElapsedTimer += Time.deltaTime;
            if (attackElapsedTimer >= attackDurationFailsafe)
            {
                FinishAttack();
            }
        }

        private void FixedUpdate()
        {
            if (isAttacking && isHitboxActive && !isDisabledByDeath)
            {
                PerformHitDetection();
            }
        }

        /// <summary>
        /// Ajusta dano e cooldown do inimigo conforme a dificuldade selecionada no menu.
        /// </summary>
        public void ConfigureDifficulty(float newDamage, float newCooldown)
        {
            if (!hasInitializedBaseStats)
            {
                initialAttackDamage = attackDamage;
                initialAttackCooldown = attackCooldown;
                hasInitializedBaseStats = true;
            }

            attackDamage = Mathf.Max(0f, newDamage);
            attackCooldown = Mathf.Max(0.1f, newCooldown);
        }

        /// <summary>
        /// Atualiza a posição espelhada do AttackPoint quando a IA vira o sprite do inimigo.
        /// </summary>
        public void UpdateAttackPointOrientation(int facingDirection)
        {
            currentFacingDirection = facingDirection >= 0 ? 1 : -1;
            if (attackPoint == null)
            {
                return;
            }

            attackPoint.localPosition = new Vector3(
                Mathf.Abs(initialAttackPointLocalPos.x) * currentFacingDirection,
                initialAttackPointLocalPos.y,
                initialAttackPointLocalPos.z
            );
        }

        /// <summary>
        /// Inicia o ataque caso esteja fora de cooldown e vivo.
        /// </summary>
        public bool TryStartAttack(int facingDirection)
        {
            if (!CanAttack)
            {
                return false;
            }

            UpdateAttackPointOrientation(facingDirection);

            isAttacking = true;
            isHitboxActive = false;
            attackElapsedTimer = 0f;
            hitTargetsThisSwing.Clear();
            nextAllowedAttackTime = Time.time + attackCooldown;

            if (body != null && forwardLungeSpeed > 0f)
            {
                body.linearVelocity = new Vector2(currentFacingDirection * forwardLungeSpeed, body.linearVelocity.y);
            }

            if (animator != null)
            {
                if (hasIsAttackingParam)
                {
                    animator.SetBool(isAttackingParamHash, true);
                }

                if (hasAttackTrigger)
                {
                    animator.SetTrigger(attackTriggerHash);
                }
            }

            OnAttackStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Interrompe imediatamente o golpe (ex: quando Ginyu sofre dano do Goku durante o ataque).
        /// </summary>
        public void CancelAttack()
        {
            if (!isAttacking && !isHitboxActive)
            {
                return;
            }

            isAttacking = false;
            isHitboxActive = false;
            attackElapsedTimer = 0f;
            hitTargetsThisSwing.Clear();

            if (animator != null)
            {
                if (hasIsAttackingParam)
                {
                    animator.SetBool(isAttackingParamHash, false);
                }

                if (hasAttackTrigger)
                {
                    animator.ResetTrigger(attackTriggerHash);
                }
            }

            OnAttackFinished?.Invoke();
        }

        /// <summary>
        /// Desativa permanentemente o combate quando o inimigo morre.
        /// </summary>
        public void DisableCombatOnDeath()
        {
            isDisabledByDeath = true;
            CancelAttack();
        }

        #region Animation Events (Chamados pelos clips do Animator do Ginyu)

        public void AnimEvent_EnableHitbox()
        {
            if (!isAttacking || isDisabledByDeath)
            {
                return;
            }

            isHitboxActive = true;
            PerformHitDetection();
        }

        public void AnimEvent_DisableHitbox()
        {
            isHitboxActive = false;
        }

        public void AnimEvent_EndAttack()
        {
            FinishAttack();
        }

        #endregion

        private void FinishAttack()
        {
            if (!isAttacking)
            {
                return;
            }

            isAttacking = false;
            isHitboxActive = false;
            attackElapsedTimer = 0f;
            hitTargetsThisSwing.Clear();

            if (animator != null)
            {
                if (hasIsAttackingParam)
                {
                    animator.SetBool(isAttackingParamHash, false);
                }

                if (hasAttackTrigger)
                {
                    animator.ResetTrigger(attackTriggerHash);
                }
            }

            OnAttackFinished?.Invoke();
        }

        private void PerformHitDetection()
        {
            Vector2 center = GetWorldHitboxCenter();
            int hitCount = hitboxShape == HitboxShape.Circle
                ? Physics2D.OverlapCircle(center, hitboxRadius, playerContactFilter, overlapResults)
                : Physics2D.OverlapBox(center, hitboxSize, 0f, playerContactFilter, overlapResults);

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hitCollider = overlapResults[i];
                if (hitCollider == null)
                {
                    continue;
                }

                if (hitCollider.gameObject == gameObject || hitCollider.transform.IsChildOf(transform))
                {
                    continue;
                }

                IDamageable damageable = hitCollider.GetComponent<IDamageable>();
                if (damageable == null)
                {
                    damageable = hitCollider.GetComponentInParent<IDamageable>();
                }

                if (damageable == null || !damageable.IsAlive)
                {
                    continue;
                }

                int targetId = damageable is Component comp
                    ? comp.GetInstanceID()
                    : hitCollider.GetInstanceID();

                if (!hitTargetsThisSwing.Add(targetId))
                {
                    continue;
                }

                Vector2 orientedKnockback = new Vector2(
                    Mathf.Abs(knockbackForce.x) * currentFacingDirection,
                    knockbackForce.y
                );

                Vector2 hitPoint = hitCollider.ClosestPoint(center);
                DamageInfo info = new DamageInfo(
                    attackDamage,
                    orientedKnockback,
                    hitstunDuration,
                    hitstopDuration,
                    hitPoint,
                    gameObject,
                    attackName
                );

                if (damageable.TakeDamage(info))
                {
                    HitstopController.RequestHitstop(hitstopDuration);
                    CameraController2D.RequestShake(hitScreenShakeTrauma);
                    HitEffectSpawner.SpawnMeleeHit(hitPoint, isHeavy: false);
                }
            }
        }

        private Vector2 GetWorldHitboxCenter()
        {
            Vector2 origin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
            return origin + new Vector2(hitboxOffset.x * currentFacingDirection, hitboxOffset.y);
        }

        private void ConfigureContactFilter()
        {
            playerContactFilter = new ContactFilter2D
            {
                useTriggers = true
            };
            playerContactFilter.SetLayerMask(playerLayer);
        }

        private void CacheAnimatorParameters()
        {
            attackTriggerHash = Animator.StringToHash(attackTriggerParam);
            isAttackingParamHash = Animator.StringToHash(isAttackingParam);
            hasAttackTrigger = false;
            hasIsAttackingParam = false;

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.nameHash == attackTriggerHash && param.type == AnimatorControllerParameterType.Trigger)
                {
                    hasAttackTrigger = true;
                }
                else if (param.nameHash == isAttackingParamHash && param.type == AnimatorControllerParameterType.Bool)
                {
                    hasIsAttackingParam = true;
                }
            }
        }

        private void OnValidate()
        {
            ConfigureContactFilter();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = isHitboxActive
                ? new Color(1f, 0.1f, 0.1f, 0.9f)
                : new Color(1f, 0.55f, 0.1f, 0.7f);

            Vector2 center = GetWorldHitboxCenter();
            if (hitboxShape == HitboxShape.Circle)
            {
                Gizmos.DrawWireSphere(center, hitboxRadius);
            }
            else
            {
                Gizmos.DrawWireCube(center, hitboxSize);
            }
        }
    }
}
