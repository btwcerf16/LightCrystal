using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public sealed class BellkeeperHammerWeapon : Weapon
{
    [SerializeField] private SpriteRenderer _renderer;
    [SerializeField] private EffectData _stun;
    [SerializeField] private BellkeeperSlamWave _slamWavePrefab;
    [SerializeField, Min(0f)] private float _sanityCost = 15f;
    [SerializeField, Min(0.01f)] private float _attackRadius = 0.55f;
    private ActorSanity _sanity;
    private bool _isSlam;
    private bool _impactPlayed;
    private readonly HashSet<IDamageable> _hitTargets = new();

    public override string DisplayName => "Молот звонаря";
    private float CurrentDamage => PhysicalDamage;
    public float HitDamage => DamageCalculator.CalculateDamage(CurrentDamage, EDamageType.Physical, OwnerStats, null);
    public float AbilityCooldown => GetReducedCooldown(BaseCooldown);
    public override string GetWeaponTooltip(bool detailed) => base.GetWeaponTooltip(detailed)
        + $"\n\nУрон ЛКМ и ПКМ: {FormatDamage(_damage, EDamageType.Physical, detailed, true)}"
        + $"\nСкорость атаки: {FormatAttackSpeed(PrimaryAttackType, detailed)}\nЦелей за удар: {SplashTargetLimit}"
        + $"\nПКМ: стан {_stun.EffectDuration:0.#} с, рассудок {_sanityCost:0.#}"
        + $"\nКулдаун ПКМ: {FormatTooltipValue(BaseCooldown, AbilityCooldown, detailed)} с";

    public override void Equip()
    {
        base.Equip();
        _sanity = GetComponentInParent<ActorSanity>();
        if (!_bonusApplied && OwnerStats != null && OwnerNetworkObject != null && OwnerNetworkObject.IsSpawned && OwnerNetworkObject.NetworkManager.IsServer)
        {
            OwnerStats.PhysicalDamage.AddModifier(new StatModifier(_damage, StatModifierType.Flat, this));
            _bonusApplied = true;
        }
        _renderer.enabled = true;
    }

    public override void Drop()
    {
        CancelUse();
        if (_bonusApplied && OwnerStats != null)
            OwnerStats.PhysicalDamage.RemoveModifiersFrom(this);
        _bonusApplied = false;
        base.Drop();
        _renderer.enabled = false;
    }

    private void BeginAttack(string trigger, bool slam)
    {
        SetAttackType(slam ? SecondaryAttackType : PrimaryAttackType);
        _isAttacking = true;
        _isSlam = slam;
        _impactPlayed = false;
        _hitTargets.Clear();
        _animator.SetTrigger(trigger);
    }

    public override bool BeginPrimaryUse()
    {
        if (!IsEquipped || !IsAvailable || IsOwnerStunned || _isAttacking)
            return false;
        BeginAttack("Swing", false);
        return true;
    }

    public override bool BeginSecondaryUse()
    {
        if (!IsEquipped || !IsAvailable || IsOwnerStunned || _isAttacking || OwnerNetworkObject == null || !OwnerNetworkObject.IsSpawned)
            return false;
        if (!OwnerNetworkObject.NetworkManager.IsServer)
        {
            BeginAttack("Slam", true);
            return true;
        }
        if (CooldownRemaining > 0f)
            return false;
        string error = SecondaryAttackType == EAttackType.Magic && IsOwnerSilenced ? "Вы под действием безмолвия"
            : _sanity == null || _sanity.CurrentSanity < _sanityCost ? "Недостаточно рассудка" : null;
        if (error != null)
        {
            OwnerNetworkObject.GetComponent<NetworkPlayerWallet>().ShowHint(error);
            return false;
        }
        return TryUse();
    }

    public override void Use()
    {
        _sanity.TrySpendSanity(_sanityCost);
        BeginAttack("Slam", true);
        NotifyStateChanged();
    }

    private void PlayImpact()
    {
        if (_impactPlayed)
            return;
        _impactPlayed = true;
        OwnerNetworkObject.GetComponent<NetworkPlayerSetup>().PlayWeaponImpact(_isSlam);
        if (_isSlam && _slamWavePrefab != null)
        {
            BellkeeperSlamWave wave = Instantiate(_slamWavePrefab, _attackPoint.position, Quaternion.identity);
            wave.NetworkObject.Spawn(destroyWithScene: true);
        }
    }

    public void Strike()
    {
        if (!_isAttacking || IsOwnerStunned || !IsEquipped || OwnerNetworkObject == null || !OwnerNetworkObject.IsSpawned || !OwnerNetworkObject.NetworkManager.IsServer)
            return;
        if (_isSlam)
            PlayImpact();
        int targetLimit = SplashTargetLimit;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(_attackPoint.position, _attackRadius, DamageCalculator.GetTargetMask(OwnerStats, _targetMask)))
        {
            if (_hitTargets.Count >= targetLimit)
                break;
            if (!TryGetDamageableTarget(hit, out IDamageable target) || _hitTargets.Contains(target))
                continue;
            if (DamageCalculator.DealCriticalDamage(target, CurrentDamage, EDamageType.Physical, OwnerStats, isMelee: true) <= 0f)
                continue;
            _hitTargets.Add(target);
            PlayImpact();
            if (_isSlam && target is ActorHealth health && !health.IsDead)
                health.GetComponent<EffectHandler>()?.AddEffect(_stun);
            NotifyMeleeHit(target, hit.ClosestPoint(_attackPoint.position));
        }
    }

    public void FinishAttack() => _isAttacking = false;
    public override void EndPrimaryUse() { }
    public override void EndSecondaryUse() { }
    public override void CancelUse()
    {
        _isAttacking = false;
        _animator.ResetTrigger("Swing");
        _animator.ResetTrigger("Slam");
        _animator.Play("Idle", 0, 0f);
    }
}
