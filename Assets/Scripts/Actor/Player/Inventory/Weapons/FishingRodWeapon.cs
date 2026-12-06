using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
public sealed class FishingRodWeapon : Weapon
{
    private const float MinimumRangeFraction = 0.25f;
    private const float PreparingCastVisual = 1f;
    private const float ReleasedFloatVisual = 2f;
    private static readonly int IdleState = Animator.StringToHash("Idle");

    [SerializeField] private FishingFloat _float;
    [SerializeField] private SpriteRenderer _hangingFloat;
    [SerializeField] private LineRenderer _line;
    [SerializeField, Min(0.01f)] private float _hangingLineLength = 0.68f;
    [SerializeField, Min(0.1f)] private float _castRange = 7f;
    [SerializeField, Min(0.1f)] private float _castSpeed = 14f;
    [SerializeField, Min(0.01f)] private float _chargeDuration = 1f;
    [SerializeField, Min(0.1f)] private float _swingRadius = 1.6f;
    private readonly HashSet<IDamageable> _targets = new();
    private bool _isPreparingCast;
    private Vector2 _castDisplacement;
    private float _castFlightSpeed;
    private float _chargeStartedAt = -1f;
    private bool _hangingInitialized;
    private Vector2 _hangingPosition;
    private Vector2 _hangingVelocity;

    internal Vector2 RodTip => _attackPoint.position;

    public override string DisplayName => "Зачарованная удочка";
    public override float ChargeProgress => _chargeStartedAt >= 0f
        ? Mathf.Clamp01((Time.time - _chargeStartedAt) / _chargeDuration)
        : -1f;
    public override float GetRange(ActorStats owner) => owner != null ? owner.GetProjectileRange(_castRange) : _castRange;
    public override string GetWeaponTooltip(bool detailed) => base.GetWeaponTooltip(detailed)
        + $"\n\nЛКМ — размашистый удар: {FormatDamage(_damage, EDamageType.Physical, detailed)} физ. урона и отталкивание."
        + $"\nПКМ — удерживайте до {_chargeDuration:0.##} с для дальнего заброса, отпустите для броска. Повторный ПКМ после выпуска возвращает поплавок. На обратном пути подтягивает врагов и наносит физ. урон, равный половине дистанции до игрока."
        + $"\n{FormatProjectile(_castSpeed, _castRange, detailed)}"
        + $"\nКД сматывания: {FormatTooltipValue(BaseCooldown, GetReducedCooldown(BaseCooldown), detailed)} с.";

    public override void Drop()
    {
        CancelUse();
        _float.Stop();
        _hangingInitialized = false;
        base.Drop();
    }

    public override bool BeginPrimaryUse()
    {
        if (!IsEquipped || !IsAvailable || IsOwnerStunned || _isAttacking || _chargeStartedAt >= 0f)
            return false;

        _isAttacking = true;
        SetAttackType(PrimaryAttackType);
        _animator.Play("Swing", 0, 0f);
        return true;
    }

    public override bool BeginSecondaryUse()
    {
        if (!IsEquipped || !IsAvailable || IsOwnerStunned || _hand == null)
            return false;
        if (!IsServer)
            return true;
        if (_float.IsReleased)
            return TryUse();
        if (_isAttacking || _chargeStartedAt >= 0f || CooldownRemaining > 0f)
            return false;

        _chargeStartedAt = Time.time;
        return true;
    }

    public override void EndSecondaryUse()
    {
        if (!IsServer || _chargeStartedAt < 0f)
            return;

        float charge = ChargeProgress;
        _chargeStartedAt = -1f;
        if (!IsEquipped || !IsAvailable || IsOwnerStunned || _hand == null)
            return;

        float range = Mathf.Max(0f, GetRange(OwnerStats)) * Mathf.Lerp(MinimumRangeFraction, 1f, charge);
        _castDisplacement = _hand.AimDirection.normalized * range;
        _castFlightSpeed = Mathf.Max(0.1f, OwnerStats.GetProjectileSpeed(_castSpeed));
        _isPreparingCast = true;
        _isAttacking = true;
        PlayCastAnimation();
    }

    private void PlayCastAnimation()
    {
        SetAttackType(SecondaryAttackType);
        _animator.Play("Cast", 0, 0f);
    }

    public void ReleaseFloat()
    {
        if (!IsServer || !_isPreparingCast || !_isAttacking)
            return;
        if (!IsEquipped || !IsAvailable || IsOwnerStunned)
        {
            CancelUse();
            return;
        }

        _isPreparingCast = false;
        _float.Launch(this, _hangingFloat.transform.position, _castDisplacement, _castFlightSpeed);
    }

