using UnityEngine;

[CreateAssetMenu(menuName = "Spells/Bodyguard/Skewer")]
public sealed class BodyguardSkewerConfig : SpellConfig
{
    [Min(0.01f)] public float Distance = 6f;
    [Min(0.01f)] public float Radius = 1f;
    [Min(0.01f)] public float Duration = 0.5f;
    public string[] TargetTags = { "Player", "Enemy" };
    public LayerMask WallMask;
    public EffectData Stun;

    public override float GetRange(ActorStats owner) => Distance + (owner?.MoveSpeed.Value ?? 0f) / 3f;
    public override Spell AddSpell(GameObject owner) => owner.AddComponent<BodyguardSkewerSpell>();
}
