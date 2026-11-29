using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using Unity.Netcode;

public abstract class Projectile : MonoBehaviour
{
    [FormerlySerializedAs("_radius")]
    [SerializeField, Min(0.01f)] private float _collisionRadius = 0.06f;
    [SerializeField] private string _finishEffectId;
    [SerializeField, Min(0f)] private float _finishEffectRadius;
    private readonly List<RaycastHit2D> _collisionHits = new();
    private static readonly Comparison<RaycastHit2D> CompareHitsByDistance = (firstHit, secondHit) => firstHit.distance.CompareTo(secondHit.distance);
    private Vector2 _flightDirection;
    private float _remainingLifetime;
    private bool _isFlying;
    private bool _hasFinishedFlight;
    private CircleCollider2D _hitbox;
    protected internal bool IsFlying => _isFlying;

    protected ProjectileData Data { get; private set; }
    protected int ExtraPiercing { get; private set; }
    private readonly HashSet<IDamageable> _hitTargets = new();
    public event Action Finished;
    public static event Action<Projectile> Launched;
    public static event Action<Projectile, ActorHealth, float> TargetHit;
    public ProjectileData ShotData => Data;
    public void SetPiercing(int piercingCount) => ExtraPiercing = Mathf.Max(0, piercingCount);

    public virtual void Launch(ProjectileData projectileData)
    {
        if (_hitbox == null)
        {
            _hitbox = gameObject.AddComponent<CircleCollider2D>();
            _hitbox.isTrigger = true;
            _hitbox.radius = _collisionRadius;
        }
        projectileData.LayerMask = DamageCalculator.GetTargetMask(projectileData.Attacker, projectileData.LayerMask);
        ExtraPiercing = 0;
        _hitTargets.Clear();
        if (projectileData.Attacker != null && !projectileData.StatsApplied)
        {
            ActorStats attackerStats = projectileData.Attacker;
            float flightRange = attackerStats.GetProjectileRange(projectileData.Speed * projectileData.LifeTime);
            projectileData.Speed = attackerStats.GetProjectileSpeed(projectileData.Speed);
            projectileData.LifeTime = flightRange / projectileData.Speed;
            if (projectileData.DamageType == EDamageType.Physical ||
                (projectileData.DamageType == EDamageType.Magic && UnityEngine.Random.value < 0.2f))
                ExtraPiercing = Mathf.Max(0, Mathf.FloorToInt(attackerStats.ProjectilePiercing.Value));
        }
        if (projectileData.SourceWeapon != null)
            ExtraPiercing += projectileData.SourceWeapon.TargetLimit - 1;
        projectileData.StatsApplied = true;
        Data = projectileData;
        SetDirection(projectileData.Direction);
        _remainingLifetime = projectileData.LifeTime;
        _isFlying = true;
        _hasFinishedFlight = false;

        if (!projectileData.IgnoreItemEffects) Launched?.Invoke(this);
    }

    protected void SetDirection(Vector2 flightDirection)
    {
        _flightDirection = flightDirection.normalized;
        float flightAngle = Mathf.Atan2(_flightDirection.y, _flightDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, flightAngle);
    }

    private void FixedUpdate()
    {
        if (!_isFlying)
            return;
        float simulationDeltaTime = Mathf.Min(Time.fixedDeltaTime, _remainingLifetime);
        if (simulationDeltaTime <= 0f)
        {
            OnLifetimeExpired();
            return;
        }

        _remainingLifetime -= simulationDeltaTime;
        Vector2 movement = _flightDirection * (Mathf.Max(0f, Data.Speed) * simulationDeltaTime);
        float movementDistance = movement.magnitude;
        if (movementDistance <= 0f)
        {
            if (_isFlying && _remainingLifetime <= 0f)
                OnLifetimeExpired();
            return;
        }
        Vector2 movementDirection = movement / movementDistance;
        if (_flightDirection != movementDirection)
            SetDirection(movementDirection);
        ContactFilter2D collisionFilter = new ContactFilter2D();
        collisionFilter.SetLayerMask(Data.LayerMask);
        collisionFilter.useTriggers = true;
        Physics2D.CircleCast(transform.position, _collisionRadius, _flightDirection, collisionFilter, _collisionHits, movementDistance);
        _collisionHits.Sort(CompareHitsByDistance);
        Vector3 movementStartPosition = transform.position;
        foreach (RaycastHit2D collisionHit in _collisionHits)
        {
            if (!CanHit(collisionHit.collider))
                continue;
            transform.position = movementStartPosition + (Vector3)(_flightDirection * collisionHit.distance);
            OnHit(collisionHit.collider);
            if (!_isFlying)
                return;
        }
        transform.position = movementStartPosition + (Vector3)(_flightDirection * movementDistance);
        if (_isFlying && _remainingLifetime <= 0f)
            OnLifetimeExpired();
    }

