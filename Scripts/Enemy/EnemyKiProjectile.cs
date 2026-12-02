using UnityEngine;
using DragonBall.Combat;
using DragonBall.Core;

namespace DragonBall.Enemy
{
    /// <summary>
    /// Projectile fired by 2D enemies (e.g., Ginyu Ki Blast).
    /// Handles linear flight, target hit detection via IDamageable, knockback, hitstop,
    /// screen shake, obstacle impact, and lifetime cleanup.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class EnemyKiProjectile : MonoBehaviour
    {
        [Header("Default Stats (Overridden by EnemyCombat on Spawn)")]
        [SerializeField, Min(0.5f)] private float speed = 13f;
        [SerializeField, Min(0f)] private float damage = 10f;
        [SerializeField] private Vector2 knockbackForce = new Vector2(4.5f, 1.5f);
        [SerializeField, Min(0f)] private float hitstunDuration = 0.2f;
        [SerializeField, Range(0f, 0.2f)] private float hitstopDuration = 0.035f;
        [SerializeField, Range(0f, 1f)] private float hitScreenShakeTrauma = 0.24f;
        [SerializeField, Min(0.1f)] private float maxLifetime = 3.5f;
        [SerializeField] private string attackName = "Ginyu Ki Blast";

        [Header("Collision & Visuals")]
        [SerializeField] private LayerMask targetLayer;
        [SerializeField] private LayerMask obstacleLayer;
        [SerializeField] private bool rotateToVelocity = true;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private GameObject hitVfxPrefab;

        private Rigidbody2D body;
        private Collider2D projectileCollider;
        private GameObject owner;
        private Vector2 travelDirection = Vector2.left;
        private float lifeTimer;
        private bool isInitialized;
        private bool hasImpacted;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            projectileCollider = GetComponent<Collider2D>();

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (body != null)
            {
                body.gravityScale = 0f;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            }

            if (projectileCollider != null)
            {
                projectileCollider.isTrigger = true;
            }

            ResolveDefaultLayers();
        }

        private void Start()
        {
            if (!isInitialized)
            {
                ApplyVelocityAndOrientation();
            }
        }

        private void Update()
        {
            lifeTimer += Time.deltaTime;
            if (lifeTimer >= maxLifetime)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Configures the projectile immediately after instantiation by EnemyCombat.
        /// </summary>
        public void Initialize(
            Vector2 direction,
            float projectileSpeed,
            float projectileDamage,
            Vector2 knockback,
            float hitstun,
            float hitstop,
            float screenShake,
            float lifetime,
            LayerMask playerLayerMask,
            LayerMask groundObstacleLayerMask,
            GameObject shooter,
            string moveName)
        {
            travelDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            speed = Mathf.Max(0.5f, projectileSpeed);
            damage = Mathf.Max(0f, projectileDamage);
            knockbackForce = knockback;
            hitstunDuration = Mathf.Max(0f, hitstun);
            hitstopDuration = Mathf.Clamp(hitstop, 0f, 0.2f);
            hitScreenShakeTrauma = Mathf.Clamp01(screenShake);
            maxLifetime = Mathf.Max(0.1f, lifetime);
            owner = shooter;

            if (!string.IsNullOrEmpty(moveName))
            {
                attackName = moveName;
            }

            if (playerLayerMask.value != 0)
            {
                targetLayer = playerLayerMask;
            }

            if (groundObstacleLayerMask.value != 0)
            {
                obstacleLayer = groundObstacleLayerMask;
            }

            lifeTimer = 0f;
            hasImpacted = false;
            isInitialized = true;

            ApplyVelocityAndOrientation();
        }

        private void ApplyVelocityAndOrientation()
        {
            if (body != null)
            {
                body.linearVelocity = travelDirection * speed;
            }

            if (rotateToVelocity)
            {
                float angle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
            else if (spriteRenderer != null)
            {
                spriteRenderer.flipX = travelDirection.x < 0f;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (hasImpacted || other == null)
            {
                return;
            }

            if (owner != null && (other.gameObject == owner || other.transform.IsChildOf(owner.transform)))
            {
                return;
            }

            int otherLayerBit = 1 << other.gameObject.layer;

            // 1. Check hit against Player
            if ((targetLayer.value & otherLayerBit) != 0)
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

                hasImpacted = true;

                float knockDirX = Mathf.Abs(travelDirection.x) > 0.05f ? Mathf.Sign(travelDirection.x) : 1f;
                Vector2 orientedKnockback = new Vector2(
                    Mathf.Abs(knockbackForce.x) * knockDirX,
                    knockbackForce.y
                );

                Vector2 hitPoint = other.ClosestPoint(transform.position);
                DamageInfo info = new DamageInfo(
                    damage,
                    orientedKnockback,
                    hitstunDuration,
                    hitstopDuration,
                    hitPoint,
                    owner != null ? owner : gameObject,
                    attackName
                );

                if (damageable.TakeDamage(info))
                {
                    HitstopController.RequestHitstop(hitstopDuration);
                    CameraController2D.RequestShake(hitScreenShakeTrauma);
                    SpawnImpactEffect(hitPoint);
                }

                Destroy(gameObject);
                return;
            }

            // 2. Check impact against solid Ground/Walls (ignore non-solid trigger zones)
            if (!other.isTrigger && (obstacleLayer.value & otherLayerBit) != 0)
            {
                hasImpacted = true;
                Vector2 impactPoint = other.ClosestPoint(transform.position);
                SpawnImpactEffect(impactPoint);
                Destroy(gameObject);
            }
        }

        private void SpawnImpactEffect(Vector2 position)
        {
            if (hitVfxPrefab != null)
            {
                Instantiate(hitVfxPrefab, position, Quaternion.identity);
            }
            else
            {
                HitEffectSpawner.SpawnMeleeHit(position, isHeavy: false);
            }
        }

        private void ResolveDefaultLayers()
        {
            if (targetLayer.value == 0)
            {
                int resolvedPlayer = LayerMask.NameToLayer("Player");
                if (resolvedPlayer != -1)
                {
                    targetLayer = 1 << resolvedPlayer;
                }
            }

            if (obstacleLayer.value == 0)
            {
                int resolvedGround = LayerMask.NameToLayer("Ground");
                if (resolvedGround != -1)
                {
                    obstacleLayer = 1 << resolvedGround;
                }
            }
        }
    }
}