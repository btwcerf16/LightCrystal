public sealed class BodyguardRescueRecovery : Effect
{
    private ActorHealth _health;
    private ActorSanity _sanity;

    public override void EffectStart(ActorStats owner)
    {
        _health = owner.GetComponent<ActorHealth>();
        _sanity = owner.GetComponent<ActorSanity>();
    }

    public override void EffectTick(ActorStats owner, float deltaTime)
    {
        var config = (BodyguardRescueRecoveryData)EffectData;
        _health.Heal(owner.MaxHealth.Value * config.HealthPerSecond * deltaTime);
        _sanity.RestoreSanity(owner.MaxSanity.Value * config.SanityPerSecond * deltaTime);
    }
}
