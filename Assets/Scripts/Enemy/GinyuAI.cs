using System.Collections.Generic;
using UnityEngine;
using DragonBall.Combat;

namespace DragonBall.Enemy
{
    public enum GinyuState
    {
        Idle,
        Chasing,
        Attacking,
        Hurt,
        Dead,
        Jumping
    }

    /// <summary>
    /// State-machine AI for 2D side-view enemies (Captain Ginyu and future enemies).
    /// Handles target detection, sprite flipping, ground/air chasing, contextual jumping
    /// (anti-air chase, projectile dodging, obstacle clearing, tactical hops), attacks via EnemyCombat,
    /// hitstun interruption, and safe shutdown on death.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(HealthSystem))]
    [RequireComponent(typeof(EnemyCombat))]
    public class GinyuAI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private Collider2D mainCollider;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private HealthSystem healthSystem;
        [SerializeField] private EnemyCombat enemyCombat;
        [SerializeField] private Transform target;

        [Header("Detection & Range")]
        [Tooltip("Maximum distance at which the enemy detects the player and starts chasing.")]
        [SerializeField, Min(1f)] private float detectionRange = 22f;

        [Tooltip("Distance beyond which the enemy loses interest and returns to Idle.")]
        [SerializeField, Min(1f)] private float loseInterestRange = 26f;

        [Tooltip("Horizontal distance at which the enemy stops running and tries to attack.")]
        [SerializeField, Min(0.5f)] private float attackRange = 1.65f;

        [Tooltip("Maximum vertical difference allowed to start an attack.")]
        [SerializeField, Min(0.5f)] private float maxVerticalAttackDelta = 1.6f;

        [Tooltip("Allows the enemy to execute melee attacks while airborne.")]
        [SerializeField] private bool allowAirAttacks = true;

        [Header("Ground Movement")]
        [SerializeField, Min(0f)] private float moveSpeed = 4.35f;
        [SerializeField, Min(0f)] private float acceleration = 36f;
        [SerializeField, Min(0f)] private float deceleration = 42f;
        [SerializeField, Min(0f)] private float postAttackPause = 0.28f;
        [SerializeField, Min(0f)] private float postHurtRecoveryPause = 0.18f;

        [Header("Jumping & Air Physics")]
        [SerializeField] private bool enableJumping = true;
        [SerializeField, Min(1f)] private float jumpForce = 12.5f;
        [SerializeField, Min(0f)] private float jumpHorizontalBoost = 1.25f;
        [SerializeField, Min(0.1f)] private float jumpCooldown = 1.15f;
        [SerializeField, Min(0f)] private float airAcceleration = 22f;
        [SerializeField, Min(0f)] private float airDeceleration = 14f;
        [Tooltip("Extra gravity multiplier while falling (> 1 gives snappier 2D fighter landings).")]
        [SerializeField, Min(1f)] private float fallGravityMultiplier = 1.35f;

        [Header("Ground Check")]
        [Tooltip("Optional child transform placed at the enemy's feet. Falls back to Collider2D bottom if left empty.")]
        [SerializeField] private Transform groundCheck;
        [SerializeField, Min(0.02f)] private float groundCheckRadius = 0.18f;
        [SerializeField] private LayerMask groundLayer;

        [Header("Jump Decision Tuning")]
        [Tooltip("Jump to chase the player when the player is at least this much higher than the enemy.")]
        [SerializeField, Min(0.25f)] private float chaseJumpHeightThreshold = 1.35f;
        [Tooltip("Maximum horizontal distance from the player to trigger an anti-air chase jump.")]
        [SerializeField, Min(0.5f)] private float chaseJumpMaxHorizontalRange = 6.5f;

