using UnityEngine;

namespace DragonBall.Combat
{
    /// <summary>
    /// Pacote imutável de informações de dano transmitido de uma Hitbox ou Projétil para uma Hurtbox/IDamageable.
    /// Evita acoplamento direto entre quem ataca e quem sofre o dano.
    /// </summary>
    public readonly struct DamageInfo
    {
        /// <summary>Quantidade de dano bruto aplicado.</summary>
        public float Damage { get; }

        /// <summary>Vetor de empurrão (já orientado para esquerda/direita conforme a direção do golpe).</summary>
        public Vector2 Knockback { get; }

        /// <summary>Duração do atordoamento (hitstun) no alvo atingido.</summary>
        public float HitstunDuration { get; }

        /// <summary>Pausa de impacto (hitstop) recomendada ao conectar este golpe.</summary>
        public float HitstopDuration { get; }

        /// <summary>Ponto aproximado de impacto no mundo (útil para VFX de faísca/hit spark).</summary>
        public Vector2 HitPoint { get; }

        /// <summary>GameObject raiz do atacante (usado para ignorar auto-dano e atribuir autoria).</summary>
        public GameObject Source { get; }

        /// <summary>Nome do ataque para logs, telemetria ou reações específicas.</summary>
        public string AttackName { get; }

        public DamageInfo(
            float damage,
            Vector2 knockback,
            float hitstunDuration,
            float hitstopDuration,
            Vector2 hitPoint,
            GameObject source,
            string attackName)
        {
            Damage = damage;
            Knockback = knockback;
            HitstunDuration = hitstunDuration;
            HitstopDuration = hitstopDuration;
            HitPoint = hitPoint;
            Source = source;
            AttackName = attackName;
        }
    }

    /// <summary>
    /// Contrato genérico para qualquer entidade que possa receber dano (inimigos, chefes, player, objetos destrutíveis).
    /// </summary>
    public interface IDamageable
    {
        bool IsAlive { get; }

        /// <summary>
        /// Aplica dano à entidade. Retorna true se o golpe foi efetivamente conectado (não ignorado por invulnerabilidade/morte).
        /// </summary>
        bool TakeDamage(DamageInfo damageInfo);
    }
}
