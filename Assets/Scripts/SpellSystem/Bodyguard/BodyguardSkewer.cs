using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public sealed class BodyguardSkewer : MonoBehaviour
{
    private readonly Dictionary<ActorHealth, Effect> _carried = new();
    private readonly List<Collider2D> _hits = new();
    private readonly RaycastHit2D[] _wallHits = new RaycastHit2D[8];
    private BodyguardSkewerConfig _config;
    private ActorHealth _caster;
    private Vector2 _direction;
    private float _remaining;
    private float _speed;
    private bool _finished;

    internal void Begin(ActorHealth caster, Vector2 direction, BodyguardSkewerConfig config)
    {
        _caster = caster;
        _direction = direction;
        _config = config;
        _remaining = config.Distance;
        _speed = config.Distance / config.Duration;
        Grab(caster);
    }

    private void FixedUpdate()
    {
        if (_caster == null || _caster.IsDead || !_caster.gameObject.activeInHierarchy || _remaining <= 0f)
        {
            Finish();
            return;
        }

        float stepTime = Time.fixedDeltaTime;
        float step = Mathf.Min(_remaining, _speed * stepTime);
        Vector2 center = transform.position;
        var wallFilter = new ContactFilter2D { useTriggers = false };
        wallFilter.SetLayerMask(_config.WallMask);
        int wallCount = Physics2D.CircleCast(center, 0.24f, _direction, wallFilter, _wallHits, step);
        if (wallCount > 0)
        {
            for (int i = 0; i < wallCount; i++)
                step = Mathf.Min(step, Mathf.Max(0f, _wallHits[i].distance - 0.02f));
            _remaining = step;
        }

        var targets = new ContactFilter2D { useTriggers = true };
        targets.SetLayerMask(DamageCalculator.CombatLayers);
        Physics2D.OverlapCircle(center, _config.Radius, targets, _hits);
        foreach (Collider2D hit in _hits)
        {
            ActorHealth actor = hit.GetComponentInParent<ActorHealth>();
            if (actor == null || _carried.ContainsKey(actor) || !CanCarry(actor))
                continue;
            Grab(actor);
        }

        Vector2 next = center + _direction * step;
        foreach (ActorHealth actor in _carried.Keys)
        {
            if (actor == null || !actor.gameObject.activeInHierarchy || (actor != _caster && !CanCarry(actor)))
                continue;

            Vector2 offset = (Vector2)actor.transform.position - center;
            Vector2 lateral = offset - _direction * Vector2.Dot(offset, _direction);
            Vector2 target = actor == _caster ? next
                : next + _direction * (_config.Radius * 0.65f) + Vector2.ClampMagnitude(lateral, _config.Radius * 0.7f);
            Vector2 displacement = Vector2.ClampMagnitude(target - (Vector2)actor.transform.position, _speed * stepTime * 1.5f);
            PushStep(actor, displacement, stepTime);
        }

        transform.position = next;
        _remaining -= step;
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
        float duration = _remaining / _speed + Time.fixedDeltaTime * 2f;
        Effect stun = actor.GetComponent<EffectHandler>().AddEffect(_config.Stun, duration);
        if (stun != null)
            _carried.Add(actor, stun);
    }

    private static void PushStep(ActorHealth actor, Vector2 displacement, float stepTime)
    {
        float speed = displacement.magnitude / stepTime;
        if (actor.TryGetComponent(out PlayableActorMovement movement))
        {
            // Player forces decay before movement, so the first of two steps has half strength.
            movement.ApplyKnockback(displacement, speed * 2f, stepTime * 2f);
        }
        else if (actor.TryGetComponent(out Enemy enemy))
        {
            enemy.ApplyKnockback(displacement, speed, stepTime);
        }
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
