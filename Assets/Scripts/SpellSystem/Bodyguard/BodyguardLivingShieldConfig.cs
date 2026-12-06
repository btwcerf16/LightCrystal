using UnityEngine;

[CreateAssetMenu(menuName = "Spells/Bodyguard/Living Shield")]
public sealed class BodyguardLivingShieldConfig : SpellConfig
{
    [Min(0.01f)] public float Radius = 3f;
    [Range(0f, 1f)] public float PassiveFraction = 0.2f;
    [Min(0.01f)] public float ActiveDuration = 5f;
    public EffectData ActiveEffect;
    public float PassivePercent => PassiveFraction * 100f;

    public override float GetRange(ActorStats owner) => Radius;
    public override Spell AddSpell(GameObject owner) => owner.AddComponent<BodyguardLivingShieldSpell>();
}
