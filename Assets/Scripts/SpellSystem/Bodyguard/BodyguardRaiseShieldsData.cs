using UnityEngine;

[CreateAssetMenu(menuName = "Effects/Bodyguard/Raise Shields")]
public sealed class BodyguardRaiseShieldsData : EffectData
{
    [Range(0f, 1f)] public float Resistance = 0.8f;
    [Min(0f)] public float MinimumDamage = 10f;
    [Min(0f)] public float MaximumDamage = 30f;
    [Min(0.01f)] public float Radius = 2.5f;
    public float ResistancePercent => Resistance * 100f;

    public override Effect CreateEffect(GameObject owner)
    {
        var effect = owner.AddComponent<BodyguardRaiseShields>();
        effect.Initialize(this);
        return effect;
    }
}
