using System;
using UnityEngine;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(ActorStats))]
public sealed class ActorHealth : MonoBehaviour, IDamageable
{
    [SerializeField] private LayerMask _damageSourceMask = ~0;
    [SerializeField] private EffectData _downedEffect;
    private ActorStats _stats;
    private EffectHandler _effects;

    public event Action<float, float> HealthChanged;
    public event Action<float> DamageTaken;
    public event Action<float, EDamageType, bool, float> DamageReceived;
    public event Action<float> DamageDealt;
    public event Action Died;
    public event Action Revived;
    public event Action<ActorHealth> EnemyKilled;
    public event Action<ActorHealth> EnemyHit;

    public float CurrentHealth { get; private set; }
    public float MaxHealth => _stats.MaxHealth.Value;
    public bool IsDead { get; private set; }
    public float ReviveProgress { get; internal set; }
    private Func<float, float> _absorbDamage;
    private Func<ActorStats, (ActorHealth Protector, float Fraction)> _damageRedirect;
    private Action _absorbNextHit;
    private event Func<Action> PrepareLethalHitRecovery;

    internal bool HasNextHitAbsorption => _absorbNextHit != null;

    internal bool TryRegisterNextHitAbsorption(Action handler)
    {
        if (handler == null || HasNextHitAbsorption)
            return false;

        _absorbNextHit = handler;
        return true;
    }

    internal void UnregisterNextHitAbsorption(Action handler)
    {
        if (_absorbNextHit == handler)
            _absorbNextHit = null;
    }

    internal bool TryRegisterDamageRedirect(Func<ActorStats, (ActorHealth Protector, float Fraction)> redirect)
    {
        if (redirect == null || _damageRedirect != null)
            return false;

        _damageRedirect = redirect;
        return true;
    }

    internal void UnregisterDamageRedirect(Func<ActorStats, (ActorHealth Protector, float Fraction)> redirect)
    {
        if (_damageRedirect == redirect)
            _damageRedirect = null;
    }

    internal bool TryRegisterShield(Func<float, float> absorbDamage)
    {
        if (absorbDamage == null || _absorbDamage != null)
            return false;

        _absorbDamage = absorbDamage;
        return true;
    }

    internal void UnregisterShield(Func<float, float> absorbDamage)
    {
        if (_absorbDamage == absorbDamage)
            _absorbDamage = null;
    }

    internal bool TryRegisterLethalHitRecovery(Func<Action> handler)
    {
        if (handler == null || PrepareLethalHitRecovery != null)
            return false;

        PrepareLethalHitRecovery += handler;
        return true;
    }

    internal void UnregisterLethalHitRecovery(Func<Action> handler)
    {
        PrepareLethalHitRecovery -= handler;
    }

    private void Awake()
    {
        _stats = GetComponent<ActorStats>();
        _effects = GetComponent<EffectHandler>();
        CurrentHealth = MaxHealth;
    }

    private void OnEnable()
    {
        _stats.MaxHealth.ValueChanged += OnMaxHealthChanged;
    }

    private void OnDisable()
    {
        _stats.MaxHealth.ValueChanged -= OnMaxHealthChanged;
    }

    public bool AcceptsDamageFrom(ActorStats attacker) => _damageSourceMask.value == -1 ||
        (attacker != null && (_damageSourceMask.value & (1 << attacker.gameObject.layer)) != 0);

    public float TakeDamage(float amount, EDamageType damageType, ActorStats attacker = null)
    {
        return TakeDamage(amount, damageType, attacker, false);
    }

    public float TakeDamage(float amount, EDamageType damageType, ActorStats attacker, bool critical, bool isMelee = false)
    {
        if (amount <= 0f || !CanReceiveDamageFrom(attacker))
            return 0f;

        if (_damageRedirect != null)
        {
            var (protector, fraction) = _damageRedirect(attacker);
            if (protector != null && protector != this && protector.CanReceiveDamageFrom(attacker))
            {
                float redirected = amount * Mathf.Clamp01(fraction);
                amount -= redirected;
                protector.ApplyDamage(redirected, damageType, attacker, critical, isMelee);
            }
        }

        return ApplyDamage(amount, damageType, attacker, critical, isMelee);
    }

