using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer), typeof(Rigidbody2D), typeof(CircleCollider2D))]
public sealed class FishingFloat : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float _returnSpeed = 24f;

    private readonly HashSet<Enemy> _pulledEnemies = new();
    private Rigidbody2D _body;
    private CircleCollider2D _pullTrigger;
    private FishingRodWeapon _rod;
    private Vector2 _destination;
    private Vector2 _visualTarget;
    private float _speed;
    private bool _reachedRod;

    internal Vector2 Position { get; private set; }
    internal bool IsReleased => gameObject.activeSelf;
    internal bool IsReturning { get; private set; }

    private void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        _pullTrigger = GetComponent<CircleCollider2D>();
    }

    internal void Launch(FishingRodWeapon rod, Vector2 origin, Vector2 displacement, float speed)
    {
        _rod = rod;
        Position = origin;
        _destination = origin + displacement;
        _speed = speed;
        gameObject.SetActive(true);
        ApplyPosition();
        _body.position = origin;
        _body.simulated = true;
    }

    internal void ShowAt(Vector2 position)
    {
        _visualTarget = position;
        if (IsReleased)
            return;

        Position = position;
        gameObject.SetActive(true);
        ApplyPosition();
    }

    internal void BeginReturn()
    {
        _body.position = Position;
        IsReturning = true;
    }

    internal void Stop()
    {
        if (IsReleased)
            gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        _pullTrigger.enabled = false;
        _body.simulated = false;
        _pulledEnemies.Clear();
        _rod = null;
        _reachedRod = false;
        IsReturning = false;
    }

    private void Update()
    {
        if (_rod == null)
        {
            Position = Vector2.MoveTowards(Position, _visualTarget, _returnSpeed * Time.deltaTime);
            return;
        }

        if (!IsReturning)
            Position = Vector2.MoveTowards(Position, _destination, _speed * Time.deltaTime);
    }

    internal void ApplyPosition()
    {
        Vector3 worldPosition = transform.position;
        worldPosition.x = Position.x;
        worldPosition.y = Position.y;
        transform.SetPositionAndRotation(worldPosition, Quaternion.identity);
    }

    private void FixedUpdate()
    {
        if (!IsReturning)
            return;

        if (_reachedRod)
        {
            Stop();
            return;
        }

        if (!_pullTrigger.enabled)
        {
            // Give physics a step at the turn to report initial overlaps.
            _pullTrigger.enabled = true;
            return;
        }

        Vector2 tip = _rod.RodTip;
        Position = Vector2.MoveTowards(Position, tip, _returnSpeed * Time.fixedDeltaTime);
        _body.MovePosition(Position);
        _reachedRod = Position == tip;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsReturning || _rod == null || !_rod.IsEquipped)
            return;

        Enemy enemy = _rod.GetPullTarget(other);
        if (enemy == null || !_pulledEnemies.Add(enemy))
            return;

        ActorStats attacker = _rod.OwnerStats;
        ActorHealth target = enemy.GetComponent<ActorHealth>();
        Vector2 towardPlayer = attacker.transform.position - enemy.transform.position;
        float distance = towardPlayer.magnitude;
        float dealtDamage = target.TakeDamage(distance * 0.5f, EDamageType.Physical, attacker);
        if (towardPlayer.sqrMagnitude > 0.000001f)
            enemy.ApplyKnockback(towardPlayer, distance * 4f, 0.5f);
        if (dealtDamage > 0f)
            _rod.NotifyHit(target, _rod.SecondaryAttackType, other.ClosestPoint(Position));
    }
}
