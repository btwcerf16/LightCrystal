using Unity.Netcode;
using UnityEngine;

public sealed class MagicMissleBookWeapon : MagicWeapon
{
    [SerializeField] private SpriteRenderer _renderer;
    [SerializeField] private MagicMissleProjectile _missilePrefab;
    [SerializeField] private MagicMissileBurstProjectile _burstPrefab;
    [SerializeField, Min(0f)] private float _sanityCost = 15f;
    [SerializeField, Min(0.01f)] private float _primaryCastTime = 2.5f;
    [SerializeField, Min(0.01f)] private float _secondaryCastTime = 1f;
    [SerializeField, Min(1)] private int _magicMisslesCount = 3;
    [SerializeField, Min(0f)] private float _spreadAngle = 40f;
    [SerializeField, Min(0.1f)] private float _missileSpeed = 12f;
    [SerializeField, Min(0.1f)] private float _missileRange = 12f;
    [SerializeField, Min(0.1f)] private float _burstSpeed = 4f;
    [SerializeField, Min(0.1f)] private float _burstRange = 8f;
    private bool _secondary;
    private bool IsCastBlocked => IsOwnerStunned || IsOwnerSilenced;

    public override float GetRange(ActorStats owner) => owner != null ? owner.GetProjectileRange(_missileRange) : Mathf.Max(0f, _missileRange);
    public override string DisplayName => "Magic Missile";
    public float MissileDamage => DamageCalculator.CalculateDamage(_damage, EDamageType.Magic, OwnerStats, null);
    public float BurstMissileDamage => MissileDamage / 3f;
    public override string GetWeaponTooltip(bool detailed) => base.GetWeaponTooltip(detailed)
        + $"\n\nСкорость каста: {FormatAttackSpeed(PrimaryAttackType, detailed)}"
        + $"\nЛКМ (удерживать): {_magicMisslesCount} × ({FormatDamage(_damage, EDamageType.Magic, detailed)}) маг. урона"
        + $"\nВремя каста: {FormatTooltipValue(_primaryCastTime, _primaryCastTime / CastSpeed, detailed)} с."
        + $"\n{FormatProjectile(_missileSpeed, _missileRange, detailed)}"
        + $"\n\nПКМ (удерживать): шар выпускает 8 снарядов по {FormatDamage(_damage / 3f, EDamageType.Magic, detailed)} маг. урона"
        + $"\nВремя каста: {FormatTooltipValue(_secondaryCastTime, _secondaryCastTime / CastSpeed, detailed)} с."
        + $"\n{FormatProjectile(_burstSpeed, _burstRange, detailed)}"
        + $"\nРассудок: {_sanityCost:0.#}. КД: {FormatTooltipValue(BaseCooldown, GetReducedCooldown(BaseCooldown), detailed)} с.";

    public override void Equip()
    {
        base.Equip();
        _renderer.enabled = true;
        Projectile.TargetHit -= OnProjectileHit;
        if (IsServer)
            Projectile.TargetHit += OnProjectileHit;
    }

    public override void Drop()
    {
        Projectile.TargetHit -= OnProjectileHit;
        base.Drop();
        _renderer.enabled = false;
    }

    public override bool BeginPrimaryUse()
    {
        if (!IsEquipped || !IsAvailable || IsCastBlocked || _isAttacking)
            return false;
        BeginAttack(false);
        return true;
    }

    public override bool BeginSecondaryUse()
    {
        if (!IsEquipped || !IsAvailable || IsOwnerStunned || _isAttacking)
            return false;
        if (!IsServer)
        {
            BeginAttack(true);
            return true;
        }
        if (CooldownRemaining > 0f)
            return false;
        string error = IsOwnerSilenced ? "Вы под действием безмолвия"
            : _sanity.CurrentSanity < _sanityCost ? "Недостаточно рассудка" : null;
        if (error != null)
        {
            OwnerStats.GetComponent<NetworkPlayerWallet>().ShowHint(error);
            return false;
        }
        return TryUse();
    }

    public override void Use()
    {
        _sanity.TrySpendSanity(_sanityCost);
        BeginAttack(true);
        NotifyStateChanged();
    }

    private void BeginAttack(bool secondary)
    {
        SetAttackType(secondary ? SecondaryAttackType : PrimaryAttackType);
        _secondary = secondary;
        _isAttacking = true;
        SetCasting(true);
        StartCastTimer(secondary ? _secondaryCastTime : _primaryCastTime);
    }

    public override void EndPrimaryUse()
    {
        if (IsCasting && !_secondary)
            CancelUse();
    }

    public override void EndSecondaryUse()
    {
        if (IsCasting && _secondary)
            CancelUse();
    }

    private void Update()
    {
        if (!IsCasting)
            return;
        if (IsCastBlocked || (IsServer && !CanAttack))
        {
            CancelUse();
            return;
        }
        if (!IsCastTimerReady)
            return;

        _isAttacking = false;
        SetCasting(false);
        _animator.SetTrigger("Shake");
        if (IsServer)
            ReleaseMissiles();
    }

    private void ReleaseMissiles()
    {
        NetworkObjectPool pool = OwnerStats.GetComponent<NetworkObject>().NetworkManager.GetComponent<NetworkObjectPool>();
        Vector2 direction = _hand.AimDirection;
        ProjectileData data = new ProjectileData
        {
            Attacker = OwnerStats, Damage = _damage, DamageType = EDamageType.Magic,
            Direction = direction, Speed = _missileSpeed, LifeTime = _missileRange / _missileSpeed, LayerMask = _targetMask
        };
        if (_secondary)
        {
            MagicMissileBurstProjectile burst = pool.GetObject(_burstPrefab, _attackPoint.position, Quaternion.identity);
            burst.SetSource(this);
            data.Speed = _burstSpeed;
            data.LifeTime = _burstRange / _burstSpeed;
            burst.Launch(data);
            burst.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
            return;
        }
        for (int i = 0; i < _magicMisslesCount; i++)
        {
            float angle = _magicMisslesCount == 1 ? 0f : Mathf.Lerp(-_spreadAngle * 0.5f, _spreadAngle * 0.5f, (float)i / (_magicMisslesCount - 1));
            data.Direction = Quaternion.Euler(0f, 0f, angle) * direction;
            MagicMissleProjectile missile = pool.GetObject(_missilePrefab, _attackPoint.position, Quaternion.identity);
            missile.SetSource(this);
            missile.Launch(data);
            missile.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
        }
    }

    private void OnProjectileHit(Projectile projectile, ActorHealth target, float damage)
    {
        if (damage > 0f && projectile is MagicMissleProjectile missile && missile.Source == this)
            NotifyHit(target, EAttackType.Magic);
    }

    public override void CancelUse()
    {
        _animator.ResetTrigger("Shake");
        base.CancelUse();
    }

    protected override void OnDestroy()
    {
        Projectile.TargetHit -= OnProjectileHit;
        base.OnDestroy();
    }
}