    internal override Vector3 GetNetworkVisual()
    {
        if (_float.IsReleased)
        {
            Vector2 position = _float.Position;
            return new Vector3(position.x, position.y, ReleasedFloatVisual);
        }

        return _isPreparingCast ? new Vector3(0f, 0f, PreparingCastVisual) : default;
    }

    internal override void ApplyNetworkVisual(Vector3 visual)
    {
        bool preparing = visual.z == PreparingCastVisual;
        if (preparing && !_isPreparingCast)
            PlayCastAnimation();
        _isPreparingCast = preparing;

        if (visual.z == ReleasedFloatVisual)
            _float.ShowAt(visual);
        else
            _float.Stop();
    }

    public override void Use()
    {
        _float.BeginReturn();
        NotifyStateChanged();
    }

    protected override bool CanUse() => _float.IsReleased && !_float.IsReturning;

    internal Enemy GetPullTarget(Collider2D collider)
    {
        return TryGetDamageableTarget(collider, out IDamageable target)
            && target is ActorHealth health && health.TryGetComponent(out Enemy enemy)
            ? enemy : null;
    }

    public void Strike()
    {
        if (!IsServer || !IsEquipped || IsOwnerStunned || !_isAttacking)
            return;

        _targets.Clear();
        Vector2 forward = _hand.AimDirection;
        Vector2 origin = _hand.Position;
        Vector2 center = origin + forward * (_swingRadius * 0.5f);
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, _swingRadius, DamageCalculator.GetTargetMask(OwnerStats, _targetMask)))
        {
            if (_targets.Count >= SplashTargetLimit)
                break;
            if (!TryGetDamageableTarget(hit, out IDamageable target) || _targets.Contains(target))
                continue;
            Vector2 impact = hit.ClosestPoint(origin);
            if (Vector2.Dot(impact - origin, forward) < 0f
                || DamageCalculator.DealCriticalDamage(target, _damage, EDamageType.Physical, OwnerStats, isMelee: true) <= 0f)
                continue;

            _targets.Add(target);
            if (target is ActorHealth health && health.TryGetComponent(out Enemy enemy))
                enemy.ApplyKnockback(forward, 8f, 0.25f);
            NotifyMeleeHit(target, impact);
        }
    }

    private void LateUpdate()
    {
        if (!IsEquipped)
            return;

        Vector3 tip = _attackPoint.position;
        bool released = _float.IsReleased;
        if (released)
            _float.ApplyPosition();

        _hangingFloat.enabled = IsAvailable && !released;
        if (_hangingFloat.enabled && _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == IdleState)
        {
            UpdateHangingFloat(tip);
        }
        else if (_hangingInitialized)
        {
            _hangingInitialized = false;
            _hangingFloat.transform.localRotation = Quaternion.identity;
        }

        _line.enabled = IsAvailable;
        if (_line.enabled)
        {
            _line.SetPosition(0, tip);
            _line.SetPosition(1, released ? _float.transform.position : _hangingFloat.transform.position);
        }
    }

    private void UpdateHangingFloat(Vector3 tip)
    {
        Vector2 anchor = tip;
        if (!_hangingInitialized)
        {
            _hangingPosition = anchor + Vector2.down * _hangingLineLength;
            _hangingVelocity = Vector2.zero;
            _hangingInitialized = true;
        }

        float step = Mathf.Min(Time.deltaTime, 0.05f);
        Vector2 freePosition = _hangingPosition + (_hangingVelocity + Vector2.down * (10f * step)) * step;
        Vector2 offset = freePosition - anchor;
        Vector2 direction = offset.sqrMagnitude > 0.000001f ? offset.normalized : Vector2.down;
        Vector2 nextPosition = anchor + direction * _hangingLineLength;
        if (step > 0f)
            _hangingVelocity = Vector2.ClampMagnitude((nextPosition - _hangingPosition) / step, 12f) * Mathf.Exp(-2f * step);
        _hangingPosition = nextPosition;

        float angle = Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg;
        Transform visual = _hangingFloat.transform;
        visual.SetPositionAndRotation(new Vector3(nextPosition.x, nextPosition.y, tip.z), Quaternion.Euler(0f, 0f, angle));
    }

    public void FinishAttack() => _isAttacking = false;
    public override void EndPrimaryUse() { }

    public override void CancelUse()
    {
        _chargeStartedAt = -1f;
        _isAttacking = false;
        _isPreparingCast = false;
        if (_animator.isActiveAndEnabled)
            _animator.Play("Idle", 0, 0f);
    }
}
