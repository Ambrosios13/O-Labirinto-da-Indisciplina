namespace Labirinto.Combat;

/// <summary>Um golpe: tempos em segundos. Preparação, janela de acerto e recuperação.</summary>
public sealed record Attack(float Windup, float Active, float Recover, float Damage, float Stamina, float Range, float ArcDegrees, float Knockback, bool Heavy);

public enum HitOutcome { Hit, Blocked, GuardBroken, Parried, Dodged }

public readonly record struct HitResult(HitOutcome Outcome, float Damage, float StaminaCost);

/// <summary>Números e regras do combate, sem Godot, para poderem ser testados à parte.</summary>
public static class CombatRules
{
    public const float MaxHealth = 100, MaxStamina = 100;
    public const float StaminaRegen = 34, StaminaDelay = 0.6f;
    public const float HoldForHeavy = 0.24f, MaxCharge = 1.1f;
    public const float ParryWindow = 0.2f;
    public const float BlockedDamage = 0.15f, BlockCostPerDamage = 1.8f;
    public const float DodgeDuration = 0.55f, DodgeInvulnerability = 0.4f, DodgeSpeed = 9.5f, DodgeStamina = 22; // rolamento

    /// <summary>Sequência de golpes leves; o terceiro é o finalizador.</summary>
    public static readonly Attack[] Combo =
    {
        new(0.11f, 0.08f, 0.24f, 18, 11, 2.6f, 85, 3, false),
        new(0.10f, 0.08f, 0.24f, 20, 11, 2.6f, 85, 3, false),
        new(0.19f, 0.09f, 0.40f, 32, 18, 2.9f, 65, 8, true),
    };

    public static readonly Attack Heavy = new(0.12f, 0.10f, 0.46f, 46, 28, 3.0f, 110, 10, true);

    /// <param name="blockAge">Há quanto tempo o bloqueio está erguido; negativo = não está bloqueando.</param>
    public static HitResult Resolve(float damage, float blockAge, bool fromFront, bool invulnerable, float stamina, bool unblockable = false)
    {
        if (invulnerable) return new(HitOutcome.Dodged, 0, 0);
        if (unblockable || blockAge < 0 || !fromFront) return new(HitOutcome.Hit, damage, 0);
        if (blockAge <= ParryWindow) return new(HitOutcome.Parried, 0, 0);
        float cost = damage * BlockCostPerDamage;
        return stamina >= cost
            ? new(HitOutcome.Blocked, damage * BlockedDamage, cost)
            : new(HitOutcome.GuardBroken, damage * 0.5f, stamina);
    }
}