        [Tooltip("Jump over incoming KiProjectiles detected in front of the enemy.")]
        [SerializeField] private bool dodgeProjectilesWithJump = true;
        [SerializeField, Range(0f, 1f)] private float projectileDodgeChance = 0.65f;
        [SerializeField] private Vector2 projectileDetectOffset = new Vector2(1.8f, 0.9f);
        [SerializeField] private Vector2 projectileDetectSize = new Vector2(3.2f, 1.5f);
        [Tooltip("Optional layer filter for projectiles. Leave as Nothing (0) to scan all layers for KiProjectile.")]
        [SerializeField] private LayerMask projectileLayer;

        [Tooltip("Jump over low ground-layer obstacles blocking horizontal pursuit.")]
        [SerializeField] private bool jumpOverObstacles = true;
        [SerializeField, Min(0.1f)] private float obstacleCheckDistance = 0.75f;
        [SerializeField, Min(0.05f)] private float obstacleCheckHeight = 0.45f;

        [Tooltip("Occasionally perform a forward pressure hop while closing distance.")]
        [SerializeField] private bool enableTacticalJumps = true;
        [SerializeField, Range(0f, 1f)] private float tacticalJumpChance = 0.25f;
        [SerializeField, Min(0.5f)] private float tacticalJumpCheckInterval = 1.6f;
        [SerializeField, Min(1f)] private float tacticalJumpMaxRange = 6.0f;

        [Header("Orientation & Animator")]
        [SerializeField] private bool spritesFaceRightByDefault = true;
        [SerializeField] private string speedParam = "Speed";
        [SerializeField] private string isGroundedParam = "IsGrounded";
        [SerializeField] private string velocityYParam = "VelocityY";
        [SerializeField] private string jumpTriggerParam = "Jump";

        private IDamageable targetDamageable;
        private Hurtbox2D[] childHurtboxes;
        private PhysicsMaterial2D runtimeFrictionlessMaterial;
        private int facingDirection = -1;
        private float targetMoveInputX;
        private float postAttackPauseTimer;
        private float jumpCooldownTimer;
        private float tacticalJumpTimer;
        private bool isAwareOfTarget;
        private bool isBehaviorLocked;
        private bool isGrounded;
        private bool jumpQueued;
        private float queuedJumpHorizontalDir;

        // Zero-GC physics buffers & projectile tracking
        private readonly Collider2D[] groundOverlapResults = new Collider2D[8];
        private readonly Collider2D[] projectileOverlapResults = new Collider2D[8];
        private readonly Collider2D[] obstacleOverlapResults = new Collider2D[4];
        private readonly HashSet<int> evaluatedProjectiles = new HashSet<int>();
        private ContactFilter2D groundContactFilter;
        private ContactFilter2D projectileContactFilter;

        // Cached Animator hashes
        private int speedParamHash;
        private int isGroundedParamHash;
        private int velocityYParamHash;
        private int jumpTriggerParamHash;
        private bool hasSpeedParam;
        private bool hasIsGroundedParam;
        private bool hasVelocityYParam;
        private bool hasJumpTriggerParam;

        public GinyuState CurrentState { get; private set; } = GinyuState.Idle;
        public int FacingDirection => facingDirection;
        public bool IsBehaviorLocked => isBehaviorLocked;
        public bool IsGrounded => isGrounded;

        /// <summary>
        /// Locks or unlocks enemy AI (e.g., during match intro or match end screens).
        /// </summary>
        public void SetBehaviorLocked(bool locked)
        {
            isBehaviorLocked = locked;
            if (locked)
            {
                targetMoveInputX = 0f;
                jumpQueued = false;
                isAwareOfTarget = false;
                if (enemyCombat != null)
                {
                    enemyCombat.CancelAttack();
                }
                if (CurrentState != GinyuState.Dead)
                {
                    CurrentState = GinyuState.Idle;
                }
                if (body != null)
                {
                    body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                }
            }
        }

