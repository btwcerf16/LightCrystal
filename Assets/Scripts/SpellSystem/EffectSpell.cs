public sealed class EffectSpell : Spell
{
    protected override string GetCastError(SpellCastData data) =>
        ((EffectSpellConfig)SpellData).Effect?.GetApplyError(gameObject);

    protected override void Cast(SpellCastData data)
    {
        GetComponent<EffectHandler>().AddEffect(((EffectSpellConfig)SpellData).Effect);
    }
}