    private bool CanReceiveDamageFrom(ActorStats attacker) => !IsDead
        && (_effects == null || (_effects.Status & EActorStatus.Invulnerable) == 0)
        && AcceptsDamageFrom(attacker);

    private float ApplyDamage(float amount, EDamageType damageType, ActorStats attacker, bool critical, bool isMelee)
    {
        if (amount <= 0f)
            return 0f;

        amount = DamageCalculator.CalculateDamage(amount, damageType, attacker, _stats, out float damageBeforeResistance);
        if (amount <= 0f)
            return 0f;

        if (_absorbNextHit != null)
        {
            Action absorb = _absorbNextHit;
            _absorbNextHit = null;
            absorb();
            return 0f;
        }

        float incomingDamage = amount;
        amount = _absorbDamage?.Invoke(amount) ?? amount;
        float absorbedDamage = incomingDamage - amount;
        float previousHealth = CurrentHealth;
        Action recover = amount > 0f && amount >= previousHealth ? PrepareLethalHitRecovery?.Invoke() : null;
        CurrentHealth = recover != null ? Mathf.Min(1f, MaxHealth) : Mathf.Max(previousHealth - amount, 0f);
        float healthLost = Mathf.Max(previousHealth - CurrentHealth, 0f);
        float dealtDamage = healthLost + absorbedDamage;
        Enemy enemy = GetComponent<Enemy>();
        if (dealtDamage > 0f && attacker != null && enemy != null)
            enemy.RecordGoldContributor(attacker);

        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        DamageReceived?.Invoke(dealtDamage, damageType, critical, damageBeforeResistance);
        DamageTaken?.Invoke(dealtDamage);
        if (attacker != null && attacker.gameObject != gameObject)
        {
            ActorHealth attackerHealth = attacker.GetComponent<ActorHealth>();
            if (attackerHealth != null)
            {
                attackerHealth.DamageDealt?.Invoke(dealtDamage);
                float lifeSteal = damageType == EDamageType.Magic ? attacker.MagicLifeSteal.Value
                    : isMelee && damageType == EDamageType.Physical ? attacker.PhysicalLifeSteal.Value : 0f;
                if (healthLost > 0f && lifeSteal > 0f && (enemy != null) != attacker.TryGetComponent<Enemy>(out _))
                    attackerHealth.Heal(healthLost * lifeSteal);
            }
        }

        if (CurrentHealth <= 0f)
        {
            Kill();
            if (attacker != null && attacker.gameObject != gameObject && enemy != null)
            {
                ActorHealth killer = attacker.GetComponent<ActorHealth>();
                if (killer != null)
                    killer.EnemyKilled?.Invoke(this);
            }
        }

        if (attacker != null && attacker.gameObject != gameObject && enemy != null)
            attacker.GetComponent<ActorHealth>()?.EnemyHit?.Invoke(this);
        recover?.Invoke();
        return dealtDamage;
    }

    public void ResetHealth() => Revive(MaxHealth);

    public void Revive(float health)
    {
        bool wasDead = IsDead;
        IsDead = false;
        CurrentHealth = Mathf.Clamp(health, 1f, MaxHealth);
        if (_effects != null)
            for (int i = _effects.ActiveEffects.Count - 1; i >= 0; i--)
                if ((_effects.ActiveEffects[i].EffectData.Status & EActorStatus.Downed) != 0)
                    _effects.RemoveEffect(_effects.ActiveEffects[i]);
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        if (wasDead)
            Revived?.Invoke();
    }

    public float Heal(float amount)
    {
        if (amount <= 0f || IsDead)
            return 0f;

        float previousHealth = CurrentHealth;
        CurrentHealth = Mathf.Min(CurrentHealth + amount, MaxHealth);
        float restoredHealth = CurrentHealth - previousHealth;

        if (restoredHealth > 0f)
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);

        return restoredHealth;
    }
    public void Kill()
    {
        if (IsDead)
            return;

        CurrentHealth = 0f;
        IsDead = true;
        if (_downedEffect != null && _effects != null)
            _effects.AddEffect(_downedEffect);

        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        Died?.Invoke();
    }

    private void OnMaxHealthChanged(float maxHealth)
    {
        CurrentHealth = Mathf.Min(CurrentHealth, maxHealth);
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
    }
}
