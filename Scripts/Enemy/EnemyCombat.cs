using System;
using System.Collections.Generic;
using UnityEngine;
using DragonBall.Combat;
using DragonBall.Core;

namespace DragonBall.Enemy
{
    /// <summary>
    /// Decoupled combat module for 2D enemies (Captain Ginyu and future enemies).
    /// Handles melee attacks (Physics2D Hitbox via Animation Events), ranged projectile attacks,
    /// cooldowns, knockback, hitstop, and safe cancellation on hurt or death.
    /// </summary>
    public class EnemyCombat : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private Animator animator;
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private Transform attackPoint;
        [SerializeField] private Transform firePoint;

        [Header("Atributos do Golpe (Melee)")]
        [SerializeField] private string attackName = "Ginyu Rush";
        [SerializeField, Min(0f)] private float attackDamage = 12f;
        [SerializeField] private Vector2 knockbackForce = new Vector2(6f, 2.2f);
        [SerializeField, Min(0f)] private float hitstunDuration = 0.25f;
        [SerializeField, Range(0f, 0.2f)] private float hitstopDuration = 0.05f;
        [SerializeField, Range(0f, 1f)] private float hitScreenShakeTrauma = 0.34f;
        [SerializeField, Min(0f)] private float forwardLungeSpeed = 3.0f;

        [Header("Cooldown e Failsafe (Melee)")]
        [SerializeField, Min(0.1f)] private float attackCooldown = 1.35f;
        [Tooltip("Duração máxima de segurança caso o Animation Event 'AnimEvent_EndAttack' não dispare.")]
        [SerializeField, Min(0.1f)] private float attackDurationFailsafe = 0.65f;

        [Header("Hitbox (Detecção de Dano no Player)")]
        [SerializeField] private HitboxShape hitboxShape = HitboxShape.Box;
        [SerializeField] private Vector2 hitboxOffset = new Vector2(0.35f, 0f);
        [SerializeField] private Vector2 hitboxSize = new Vector2(1.25f, 1.05f);
        [SerializeField, Min(0.05f)] private float hitboxRadius = 0.75f;
        [SerializeField] private LayerMask playerLayer;

        [Header("Ataque de Projétil (Ki Blast)")]
        [SerializeField] private EnemyKiProjectile projectilePrefab;
        [SerializeField] private string projectileAttackName = "Ginyu Ki Blast";
        [SerializeField, Min(0f)] private float projectileDamage = 10f;
        [SerializeField, Min(1f)] private float projectileSpeed = 13f;
        [SerializeField] private Vector2 projectileKnockbackForce = new Vector2(4.5f, 1.5f);
        [SerializeField, Min(0f)] private float projectileHitstunDuration = 0.2f;
        [SerializeField, Range(0f, 0.2f)] private float projectileHitstopDuration = 0.035f;
        [SerializeField, Range(0f, 1f)] private float projectileScreenShakeTrauma = 0.24f;
        [SerializeField, Min(0.2f)] private float projectileLifetime = 3.5f;
        [SerializeField, Min(0f)] private float projectileRecoilSpeed = 1.1f;
        [SerializeField, Min(0.2f)] private float projectileCooldown = 2.4f;
        [Tooltip("Tempo até disparar o projétil automaticamente caso o Animation Event 'AnimEvent_FireProjectile' não seja chamado antes.")]
        [SerializeField, Min(0f)] private float projectileFireDelay = 0.16f;
        [Tooltip("Duração máxima do estado de disparo caso 'AnimEvent_EndAttack' não dispare.")]
        [SerializeField, Min(0.1f)] private float projectileAttackDurationFailsafe = 0.45f;
        [SerializeField] private LayerMask projectileObstacleLayer;
        [SerializeField] private bool scaleProjectileWithDifficulty = true;

        [Header("Parâmetros do Animator")]
        [SerializeField] private string attackTriggerParam = "Attack";
        [SerializeField] private string projectileTriggerParam = "KiBlast";
        [SerializeField] private string isAttackingParam = "IsAttacking";
        [Tooltip("Usa o trigger de ataque melee como fallback se o Animator ainda não tiver o trigger 'KiBlast'.")]
        [SerializeField] private bool fallbackToMeleeTriggerForProjectile = true;

