using UnityEngine;

/// <summary>
/// 적 탄환. 플레이어에게 닿으면 피해를 주고 소멸 애니메이션을 재생한다.
/// </summary>
public class EnemyBullet : Bullet, IEatable
{
    static readonly int CollisionTrigger = Animator.StringToHash("Collision_Trigger");

    Animator animator;

    protected override float HitBoxScale => 0.13f;
    protected override float TrailWidthPerScale => 0.23f;

    protected override void Awake()
    {
        base.Awake();
        animator = GetComponent<Animator>();
    }

    internal override void OnHitBoxEnter(Collider2D other)
    {
        if (!other.CompareTag("Player_ani")) return;

        hitBox.Disarm();
        PlayerHud.Instance.TakeDamage(damage, hitBox.transform.position);
        Stop();
        animator.SetTrigger(CollisionTrigger);
    }

    // 삼켜졌을 때(IEatable): 소멸 애니메이션 없이 바로 사라진다
    public void OnEaten(ref Morsel morsel)
    {
        hitBox.Disarm();
        Destroy(gameObject);
    }

    // 애니메이션 이벤트(Collision_FX): 소멸 애니메이션 종료
    public void End()
    {
        Destroy(gameObject);
    }
}
