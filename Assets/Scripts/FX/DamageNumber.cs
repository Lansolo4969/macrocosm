using UnityEngine;

/// <summary>
/// 피해량 숫자. 맞은 자리에서 튀어 올라 잠깐 머물다 흐려지며 사라진다.
/// 큰 피해일수록 크고 노랗게 보인다.
/// </summary>
[RequireComponent(typeof(TextMesh))]
public class DamageNumber : MonoBehaviour
{
    const int Lifetime = 34;             // 프레임
    const int FadeFrames = 12;           // 마지막 이만큼 동안 흐려진다
    const float RiseSpeed = 0.07f;       // 처음 튀어 오르는 속도(프레임당)
    const float RiseDamping = 0.88f;
    const float Scatter = 0.15f;         // 겹치지 않도록 좌우로 흩는 폭
    const float BigDamage = 30f;         // 이 이상이면 가장 크고 진한 색
    const float MinScale = 1f;
    const float MaxScale = 1.9f;
    const int PopFrames = 5;             // 나타날 때 잠깐 크게 부푸는 시간
    const float PopScale = 1.5f;

    static readonly Color SmallColor = Color.white;
    static readonly Color BigColor = new Color(1f, 0.85f, 0.2f, 1f);

    [SerializeField] int sortingOrder = 20;

    Transform tf;
    TextMesh text;
    Color color;
    Vector3 baseScale;
    float rise;
    int frame;

    void Awake()
    {
        tf = transform;
        text = GetComponent<TextMesh>();
        baseScale = tf.localScale;
        GetComponent<MeshRenderer>().sortingOrder = sortingOrder;
    }

    public void Show(int amount)
    {
        float weight = Mathf.Clamp01(amount / BigDamage);
        color = Color.Lerp(SmallColor, BigColor, weight);
        baseScale *= Mathf.Lerp(MinScale, MaxScale, weight);
        rise = RiseSpeed;

        text.text = amount.ToString();
        text.color = color;
        tf.position += new Vector3(Random.Range(-Scatter, Scatter), 0f, 0f);
        tf.localScale = baseScale * PopScale;
    }

    void FixedUpdate()
    {
        tf.position += new Vector3(0f, rise, 0f);
        rise *= RiseDamping;

        float pop = frame < PopFrames ? Mathf.Lerp(PopScale, 1f, (frame + 1f) / PopFrames) : 1f;
        tf.localScale = baseScale * pop;

        int left = Lifetime - frame;
        if (left <= FadeFrames)
        {
            color.a = left / (float)FadeFrames;
            text.color = color;
        }

        frame++;
        if (frame >= Lifetime)
        {
            Destroy(gameObject);
        }
    }
}