        private Vector3 initialAttackPointLocalPos;
        private Vector3 initialFirePointLocalPos;
        private float initialAttackDamage;
        private float initialAttackCooldown;
        private float initialProjectileDamage;
        private float initialProjectileCooldown;
        private bool hasInitializedBaseStats;
        private int currentFacingDirection = 1;
        private float nextAllowedAttackTime;
        private float nextAllowedProjectileTime;
        private float attackElapsedTimer;
        private bool isAttacking;
        private bool isHitboxActive;
        private bool isPerformingRangedAttack;
        private bool hasFiredCurrentProjectile;
        private Vector2 pendingProjectileDirection = Vector2.right;
        private bool isDisabledByDeath;

        private int attackTriggerHash;
        private int projectileTriggerHash;
        private int isAttackingParamHash;
        private bool hasAttackTrigger;
        private bool hasProjectileTrigger;
        private bool hasIsAttackingParam;

        // Evita múltiplos acertos no mesmo ataque e evita alocação de GC
        private readonly HashSet<int> hitTargetsThisSwing = new HashSet<int>();
        private readonly Collider2D[] overlapResults = new Collider2D[8];
        private ContactFilter2D playerContactFilter;

        public float BaseAttackDamage => hasInitializedBaseStats ? initialAttackDamage : attackDamage;
        public float BaseAttackCooldown => hasInitializedBaseStats ? initialAttackCooldown : attackCooldown;
        public float BaseProjectileDamage => hasInitializedBaseStats ? initialProjectileDamage : projectileDamage;
        public float BaseProjectileCooldown => hasInitializedBaseStats ? initialProjectileCooldown : projectileCooldown;
        public bool IsAttacking => isAttacking;
        public bool IsPerformingRangedAttack => isAttacking && isPerformingRangedAttack;
        public bool IsOnCooldown => Time.time < nextAllowedAttackTime;
        public bool IsProjectileOnCooldown => Time.time < nextAllowedProjectileTime;
        public bool CanAttack => !isDisabledByDeath && !isAttacking && !IsOnCooldown;
        public bool CanFireProjectile => !isDisabledByDeath && !isAttacking && !IsProjectileOnCooldown && projectilePrefab != null;

        public event Action OnAttackStarted;
        public event Action OnAttackFinished;
        public event Action OnProjectileFired;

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

            if (firePoint == null)
            {
                firePoint = transform.Find("FirePoint");
                if (firePoint == null)
                {
                    GameObject fp = new GameObject("FirePoint");
                    fp.transform.SetParent(transform);
                    fp.transform.localPosition = new Vector3(0.85f, 1.05f, 0f);
                    firePoint = fp.transform;
                }
            }

            initialAttackPointLocalPos = attackPoint.localPosition;
            initialFirePointLocalPos = firePoint.localPosition;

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

            if (projectileObstacleLayer.value == 0)
            {
                int resolvedGroundLayer = LayerMask.NameToLayer("Ground");
                if (resolvedGroundLayer != -1)
                {
                    projectileObstacleLayer = 1 << resolvedGroundLayer;
                }
            }

            InitializeBaseStatsIfNeeded();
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

