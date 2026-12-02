using UnityEngine;

/// <summary>
/// 플레이어 본체의 연출과 자동 사격: 상태에 맞는 스프라이트 프레임, 빛 색 동기화, 가장 가까운 적 조준.
/// 스프라이트는 애니메이터가 아니라 여기서 프레임 번호로 직접 고른다(돌진 프레임 수와 정확히 맞추기 위해).
/// </summary>
public class PlayerAnimController : MonoBehaviour
{
    const int FirstShotDelay = 10;
    const int ShotInterval = 8;       // 2연사 사이 간격
    const int BurstInterval = 80;     // 2연사 후 쉬는 시간
    const int ShotsPerBurst = 2;
    const float BulletSpeed = 0.15f;
    const int BulletDamage = 5;
    const float GlowAlpha = 0.3f;
    const float GlowLifetime = 0.8f;
    const float GlowLifetimeOnHit = 5f;

    // frames 배열에서의 위치. 원본 키 프레임 10장 사이에 중간 프레임이 2장씩 들어 있다.
    const int FramesPerKey = 3;
    const int FrameBall = 0;                     // 동그란 기본 모습
    const int FrameStretch = 2 * FramesPerKey;   // 꼬리가 길게 늘어난 물방울
    const int FrameWide = 6 * FramesPerKey;      // 입을 가장 크게 벌림
    const float OpenPerFrame = 1.5f;             // 돌진 중 입이 벌어지는 속도
    const float StretchFullSpeed = 0.12f;        // 이 속도(프레임당 유닛) 이상이면 꼬리가 끝까지 늘어난다
    const int SpitTicksPerFrame = 2;             // 뱉기 프레임 한 장을 보여 주는 FixedUpdate 수

    static readonly int TypeInt = Animator.StringToHash("Type_Int");
    static readonly Vector3 BulletScale = new Vector3(0.1f, 0.1f, 1f);
    static readonly Color TrailColor = new Color(197f / 255f, 227f / 255f, 234f / 255f, 255f);

    [SerializeField] SpriteRenderer glow;
    [SerializeField] ParticleSystem glowParticles;
    [SerializeField] PlayerBullet bulletPrefab;
    [Tooltip("잡아먹는 애니메이션 프레임 전체(순서대로). 앞쪽은 이동할 때의 늘어남에도 쓴다.")]
    [SerializeField] Sprite[] frames;
    [Tooltip("뱉는 애니메이션: 입이 터지듯 벌어짐 → 반동으로 납작해짐 → 동그란 모습")]
    [SerializeField] Sprite[] spitFrames;

    Transform tf;
    PlayerController player;
    Animator animator;
    SpriteRenderer body;
    TrailRenderer trail;

    Vector3 previousPosition; // 한 프레임 이전의 위치

    float frame;              // 지금 보여 주는 프레임(소수는 반올림해서 쓴다)
    bool wasLunging;
    bool chomping;            // 돌진이 끝나고 입을 다무는 중
    int seenSpitCount;
    int spitTick = -1;        // 0 이상이면 뱉기 애니메이션을 재생 중
    bool blinkHidden;         // 피격 무적 동안 깜빡이며 숨은 상태

    int fireDelay;
    int shotsFired;

    Color syncedColor;
    bool glowInitialized;
    bool glowOnHit;

    void Awake()
    {
        tf = transform;
        player = GetComponentInParent<PlayerController>(true);
        animator = GetComponent<Animator>();
        body = GetComponent<SpriteRenderer>();
        trail = GetComponent<TrailRenderer>();
    }

    void Start()
    {
        shotsFired = 0;
        fireDelay = FirstShotDelay;
        previousPosition = tf.position;
        frame = FrameBall;
        body.sprite = frames[FrameBall];
    }

    void FixedUpdate()
    {
        UpdatePose();
        UpdateGlow();
        UpdateAutoFire();
    }

