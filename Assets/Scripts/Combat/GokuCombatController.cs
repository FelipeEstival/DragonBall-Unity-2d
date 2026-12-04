using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using DragonBall.Core;
using DragonBall.Player;

namespace DragonBall.Combat
{
    /// <summary>
    /// Estados internos do módulo de combate para controlar Startup, Active Frames, Recovery e Especiais.
    /// </summary>
    public enum CombatPhase
    {
        Idle,
        Startup,
        Active,
        Recovery
    }

    /// <summary>
    /// Controlador modular de combate do Goku, totalmente desacoplado do GokuController.
    /// Gerencia:
    /// - Combo corpo a corpo de múltiplos hits com input buffering e reset automático;
    /// - Ataque aéreo (chute voador / air kick);
    /// - Ataques à distância (Ki Blast e Especial/Kamehameha) com custo de Ki e cooldown;
    /// - Hitbox via Physics2D.OverlapBox/OverlapCircle acionada por Animation Events;
    /// - Hitstop, knockback, travamento de direção/movimento e failsafes de segurança.
    /// </summary>
    [RequireComponent(typeof(GokuController))]
    [RequireComponent(typeof(KiSystem))]
    [RequireComponent(typeof(HitstopController))]
    public class GokuCombatController : MonoBehaviour
    {
        [Header("Referências do Personagem")]
        [SerializeField] private GokuController gokuController;
        [SerializeField] private KiSystem kiSystem;
        [SerializeField] private HitstopController hitstopController;
        [FormerlySerializedAs("fighterHealth")]
        [SerializeField] private HealthSystem healthSystem;

        [Header("Pontos de Origem (Filhos do Goku)")]
        [Tooltip("Ponto base de origem da Hitbox corpo a corpo (espelhado automaticamente em X).")]
        [SerializeField] private Transform attackPoint;

        [Tooltip("Ponto de saída dos projéteis de Ki Blast e Kamehameha (espelhado automaticamente em X).")]
        [SerializeField] private Transform firePoint;

        [Header("Golpes Configuráveis (ScriptableObjects)")]
        [Tooltip("Sequência de golpes do combo terrestre (ex: Hit 1 Soco Jab -> Hit 2 Cruzado -> Hit 3 Chute Finalizador).")]
        [SerializeField] private AttackData[] groundComboAttacks;

        [Tooltip("Golpe executado quando o jogador ataca no ar (ex: Chute Aéreo).")]
        [SerializeField] private AttackData airAttack;

        [Tooltip("Ataque à distância rápido (ex: Ki Blast - tecla K / X).")]
        [SerializeField] private AttackData kiBlastAttack;

        [Tooltip("Ataque especial poderoso (ex: Kamehameha - tecla I / C).")]
        [SerializeField] private AttackData specialAttack;

        [Header("Combo, Buffer e Física de Golpe")]
        [Tooltip("Tempo em segundos que um clique de ataque fica guardado no buffer para encadear o próximo golpe.")]
        [SerializeField, Min(0.05f)] private float attackBufferTime = 0.26f;

        [Tooltip("Tempo sem atacar após o fim de um golpe antes de resetar o combo para o Hit 1.")]
        [SerializeField, Min(0.1f)] private float comboResetTime = 0.75f;

        [Tooltip("Desaceleração horizontal suave aplicada durante o avanço (lunge) de golpes corpo a corpo.")]
        [SerializeField, Min(0f)] private float attackLungeDeceleration = 32f;

        [Header("Detecção de Alvos (Hitbox)")]
        [Tooltip("Camada dos inimigos/alvos que podem receber dano.")]
        [SerializeField] private LayerMask enemyLayer;

        [Tooltip("Efeito visual opcional instanciado no ponto de impacto de golpes corpo a corpo.")]
        [SerializeField] private GameObject meleeHitVfxPrefab;

        [Header("Failsafe (Testes sem Animation Events)")]
        [Tooltip("Ativa disparo de projétil, janela de combo e fim de ataque por tempo caso os Animation Events ainda não estejam nos clips.")]
        [SerializeField] private bool enableFallbackTimers = true;

