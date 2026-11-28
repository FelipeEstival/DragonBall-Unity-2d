namespace DragonBall.Combat
{
    /// <summary>
    /// Alias de compatibilidade para cenas antigas que ainda referenciam FighterHealth.
    /// Toda a lógica centralizada de vida, eventos de UI e morte vive em HealthSystem.
    /// </summary>
    public class FighterHealth : HealthSystem
    {
    }
}
