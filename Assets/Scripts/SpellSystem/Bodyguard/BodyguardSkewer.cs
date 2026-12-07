using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public sealed class BodyguardSkewer : MonoBehaviour
{
    private readonly Dictionary<ActorHealth, Effect> _carried = new();
    private Rigidbody2D _body;
    private BodyguardSkewerConfig _config;
    private ActorHealth _caster;
    private Vector2 _direction;
    private float _remaining;
    private float _speed;
    private bool _finished;
    private bool _readyToMove;

    internal void Begin(ActorHealth caster, Vector2 direction, BodyguardSkewerConfig config, float distance)
    {
        _caster = caster;
        _direction = direction;
        _config = config;
        _remaining = distance;
        _speed = distance / config.Duration;

        _body = GetComponent<Rigidbody2D>();
        _body.bodyType = RigidbodyType2D.Kinematic;
        _body.useFullKinematicContacts = true;
        CircleCollider2D trigger = GetComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        trigger.radius = config.Radius;

        Grab(caster);
    }

    private void FixedUpdate()
    {
        if (_caster == null || _caster.IsDead || !_caster.gameObject.activeInHierarchy || _remaining <= 0f)
        {
            Finish();
            return;
        }

        if (!_readyToMove)
        {
            _readyToMove = true;
            return;
        }

        float step = Mathf.Min(_remaining, _speed * Time.fixedDeltaTime);
        _body.MovePosition(_body.position + _direction * step);
        _remaining -= step;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_finished || _remaining <= 0f || _caster == null || _caster.IsDead)
            return;

        int layer = 1 << other.gameObject.layer;
        if (!other.isTrigger && (_config.WallMask.value & layer) != 0)
        {
            Vector2 origin = _body.position;
            Vector2 toWall = other.ClosestPoint(origin) - origin;
            if (toWall.sqrMagnitude <= 0.000001f || Vector2.Dot(toWall, _direction) > 0f)
                Finish();
            return;
        }

        if ((DamageCalculator.CombatLayers & layer) == 0)
            return;

        ActorHealth actor = other.GetComponentInParent<ActorHealth>();
        if (actor != null && !_carried.ContainsKey(actor) && CanCarry(actor))
            Grab(actor);
    }

    private bool CanCarry(ActorHealth actor)
    {
        foreach (string tag in _config.TargetTags)
        {
            if (!actor.CompareTag(tag))
                continue;
            return !actor.IsDead || actor.GetComponent<EffectHandler>().IsDowned;
        }
        return false;
    }

    private void Grab(ActorHealth actor)
    {
        float duration = _remaining / _speed;
        Effect stun = actor.GetComponent<EffectHandler>().AddEffect(
            _config.Stun, duration + Time.fixedDeltaTime * 2f);
        if (stun == null)
            return;

        _carried.Add(actor, stun);
        float strength = _speed * 2f;
        if (actor.TryGetComponent(out PlayableActorMovement movement))
            movement.ApplyKnockback(_direction, strength, duration);
        else if (actor.TryGetComponent(out Enemy enemy))
            enemy.ApplyKnockback(_direction, strength, duration);
    }

    internal void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        enabled = false;
        Release();
        Destroy(gameObject);
    }

    private void OnDestroy() => Release();

    private void Release()
    {
        foreach (var entry in _carried)
            if (entry.Key != null && entry.Value != null)
                entry.Key.GetComponent<EffectHandler>().RemoveEffect(entry.Value);
        _carried.Clear();
    }
}
