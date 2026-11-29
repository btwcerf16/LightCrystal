using UnityEngine;

public sealed class ChurchFireProjectile : Projectile
{
    private ChurchBlacklistItem _source;
    public void SetSource(ChurchBlacklistItem source) => _source = source;
    protected override bool CanHit(Collider2D target) => CanHit(target, enemiesAndBreakablesOnly: true);

    public override void OnHit(Collider2D target)
    {
        if (!IsFlying || !CanHit(target)) return;
        IDamageable damageable = target.GetComponentInParent<IDamageable>();
        damageable?.TakeDamage(Data.Damage, Data.DamageType, Data.Attacker);
        if (damageable is ActorHealth health && !health.IsDead && _source != null)
            _source.ApplyBrand(health, Data);
        Finish();
    }

    protected override void OnDisable()
    {
        _source = null;
        base.OnDisable();
    }
}
