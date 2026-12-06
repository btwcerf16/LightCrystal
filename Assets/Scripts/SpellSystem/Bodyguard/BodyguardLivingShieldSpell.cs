using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public sealed class BodyguardLivingShieldSpell : Spell
{
    private readonly Dictionary<ActorHealth, Func<ActorStats, (ActorHealth Protector, float Fraction)>> _protected = new();
    private readonly HashSet<ActorHealth> _nearby = new();
    private readonly List<ActorHealth> _removed = new();
    private NetworkObject _networkObject;
    private ActorHealth _health;
    private Effect _activeProtection;

    public override void Activate()
    {
        base.Activate();
        _networkObject = _owner.GetComponent<NetworkObject>();
        _health = _owner.GetComponent<ActorHealth>();
    }

    protected override void Cast(SpellCastData data)
    {
        var config = (BodyguardLivingShieldConfig)SpellData;
        _activeProtection = _ownerEffects.AddEffect(config.ActiveEffect, config.ActiveDuration);
        RefreshTargets();
    }

    private void FixedUpdate()
    {
        if (_health == null || _health.IsDead || !_networkObject.IsSpawned)
        {
            ClearTargets();
            if (_activeProtection != null)
            {
                _ownerEffects.RemoveEffect(_activeProtection);
                _activeProtection = null;
            }
            return;
        }
        RefreshTargets();
    }

    private float RedirectFraction => _activeProtection != null && _activeProtection.TimeRemaining > 0f
        ? 1f : CooldownRemaining <= 0f ? ((BodyguardLivingShieldConfig)SpellData).PassiveFraction : 0f;

    private void RefreshTargets()
    {
        if (!IsActive || RedirectFraction <= 0f)
        {
            ClearTargets();
            return;
        }

        float radius = ((BodyguardLivingShieldConfig)SpellData).Radius;
        _nearby.Clear();
        foreach (NetworkClient client in _networkObject.NetworkManager.ConnectedClientsList)
        {
            NetworkObject player = client.PlayerObject;
            if (player == null || !player.IsSpawned || player == _networkObject
                || ((Vector2)(player.transform.position - _owner.transform.position)).sqrMagnitude > radius * radius)
                continue;
            ActorHealth ally = player.GetComponent<ActorHealth>();
            if (!ally.IsDead)
                _nearby.Add(ally);
        }

        _removed.Clear();
        foreach (var registration in _protected)
        {
            ActorHealth ally = registration.Key;
            if (ally != null && _nearby.Contains(ally))
                continue;
            if (ally != null)
                ally.UnregisterDamageRedirect(registration.Value);
            _removed.Add(ally);
        }
        foreach (ActorHealth ally in _removed)
            _protected.Remove(ally);

        foreach (ActorHealth ally in _nearby)
        {
            if (_protected.ContainsKey(ally))
                continue;
            Func<ActorStats, (ActorHealth Protector, float Fraction)> redirect =
                attacker => GetRedirect(ally, attacker);
            if (ally.TryRegisterDamageRedirect(redirect))
                _protected.Add(ally, redirect);
        }
    }

    private (ActorHealth Protector, float Fraction) GetRedirect(ActorHealth ally, ActorStats attacker)
    {
        float radius = ((BodyguardLivingShieldConfig)SpellData).Radius;
        if (!IsActive || _health.IsDead || !_networkObject.IsSpawned
            || (attacker != null && attacker.CompareTag("Player"))
            || ((Vector2)(ally.transform.position - _owner.transform.position)).sqrMagnitude > radius * radius)
            return default;
        return (_health, RedirectFraction);
    }

    public override void Deactivate()
    {
        ClearTargets();
        if (_activeProtection != null)
        {
            _ownerEffects.RemoveEffect(_activeProtection);
            _activeProtection = null;
        }
        base.Deactivate();
    }

    private void ClearTargets()
    {
        foreach (var registration in _protected)
            if (registration.Key != null)
                registration.Key.UnregisterDamageRedirect(registration.Value);
        _protected.Clear();
    }

    private void OnDestroy() => ClearTargets();
}
