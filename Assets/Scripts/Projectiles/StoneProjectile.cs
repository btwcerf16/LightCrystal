using UnityEngine;

public sealed class StoneProjectile : Projectile
{
    protected override bool CanHit(Collider2D targetCollider) => CanHit(targetCollider, enemiesAndBreakablesOnly: true);
}