    protected virtual bool CanHit(Collider2D targetCollider) => CanHit(targetCollider, enemiesAndBreakablesOnly: false);

    protected bool CanHit(Collider2D targetCollider, bool enemiesAndBreakablesOnly)
    {
        if ((Data.LayerMask.value & (1 << targetCollider.gameObject.layer)) == 0)
            return false;
        IDamageable target = targetCollider.GetComponentInParent<IDamageable>();
        if (target == null)
            return !targetCollider.isTrigger;

        if (target.IsDead || _hitTargets.Contains(target) || (enemiesAndBreakablesOnly && !IsEnemyOrBreakable(target)))
            return false;

        ActorStats attacker = Data.Attacker;
        return !(target is ActorHealth health)
            || ((attacker == null || health != attacker.GetComponent<ActorHealth>()) && health.AcceptsDamageFrom(attacker));
    }

    protected static bool IsEnemyOrBreakable(IDamageable target) =>
        target is ActorHealth health ? health.TryGetComponent<Enemy>(out _) : target != null;

    public virtual void OnHit(Collider2D targetCollider)
    {
        if (!_isFlying)
            return;
        IDamageable damageableTarget = targetCollider.GetComponentInParent<IDamageable>();
        if (damageableTarget != null)
        {
            _hitTargets.Add(damageableTarget);
            if (Data.Attacker == null && Data.SourceWeapon != null)
            {
                Finish();
                return;
            }
            float dealtDamage = DamageCalculator.DealCriticalDamage(damageableTarget, Data.Damage, Data.DamageType, Data.Attacker);
            if (dealtDamage > 0f)
            {
                if (!damageableTarget.IsDead && Data.EffectOnHit != null)
                    targetCollider.GetComponentInParent<EffectHandler>()?.AddEffect(Data.EffectOnHit);
                if (Data.SourceWeapon != null && Data.SourceWeapon.OwnerStats == Data.Attacker)
                {
                    EAttackType attackType = Data.DamageType == EDamageType.Magic ? EAttackType.Magic : EAttackType.Range;
                    Data.SourceWeapon.NotifyHit(damageableTarget, attackType, targetCollider.ClosestPoint(transform.position));
                }
            }
            if (damageableTarget is ActorHealth targetHealth)
            {
                if (!Data.IgnoreItemEffects)
                    TargetHit?.Invoke(this, targetHealth, dealtDamage);
            }
            if (_hitTargets.Count > ExtraPiercing)
                Finish();
            return;
        }
        Finish();
    }

    protected virtual void OnLifetimeExpired() => Finish();
    protected void StopFlight() => _isFlying = false;

    protected internal void Finish()
    {
        if (_hasFinishedFlight)
            return;
        _hasFinishedFlight = true;
        _isFlying = false;
        if (_finishEffectRadius > 0f)
            PlayFinishEffect(_finishEffectRadius);
        Finished?.Invoke();
    }

    protected void PlayFinishEffect(float radius)
    {
        if (!string.IsNullOrEmpty(_finishEffectId) && TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned)
            NetworkEffects.Play(networkObject.NetworkManager, _finishEffectId, transform.position, radius);
    }

    protected virtual void OnDisable()
    {
        _isFlying = false;
        _flightDirection = Vector2.zero;
        _remainingLifetime = 0f;
        _collisionHits.Clear();
        _hitTargets.Clear();
        ExtraPiercing = 0;
        Data = default;
        Finished = null;
    }

}
