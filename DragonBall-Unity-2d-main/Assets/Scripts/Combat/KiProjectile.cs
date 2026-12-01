using System.Collections.Generic;
using UnityEngine;
using DragonBall.Core;

namespace DragonBall.Combat
{
    /// <summary>
    /// Projétil de energia 2D para Ki Blast ou feixe especial (Kamehameha).
    /// Controla direção, flip do sprite, colisão por LayerMask, anti-multi-hit e tempo de vida.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class KiProjectile : MonoBehaviour
    {
        [Header("Referências Visuais")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private bool spriteFacesRightByDefault = true;
        [SerializeField] private GameObject impactVfxPrefab;

        [Header("Camadas de Obstáculo")]
        [Tooltip("Camadas que destroem o projétil ao colidir (ex: Ground / paredes).")]
        [SerializeField] private LayerMask obstacleLayer;

        private Rigidbody2D body;
        private Collider2D projectileCollider;

        private GameObject owner;
        private LayerMask targetLayer;
        private float damage;
        private Vector2 knockbackForce;
        private float hitstunDuration;
        private float hitstopDuration;
        private float speed;
        private float lifetime;
        private bool isPiercing;
        private int direction = 1;
        private string attackName = "Ki Blast";
        private bool isInitialized;

        // Garante que um projétil perfurante não acerte o mesmo inimigo várias vezes no mesmo disparo
        private readonly HashSet<int> hitTargetIds = new HashSet<int>();

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            projectileCollider = GetComponent<Collider2D>();

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            // Configuração segura para projétil 2D sem queda por gravidade
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            projectileCollider.isTrigger = true;

            if (obstacleLayer.value == 0)
            {
                int groundLayerIndex = LayerMask.NameToLayer("Ground");
                if (groundLayerIndex != -1)
                {
                    obstacleLayer = 1 << groundLayerIndex;
                }
            }
        }

        /// <summary>
        /// Inicializa o projétil logo após ser instanciado pelo GokuCombatController.
        /// </summary>
        public void Initialize(
            GameObject projectileOwner,
            int facingDirection,
            AttackData attackData,
            LayerMask enemyLayerMask)
        {
            owner = projectileOwner;
            direction = facingDirection >= 0 ? 1 : -1;
            targetLayer = enemyLayerMask;

            damage = attackData.damage;
            knockbackForce = attackData.knockbackForce;
            hitstunDuration = attackData.hitstunDuration;
            hitstopDuration = attackData.hitstopDuration;
            speed = attackData.projectileSpeed;
            lifetime = attackData.projectileLifetime;
            isPiercing = attackData.projectilePiercing;
            attackName = attackData.attackName;

            hitTargetIds.Clear();
            ApplyVisualOrientation();

            body.linearVelocity = new Vector2(direction * speed, 0f);
            isInitialized = true;

            Destroy(gameObject, Mathf.Max(0.05f, lifetime));
        }

        private void ApplyVisualOrientation()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            spriteRenderer.flipX = spriteFacesRightByDefault
                ? direction < 0
                : direction > 0;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isInitialized || other == null)
            {
                return;
            }

            // Nunca acertar o próprio dono do projétil
            if (owner != null && (other.gameObject == owner || other.transform.IsChildOf(owner.transform)))
            {
                return;
            }

            int otherLayerBit = 1 << other.gameObject.layer;

            // Verifica se atingiu um alvo válido na LayerMask de inimigos
            if ((targetLayer.value & otherLayerBit) != 0)
            {
                TryDamageTarget(other);
                return;
            }

            // Destrói ao bater em chão ou parede (se não for feixe perfurante)
            if (!isPiercing && (obstacleLayer.value & otherLayerBit) != 0)
            {
                SpawnImpactVfx(other.ClosestPoint(transform.position));
                Destroy(gameObject);
            }
        }

        private void TryDamageTarget(Collider2D other)
        {
            IDamageable damageable = other.GetComponent<IDamageable>();
            if (damageable == null)
            {
                damageable = other.GetComponentInParent<IDamageable>();
            }

            if (damageable == null || !damageable.IsAlive)
            {
                return;
            }

            int targetId = damageable is Component comp
                ? comp.GetInstanceID()
                : other.GetInstanceID();

            if (!hitTargetIds.Add(targetId))
            {
                return;
            }

            Vector2 orientedKnockback = new Vector2(
                Mathf.Abs(knockbackForce.x) * direction,
                knockbackForce.y
            );

            Vector2 hitPoint = other.ClosestPoint(transform.position);
            DamageInfo info = new DamageInfo(
                damage,
                orientedKnockback,
                hitstunDuration,
                hitstopDuration,
                hitPoint,
                owner,
                attackName
            );

            if (damageable.TakeDamage(info))
            {
                HitstopController.RequestHitstop(hitstopDuration);
                CameraController2D.RequestShake(isPiercing ? 0.55f : 0.40f);
                SpawnImpactVfx(hitPoint);

                if (!isPiercing)
                {
                    Destroy(gameObject);
                }
            }
        }

        private void SpawnImpactVfx(Vector2 position)
        {
            if (impactVfxPrefab != null)
            {
                Instantiate(impactVfxPrefab, position, Quaternion.identity);
            }
            else
            {
                HitEffectSpawner.SpawnKiHit(position);
            }
        }
    }
}
