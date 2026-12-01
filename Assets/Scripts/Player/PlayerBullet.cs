using UnityEngine;

/// <summary>
/// 플레이어 탄환. 적에게 닿으면 피해를 주고 명중 이펙트를 남긴다.
/// </summary>
public class PlayerBullet : Bullet
{
    protected override float HitBoxScale => 0.85f;
    protected override float TrailWidthPerScale => 0.85f;

    internal override void OnHitBoxEnter(Collider2D other)
    {
        if (!other.CompareTag("Enemy")) return;

        hitBox.Disarm();
        if (other.TryGetComponent(out EnemyAnimController enemy))
        {
            enemy.TakeDamage(damage, DamageType.Hit, hitBox.transform.position);
        }

        FxSpawner.Instance.SpawnBulletHit(transform.position);
        Destroy(gameObject);
    }
}
