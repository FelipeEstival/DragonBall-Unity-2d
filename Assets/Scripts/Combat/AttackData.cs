using UnityEngine;

namespace DragonBall.Combat
{
    public enum AttackCategory
    {
        MeleeGround,
        MeleeAir,
        KiBlast,
        SpecialBeam
    }

    public enum HitboxShape
    {
        Box,
        Circle
    }

    /// <summary>
    /// Dados configuráveis de um golpe individual (soco, chute, chute aéreo, Ki Blast, Kamehameha).
    /// Permite balancear dano, alcance, custo de Ki, knockback e tempos direto no Inspector sem alterar código.
    /// </summary>
    [CreateAssetMenu(fileName = "NovoAtaque", menuName = "Dragon Ball/Combate/Attack Data")]
    public class AttackData : ScriptableObject
    {
        [Header("Identificação e Animação")]
        [Tooltip("Nome legível do golpe (ex: Soco Jab, Chute Giratório, Ki Blast, Kamehameha).")]
        public string attackName = "Ataque";

        public AttackCategory category = AttackCategory.MeleeGround;

        [Tooltip("Nome do Trigger no Animator para disparar este ataque (opcional se usar ComboStep/Trigger padrão).")]
        public string animatorTrigger = "Attack";

        [Tooltip("Nome exato do State no Animator caso queira reproduzir via CrossFade/Play como fallback.")]
        public string animatorStateName = string.Empty;

        [Header("Dano, Knockback e Impacto")]
        [Min(0f)] public float damage = 10f;

        [Tooltip("Força de empurrão aplicada ao alvo (X positivo empurra para frente na direção do atacante; Y positivo joga para cima).")]
        public Vector2 knockbackForce = new Vector2(5f, 2f);

        [Min(0f)] public float hitstunDuration = 0.22f;

        [Tooltip("Duração da pausa de impacto (hitstop) em segundos reais ao conectar o golpe.")]
        [Range(0f, 0.25f)] public float hitstopDuration = 0.045f;

        [Tooltip("Pequeno impulso horizontal para frente ao executar golpes corpo a corpo.")]
        [Min(0f)] public float forwardLungeSpeed = 2.5f;

        [Header("Hitbox Corpo a Corpo (Melee)")]
        public HitboxShape hitboxShape = HitboxShape.Box;

        [Tooltip("Deslocamento local a partir do AttackPoint (X é espelhado automaticamente conforme a direção do Goku).")]
        public Vector2 hitboxOffset = new Vector2(0.35f, 0f);

        [Tooltip("Tamanho da caixa de colisão quando HitboxShape = Box.")]
        public Vector2 hitboxSize = new Vector2(1.1f, 0.9f);

        [Tooltip("Raio da área de colisão quando HitboxShape = Circle.")]
        [Min(0.05f)] public float hitboxRadius = 0.65f;

        [Header("Projétil / Ataque à Distância")]
        [Tooltip("Prefab contendo o componente KiProjectile (usado para Ki Blast ou feixe de Kamehameha).")]
        public KiProjectile projectilePrefab;

        [Min(0f)] public float projectileSpeed = 16f;
        [Min(0.05f)] public float projectileLifetime = 1.6f;

        [Tooltip("Se verdadeiro, o projétil atravessa vários inimigos (ideal para Kamehameha).")]
        public bool projectilePiercing = false;

        [Tooltip("Deslocamento adicional em relação ao FirePoint ao instanciar o projétil.")]
        public Vector2 projectileSpawnOffset = Vector2.zero;

        [Header("Custos, Cooldown e Cadência")]
        [Tooltip("Custo de Ki para iniciar o ataque (0 para golpes corpo a corpo normais).")]
        [Min(0f)] public float kiCost = 0f;

        [Tooltip("Quantidade de Ki recuperada ao acertar um inimigo (clássico de jogos de luta Dragon Ball).")]
        [Min(0f)] public float kiGainOnHit = 6f;

        [Tooltip("Tempo mínimo de recarga antes de poder executar este mesmo ataque novamente.")]
        [Min(0f)] public float cooldown = 0f;

        [Tooltip("Duração total de segurança (failsafe) caso o Animation Event 'AnimEvent_EndAttack' ainda não esteja configurado.")]
        [Min(0.05f)] public float totalDuration = 0.35f;

        [Tooltip("Fração da duração (0 a 1) a partir da qual o combo pode ser encadeado automaticamente se não houver Animation Event.")]
        [Range(0.1f, 0.95f)] public float fallbackComboWindowNormalized = 0.55f;

        [Header("Restrições de Movimento")]
        [Tooltip("Bloqueia movimentação e impede troca de direção durante o ataque.")]
        public bool lockMovement = true;

        [Tooltip("Suspende a gravidade durante o golpe (útil para ataques aéreos ou Kamehameha no ar).")]
        public bool suspendGravity = false;
    }
}
