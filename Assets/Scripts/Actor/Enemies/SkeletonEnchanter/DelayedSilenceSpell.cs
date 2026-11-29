using Unity.Netcode;
using UnityEngine;

public sealed class DelayedSilenceSpell : Spell
{
    private readonly RaycastHit2D[] _wallHits = new RaycastHit2D[1];

    public override bool CanCast(SpellCastData data) => data.Target != null
        && data.Target.TryGetComponent<ActorHealth>(out var health) && !health.IsDead
        && data.Target.TryGetComponent<PlayerInputReader>(out _);

    protected override void Cast(SpellCastData data)
    {
        if (!CanCast(data) || !data.Target.TryGetComponent(out NetworkObject player)
            || !player.IsSpawned || !player.NetworkManager.IsServer
            || !data.Target.TryGetComponent(out EffectHandler effects))
            return;

        var config = (DelayedSilenceConfig)SpellData;
        var stats = data.Target.GetComponent<ActorStats>();
        var hand = data.Target.GetComponentInChildren<ActorHand>();
        if (!TryFindRunePosition(stats, hand.AimDirection, config.RuneDistance, out Vector2 position))
            return;

        SilenceRune rune = Instantiate(config.RunePrefab, position, Quaternion.identity);
        rune.NetworkObject.Spawn(destroyWithScene: true);
        if (!rune.NetworkObject.TrySetParent(player, worldPositionStays: true)
            || effects.AddEffect(config.Mark, config.Delay) is not SilenceMarkEffect mark)
        {
            rune.NetworkObject.Despawn();
            return;
        }

        mark.SetRune(rune, config.Silence, config.SilenceDuration);
        rune.Died += mark.Cancel;
        rune.StartCountdown(mark.TimeRemaining);
    }

    private bool TryFindRunePosition(ActorStats target, Vector2 aim, float distance, out Vector2 position)
    {
        const float edgeMargin = 10f;
        const float clearance = 0.3f;
        const int attempts = 12;
        float minimumAngle = target.ViewAngle.Value * 0.5f + edgeMargin;
        if (minimumAngle >= 180f)
        {
            distance = Mathf.Max(distance, target.ViewDistance.Value + clearance);
            minimumAngle = 0f;
        }

        var walls = new ContactFilter2D { useTriggers = false };
        walls.SetLayerMask(LayerMask.GetMask("Default"));
        float firstAngle = Random.value;
        for (int i = 0; i < attempts; i++)
        {
            float fraction = Mathf.Repeat(firstAngle + (float)i / attempts, 1f);
            float angle = Mathf.Lerp(minimumAngle, 360f - minimumAngle, fraction);
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * aim;
            if (Physics2D.CircleCast(target.transform.position, clearance, direction, walls, _wallHits, distance) == 0)
            {
                position = (Vector2)target.transform.position + direction * distance;
                return true;
            }
        }

        position = default;
        return false;
    }
}
