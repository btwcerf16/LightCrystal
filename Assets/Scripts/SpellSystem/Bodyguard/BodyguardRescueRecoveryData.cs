using UnityEngine;

[CreateAssetMenu(menuName = "Effects/Bodyguard/Rescue Recovery")]
public sealed class BodyguardRescueRecoveryData : EffectData
{
    [Range(0f, 1f)] public float HealthPerSecond = 0.05f;
    [Range(0f, 1f)] public float SanityPerSecond = 0.08f;
    public float HealthPercent => HealthPerSecond * 100f;
    public float SanityPercent => SanityPerSecond * 100f;

    public override Effect CreateEffect(GameObject owner)
    {
        var effect = owner.AddComponent<BodyguardRescueRecovery>();
        effect.Initialize(this);
        return effect;
    }
}
