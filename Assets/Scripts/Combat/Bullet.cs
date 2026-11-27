using UnityEngine;

/// <summary>
/// 플레이어/적 탄환의 공통 동작: 직진, 화면 밖 회수, 충돌 판정 관리.
/// </summary>
[RequireComponent(typeof(TrailRenderer))]
public abstract class Bullet : PooledBehaviour
{
    const float BoundsX = 4f;
    const float BoundsY = 7f;

    [SerializeField] HitBox hitBoxPrefab;

    protected HitBox hitBox;
    protected int damage;

    Transform tf;
    TrailRenderer trail;
    Vector3 velocity;

    /// <summary>탄환 크기 대비 충돌 판정 크기.</summary>
    protected abstract float HitBoxScale { get; }
    /// <summary>탄환 크기 대비 궤적 굵기.</summary>
    protected abstract float TrailWidthPerScale { get; }

    protected virtual void Awake()
    {
        tf = transform;
        trail = GetComponent<TrailRenderer>();

        // 충돌 판정은 탄환마다 한 번만 만들고 재사용한다
        hitBox = Instantiate(hitBoxPrefab, tf);
        Transform hitBoxTf = hitBox.transform;
        hitBoxTf.localPosition = Vector3.zero;
        hitBoxTf.localScale *= HitBoxScale;
        hitBox.Bind(this);
    }

    /// <summary>위치/회전/크기를 정한 뒤 호출한다. 탄환은 자신의 -Y 방향으로 날아간다.</summary>
    public void Launch(float speed, int bulletDamage)
    {
        damage = bulletDamage;
        velocity = new Vector3(0f, -speed, 0f);

        trail.startWidth = tf.localScale.x * TrailWidthPerScale;
        trail.Clear();

        hitBox.Arm();
        OnLaunch();
    }

    protected virtual void OnLaunch() { }

    protected void Stop()
    {
        velocity = Vector3.zero;
    }

    void FixedUpdate()
    {
        tf.Translate(velocity);

        Vector3 position = tf.position;
        if (Mathf.Abs(position.x) > BoundsX || Mathf.Abs(position.y) > BoundsY)
        {
            Release();
        }
    }

    /// <summary>충돌 판정이 다른 콜라이더와 겹쳤을 때 HitBox가 호출한다.</summary>
    internal abstract void OnHitBoxEnter(Collider2D other);
}
