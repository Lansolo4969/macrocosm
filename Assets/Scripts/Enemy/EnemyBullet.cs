using UnityEngine;

/// <summary>
/// 적 탄환. 플레이어에게 닿으면 피해를 주고 소멸 애니메이션을 재생한다.
/// </summary>
public class EnemyBullet : Bullet
{
    static readonly int CollisionTrigger = Animator.StringToHash("Collision_Trigger");

    Animator animator;
    SpriteRenderer spriteRenderer;
    Sprite defaultSprite;

    protected override float HitBoxScale => 0.13f;
    protected override float TrailWidthPerScale => 0.23f;

    protected override void Awake()
    {
        base.Awake();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        defaultSprite = spriteRenderer.sprite;
    }

    protected override void OnLaunch()
    {
        // 재사용 시 소멸 애니메이션의 마지막 프레임이 남지 않게 한다
        spriteRenderer.sprite = defaultSprite;
    }

    internal override void OnHitBoxEnter(Collider2D other)
    {
        if (!other.CompareTag("Player_ani")) return;

        hitBox.Disarm();
        PlayerHud.Instance.TakeDamage(damage, hitBox.transform.position);
        Stop();
        animator.SetTrigger(CollisionTrigger);
    }

    // 애니메이션 이벤트(Collision_FX): 소멸 애니메이션 종료
    public void End()
    {
        Release();
    }
}
