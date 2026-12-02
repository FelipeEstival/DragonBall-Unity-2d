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
        Dead
    }

    /// <summary>
    /// Inteligência Artificial em máquina de estados para o Capitão Ginyu em 2D side-view.
    /// Gerencia detecção do Goku, flip automático do sprite, perseguição, disparo de ataques via EnemyCombat,
    /// interrupção imediata ao sofrer dano (Hurt) e desativação segura ao morrer (Dead).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(HealthSystem))]
    [RequireComponent(typeof(EnemyCombat))]
    public class GinyuAI : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] private Rigidbody2D body;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private HealthSystem healthSystem;
        [SerializeField] private EnemyCombat enemyCombat;
        [SerializeField] private Transform target;

        [Header("Detecção e Alcance")]
        [Tooltip("Distância máxima em que o Ginyu detecta o Goku e começa a perseguir.")]
        [SerializeField, Min(1f)] private float detectionRange = 22f;

        [Tooltip("Distância acima da qual o Ginyu perde o interesse e volta para Idle.")]
        [SerializeField, Min(1f)] private float loseInterestRange = 26f;

        [Tooltip("Distância horizontal para parar de correr e desferir o ataque.")]
        [SerializeField, Min(0.5f)] private float attackRange = 1.65f;

        [Tooltip("Diferença vertical máxima tolerada para atacar o jogador (evita socar o ar quando Goku está muito alto).")]
        [SerializeField, Min(0.5f)] private float maxVerticalAttackDelta = 1.6f;

        [Header("Movimentação")]
        [SerializeField, Min(0f)] private float moveSpeed = 4.35f;
        [SerializeField, Min(0f)] private float acceleration = 36f;
        [SerializeField, Min(0f)] private float deceleration = 42f;
        [SerializeField, Min(0f)] private float postAttackPause = 0.28f;
        [SerializeField, Min(0f)] private float postHurtRecoveryPause = 0.18f;

        [Header("Orientação e Animator")]
        [SerializeField] private bool spritesFaceRightByDefault = true;
        [SerializeField] private string speedParam = "Speed";

        private IDamageable targetDamageable;
        private Hurtbox2D[] childHurtboxes;
        private PhysicsMaterial2D runtimeFrictionlessMaterial;
        private int facingDirection = -1; // Começa olhando para a esquerda (em direção ao Goku)
        private float targetMoveInputX;
        private float postAttackPauseTimer;
        private bool isAwareOfTarget;
        private bool isBehaviorLocked;

        private int speedParamHash;
        private bool hasSpeedParam;

        public GinyuState CurrentState { get; private set; } = GinyuState.Idle;
        public int FacingDirection => facingDirection;
        public bool IsBehaviorLocked => isBehaviorLocked;

        /// <summary>
        /// Trava ou libera a IA do Capitão Ginyu (ex: durante a introdução "LUTEM!" ou tela de fim de partida).
        /// </summary>
        public void SetBehaviorLocked(bool locked)
        {
            isBehaviorLocked = locked;
            if (locked)
            {
                targetMoveInputX = 0f;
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

            childHurtboxes = GetComponentsInChildren<Hurtbox2D>(includeInactive: true);
            body.constraints |= RigidbodyConstraints2D.FreezeRotation;

            // Evita travamento/aderência nas paredes laterais da arena
            if (body.sharedMaterial == null)
            {
                runtimeFrictionlessMaterial = new PhysicsMaterial2D("EnemyNoFriction")
                {
                    friction = 0f,
                    bounciness = 0f
                };
                body.sharedMaterial = runtimeFrictionlessMaterial;
            }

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
                return;
            }

            if (isBehaviorLocked)
            {
                CurrentState = GinyuState.Idle;
                targetMoveInputX = 0f;
                return;
            }

            // Bloqueia completamente perseguição, flip e ataque enquanto estiver em Hurt (HitStun)
            if (healthSystem != null && healthSystem.IsInHitstun)
            {
                CurrentState = GinyuState.Hurt;
                targetMoveInputX = 0f;
                return;
            }
            else if (CurrentState == GinyuState.Hurt)
            {
                CurrentState = GinyuState.Idle;
                postAttackPauseTimer = Mathf.Max(postAttackPauseTimer, postHurtRecoveryPause);
            }

            if (postAttackPauseTimer > 0f)
            {
                postAttackPauseTimer -= Time.deltaTime;
            }

            // Enquanto estiver atacando, não se move nem troca de direção
            if (enemyCombat != null && enemyCombat.IsAttacking)
            {
                CurrentState = GinyuState.Attacking;
                targetMoveInputX = 0f;
                return;
            }

            ResolveTargetIfNeeded();
            if (target == null || (targetDamageable != null && !targetDamageable.IsAlive))
            {
                isAwareOfTarget = false;
                CurrentState = GinyuState.Idle;
                targetMoveInputX = 0f;
                return;
            }

            EvaluateTargetAndDecideAction();
        }

        private void FixedUpdate()
        {
            UpdatePhysicsVelocity();
            UpdateAnimator();
        }

        private void EvaluateTargetAndDecideAction()
        {
            Vector2 delta = target.position - transform.position;
            float totalDistance = delta.magnitude;
            float horizontalDistance = Mathf.Abs(delta.x);
            float verticalDistance = Mathf.Abs(delta.y);

            // Histerese de detecção para evitar oscilações no limite do raio
            if (!isAwareOfTarget)
            {
                if (totalDistance <= detectionRange)
                {
                    isAwareOfTarget = true;
                }
                else
                {
                    CurrentState = GinyuState.Idle;
                    targetMoveInputX = 0f;
                    return;
                }
            }
            else if (totalDistance > Mathf.Max(detectionRange, loseInterestRange))
            {
                isAwareOfTarget = false;
                CurrentState = GinyuState.Idle;
                targetMoveInputX = 0f;
                return;
            }

            // Vira na direção do Goku (apenas quando não está atacando/ferido/morto)
            if (horizontalDistance > 0.15f)
            {
                ApplyFacingDirection(delta.x > 0f ? 1 : -1);
            }

            // Pausa tática breve após finalizar um ataque
            if (postAttackPauseTimer > 0f)
            {
                CurrentState = GinyuState.Idle;
                targetMoveInputX = 0f;
                return;
            }

            // Se está no alcance de ataque, para e tenta golpear
            if (horizontalDistance <= attackRange)
            {
                targetMoveInputX = 0f;

                if (verticalDistance <= maxVerticalAttackDelta && enemyCombat != null && enemyCombat.CanAttack)
                {
                    if (enemyCombat.TryStartAttack(facingDirection))
                    {
                        CurrentState = GinyuState.Attacking;
                        return;
                    }
                }

                CurrentState = GinyuState.Idle;
                return;
            }

            // Caso contrário, persegue o Goku horizontalmente
            CurrentState = GinyuState.Chasing;
            targetMoveInputX = delta.x > 0f ? 1f : -1f;
        }

        private void UpdatePhysicsVelocity()
        {
            if (body == null)
            {
                return;
            }

            // Em Hurt, preserva o knockback aplicado pelo Goku desacelerando suavemente no ar/chão
            if (CurrentState == GinyuState.Hurt)
            {
                float dampedX = Mathf.MoveTowards(body.linearVelocity.x, 0f, deceleration * 0.45f * Time.fixedDeltaTime);
                body.linearVelocity = new Vector2(dampedX, body.linearVelocity.y);
                return;
            }

            // Em Dead ou Attacking, freia suavemente o deslocamento horizontal
            if (CurrentState == GinyuState.Dead || CurrentState == GinyuState.Attacking)
            {
                float stoppedX = Mathf.MoveTowards(body.linearVelocity.x, 0f, deceleration * Time.fixedDeltaTime);
                body.linearVelocity = new Vector2(stoppedX, body.linearVelocity.y);
                return;
            }

            float targetVelocityX = targetMoveInputX * moveSpeed;
            float rate = Mathf.Abs(targetMoveInputX) > 0.05f ? acceleration : deceleration;
            float nextVelocityX = Mathf.MoveTowards(body.linearVelocity.x, targetVelocityX, rate * Time.fixedDeltaTime);
            body.linearVelocity = new Vector2(nextVelocityX, body.linearVelocity.y);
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

            // Interrompe imediatamente qualquer golpe do Ginyu se o Goku o acertar
            if (enemyCombat != null)
            {
                enemyCombat.CancelAttack();
            }

            // Fica alerta automaticamente se tomar um Ki Blast de longe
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
            CurrentState = GinyuState.Idle;
        }

        private void HandleDeath()
        {
            CurrentState = GinyuState.Dead;
            targetMoveInputX = 0f;
            isAwareOfTarget = false;

            if (enemyCombat != null)
            {
                enemyCombat.DisableCombatOnDeath();
            }

            // Desativa Hurtboxes filhas para o corpo derrotado não continuar recebendo hits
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

        private void CacheAnimatorParameters()
        {
            speedParamHash = Animator.StringToHash(speedParam);
            hasSpeedParam = false;

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.nameHash == speedParamHash && param.type == AnimatorControllerParameterType.Float)
                {
                    hasSpeedParam = true;
                    break;
                }
            }
        }

        private void UpdateAnimator()
        {
            if (animator == null || !hasSpeedParam || body == null)
            {
                return;
            }

            float animSpeed = CurrentState == GinyuState.Chasing ? Mathf.Abs(body.linearVelocity.x) : 0f;
            animator.SetFloat(speedParamHash, animSpeed);
        }

        private void OnDrawGizmosSelected()
        {
            // Raio de detecção (amarelo)
            Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.55f);
            Gizmos.DrawWireSphere(transform.position, detectionRange);

            // Alcance de ataque (vermelho)
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.85f);
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
