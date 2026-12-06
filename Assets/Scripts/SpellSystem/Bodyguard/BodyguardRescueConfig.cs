using UnityEngine;

[CreateAssetMenu(menuName = "Spells/Bodyguard/Rescue")]
public sealed class BodyguardRescueConfig : SpellConfig
{
    public EffectData Recovery;
    [Min(0.01f)] public float PullDuration = 0.3f;
    [Min(0f)] public float StopDistance = 0.65f;

    public override float GetRange(ActorStats owner) => owner.ViewDistance.Value;
    public override Spell AddSpell(GameObject owner) => owner.AddComponent<BodyguardRescueSpell>();
}
