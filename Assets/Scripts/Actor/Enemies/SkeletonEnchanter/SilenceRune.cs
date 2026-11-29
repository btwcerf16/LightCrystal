using System;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer), typeof(CircleCollider2D))]
public sealed class SilenceRune : NetworkBehaviour, IDamageable
{
    private readonly NetworkVariable<Vector2> _timing = new();
    private SpriteRenderer _renderer;
    private Color _color;
    private ActorVision _localVision;

    public event Action<float, float> HealthChanged;
    public event Action Died;
    public float CurrentHealth { get; private set; } = 1f;
    public float MaxHealth => 1f;
    public bool IsDead => CurrentHealth <= 0f;

    private void Awake()
    {
        _renderer = GetComponent<SpriteRenderer>();
        _color = _renderer.color;
    }

    public void StartCountdown(float duration)
    {
        _timing.Value = new Vector2((float)NetworkManager.ServerTime.Time, duration);
    }

    private void LateUpdate()
    {
        if (!IsSpawned || !IsClient || _timing.Value.y <= 0f)
            return;

        if (_localVision == null && NetworkManager.LocalClient.PlayerObject is NetworkObject player)
            _localVision = player.GetComponentInChildren<ActorVision>(true);

        _renderer.enabled = _localVision != null && _localVision.CanSee(transform.position);
        if (!_renderer.enabled)
            return;

        float elapsed = (float)NetworkManager.ServerTime.Time - _timing.Value.x;
        float progress = Mathf.Clamp01(elapsed / _timing.Value.y);
        float intensity = progress * progress;
        Color color = Color.Lerp(_color, Color.white, intensity * 0.75f);
        color.a = Mathf.Lerp(0.3f, 1f, intensity);
        _renderer.color = color;
    }

    public float TakeDamage(float amount, EDamageType damageType, ActorStats attacker = null)
    {
        if (!IsSpawned || !IsServer || IsDead || amount <= 0f
            || attacker == null || !attacker.TryGetComponent<PlayerInputReader>(out _))
            return 0f;

        float damage = Mathf.Min(CurrentHealth, amount);
        if (damage >= CurrentHealth)
            Kill();
        else
        {
            CurrentHealth -= damage;
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }
        return damage;
    }

    public float Heal(float amount) => 0f;

    public void Kill()
    {
        if (!IsSpawned || !IsServer || IsDead)
            return;

        CurrentHealth = 0f;
        HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        Died?.Invoke();
    }
}
