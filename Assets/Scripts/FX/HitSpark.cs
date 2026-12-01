using UnityEngine;

/// <summary>
/// 피격 지점 반대 방향으로 튀며 사라지는 불꽃 한 조각.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class HitSpark : MonoBehaviour
{
    const int Lifetime = 30;

    Transform tf;
    SpriteRenderer spriteRenderer;
    Vector2 distance;
    Color color;
    int delay;

    void Awake()
    {
        tf = transform;
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Play(Color sparkColor, Vector2 damagePosition)
    {
        delay = Lifetime;
        color = sparkColor;
        // 머티리얼을 복제하지 않도록 렌더러 색으로 물들인다(배칭 유지)
        spriteRenderer.color = sparkColor;

        tf.localScale = new Vector3(0.1f, 0.1f, 0.1f);
        Vector3 position = tf.position;
        distance = new Vector2(
            damagePosition.x - position.x + Random.Range(-0.1f, 0.1f),
            damagePosition.y - position.y + Random.Range(-0.1f, 0.1f));
    }

    void FixedUpdate()
    {
        if (delay == 0)
        {
            Destroy(gameObject);
            return;
        }

        delay--;
        tf.Translate(-(distance.x / 80f) * delay, -(distance.y / 80f) * delay, 0f);
        color.a = (1f / Lifetime) * delay;
        spriteRenderer.color = color;
    }
}
