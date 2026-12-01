using UnityEngine;

namespace DragonBall.Combat
{
    /// <summary>
    /// Hurtbox 2D dedicada (Collider2D Trigger) que pode ser colocada em um GameObject filho do lutador/inimigo.
    /// Encaminha qualquer dano recebido para o IDamageable pai, permitindo multiplicadores (ex: defesa ou ponto fraco).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Hurtbox2D : MonoBehaviour, IDamageable
    {
        [Tooltip("Multiplicador de dano desta Hurtbox (ex: 1.0 normal, 0.25 defendendo, 1.5 crítico).")]
        [SerializeField, Min(0f)] private float damageMultiplier = 1f;

        [Tooltip("Referência opcional; se vazia, busca automaticamente o IDamageable no objeto pai.")]
        [SerializeField] private MonoBehaviour targetDamageableBehaviour;

        private IDamageable parentDamageable;

        public bool IsAlive => parentDamageable != null && parentDamageable.IsAlive;

        private void Awake()
        {
            Collider2D col = GetComponent<Collider2D>();
            col.isTrigger = true;

            if (targetDamageableBehaviour is IDamageable explicitTarget)
            {
                parentDamageable = explicitTarget;
            }
            else
            {
                // Busca no pai ignorando a própria Hurtbox2D
                Transform current = transform.parent;
                while (current != null && parentDamageable == null)
                {
                    parentDamageable = current.GetComponent<IDamageable>();
                    current = current.parent;
                }
            }

            if (parentDamageable == null)
            {
                Debug.LogWarning("[Hurtbox2D] Nenhum IDamageable encontrado nos pais deste objeto.", this);
            }
        }

        public void SetDamageMultiplier(float multiplier)
        {
            damageMultiplier = Mathf.Max(0f, multiplier);
        }

        public bool TakeDamage(DamageInfo damageInfo)
        {
            if (parentDamageable == null || !parentDamageable.IsAlive)
            {
                return false;
            }

            DamageInfo scaledInfo = new DamageInfo(
                damageInfo.Damage * damageMultiplier,
                damageInfo.Knockback,
                damageInfo.HitstunDuration,
                damageInfo.HitstopDuration,
                damageInfo.HitPoint,
                damageInfo.Source,
                damageInfo.AttackName
            );

            return parentDamageable.TakeDamage(scaledInfo);
        }
    }
}