    // 상태에 맞는 프레임을 고른다
    void UpdatePose()
    {
        Vector3 position = tf.position;
        float moveSpeed = Vector2.Distance(previousPosition, position);
        previousPosition = position;

        Sprite sprite;

        if (player.SpitCount != seenSpitCount)
        {
            // 뱉는 순간: 입이 터지듯 벌어지는 프레임부터 재생한다
            seenSpitCount = player.SpitCount;
            spitTick = 0;
            chomping = false;
            wasLunging = false;
        }

        if (player.State == PlayerState.Lunge)
        {
            // 날아가는 동안 입을 점점 크게 벌린다
            frame = Mathf.Min(FrameWide, FrameStretch + player.LungeFrame * OpenPerFrame);
            wasLunging = true;
            chomping = false;
            spitTick = -1;
            sprite = EatFrame();
        }
        else
        {
            if (wasLunging)
            {
                wasLunging = false;
                chomping = true;
                frame = FrameWide;
            }

            if (spitTick >= 0)
            {
                // 뱉기 → 반동으로 납작해짐 → 작은 물방울 → 공
                int index = spitTick / SpitTicksPerFrame;
                if (index < spitFrames.Length)
                {
                    sprite = spitFrames[index];
                    spitTick++;
                }
                else
                {
                    spitTick = -1;
                    frame = FrameBall;
                    sprite = EatFrame();
                }
            }
            else if (chomping)
            {
                // 덥석 물고 꿀꺽 삼킨 뒤 동그란 모습으로 돌아온다
                frame += 1f;
                if (frame >= frames.Length - 1)
                {
                    chomping = false;
                    frame = FrameBall;
                }
                sprite = EatFrame();
            }
            else
            {
                float target = Mathf.Clamp01(moveSpeed / StretchFullSpeed) * FrameStretch;
                frame = Mathf.MoveTowards(frame, target, 1f);
                sprite = EatFrame();
            }
        }

        body.sprite = blinkHidden ? null : sprite;
    }

    Sprite EatFrame()
    {
        return frames[Mathf.Clamp(Mathf.RoundToInt(frame), 0, frames.Length - 1)];
    }

    // 빛과 파티클을 본체 색에 맞춘다. 값이 바뀔 때만 다시 쓴다.
    void UpdateGlow()
    {
        Color color = body.color;
        bool onHit = player.State == PlayerState.Knockback;

        // Color의 == 는 근사 비교라 미세한 변화를 놓칠 수 있어 Equals로 정확히 비교한다
        if (glowInitialized && color.Equals(syncedColor) && onHit == glowOnHit) return;

        glow.color = new Color(color.r, color.b, color.g, GlowAlpha);

        ParticleSystem.MainModule main = glowParticles.main;
        main.startLifetime = onHit ? GlowLifetimeOnHit : GlowLifetime; // 피격 시 길게 남는다
        main.startColor = color;

        syncedColor = color;
        glowOnHit = onHit;
        glowInitialized = true;
    }

    // 가장 가까운 적에게 2연사
    void UpdateAutoFire()
    {
        if (fireDelay != 0)
        {
            fireDelay--;
            return;
        }

        Vector3 position = tf.position;
        EnemyController target = EnemyController.FindClosest(position);
        if (target != null)
        {
            Vector3 targetPosition = target.Body.position;
            float angle = Mathf.Atan2(targetPosition.y - position.y, targetPosition.x - position.x) * Mathf.Rad2Deg + 90f;

            PlayerBullet bullet = Instantiate(bulletPrefab, position, Quaternion.AngleAxis(angle, Vector3.forward), RuntimeGroup.Bullets);
            bullet.transform.localScale = BulletScale;
            bullet.Launch(BulletSpeed, BulletDamage);

            shotsFired++;
        }

        fireDelay = ShotInterval;
        if (shotsFired == ShotsPerBurst)
        {
            shotsFired = 0;
            fireDelay = BurstInterval;
        }
    }

    // ---- 애니메이션 이벤트 (Takes_Player_Damage_ani) ----

    public void InvincibilityTime_end()
    {
        if (player.State != PlayerState.Lunge)
        {
            player.Invincible = false;
        }
        blinkHidden = false;
        animator.SetInteger(TypeInt, 0);
    }

    // 피격 무적 동안 몸과 궤적을 깜빡인다
    public void Clear()
    {
        blinkHidden = true;
        trail.startColor = Color.clear;
    }

    public void able()
    {
        blinkHidden = false;
        trail.startColor = TrailColor;
    }
}