        [Header("Parâmetros do Animator")]
        [SerializeField] private string isAttackingParam = "IsAttacking";
        [SerializeField] private string comboStepParam = "ComboStep";

        private IFighterInput inputSource;
        private Animator animator;
        private Hurtbox2D[] childHurtboxes;
        private readonly HashSet<int> availableAnimatorParams = new HashSet<int>();
        private int isAttackingParamHash;
        private int comboStepParamHash;
        private int attackTriggerHash;
        private int airAttackTriggerHash;
        private int kiBlastTriggerHash;
        private int specialTriggerHash;

        // Posições locais iniciais para espelhar AttackPoint e FirePoint sem escalar o transform do Goku
        private Vector3 initialAttackPointLocalPos;
        private Vector3 initialFirePointLocalPos;

        // Estado do combate e combo
        private CombatPhase currentPhase = CombatPhase.Idle;
        private AttackData activeAttack;
        private int currentComboIndex;
        private float attackElapsedTimer;
        private float attackBufferTimer;
        private float comboResetTimer;
        private bool comboWindowOpen;
        private bool isHitboxActive;
        private bool projectileSpawnedThisAttack;
        private bool lockedByHitstun;

        // Cooldown individual por AttackData
        private readonly Dictionary<AttackData, float> cooldownEndTimes = new Dictionary<AttackData, float>();

        // Evita acertar o mesmo inimigo mais de uma vez no mesmo golpe + buffer sem alocação de memória (zero GC)
        private readonly HashSet<int> hitTargetsThisSwing = new HashSet<int>();
        private readonly Collider2D[] overlapResults = new Collider2D[16];
        private ContactFilter2D enemyContactFilter;

        public CombatPhase CurrentPhase => currentPhase;
        public bool IsAttacking => activeAttack != null;
        public AttackData ActiveAttack => activeAttack;

        public event Action<AttackData> OnAttackStarted;
        public event Action<AttackData, Vector2> OnMeleeHitConnected;
        public event Action<AttackData> OnAttackEnded;

