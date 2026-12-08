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
    int lifetime = Lifetime;

    // 부서지는 연출(콤보 실패): 붉게 변해 잠깐 떨다가 글자 하나하나로 흩어진다
    const int CrackFrames = 5;
    const int ShardLifetime = 20;
    const float CrackJitter = 0.02f;
    const float ShardGravity = 0.003f;
    int crackLeft;
    Vector3 crackOrigin;
    bool shard;
    Vector2 velocity;
    float spin;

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

    /// <summary>숫자 대신 글씨를 띄운다(예: 콤보 시작). life는 머무는 프레임 수.</summary>
    public void ShowText(string message, Color tint, float scale, int life)
    {
        color = tint;
        baseScale *= scale;
        rise = RiseSpeed * 0.5f;
        lifetime = Mathf.Max(FadeFrames + 1, life);

        text.text = message;
        text.color = color;
        tf.localScale = baseScale * PopScale;
    }

    /// <summary>머물던 글씨를 지금부터 흐려지며 사라지게 한다.</summary>
    public void Fade()
    {
        if (crackLeft > 0 || shard) return;
        lifetime = Mathf.Min(lifetime, frame + FadeFrames);
    }

    /// <summary>글씨가 tint 색으로 변해 떨다가 글자 조각으로 부서져 흩어진다.</summary>
    public void Shatter(Color tint)
    {
        if (crackLeft > 0 || shard) return;
        color = tint;
        text.color = color;
        tf.localScale = baseScale * 1.05f;
        crackOrigin = tf.position;
        crackLeft = CrackFrames;
    }

    void Break()
    {
        string message = text.text;
        Bounds bounds = GetComponent<MeshRenderer>().bounds;
        int letters = Mathf.Max(1, message.Length);
        float width = bounds.size.x / letters;
        Vector3 center = bounds.center;

        for (int i = 0; i < message.Length; i++)
        {
            if (char.IsWhiteSpace(message[i])) continue;
            Vector3 at = new Vector3(bounds.min.x + width * (i + 0.5f), tf.position.y, tf.position.z);
            DamageNumber piece = Instantiate(this, at, tf.rotation, tf.parent);
            Vector2 away = new Vector2(at.x - center.x, 0.4f).normalized;
            piece.BecomeShard(message[i].ToString(), color, baseScale,
                away * Random.Range(0.02f, 0.035f) + Random.insideUnitCircle * 0.008f,
                Random.Range(-6f, 6f));
        }
        FxSpawner.Instance.SpawnHitSparks(color, 4, center, center);
        Destroy(gameObject);
    }

    void BecomeShard(string letter, Color tint, Vector3 scale, Vector2 startVelocity, float spinPerFrame)
    {
        shard = true;
        crackLeft = 0;
        text.text = letter;
        color = tint;
        text.color = color;
        baseScale = scale;
        tf.localScale = scale;
        velocity = startVelocity;
        spin = spinPerFrame;
        frame = 0;
        lifetime = ShardLifetime;
    }

    void FixedUpdate()
    {
        if (crackLeft > 0)
        {
            crackLeft--;
            tf.position = crackOrigin + (Vector3)(Random.insideUnitCircle * CrackJitter);
            if (crackLeft == 0) Break();
            return;
        }

        if (shard)
        {
            tf.position += (Vector3)velocity;
            velocity.y -= ShardGravity;
            velocity *= 0.97f;
            tf.Rotate(0f, 0f, spin);
            int remain = lifetime - frame;
            if (remain <= FadeFrames)
            {
                color.a = remain / (float)FadeFrames;
                text.color = color;
            }
            frame++;
            if (frame >= lifetime) Destroy(gameObject);
            return;
        }

        tf.position += new Vector3(0f, rise, 0f);
        rise *= RiseDamping;

        float pop = frame < PopFrames ? Mathf.Lerp(PopScale, 1f, (frame + 1f) / PopFrames) : 1f;
        tf.localScale = baseScale * pop;

        int left = lifetime - frame;
        if (left <= FadeFrames)
        {
            color.a = left / (float)FadeFrames;
            text.color = color;
        }

        frame++;
        if (frame >= lifetime)
        {
            Destroy(gameObject);
        }
    }
}
