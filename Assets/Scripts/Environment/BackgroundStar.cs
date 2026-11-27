using UnityEngine;

/// <summary>
/// 배경의 별/성운 하나. 스스로 Update하지 않고 BackgroundDirector가 한꺼번에 움직인다.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class BackgroundStar : PooledBehaviour
{
    internal Transform tf;
    internal float distance; // 클수록 멀리 있다(느리게 흐르고 뒤에 그려진다)

    SpriteRenderer spriteRenderer;

    void Awake()
    {
        tf = transform;
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    /// <summary>종류/거리/색을 무작위로 정한다. sprites: 0~1 성운, 2~9 별.</summary>
    public void Init(Sprite[] sprites)
    {
        distance = Random.Range(1f, 5f);

        // 9번에 한 번꼴로 성운 쪽(0~2), 나머지는 별(3~9)
        int type = Random.Range(0, 9) == 1 ? Random.Range(0, 3) : Random.Range(3, 10);
        spriteRenderer.sprite = sprites[type];

        float r = Random.Range(0.7f, 1f);
        float g = Random.Range(0.7f, 1f);
        float b = Random.Range(0.7f, 1f);

        if (type < 2) // 성운: 크고 아주 옅다
        {
            tf.localScale = new Vector3(distance * 3f, distance * 3f, 1f);
            spriteRenderer.color = new Color(r, g, b, Random.Range(0f, 0.1f));
        }
        else if (type > 6) // 별무리: 중간 크기, 반투명
        {
            tf.localScale = new Vector3(3f / distance, 3f / distance, 1f);
            spriteRenderer.color = new Color(r, g, b, Random.Range(0.05f, 0.4f));
        }
        else // 별: 작고 또렷하다
        {
            tf.localScale = new Vector3(0.5f / distance, 0.5f / distance, 1f);
            spriteRenderer.color = new Color(r, g, b, 1f);
        }
    }
}
