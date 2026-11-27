using UnityEngine;

/// <summary>
/// 탄환에 붙는 충돌 판정. 무엇에 맞았는지는 탄환(Bullet) 쪽에서 판단한다.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class HitBox : MonoBehaviour
{
    Bullet owner;
    CircleCollider2D circle;

    void Awake()
    {
        circle = GetComponent<CircleCollider2D>();
    }

    internal void Bind(Bullet bullet)
    {
        owner = bullet;
    }

    internal void Arm()
    {
        circle.enabled = true;
    }

    internal void Disarm()
    {
        circle.enabled = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // 한 물리 스텝에 여러 대상과 겹쳐도 한 번만 맞게 한다
        if (owner == null || !circle.enabled) return;
        owner.OnHitBoxEnter(other);
    }
}