            if (isPerformingRangedAttack)
            {
                if (!hasFiredCurrentProjectile && attackElapsedTimer >= projectileFireDelay)
                {
                    SpawnProjectileNow();
                }

                if (attackElapsedTimer >= projectileAttackDurationFailsafe)
                {
                    FinishAttack();
                }
            }
            else if (attackElapsedTimer >= attackDurationFailsafe)
            {
                FinishAttack();
            }
        }

        private void FixedUpdate()
        {
            if (isAttacking && !isPerformingRangedAttack && isHitboxActive && !isDisabledByDeath)
            {
                PerformHitDetection();
            }
        }

        /// <summary>
        /// Ajusta dano e cooldown do inimigo conforme a dificuldade selecionada no menu.
        /// Escala automaticamente os atributos do projétil de forma proporcional quando ativado.
        /// </summary>
        public void ConfigureDifficulty(float newDamage, float newCooldown)
        {
            InitializeBaseStatsIfNeeded();

            float clampedDamage = Mathf.Max(0f, newDamage);
            float clampedCooldown = Mathf.Max(0.1f, newCooldown);

            if (scaleProjectileWithDifficulty)
            {
                float damageRatio = initialAttackDamage > 0.001f ? clampedDamage / initialAttackDamage : 1f;
                float cooldownRatio = initialAttackCooldown > 0.001f ? clampedCooldown / initialAttackCooldown : 1f;

                projectileDamage = Mathf.Max(0f, initialProjectileDamage * damageRatio);
                projectileCooldown = Mathf.Max(0.2f, initialProjectileCooldown * cooldownRatio);
            }

            attackDamage = clampedDamage;
            attackCooldown = clampedCooldown;
        }

        /// <summary>
        /// Sobrecarga para configurar explicitamente os atributos de melee e projétil por dificuldade.
        /// </summary>
        public void ConfigureDifficulty(float newDamage, float newCooldown, float newProjectileDamage, float newProjectileCooldown)
        {
            InitializeBaseStatsIfNeeded();

            attackDamage = Mathf.Max(0f, newDamage);
            attackCooldown = Mathf.Max(0.1f, newCooldown);
            projectileDamage = Mathf.Max(0f, newProjectileDamage);
            projectileCooldown = Mathf.Max(0.2f, newProjectileCooldown);
        }

        /// <summary>
        /// Atualiza a posição espelhada do AttackPoint e FirePoint quando a IA vira o sprite do inimigo.
        /// </summary>
        public void UpdateAttackPointOrientation(int facingDirection)
        {
            currentFacingDirection = facingDirection >= 0 ? 1 : -1;

            if (attackPoint != null)
            {
                attackPoint.localPosition = new Vector3(
                    Mathf.Abs(initialAttackPointLocalPos.x) * currentFacingDirection,
                    initialAttackPointLocalPos.y,
                    initialAttackPointLocalPos.z
                );
            }

            if (firePoint != null)
            {
                firePoint.localPosition = new Vector3(
                    Mathf.Abs(initialFirePointLocalPos.x) * currentFacingDirection,
                    initialFirePointLocalPos.y,
                    initialFirePointLocalPos.z
                );
            }
        }

        /// <summary>
        /// Inicia o ataque melee caso esteja fora de cooldown e vivo.
        /// </summary>
        public bool TryStartAttack(int facingDirection)
        {
            if (!CanAttack)
            {
                return false;
            }

            UpdateAttackPointOrientation(facingDirection);

            isAttacking = true;
            isPerformingRangedAttack = false;
            isHitboxActive = false;
            hasFiredCurrentProjectile = false;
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
        /// Inicia o ataque à distância (Ki Blast) caso esteja fora de cooldown e com prefab atribuído.
        /// </summary>
        public bool TryStartProjectileAttack(int facingDirection, Vector2? aimDirection = null)
        {
            if (projectilePrefab == null)
            {
                return false;
            }

            if (!CanFireProjectile)
            {
                return false;
            }

            UpdateAttackPointOrientation(facingDirection);

            isAttacking = true;
            isPerformingRangedAttack = true;
            isHitboxActive = false;
            hasFiredCurrentProjectile = false;
            attackElapsedTimer = 0f;
            hitTargetsThisSwing.Clear();
            nextAllowedProjectileTime = Time.time + projectileCooldown;

            if (aimDirection.HasValue && aimDirection.Value.sqrMagnitude > 0.0001f)
            {
                pendingProjectileDirection = aimDirection.Value.normalized;
            }
            else
            {
                pendingProjectileDirection = new Vector2(currentFacingDirection, 0f);
            }

            if (body != null)
            {
                float recoilX = projectileRecoilSpeed > 0f ? -currentFacingDirection * projectileRecoilSpeed : 0f;
                body.linearVelocity = new Vector2(recoilX, body.linearVelocity.y);
            }

            if (animator != null)
            {
                if (hasIsAttackingParam)
                {
                    animator.SetBool(isAttackingParamHash, true);
                }

                if (hasProjectileTrigger)
                {
                    animator.SetTrigger(projectileTriggerHash);
                }
                else if (fallbackToMeleeTriggerForProjectile && hasAttackTrigger)
                {
                    animator.SetTrigger(attackTriggerHash);
                }
            }

            OnAttackStarted?.Invoke();

            if (projectileFireDelay <= 0f)
            {
                SpawnProjectileNow();
            }

            return true;
        }

        /// <summary>
        /// Interrompe imediatamente qualquer golpe melee ou conjuração de projétil (ex: ao sofrer dano).
        /// </summary>
        public void CancelAttack()
        {
            if (!isAttacking && !isHitboxActive)
            {
                return;
            }

            isAttacking = false;
            isHitboxActive = false;
            isPerformingRangedAttack = false;
            hasFiredCurrentProjectile = false;
            attackElapsedTimer = 0f;
            hitTargetsThisSwing.Clear();

            ResetAnimatorAttackParams();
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
            if (!isAttacking || isPerformingRangedAttack || isDisabledByDeath)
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

        public void AnimEvent_FireProjectile()
        {
            if (!isAttacking || !isPerformingRangedAttack || isDisabledByDeath || hasFiredCurrentProjectile)
            {
                return;
            }

            SpawnProjectileNow();
        }

        public void AnimEvent_EndAttack()
        {
            FinishAttack();
        }

        #endregion

        private void SpawnProjectileNow()
        {
            if (hasFiredCurrentProjectile || isDisabledByDeath || projectilePrefab == null)
            {
                return;
            }

            hasFiredCurrentProjectile = true;

            Vector3 spawnPos = firePoint != null
                ? firePoint.position
                : (attackPoint != null ? attackPoint.position : transform.position);

            EnemyKiProjectile instance = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            instance.Initialize(
                pendingProjectileDirection,
                projectileSpeed,
                projectileDamage,
                projectileKnockbackForce,
                projectileHitstunDuration,
                projectileHitstopDuration,
                projectileScreenShakeTrauma,
                projectileLifetime,
                playerLayer,
                projectileObstacleLayer,
                gameObject,
                projectileAttackName
            );

            OnProjectileFired?.Invoke();
        }

        private void FinishAttack()
        {
            if (!isAttacking)
            {
                return;
            }

            isAttacking = false;
            isHitboxActive = false;
            isPerformingRangedAttack = false;
            hasFiredCurrentProjectile = false;
            attackElapsedTimer = 0f;
            hitTargetsThisSwing.Clear();

            ResetAnimatorAttackParams();
            OnAttackFinished?.Invoke();
        }

        private void ResetAnimatorAttackParams()
        {
            if (animator == null)
            {
                return;
            }

            if (hasIsAttackingParam)
            {
                animator.SetBool(isAttackingParamHash, false);
            }

            if (hasAttackTrigger)
            {
                animator.ResetTrigger(attackTriggerHash);
            }

            if (hasProjectileTrigger)
            {
                animator.ResetTrigger(projectileTriggerHash);
            }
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

        private void InitializeBaseStatsIfNeeded()
        {
            if (hasInitializedBaseStats)
            {
                return;
            }

            initialAttackDamage = attackDamage;
            initialAttackCooldown = attackCooldown;
            initialProjectileDamage = projectileDamage;
            initialProjectileCooldown = projectileCooldown;
            hasInitializedBaseStats = true;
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
            projectileTriggerHash = Animator.StringToHash(projectileTriggerParam);
            isAttackingParamHash = Animator.StringToHash(isAttackingParam);
            hasAttackTrigger = false;
            hasProjectileTrigger = false;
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
                else if (param.nameHash == projectileTriggerHash && param.type == AnimatorControllerParameterType.Trigger)
                {
                    hasProjectileTrigger = true;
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

            if (firePoint != null)
            {
                Gizmos.color = new Color(0.65f, 0.2f, 1f, 0.9f);
                Gizmos.DrawWireSphere(firePoint.position, 0.16f);
            }
        }
    }
}