using UnityEngine;

public sealed class BodyguardSkewerSpell : Spell
{
    private BodyguardSkewer _skewer;

    public float Distance => SpellData.GetRange(_ownerStats);

    protected override void Cast(SpellCastData data)
    {
        if (_skewer != null)
            return;

        Vector2 direction = data.Direction.sqrMagnitude > 0.000001f
            ? data.Direction.normalized : _owner.GetComponentInChildren<ActorHand>().AimDirection;
        var driver = new GameObject("Bodyguard Skewer");
        driver.transform.position = _owner.transform.position;
        _skewer = driver.AddComponent<BodyguardSkewer>();
        _skewer.Begin(_owner.GetComponent<ActorHealth>(), direction, (BodyguardSkewerConfig)SpellData, Distance);
    }

    protected override string GetCastError(SpellCastData data)
    {
        if (_skewer != null)
            return "Рывок уже выполняется";
        return _ownerStats.MoveSpeed.Value <= 0f ? "Вы не можете двигаться" : null;
    }

    public override void Deactivate()
    {
        if (_skewer != null)
            _skewer.Finish();
        base.Deactivate();
    }
}
