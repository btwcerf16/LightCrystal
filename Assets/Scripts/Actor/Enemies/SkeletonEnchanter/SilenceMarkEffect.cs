public sealed class SilenceMarkEffect : Effect
{
    private EffectData _silence;
    private float _duration;
    private SilenceRune _rune;

    public void SetRune(SilenceRune rune, EffectData silence, float duration)
    {
        ReleaseRune();
        _rune = rune;
        _silence = silence;
        _duration = duration;
    }

    public void Cancel() => GetComponent<EffectHandler>().RemoveEffect(this);

    public override void EffectEnd(ActorStats owner)
    {
        bool shouldSilence = TimeRemaining <= 0f && _rune != null && _rune.IsSpawned
            && !_rune.IsDead && !owner.GetComponent<ActorHealth>().IsDead;
        ReleaseRune();
        if (shouldSilence)
            owner.GetComponent<EffectHandler>().AddEffect(_silence, _duration);
    }

    private void ReleaseRune()
    {
        if (_rune == null)
            return;

        _rune.Died -= Cancel;
        if (_rune.IsSpawned && !_rune.NetworkManager.ShutdownInProgress)
            _rune.NetworkObject.Despawn();
        _rune = null;
    }
}