        private void Awake()
        {
            if (gokuController == null)
            {
                gokuController = GetComponent<GokuController>();
            }

            if (kiSystem == null)
            {
                kiSystem = GetComponent<KiSystem>();
            }

            if (hitstopController == null)
            {
                hitstopController = GetComponent<HitstopController>();
            }

            if (healthSystem == null)
            {
                healthSystem = GetComponent<HealthSystem>();
            }

            if (attackPoint == null)
            {
                attackPoint = transform.Find("AttackPoint");
                if (attackPoint == null)
                {
                    GameObject ap = new GameObject("AttackPoint");
                    ap.transform.SetParent(transform);
                    ap.transform.localPosition = new Vector3(0.65f, 1.0f, 0f);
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
            childHurtboxes = GetComponentsInChildren<Hurtbox2D>(includeInactive: true);

            // Resolve automaticamente a Layer 'Enemy' se não tiver sido configurada no Inspector
            if (enemyLayer.value == 0)
            {
                int resolvedEnemyLayer = LayerMask.NameToLayer("Enemy");
                if (resolvedEnemyLayer != -1)
                {
                    enemyLayer = 1 << resolvedEnemyLayer;
                }
                else
                {
                    Debug.LogWarning("[GokuCombatController] Layer 'Enemy' não encontrada. Configure Enemy Layer no Inspector.", this);
                }
            }

            ConfigureContactFilter();
        }

        private void OnEnable()
        {
            if (gokuController != null)
            {
                gokuController.OnFacingChanged += HandleFacingChanged;
            }

            if (healthSystem != null)
            {
                healthSystem.OnDamaged += HandleSelfDamaged;
                healthSystem.OnDeath += HandleSelfDied;
            }
        }

        private void Start()
        {
            inputSource = gokuController != null ? gokuController.InputSource : GetComponent<IFighterInput>();
            animator = gokuController != null ? gokuController.Animator : GetComponentInChildren<Animator>();

            CacheAnimatorParameters();
            UpdateActionPointsOrientation(gokuController != null ? gokuController.FacingDirection : 1);
        }

        private void OnDisable()
        {
            if (gokuController != null)
            {
                gokuController.OnFacingChanged -= HandleFacingChanged;
            }

            if (healthSystem != null)
            {
                healthSystem.OnDamaged -= HandleSelfDamaged;
                healthSystem.OnDeath -= HandleSelfDied;
            }

            ForceCancelAttack();
            lockedByHitstun = false;
        }

        private void Update()
        {
            if (healthSystem != null)
            {
                if (!healthSystem.IsAlive)
                {
                    return;
                }

                if (healthSystem.IsInHitstun)
                {
                    if (!lockedByHitstun)
                    {
                        lockedByHitstun = true;
                        ForceCancelAttack();
                        if (gokuController != null)
                        {
                            gokuController.SetMovementLocked(true, stopHorizontalVelocity: false);
                            gokuController.SetState(FighterState.HitStun);
                        }
                    }
                    return;
                }
                else if (lockedByHitstun)
                {
                    lockedByHitstun = false;
                    if (gokuController != null)
                    {
                        gokuController.SetMovementLocked(false, stopHorizontalVelocity: false);
                    }
                }
            }

            if (gokuController != null && gokuController.IsExternallyLocked)
            {
                return;
            }

            if (inputSource == null)
            {
                inputSource = gokuController != null ? gokuController.InputSource : GetComponent<IFighterInput>();
                if (inputSource == null)
                {
                    return;
                }
            }

            ReadCombatInputs();
            UpdateTimers();
            ProcessBufferedCombo();
        }

        private void FixedUpdate()
        {
            if (!IsAttacking)
            {
                return;
            }

            // Durante golpes corpo a corpo travados, desacelera suavemente o avanço (lunge) para não deslizar no chão
            if (activeAttack.lockMovement && gokuController != null && gokuController.Body != null)
            {
                Rigidbody2D body = gokuController.Body;
                float dampedX = Mathf.MoveTowards(body.linearVelocity.x, 0f, attackLungeDeceleration * Time.fixedDeltaTime);
                body.linearVelocity = new Vector2(dampedX, body.linearVelocity.y);
            }

            // Detecta colisões apenas enquanto os Active Frames estiverem abertos pelo Animation Event
            if (isHitboxActive)
            {
                PerformMeleeHitDetection();
            }
        }

        private void ReadCombatInputs()
        {
            // 1. Ataque Especial (Kamehameha) — prioridade máxima se estiver livre
            if (inputSource.SpecialAttackPressed && !IsAttacking)
            {
                if (TryStartAttack(specialAttack))
                {
                    currentComboIndex = 0;
                    comboResetTimer = 0f;
                    return;
                }
            }

            // 2. Ki Blast rápido — só dispara se não estiver no meio de outro golpe
            if (inputSource.KiBlastPressed && !IsAttacking)
            {
                if (TryStartAttack(kiBlastAttack))
                {
                    currentComboIndex = 0;
                    comboResetTimer = 0f;
                    return;
                }
            }

            // 3. Ataque Corpo a Corpo (Combo terrestre ou Chute Aéreo)
            if (inputSource.AttackPressed)
            {
                // Se estiver livre, executa imediatamente
                if (!IsAttacking)
                {
                    ExecuteMeleeAttack();
                }
                // Se já estiver em um golpe melee terrestre, guarda o clique no buffer para encadear o combo
                else if (activeAttack.category == AttackCategory.MeleeGround)
                {
                    attackBufferTimer = attackBufferTime;
                }
            }
        }

        private void UpdateTimers()
        {
            if (attackBufferTimer > 0f)
            {
                attackBufferTimer -= Time.deltaTime;
            }

            if (!IsAttacking)
            {
                if (comboResetTimer > 0f)
                {
                    comboResetTimer -= Time.deltaTime;
                    if (comboResetTimer <= 0f)
                    {
                        ResetCombo();
                    }
                }
                return;
            }

            attackElapsedTimer += Time.deltaTime;

            if (enableFallbackTimers)
            {
                // Fallback para ataques à distância caso AnimEvent_SpawnProjectile ainda não esteja no clip
                bool isRanged = activeAttack.category == AttackCategory.KiBlast ||
                                activeAttack.category == AttackCategory.SpecialBeam;
                if (isRanged && !projectileSpawnedThisAttack && attackElapsedTimer >= activeAttack.totalDuration * 0.45f)
                {
                    AnimEvent_SpawnProjectile();
                }

                // Abre a janela de combo automaticamente caso AnimEvent_OpenComboWindow ainda não esteja no clip
                if (!comboWindowOpen &&
                    activeAttack.category == AttackCategory.MeleeGround &&
                    attackElapsedTimer >= activeAttack.totalDuration * activeAttack.fallbackComboWindowNormalized)
                {
                    comboWindowOpen = true;
                }

                // Failsafe de segurança: garante que Goku nunca fique travado se faltar AnimEvent_EndAttack no clip
                if (attackElapsedTimer >= activeAttack.totalDuration)
                {
                    FinishCurrentAttack();
                }
            }
        }

        private void ProcessBufferedCombo()
        {
            if (!IsAttacking || !comboWindowOpen || attackBufferTimer <= 0f)
            {
                return;
            }

            // Impede encadear combo se o jogador deixou o chão ou não há próximo golpe terrestre
            if (activeAttack.category != AttackCategory.MeleeGround || !gokuController.IsGrounded)
            {
                return;
            }

            if (groundComboAttacks == null || groundComboAttacks.Length <= 1)
            {
                return;
            }

            // O golpe finalizador (último do combo) deve concluir sua recuperação antes de iniciar novo combo
            int nextIndex = currentComboIndex + 1;
            if (nextIndex >= groundComboAttacks.Length)
            {
                return;
            }

            attackBufferTimer = 0f;
            int previousIndex = currentComboIndex;
            currentComboIndex = nextIndex;

            if (!TryStartAttack(groundComboAttacks[currentComboIndex], isComboChain: true))
            {
                currentComboIndex = previousIndex;
            }
        }

        private void ExecuteMeleeAttack()
        {
            // Se estiver no ar, executa o chute aéreo (Air Kick)
            if (gokuController != null && !gokuController.IsGrounded)
            {
                if (airAttack != null)
                {
                    TryStartAttack(airAttack);
                }
                return;
            }

            // No chão, executa o golpe atual da cadeia de combo
            if (groundComboAttacks == null || groundComboAttacks.Length == 0)
            {
                Debug.LogWarning("[GokuCombatController] Nenhum AttackData configurado em 'Ground Combo Attacks'.", this);
                return;
            }

            if (currentComboIndex >= groundComboAttacks.Length)
            {
                currentComboIndex = 0;
            }

            if (TryStartAttack(groundComboAttacks[currentComboIndex]))
            {
                // Se for o último hit do combo, já prepara para voltar ao Hit 1 após terminar
                if (currentComboIndex >= groundComboAttacks.Length - 1)
                {
                    comboResetTimer = 0f;
                }
            }
        }

        private bool TryStartAttack(AttackData attack, bool isComboChain = false)
        {
            if (attack == null)
            {
                return false;
            }

            // Verifica cooldown individual do golpe
            if (IsOnCooldown(attack))
            {
                return false;
            }

            // Verifica e consome Ki antes de iniciar o golpe
            if (attack.kiCost > 0f)
            {
                if (kiSystem == null)
                {
                    Debug.LogWarning("[GokuCombatController] Ataque exige Ki, mas KiSystem não está atribuído.", this);
                    return false;
                }

                if (!kiSystem.TryConsumeKi(attack.kiCost))
                {
                    return false;
                }
            }

            // Permite escolher direção no início de um golpe novo (mas NUNCA no meio de um golpe em andamento)
            if (!isComboChain && inputSource != null && Mathf.Abs(inputSource.MoveX) > 0.1f && gokuController != null)
            {
                gokuController.FaceDirection(inputSource.MoveX);
            }

            activeAttack = attack;
            currentPhase = CombatPhase.Startup;
            attackElapsedTimer = 0f;
            attackBufferTimer = 0f;
            comboWindowOpen = false;
            isHitboxActive = false;
            projectileSpawnedThisAttack = false;
            hitTargetsThisSwing.Clear();

            if (attack.cooldown > 0f)
            {
                cooldownEndTimes[attack] = Time.time + attack.cooldown;
            }

            // Trava movimentação e virada durante o golpe
            if (gokuController != null)
            {
                gokuController.SetState(FighterState.Attacking);

                if (attack.lockMovement)
                {
                    gokuController.SetMovementLocked(true, stopHorizontalVelocity: true);
                }

                if (attack.suspendGravity)
                {
                    gokuController.SetGravitySuspended(true, stopVerticalVelocity: true);
                }

                // Aplica leve avanço para frente em golpes melee para dar peso/alcance ao combo
                if (attack.forwardLungeSpeed > 0f && gokuController.Body != null)
                {
                    gokuController.Body.linearVelocity = new Vector2(
                        gokuController.FacingDirection * attack.forwardLungeSpeed,
                        gokuController.Body.linearVelocity.y
                    );
                }
            }

            TriggerAttackAnimation(attack);
            OnAttackStarted?.Invoke(attack);
            return true;
        }

        private void FinishCurrentAttack()
        {
            if (activeAttack == null)
            {
                return;
            }

            AttackData finishedAttack = activeAttack;
            bool wasGroundMelee = finishedAttack.category == AttackCategory.MeleeGround;
            bool wasLastComboHit = groundComboAttacks != null &&
                                   groundComboAttacks.Length > 0 &&
                                   currentComboIndex >= groundComboAttacks.Length - 1;

            activeAttack = null;
            currentPhase = CombatPhase.Idle;
            isHitboxActive = false;
            comboWindowOpen = false;
            attackElapsedTimer = 0f;
            hitTargetsThisSwing.Clear();

            if (gokuController != null)
            {
                gokuController.SetGravitySuspended(false, stopVerticalVelocity: false);
                gokuController.SetMovementLocked(false, stopHorizontalVelocity: false);
            }

            if (animator != null && availableAnimatorParams.Contains(isAttackingParamHash))
            {
                animator.SetBool(isAttackingParamHash, false);
            }
            ResetAttackTriggers();

            // Avança o índice para o próximo clique dentro da janela de reset ou reseta após o golpe finalizador
            if (wasGroundMelee && !wasLastComboHit)
            {
                currentComboIndex++;
                comboResetTimer = comboResetTime;
            }
            else
            {
                ResetCombo();
            }

            OnAttackEnded?.Invoke(finishedAttack);
        }

        /// <summary>
        /// Cancela imediatamente qualquer golpe em execução (ex: quando Goku sofre dano/HitStun ou morre).
        /// </summary>
        public void ForceCancelAttack()
        {
            if (activeAttack == null && currentPhase == CombatPhase.Idle)
            {
                return;
            }

            activeAttack = null;
            currentPhase = CombatPhase.Idle;
            isHitboxActive = false;
            comboWindowOpen = false;
            attackBufferTimer = 0f;
            attackElapsedTimer = 0f;
            hitTargetsThisSwing.Clear();
            ResetCombo();

            if (gokuController != null)
            {
                gokuController.SetGravitySuspended(false, stopVerticalVelocity: false);
                gokuController.SetMovementLocked(false, stopHorizontalVelocity: false);
            }

            if (animator != null && availableAnimatorParams.Contains(isAttackingParamHash))
            {
                animator.SetBool(isAttackingParamHash, false);
            }
            ResetAttackTriggers();
        }

        private void ResetCombo()
        {
            currentComboIndex = 0;
            comboResetTimer = 0f;

            if (animator != null && availableAnimatorParams.Contains(comboStepParamHash))
            {
                animator.SetInteger(comboStepParamHash, 0);
            }
        }

        #region Animation Events (Chamados pelos Animation Clips na Unity)

        /// <summary>
        /// Animation Event: ativa a hitbox de dano no início dos frames ativos do golpe.
        /// </summary>
        public void AnimEvent_EnableHitbox()
        {
            if (!IsAttacking)
            {
                return;
            }

            currentPhase = CombatPhase.Active;
            isHitboxActive = true;
            PerformMeleeHitDetection();
        }

        /// <summary>
        /// Animation Event: desativa a hitbox ao entrar nos frames de recuperação do golpe.
        /// </summary>
        public void AnimEvent_DisableHitbox()
        {
            isHitboxActive = false;
            if (IsAttacking)
            {
                currentPhase = CombatPhase.Recovery;
            }
        }

        /// <summary>
        /// Animation Event: executa uma verificação instantânea de dano em 1 único frame (alternativa para golpes muito rápidos).
        /// </summary>
        public void AnimEvent_TriggerHitOnce()
        {
            if (!IsAttacking)
            {
                return;
            }

            currentPhase = CombatPhase.Active;
            PerformMeleeHitDetection();
            if (IsAttacking)
            {
                currentPhase = CombatPhase.Recovery;
            }
        }

        /// <summary>
        /// Animation Event: abre a janela que permite consumir o Input Buffer para encadear o próximo golpe do combo.
        /// </summary>
        public void AnimEvent_OpenComboWindow()
        {
            if (!IsAttacking)
            {
                return;
            }

            comboWindowOpen = true;
        }

        /// <summary>
        /// Animation Event: instancia o projétil (Ki Blast ou Kamehameha) no frame exato em que Goku dispara.
        /// </summary>
        public void AnimEvent_SpawnProjectile()
        {
            if (!IsAttacking || projectileSpawnedThisAttack)
            {
                return;
            }

            if (activeAttack.projectilePrefab == null)
            {
                Debug.LogWarning($"[GokuCombatController] O ataque '{activeAttack.attackName}' não tem Projectile Prefab atribuído.", this);
                return;
            }

            projectileSpawnedThisAttack = true;
            currentPhase = CombatPhase.Active;

            int facing = gokuController != null ? gokuController.FacingDirection : 1;
            Vector2 basePos = firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;
            Vector2 spawnPos = basePos + new Vector2(
                activeAttack.projectileSpawnOffset.x * facing,
                activeAttack.projectileSpawnOffset.y
            );

            KiProjectile projectile = Instantiate(activeAttack.projectilePrefab, spawnPos, Quaternion.identity);
            projectile.Initialize(gameObject, facing, activeAttack, enemyLayer);
        }

        /// <summary>
        /// Animation Event: encerra o golpe no último frame da animação e devolve o controle ao jogador.
        /// </summary>
        public void AnimEvent_EndAttack()
        {
            FinishCurrentAttack();
        }

        #endregion

        private void PerformMeleeHitDetection()
        {
            // Guarda referência local: se TakeDamage matar o inimigo e cancelar o ataque, evita NullReferenceException
            AttackData attack = activeAttack;
            if (attack == null)
            {
                return;
            }

            int facing = gokuController != null ? gokuController.FacingDirection : 1;
            Vector2 hitboxCenter = GetWorldHitboxCenter(attack, facing);
            int hitCount;

            if (attack.hitboxShape == HitboxShape.Circle)
            {
                hitCount = Physics2D.OverlapCircle(
                    hitboxCenter,
                    attack.hitboxRadius,
                    enemyContactFilter,
                    overlapResults
                );
            }
            else
            {
                hitCount = Physics2D.OverlapBox(
                    hitboxCenter,
                    attack.hitboxSize,
                    0f,
                    enemyContactFilter,
                    overlapResults
                );
            }

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hitCollider = overlapResults[i];
                if (hitCollider == null)
                {
                    continue;
                }

                // Ignora o próprio Goku e suas hurtboxes filhas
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

                // Garante apenas 1 hit por alvo durante os frames ativos deste golpe
                if (!hitTargetsThisSwing.Add(targetId))
                {
                    continue;
                }

                Vector2 orientedKnockback = new Vector2(
                    Mathf.Abs(attack.knockbackForce.x) * facing,
                    attack.knockbackForce.y
                );

                Vector2 hitPoint = hitCollider.ClosestPoint(hitboxCenter);
                DamageInfo info = new DamageInfo(
                    attack.damage,
                    orientedKnockback,
                    attack.hitstunDuration,
                    attack.hitstopDuration,
                    hitPoint,
                    gameObject,
                    attack.attackName
                );

                if (damageable.TakeDamage(info))
                {
                    // Recupera Ki ao acertar golpe corpo a corpo
                    if (kiSystem != null && attack.kiGainOnHit > 0f)
                    {
                        kiSystem.AddKi(attack.kiGainOnHit);
                    }

                    // Aplica pausa de impacto (hitstop)
                    if (hitstopController != null)
                    {
                        hitstopController.TriggerHitstop(attack.hitstopDuration);
                    }
                    else
                    {
                        HitstopController.RequestHitstop(attack.hitstopDuration);
                    }

                    // Screen Shake proporcional à força do golpe (leve para jab, médio para cruzado/chute aéreo, forte para finalizador)
                    bool isHeavyHit = attack.damage >= 15f
                        || (groundComboAttacks != null && groundComboAttacks.Length > 1 && currentComboIndex >= groundComboAttacks.Length - 1);
                    float shakeTrauma = isHeavyHit ? 0.50f : (attack.damage >= 10f ? 0.30f : 0.22f);
                    CameraController2D.RequestShake(shakeTrauma);

                    if (meleeHitVfxPrefab != null)
                    {
                        Instantiate(meleeHitVfxPrefab, hitPoint, Quaternion.identity);
                    }
                    else
                    {
                        HitEffectSpawner.SpawnMeleeHit(hitPoint, isHeavyHit);
                    }

                    OnMeleeHitConnected?.Invoke(attack, hitPoint);

                    // Se o golpe finalizou a luta e cancelou o ataque ativo, encerra o ciclo
                    if (activeAttack == null)
                    {
                        break;
                    }
                }
            }
        }

        private Vector2 GetWorldHitboxCenter(AttackData attack, int facing)
        {
            Vector2 origin = attackPoint != null ? (Vector2)attackPoint.position : (Vector2)transform.position;
            return origin + new Vector2(attack.hitboxOffset.x * facing, attack.hitboxOffset.y);
        }

        private void HandleFacingChanged(int newFacingDirection)
        {
            UpdateActionPointsOrientation(newFacingDirection);
        }

        private void UpdateActionPointsOrientation(int facingDirection)
        {
            int dir = facingDirection >= 0 ? 1 : -1;

            if (attackPoint != null)
            {
                attackPoint.localPosition = new Vector3(
                    Mathf.Abs(initialAttackPointLocalPos.x) * dir,
                    initialAttackPointLocalPos.y,
                    initialAttackPointLocalPos.z
                );
            }

            if (firePoint != null)
            {
                firePoint.localPosition = new Vector3(
                    Mathf.Abs(initialFirePointLocalPos.x) * dir,
                    initialFirePointLocalPos.y,
                    initialFirePointLocalPos.z
                );
            }
        }

        private void HandleSelfDamaged(DamageInfo _)
        {
            // Se Goku tomar dano no meio de um ataque, interrompe o ataque imediatamente
            ForceCancelAttack();
            if (gokuController != null)
            {
                if (healthSystem != null && healthSystem.IsInHitstun)
                {
                    lockedByHitstun = true;
                    gokuController.SetMovementLocked(true, stopHorizontalVelocity: false);
                }
                gokuController.SetState(FighterState.HitStun);
            }
        }

        private void HandleSelfDied()
        {
            ForceCancelAttack();
            if (gokuController != null)
            {
                gokuController.SetExternalLock(true, stopHorizontalVelocity: true);
                gokuController.SetState(FighterState.Dead);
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

        private bool IsOnCooldown(AttackData attack)
        {
            return cooldownEndTimes.TryGetValue(attack, out float readyTime) && Time.time < readyTime;
        }

        private void ConfigureContactFilter()
        {
            enemyContactFilter = new ContactFilter2D
            {
                useTriggers = true
            };
            enemyContactFilter.SetLayerMask(enemyLayer);
        }

        private void CacheAnimatorParameters()
        {
            availableAnimatorParams.Clear();
            isAttackingParamHash = Animator.StringToHash(isAttackingParam);
            comboStepParamHash = Animator.StringToHash(comboStepParam);
            attackTriggerHash = Animator.StringToHash("Attack");
            airAttackTriggerHash = Animator.StringToHash("AirAttack");
            kiBlastTriggerHash = Animator.StringToHash("KiBlast");
            specialTriggerHash = Animator.StringToHash("Special");

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                availableAnimatorParams.Add(param.nameHash);
            }
        }

        private void ResetAttackTriggers()
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            if (availableAnimatorParams.Contains(attackTriggerHash)) animator.ResetTrigger(attackTriggerHash);
            if (availableAnimatorParams.Contains(airAttackTriggerHash)) animator.ResetTrigger(airAttackTriggerHash);
            if (availableAnimatorParams.Contains(kiBlastTriggerHash)) animator.ResetTrigger(kiBlastTriggerHash);
            if (availableAnimatorParams.Contains(specialTriggerHash)) animator.ResetTrigger(specialTriggerHash);
        }

        private void TriggerAttackAnimation(AttackData attack)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            if (availableAnimatorParams.Count == 0 && animator.parameterCount > 0)
            {
                CacheAnimatorParameters();
            }

            if (availableAnimatorParams.Contains(isAttackingParamHash))
            {
                animator.SetBool(isAttackingParamHash, true);
            }

            if (attack.category == AttackCategory.MeleeGround &&
                availableAnimatorParams.Contains(comboStepParamHash))
            {
                animator.SetInteger(comboStepParamHash, currentComboIndex + 1);
            }

            if (!string.IsNullOrEmpty(attack.animatorTrigger))
            {
                int triggerHash = Animator.StringToHash(attack.animatorTrigger);
                if (availableAnimatorParams.Contains(triggerHash))
                {
                    animator.SetTrigger(triggerHash);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(attack.animatorStateName))
            {
                animator.Play(attack.animatorStateName, 0, 0f);
            }
        }

        private void OnValidate()
        {
            ConfigureContactFilter();
        }

        private void OnDrawGizmosSelected()
        {
            int facing = Application.isPlaying && gokuController != null ? gokuController.FacingDirection : 1;

            // Desenha preview da hitbox do ataque ativo ou do primeiro golpe do combo
            AttackData previewAttack = activeAttack != null
                ? activeAttack
                : (groundComboAttacks != null && groundComboAttacks.Length > 0 ? groundComboAttacks[0] : null);

            if (previewAttack != null)
            {
                Gizmos.color = isHitboxActive
                    ? new Color(1f, 0.15f, 0.15f, 0.9f)
                    : new Color(1f, 0.85f, 0.15f, 0.7f);

                Vector2 center = GetWorldHitboxCenter(previewAttack, facing);
                if (previewAttack.hitboxShape == HitboxShape.Circle)
                {
                    Gizmos.DrawWireSphere(center, previewAttack.hitboxRadius);
                }
                else
                {
                    Gizmos.DrawWireCube(center, previewAttack.hitboxSize);
                }
            }

            if (firePoint != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(firePoint.position, 0.14f);
            }
        }
    }
}