        private void Awake()
        {
            if (body == null)
            {
                body = GetComponent<Rigidbody2D>();
            }

            if (mainCollider == null)
            {
                mainCollider = GetComponent<Collider2D>();
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (healthSystem == null)
            {
                healthSystem = GetComponent<HealthSystem>();
            }

            if (enemyCombat == null)
            {
                enemyCombat = GetComponent<EnemyCombat>();
            }

            if (groundCheck == null)
            {
                groundCheck = transform.Find("GroundCheck");
            }

            if (groundLayer.value == 0)
            {
                int resolvedGroundLayer = LayerMask.NameToLayer("Ground");
                if (resolvedGroundLayer != -1)
                {
                    groundLayer = 1 << resolvedGroundLayer;
                }
                else
                {
                    Debug.LogWarning("[GinyuAI] 'Ground' layer not found. Assign Ground Layer in the Inspector for enemy jumping.", this);
                }
            }

            childHurtboxes = GetComponentsInChildren<Hurtbox2D>(includeInactive: true);
            body.constraints |= RigidbodyConstraints2D.FreezeRotation;

            // Prevents sticking to arena walls
            if (body.sharedMaterial == null)
            {
                runtimeFrictionlessMaterial = new PhysicsMaterial2D("EnemyNoFriction")
                {
                    friction = 0f,
                    bounciness = 0f
                };
                body.sharedMaterial = runtimeFrictionlessMaterial;
            }

            tacticalJumpTimer = tacticalJumpCheckInterval;
            ConfigureContactFilters();
            CacheAnimatorParameters();
            ApplyFacingDirection(facingDirection);
        }

        private void OnDestroy()
        {
            if (runtimeFrictionlessMaterial != null)
            {
                Destroy(runtimeFrictionlessMaterial);
            }
        }

        private void OnEnable()
        {
            if (healthSystem != null)
            {
                healthSystem.OnDamaged += HandleDamaged;
                healthSystem.OnDeath += HandleDeath;
            }

            if (enemyCombat != null)
            {
                enemyCombat.OnAttackFinished += HandleAttackFinished;
            }
        }

        private void Start()
        {
            ResolveTargetIfNeeded();
            UpdateGroundCheck();
        }

        private void OnDisable()
        {
            if (healthSystem != null)
            {
                healthSystem.OnDamaged -= HandleDamaged;
                healthSystem.OnDeath -= HandleDeath;
            }

            if (enemyCombat != null)
            {
                enemyCombat.OnAttackFinished -= HandleAttackFinished;
            }
        }

        private void Update()
        {
            if (CurrentState == GinyuState.Dead)
            {
                targetMoveInputX = 0f;
                jumpQueued = false;
                return;
            }

            if (isBehaviorLocked)
            {
                CurrentState = GinyuState.Idle;
                targetMoveInputX = 0f;
                jumpQueued = false;
                return;
            }

            if (jumpCooldownTimer > 0f)
            {
                jumpCooldownTimer -= Time.deltaTime;
            }

            // Block movement, jumping, flipping, and attacking while in HitStun
            if (healthSystem != null && healthSystem.IsInHitstun)
            {
                CurrentState = GinyuState.Hurt;
                targetMoveInputX = 0f;
                jumpQueued = false;
                return;
            }
            else if (CurrentState == GinyuState.Hurt)
            {
                CurrentState = isGrounded ? GinyuState.Idle : GinyuState.Jumping;
                postAttackPauseTimer = Mathf.Max(postAttackPauseTimer, postHurtRecoveryPause);
            }

            if (postAttackPauseTimer > 0f)
            {
                postAttackPauseTimer -= Time.deltaTime;
            }

            // While attacking, hold movement and facing
            if (enemyCombat != null && enemyCombat.IsAttacking)
            {
                CurrentState = GinyuState.Attacking;
                targetMoveInputX = 0f;
                jumpQueued = false;
                return;
            }

            ResolveTargetIfNeeded();
            if (target == null || (targetDamageable != null && !targetDamageable.IsAlive))
            {
                isAwareOfTarget = false;
                CurrentState = isGrounded ? GinyuState.Idle : GinyuState.Jumping;
                targetMoveInputX = 0f;
                jumpQueued = false;
                evaluatedProjectiles.Clear();
                return;
            }

            EvaluateTargetAndDecideAction();
        }

        private void FixedUpdate()
        {
            UpdateGroundCheck();
            UpdatePhysicsVelocity();
            UpdateAnimator();
        }

        private void EvaluateTargetAndDecideAction()
        {
            Vector2 delta = target.position - transform.position;
            float totalDistance = delta.magnitude;
            float horizontalDistance = Mathf.Abs(delta.x);
            float verticalDistance = Mathf.Abs(delta.y);
            float horizontalDir = delta.x >= 0f ? 1f : -1f;

            // Detection hysteresis to avoid flickering at the edge of detectionRange
            if (!isAwareOfTarget)
            {
                if (totalDistance <= detectionRange)
                {
                    isAwareOfTarget = true;
                }
                else
                {
                    CurrentState = isGrounded ? GinyuState.Idle : GinyuState.Jumping;
                    targetMoveInputX = 0f;
                    return;
                }
            }
            else if (totalDistance > Mathf.Max(detectionRange, loseInterestRange))
            {
                isAwareOfTarget = false;
                CurrentState = isGrounded ? GinyuState.Idle : GinyuState.Jumping;
                targetMoveInputX = 0f;
                evaluatedProjectiles.Clear();
                return;
            }

            // Face toward the player when not attacking/hurt/dead
            if (horizontalDistance > 0.15f)
            {
                ApplyFacingDirection(delta.x > 0f ? 1 : -1);
            }

            // Priority jump check: leap over incoming Ki Blasts if grounded and ready
            if (CanAttemptJump() && dodgeProjectilesWithJump && ShouldJumpOverProjectile())
            {
                QueueJump(horizontalDir);
            }

            // Brief tactical pause after finishing an attack (still allows projectile dodge above)
            if (postAttackPauseTimer > 0f)
            {
                CurrentState = isGrounded ? GinyuState.Idle : GinyuState.Jumping;
                targetMoveInputX = 0f;
                return;
            }

            // Within horizontal attack range
            if (horizontalDistance <= attackRange)
            {
                targetMoveInputX = 0f;

                bool canAttackAtCurrentHeight = verticalDistance <= maxVerticalAttackDelta
                    && (isGrounded || allowAirAttacks);

                if (canAttackAtCurrentHeight && enemyCombat != null && enemyCombat.CanAttack)
                {
                    if (enemyCombat.TryStartAttack(facingDirection))
                    {
                        CurrentState = GinyuState.Attacking;
                        return;
                    }
                }

                // If player is directly above and out of vertical reach, jump up to meet them
                if (CanAttemptJump() && delta.y >= chaseJumpHeightThreshold)
                {
                    QueueJump(horizontalDir * 0.35f);
                }

                CurrentState = isGrounded ? GinyuState.Idle : GinyuState.Jumping;
                return;
            }

            // Chase horizontally
            targetMoveInputX = horizontalDir;

            if (CanAttemptJump())
            {
                // 1. Player jumped high nearby -> intercept in the air
                if (delta.y >= chaseJumpHeightThreshold && horizontalDistance <= chaseJumpMaxHorizontalRange)
                {
                    QueueJump(horizontalDir);
                }
                // 2. Low obstacle ahead -> vault over it
                else if (jumpOverObstacles && IsObstacleAhead())
                {
                    QueueJump(horizontalDir);
                }
                // 3. Occasional tactical pressure hop at mid-range
                else if (enableTacticalJumps && horizontalDistance <= tacticalJumpMaxRange && horizontalDistance >= attackRange * 1.4f)
                {
                    tacticalJumpTimer -= Time.deltaTime;
                    if (tacticalJumpTimer <= 0f)
                    {
                        tacticalJumpTimer = tacticalJumpCheckInterval;
                        if (Random.value <= tacticalJumpChance)
                        {
                            QueueJump(horizontalDir);
                        }
                    }
                }
            }

            CurrentState = isGrounded ? GinyuState.Chasing : GinyuState.Jumping;
        }

        private bool CanAttemptJump()
        {
            return enableJumping && isGrounded && !jumpQueued && jumpCooldownTimer <= 0f;
        }

        private void QueueJump(float horizontalDirection)
        {
            jumpQueued = true;
            queuedJumpHorizontalDir = horizontalDirection;
        }

        private bool ShouldJumpOverProjectile()
        {
            Vector2 boxCenter = GetProjectileDetectCenter();
            int count = Physics2D.OverlapBox(boxCenter, projectileDetectSize, 0f, projectileContactFilter, projectileOverlapResults);

            if (count == 0)
            {
                if (evaluatedProjectiles.Count > 32)
                {
                    evaluatedProjectiles.Clear();
                }
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                Collider2D col = projectileOverlapResults[i];
                if (col == null || col.gameObject == gameObject || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                KiProjectile projectile = col.GetComponent<KiProjectile>();
                if (projectile == null)
                {
                    projectile = col.GetComponentInParent<KiProjectile>();
                }

                if (projectile == null)
                {
                    continue;
                }

                int projId = projectile.GetInstanceID();
                // Roll dodge chance once per projectile to avoid frame-by-frame rerolling
                if (!evaluatedProjectiles.Add(projId))
                {
                    continue;
                }

                // Confirm projectile is approaching (or at least in front of us)
                Rigidbody2D projBody = projectile.GetComponent<Rigidbody2D>();
                if (projBody != null && Mathf.Abs(projBody.linearVelocity.x) > 0.1f)
                {
                    bool movingTowardEnemy = (projectile.transform.position.x - transform.position.x) * projBody.linearVelocity.x < 0f;
                    if (!movingTowardEnemy)
                    {
                        continue;
                    }
                }

                if (Random.value <= projectileDodgeChance)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsObstacleAhead()
        {
            Vector2 basePos = GetGroundCheckPosition();
            Vector2 checkOrigin = basePos + new Vector2(facingDirection * obstacleCheckDistance * 0.5f, obstacleCheckHeight);
            Vector2 checkSize = new Vector2(obstacleCheckDistance, obstacleCheckHeight);

            int count = Physics2D.OverlapBox(checkOrigin, checkSize, 0f, groundContactFilter, obstacleOverlapResults);
            for (int i = 0; i < count; i++)
            {
                Collider2D col = obstacleOverlapResults[i];
                if (col != null && col.gameObject != gameObject && !col.transform.IsChildOf(transform))
                {
                    return true;
                }
            }

            return false;
        }

        private void UpdateGroundCheck()
        {
            Vector2 checkPos = GetGroundCheckPosition();
            int hitCount = Physics2D.OverlapCircle(checkPos, groundCheckRadius, groundContactFilter, groundOverlapResults);

            bool foundGround = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = groundOverlapResults[i];
                if (col != null && col.gameObject != gameObject && !col.transform.IsChildOf(transform))
                {
                    foundGround = true;
                    break;
                }
            }

            isGrounded = foundGround;
        }

        private void UpdatePhysicsVelocity()
        {
            if (body == null)
            {
                return;
            }

            // Execute queued jump cleanly inside FixedUpdate
            if (jumpQueued && isGrounded && CurrentState != GinyuState.Hurt && CurrentState != GinyuState.Dead && CurrentState != GinyuState.Attacking)
            {
                jumpQueued = false;
                jumpCooldownTimer = jumpCooldown;
                isGrounded = false;
                CurrentState = GinyuState.Jumping;

                float launchX = body.linearVelocity.x + queuedJumpHorizontalDir * jumpHorizontalBoost;
                launchX = Mathf.Clamp(launchX, -(moveSpeed + jumpHorizontalBoost), moveSpeed + jumpHorizontalBoost);
                body.linearVelocity = new Vector2(launchX, jumpForce);

                if (animator != null && hasJumpTriggerParam)
                {
                    animator.SetTrigger(jumpTriggerParamHash);
                }

                return;
            }

            // In Hurt, preserve knockback while damping horizontal speed gradually
            if (CurrentState == GinyuState.Hurt)
            {
                float dampedX = Mathf.MoveTowards(body.linearVelocity.x, 0f, deceleration * 0.45f * Time.fixedDeltaTime);
                body.linearVelocity = new Vector2(dampedX, body.linearVelocity.y);
                return;
            }

            // In Dead or Attacking, damp horizontal motion
            if (CurrentState == GinyuState.Dead || CurrentState == GinyuState.Attacking)
            {
                float stoppedX = Mathf.MoveTowards(body.linearVelocity.x, 0f, deceleration * Time.fixedDeltaTime);
                body.linearVelocity = new Vector2(stoppedX, body.linearVelocity.y);
                return;
            }

            float targetVelocityX = targetMoveInputX * moveSpeed;
            float accel = isGrounded ? acceleration : airAcceleration;
            float decel = isGrounded ? deceleration : airDeceleration;
            float rate = Mathf.Abs(targetMoveInputX) > 0.05f ? accel : decel;
            float nextVelocityX = Mathf.MoveTowards(body.linearVelocity.x, targetVelocityX, rate * Time.fixedDeltaTime);

            float nextVelocityY = body.linearVelocity.y;
            if (!isGrounded && nextVelocityY < 0f && fallGravityMultiplier > 1f)
            {
                nextVelocityY += Physics2D.gravity.y * body.gravityScale * (fallGravityMultiplier - 1f) * Time.fixedDeltaTime;
            }

            body.linearVelocity = new Vector2(nextVelocityX, nextVelocityY);
        }

        private void ApplyFacingDirection(int newDirection)
        {
            facingDirection = newDirection >= 0 ? 1 : -1;

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = spritesFaceRightByDefault
                    ? facingDirection < 0
                    : facingDirection > 0;
            }

            if (enemyCombat != null)
            {
                enemyCombat.UpdateAttackPointOrientation(facingDirection);
            }
        }

        private void HandleDamaged(DamageInfo damageInfo)
        {
            if (CurrentState == GinyuState.Dead)
            {
                return;
            }

            jumpQueued = false;

            if (enemyCombat != null)
            {
                enemyCombat.CancelAttack();
            }

            // Automatically alert when hit from afar (e.g., Ki Blast)
            isAwareOfTarget = true;

            if (healthSystem != null && healthSystem.IsInHitstun)
            {
                CurrentState = GinyuState.Hurt;
                targetMoveInputX = 0f;
            }
        }

        private void HandleAttackFinished()
        {
            if (CurrentState == GinyuState.Dead || CurrentState == GinyuState.Hurt)
            {
                return;
            }

            postAttackPauseTimer = postAttackPause;
            CurrentState = isGrounded ? GinyuState.Idle : GinyuState.Jumping;
        }

        private void HandleDeath()
        {
            CurrentState = GinyuState.Dead;
            targetMoveInputX = 0f;
            jumpQueued = false;
            isAwareOfTarget = false;
            evaluatedProjectiles.Clear();

            if (enemyCombat != null)
            {
                enemyCombat.DisableCombatOnDeath();
            }

            if (childHurtboxes != null)
            {
                foreach (Hurtbox2D hurtbox in childHurtboxes)
                {
                    if (hurtbox == null)
                    {
                        continue;
                    }

                    hurtbox.enabled = false;
                    Collider2D col = hurtbox.GetComponent<Collider2D>();
                    if (col != null)
                    {
                        col.enabled = false;
                    }
                }
            }
        }

        private void ResolveTargetIfNeeded()
        {
            if (target == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    target = playerObj.transform;
                }
            }

            if (target != null && targetDamageable == null)
            {
                targetDamageable = target.GetComponent<IDamageable>();
                if (targetDamageable == null)
                {
                    targetDamageable = target.GetComponentInParent<IDamageable>();
                }
            }
        }

        private Vector2 GetGroundCheckPosition()
        {
            if (groundCheck != null)
            {
                return groundCheck.position;
            }

            if (mainCollider != null)
            {
                Bounds bounds = mainCollider.bounds;
                return new Vector2(bounds.center.x, bounds.min.y);
            }

            return transform.position;
        }

        private Vector2 GetProjectileDetectCenter()
        {
            return (Vector2)transform.position + new Vector2(
                projectileDetectOffset.x * facingDirection,
                projectileDetectOffset.y
            );
        }

        private void ConfigureContactFilters()
        {
            groundContactFilter = new ContactFilter2D
            {
                useTriggers = false
            };
            groundContactFilter.SetLayerMask(groundLayer);

            projectileContactFilter = new ContactFilter2D
            {
                useTriggers = true
            };

            if (projectileLayer.value != 0)
            {
                projectileContactFilter.SetLayerMask(projectileLayer);
            }
            else
            {
                projectileContactFilter.useLayerMask = false;
            }
        }

        private void CacheAnimatorParameters()
        {
            speedParamHash = Animator.StringToHash(speedParam);
            isGroundedParamHash = Animator.StringToHash(isGroundedParam);
            velocityYParamHash = Animator.StringToHash(velocityYParam);
            jumpTriggerParamHash = Animator.StringToHash(jumpTriggerParam);

            hasSpeedParam = false;
            hasIsGroundedParam = false;
            hasVelocityYParam = false;
            hasJumpTriggerParam = false;

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.nameHash == speedParamHash && param.type == AnimatorControllerParameterType.Float)
                {
                    hasSpeedParam = true;
                }
                else if (param.nameHash == isGroundedParamHash && param.type == AnimatorControllerParameterType.Bool)
                {
                    hasIsGroundedParam = true;
                }
                else if (param.nameHash == velocityYParamHash && param.type == AnimatorControllerParameterType.Float)
                {
                    hasVelocityYParam = true;
                }
                else if (param.nameHash == jumpTriggerParamHash && param.type == AnimatorControllerParameterType.Trigger)
                {
                    hasJumpTriggerParam = true;
                }
            }
        }

        private void UpdateAnimator()
        {
            if (animator == null || body == null)
            {
                return;
            }

            if (hasSpeedParam)
            {
                float animSpeed = (isGrounded && CurrentState == GinyuState.Chasing)
                    ? Mathf.Abs(body.linearVelocity.x)
                    : 0f;
                animator.SetFloat(speedParamHash, animSpeed);
            }

            if (hasIsGroundedParam)
            {
                animator.SetBool(isGroundedParamHash, isGrounded);
            }

            if (hasVelocityYParam)
            {
                animator.SetFloat(velocityYParamHash, body.linearVelocity.y);
            }
        }

        private void OnValidate()
        {
            ConfigureContactFilters();
        }

        private void OnDrawGizmosSelected()
        {
            // Detection range (yellow)
            Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.55f);
            Gizmos.DrawWireSphere(transform.position, detectionRange);

            // Attack range (red)
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.85f);
            Gizmos.DrawWireSphere(transform.position, attackRange);

            // Ground check (green when grounded, magenta when airborne)
            Gizmos.color = isGrounded ? Color.green : Color.magenta;
            Gizmos.DrawWireSphere(GetGroundCheckPosition(), groundCheckRadius);

            // Projectile dodge detection box (cyan)
            if (dodgeProjectilesWithJump)
            {
                Gizmos.color = new Color(0.1f, 0.85f, 1f, 0.7f);
                Gizmos.DrawWireCube(GetProjectileDetectCenter(), projectileDetectSize);
            }
        }
    }
}
