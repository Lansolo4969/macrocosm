using UnityEngine;

/// <summary>
/// 플레이어 본체의 연출과 자동 사격: 속도에 따른 늘어남, 빛 색 동기화, 가장 가까운 적 조준.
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

    static readonly int TypeInt = Animator.StringToHash("Type_Int");
    static readonly Vector3 BulletScale = new Vector3(0.1f, 0.1f, 1f);
    static readonly Color TrailColor = new Color(197f / 255f, 227f / 255f, 234f / 255f, 255f);

    [SerializeField] SpriteRenderer glow;
    [SerializeField] ParticleSystem glowParticles;
    [SerializeField] PlayerBullet bulletPrefab;

    Transform tf;
    PlayerController player;
    Animator animator;
    SpriteRenderer body;
    TrailRenderer trail;

    Vector3 previousPosition; // 한 프레임 이전의 위치
    float previousSpeed;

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
        previousSpeed = 0f;
    }

    void FixedUpdate()
    {
        UpdateStretch();
        UpdateGlow();
        UpdateAutoFire();
    }

    // 속도가 변하는 만큼 진행 방향으로 늘어났다가 원래 크기로 돌아온다
    void UpdateStretch()
    {
        Vector3 position = tf.position;
        float moveSpeed = Vector2.Distance(previousPosition, position);
        Vector3 scale = tf.localScale;

        switch (player.State)
        {
            case PlayerState.Normal:
            case PlayerState.Knockback:
                scale.x += Mathf.Clamp((moveSpeed - previousSpeed) * 2f, -0.1f, 0.8f);
                scale.x += (1f - scale.x) / 15f;
                break;

            case PlayerState.ChargeDash:
            case PlayerState.Dash:
                scale.x += Mathf.Clamp((moveSpeed - previousSpeed) * 10f, -0.2f, 0.4f);
                scale.x += (1f - scale.x) / 4f;
                break;
        }

        tf.localScale = scale;
        previousPosition = position;
        previousSpeed = moveSpeed;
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

            PlayerBullet bullet = Pool.Spawn(bulletPrefab, position, Quaternion.AngleAxis(angle, Vector3.forward));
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
        if (player.State != PlayerState.ChargeDash)
        {
            player.Invincible = false;
        }
        animator.SetInteger(TypeInt, 0);
    }

    // 피격 무적 동안 궤적을 깜빡인다
    public void Clear()
    {
        trail.startColor = Color.clear;
    }

    public void able()
    {
        trail.startColor = TrailColor;
    }
}
