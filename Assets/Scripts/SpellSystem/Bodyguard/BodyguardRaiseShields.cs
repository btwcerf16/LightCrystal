using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public sealed class BodyguardRaiseShields : Effect
{
    private ActorHealth _health;
    private EffectHandler _effects;
    private float _storedDamage;

    public override void EffectStart(ActorStats owner)
    {
        var config = (BodyguardRaiseShieldsData)EffectData;
        _health = owner.GetComponent<ActorHealth>();
        _effects = owner.GetComponent<EffectHandler>();
        owner.MoveSpeed.AddModifier(new StatModifier(0.5f, StatModifierType.Multiplier, this));
        RaiseResistance(owner.PhysicalResistance, config.Resistance);
        RaiseResistance(owner.MagicResistance, config.Resistance);
        _health.DamageReceived += StoreDamage;
        _health.Died += OnDied;
    }

    private void RaiseResistance(Stat stat, float minimum)
    {
        float difference = minimum - stat.Value;
        if (difference > 0f)
            stat.AddModifier(new StatModifier(difference, StatModifierType.Flat, this));
    }

    private void StoreDamage(float damage, EDamageType type, bool critical, float damageBeforeResistance)
    {
        _storedDamage += damageBeforeResistance;
    }

    private void OnDied() => _effects.RemoveEffect(this);

    public override void EffectEnd(ActorStats owner)
    {
        _health.DamageReceived -= StoreDamage;
        _health.Died -= OnDied;
        owner.MoveSpeed.RemoveModifiersFrom(this);
        owner.PhysicalResistance.RemoveModifiersFrom(this);
        owner.MagicResistance.RemoveModifiersFrom(this);

        if (TimeRemaining > 0f || _health.IsDead || !owner.gameObject.activeInHierarchy)
            return;

        var config = (BodyguardRaiseShieldsData)EffectData;
        Vector2 center = owner.transform.position;
        float damage = Mathf.Min(config.MaximumDamage, config.MinimumDamage + _storedDamage);
        if (owner.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned)
            NetworkEffects.Play(networkObject.NetworkManager, "magic-explosion", center, config.Radius);

        HashSet<ActorHealth> hitTargets = new();
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, config.Radius, LayerMask.GetMask("Enemy")))
        {
            ActorHealth target = hit.GetComponentInParent<ActorHealth>();
            if (target != null && !target.IsDead && hitTargets.Add(target))
                target.TakeDamage(damage, EDamageType.Magic, owner);
        }
    }
}
