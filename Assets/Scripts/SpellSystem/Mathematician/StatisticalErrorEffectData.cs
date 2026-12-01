using UnityEngine;

[CreateAssetMenu(menuName = "Effects/Mathematician/Statistical Error")]
public sealed class StatisticalErrorEffectData : EffectData
{
    public override string GetApplyError(GameObject owner) =>
        owner.TryGetComponent(out ActorHealth health) && health.HasNextHitAbsorption
            ? "Защита от следующего удара уже активна"
            : null;

    public override Effect CreateEffect(GameObject owner)
    {
        StatisticalErrorEffect effect = owner.AddComponent<StatisticalErrorEffect>();
        effect.Initialize(this);
        return effect;
    }
}
