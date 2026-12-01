using UnityEngine;

public abstract class EffectData : ScriptableObject
{
    public string EffectName;
    [Min(0.01f)] public float EffectDuration = 5f;
    [TextArea] public string EffectDescription;
    [TextArea] public string EffectStats;
    public Sprite SpriteIcon;
    public Color EffectColor = Color.white;
    public bool IsBuff;
    public bool IsPermanent;
    public EActorStatus Status;
    [Tooltip("Also shorten this debuff with effect resistance when it has no status flag.")]
    public bool AffectedByEffectResistance;
    public bool CanPurged = true;
    public bool Stackable;
    [Tooltip("Maximum stacks sharing one timer when Stackable is disabled."), Min(1)] public int MaxSharedStacks = 1;
    public bool RestartOnReapply = true;
    [Header("Actor visuals")]
    public bool TintActor;
    [Range(0f, 1f)] public float ActorTintStrength = 0.7f;

    public virtual string GetApplyError(GameObject owner) => null;

    public abstract Effect CreateEffect(GameObject owner);

    public string FormatText(string template)
    {
        return TooltipText.Format(this, template);
    }
}
