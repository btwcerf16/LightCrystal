using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public sealed class BodyguardRescueSpell : Spell
{
    private readonly List<NetworkObject> _targets = new();

    protected override string GetCastError(SpellCastData data)
    {
        _targets.Clear();
        Vector2 direction = data.Direction.sqrMagnitude > 0.000001f
            ? data.Direction.normalized : _owner.GetComponentInChildren<ActorHand>().AimDirection;
        float range = _ownerStats.ViewDistance.Value;
        float angle = _ownerStats.ViewAngle.Value;
        if (range <= 0f || angle <= 0f)
            return "Нет союзников в поле зрения";

        foreach (NetworkClient client in _owner.GetComponent<NetworkObject>().NetworkManager.ConnectedClientsList)
        {
            NetworkObject player = client.PlayerObject;
            if (player == null || !player.IsSpawned || player.gameObject == _owner)
                continue;
            if (player.GetComponent<ActorHealth>().IsDead && !player.GetComponent<EffectHandler>().IsDowned)
                continue;

            Vector2 offset = player.transform.position - _owner.transform.position;
            if (offset.sqrMagnitude <= range * range && Vector2.Angle(direction, offset) <= angle * 0.5f)
                _targets.Add(player);
        }

        return _targets.Count == 0 ? "Нет союзников в поле зрения" : null;
    }

    protected override void Cast(SpellCastData data)
    {
        BodyguardRescueConfig config = (BodyguardRescueConfig)SpellData;
        foreach (NetworkObject player in _targets)
        {
            if (player == null || !player.IsSpawned)
                continue;

            Vector2 towardCaster = _owner.transform.position - player.transform.position;
            float distance = Mathf.Max(0f, towardCaster.magnitude - config.StopDistance);
            player.GetComponent<PlayableActorMovement>().ApplyKnockback(
                towardCaster, distance * 2f / config.PullDuration, config.PullDuration);
            player.GetComponent<EffectHandler>().AddEffect(config.Recovery);
        }
        _targets.Clear();
    }
}
