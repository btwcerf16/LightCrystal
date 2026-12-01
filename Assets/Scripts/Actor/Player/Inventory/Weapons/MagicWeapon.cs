using UnityEngine;

public abstract class MagicWeapon : Weapon
{
    [SerializeField] private string _displayName;
    [SerializeField] private float _sanityBonus;
    [SerializeField] private float _castSpeedBonus;
    [SerializeField, Min(0.1f)] protected float _range = 3f;
    [SerializeField, Min(0f)] protected float _primarySanityCost;

    private EffectHandler _effects;
    protected ActorSanity _sanity;

    private bool _isCasting;
    private float _timedCastDuration;
    private float _timedCastEndsAt;

    public override bool IsCasting => _isCasting;

    public override float ChargeProgress => IsCasting && _timedCastDuration > 0f
        ? 1f - Mathf.Clamp01((_timedCastEndsAt - Time.time) / _timedCastDuration)
        : -1f;

    protected virtual void SetCasting(bool isCasting)
    {
        _isCasting = isCasting;
        if (!isCasting)
            _timedCastDuration = 0f;
    }

    protected void StartCastTimer(float baseDuration)
    {
        _timedCastDuration = baseDuration / CastSpeed;
        _timedCastEndsAt = Time.time + _timedCastDuration;
    }

    protected bool IsCastTimerReady => Time.time >= _timedCastEndsAt;

    protected bool CanAttack => IsServer && IsEquipped && IsAvailable && _hand != null
        && !IsOwnerStunned && (_effects == null || (!_effects.IsDowned && !_effects.IsSilenced));
    protected bool CanStartAttack => CanAttack && !_isAttacking;
    protected float CastSpeed => Mathf.Max(0.01f, OwnerStats?.CastSpeed.Value ?? 1f);
    public override string DisplayName => _displayName;

    public override void Equip()
    {
        if (IsEquipped)
            return;

        base.Equip();
        _effects = OwnerStats.GetComponent<EffectHandler>();
        _sanity = OwnerStats.GetComponent<ActorSanity>();
        if (_effects != null)
            _effects.StatusChanged += OnStatusChanged;
        if (!IsServer)
            return;

        if (_sanityBonus != 0f)
            OwnerStats.MaxSanity.AddModifier(new StatModifier(_sanityBonus, StatModifierType.AdditivePercent, this));
        if (_castSpeedBonus != 0f)
            OwnerStats.CastSpeed.AddModifier(new StatModifier(_castSpeedBonus, StatModifierType.AdditivePercent, this));
    }

    public override void Drop()
    {
        if (_effects != null)
            _effects.StatusChanged -= OnStatusChanged;
        CancelUse();
        if (OwnerStats != null)
        {
            OwnerStats.MaxSanity.RemoveModifiersFrom(this);
            OwnerStats.CastSpeed.RemoveModifiersFrom(this);
        }
        base.Drop();
    }

    protected bool CheckSanity(float cost, bool spend)
    {
        if (cost <= 0f || (_sanity != null && (spend ? _sanity.TrySpendSanity(cost) : _sanity.CurrentSanity >= cost)))
            return true;

        OwnerNetworkObject.GetComponent<NetworkPlayerWallet>()?.ShowHint("Недостаточно рассудка");
        return false;
    }

    private void OnStatusChanged()
    {
        if (_effects.IsStunned || ((IsCasting || !_isAttacking) && (_effects.IsDowned || _effects.IsSilenced)))
            CancelUse();
    }

    protected override void OnDestroy()
    {
        if (_effects != null)
            _effects.StatusChanged -= OnStatusChanged;
        base.OnDestroy();
    }

    public override void CancelUse()
    {
        _isAttacking = false;
        SetCasting(false);
        if (_animator != null && _animator.isActiveAndEnabled)
            _animator.Play("Idle", 0, 0f);
    }

    public override void EndPrimaryUse() { }
    public override void EndSecondaryUse() { }
    public override void Use() { }
}
