using UnityEngine;
using UnityEngine.Serialization;

/// <summary>플레이어의 이동 상태.</summary>
public enum PlayerState
{
    Normal = 0,      // 기본(드래그 이동, 터치 인식)
    ChargeDash = 1,  // 차지 대쉬
    Dash = 2,        // 일반 대쉬
    Knockback = 3,   // 피격 후 밀려나는 중
}

/// <summary>터치가 어떻게 해석되고 있는지.</summary>
public enum TouchMode
{
    None = 0,        // 터치 없음
    Drag = 1,        // 플레이어 근처를 눌러 끌고 다니는 중
    Charging = 3,    // 홀드로 인식되어 차지 중
    Detecting = 500, // 멀리 눌림: 탭인지 홀드인지 판별 중
}

/// <summary>
/// 플레이어 이동: 드래그 이동, 탭 대쉬, 홀드 차지 대쉬, 피격 넉백.
/// 모든 타이밍은 FixedUpdate 프레임 수 기준이다.
/// 차지 해제는 TouchInputController가 먼저 처리해야 하므로 그보다 늦게 실행된다.
/// </summary>
[DefaultExecutionOrder(-10)]
public class PlayerController : MonoBehaviour
{
    const int MoveDivisor = 6;             // 터치 지점까지 거리의 1/6씩 따라간다
    const float DragStartRadius = 0.8f;    // 이 안쪽을 누르면 드래그 이동
    const int HoldFrames = 8;              // 이 이상 누르고 있으면 홀드(차지)
    const int LightningInterval = 14;      // 차지 중 번개 이펙트 간격
    const float LightningSpread = 0.6f;
    const int ChargeDashFrames = 15;
    const int ChargeDashStepSum = 120;     // 1..15의 합: 프레임마다 Delay만큼 가속해 정확히 목표에 도착
    const int DashFrames = 8;
    const int DashStepSum = 36;            // 1..8의 합
    const float TrailTime = 0.5f;
    const float TrailDecay = 0.008f;
    const int ChargeDashDamage = 15;
    const float ChargeDashRadius = 1.5f;
    const float KnockbackDivisor = 15f;

    static readonly int TypeInt = Animator.StringToHash("Type_Int");
    static readonly Collider2D[] areaHits = new Collider2D[32];

    static PlayerController instance;
    public static PlayerController Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
            }
            return instance;
        }
    }

    [FormerlySerializedAs("player_ani")]
    [SerializeField] GameObject playerAni;

    /// <summary>무적 여부.</summary>
    public bool Invincible { get; set; }
    /// <summary>터치 지점의 월드 좌표.</summary>
    public Vector3 Pointer { get; private set; }
    public PlayerState State { get; set; }
    public TouchMode Touch { get; set; }
    /// <summary>상태별 프레임 카운터. 차지 해제 시 TouchInputController가 0으로 되돌린다.</summary>
    public int Delay { get; set; }

    Transform tf;
    Camera cam;
    Animator bodyAnimator;
    TrailRenderer bodyTrail;
    ContactFilter2D areaFilter; // 기본값: 트리거 제외, 레이어 필터 없음

    Vector3 origin;       // 대쉬/넉백을 시작한 위치
    Vector3 dashTarget;
    Vector3 hitPosition;

    void Awake()
    {
        instance = this;
        tf = transform;
        cam = Camera.main;
        bodyAnimator = playerAni.GetComponent<Animator>();
        bodyTrail = playerAni.GetComponent<TrailRenderer>();
    }

    void Start()
    {
        Invincible = false;
        State = PlayerState.Normal;
        Touch = TouchMode.None;
        Delay = 0;
    }

    void FixedUpdate()
    {
        Vector3 mouse = Input.mousePosition;
        Pointer = cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, 0f));

        switch (State)
        {
            case PlayerState.Normal:
                UpdateNormal();
                break;
            case PlayerState.ChargeDash:
                UpdateDash(ChargeDashFrames, ChargeDashStepSum, true);
                break;
            case PlayerState.Dash:
                UpdateDash(DashFrames, DashStepSum, false);
                break;
            case PlayerState.Knockback:
                tf.Translate(new Vector3(
                    -((hitPosition.x - origin.x) / KnockbackDivisor),
                    -((hitPosition.y - origin.y) / KnockbackDivisor),
                    0f), Space.World);
                break;
        }
    }

    void UpdateNormal()
    {
        Vector3 position = tf.position;
        float pointerDistance = Vector2.Distance(Pointer, position);

        tf.rotation = Quaternion.AngleAxis(
            Mathf.Atan2(Pointer.y - position.y, Pointer.x - position.x) * Mathf.Rad2Deg, Vector3.forward);

        if (Input.GetMouseButton(0))
        {
            switch (Touch)
            {
                case TouchMode.None:
                    if (pointerDistance < DragStartRadius) // 플레이어 근처
                    {
                        tf.Translate(pointerDistance / MoveDivisor, 0f, 0f);
                        Touch = TouchMode.Drag;
                    }
                    else // 플레이어와 멀리 있음: 탭/홀드 판별 시작
                    {
                        Delay = 0;
                        Touch = TouchMode.Detecting;
                    }
                    break;

                case TouchMode.Drag:
                    tf.Translate(pointerDistance / MoveDivisor, 0f, 0f);
                    break;

                case TouchMode.Charging:
                    if (Delay == LightningInterval)
                    {
                        Vector3 p = tf.position;
                        FxSpawner.Instance.SpawnChargeLightning(new Vector2(
                            p.x + Random.Range(-LightningSpread, LightningSpread),
                            p.y + Random.Range(-LightningSpread, LightningSpread)));
                        Delay = 0;
                    }
                    Delay++;
                    break;

                case TouchMode.Detecting:
                    Delay++;
                    break;
            }

            if (Delay == HoldFrames && Touch == TouchMode.Detecting) // 홀드로 인식
            {
                origin = tf.position;
                Delay = LightningInterval - 1;
                Touch = TouchMode.Charging;
            }
        }
        else
        {
            if (Touch == TouchMode.Detecting) // 홀드가 되기 전에 뗌: 탭 → 일반 대쉬
            {
                origin = tf.position;
                Delay = 0;
                State = PlayerState.Dash;
            }
            Touch = TouchMode.None;
        }

        // 대쉬 궤적이 사라지면 대쉬 무적도 끝난다
        if (bodyTrail.time > 0f)
        {
            bodyTrail.time -= TrailDecay;
        }
        else if (bodyTrail.enabled)
        {
            Invincible = false;
            bodyTrail.time = 0f;
            bodyTrail.enabled = false;
        }
    }

    void UpdateDash(int frames, int stepSum, bool charged)
    {
        if (Delay == 0)
        {
            Invincible = true;
            dashTarget = Pointer;
            bodyTrail.enabled = true;
            bodyTrail.time = TrailTime;
            FxSpawner.Instance.SpawnDashStart(tf.position);
        }

        if (Delay == frames)
        {
            if (charged)
            {
                Vector3 position = tf.position;
                DealAreaDamage(position, ChargeDashRadius, ChargeDashDamage);
                FxSpawner.Instance.SpawnDashImpact(position);
            }

            State = PlayerState.Normal;
            Touch = TouchMode.None;
        }
        else
        {
            Delay++;
            float distance = Vector2.Distance(dashTarget, origin);
            tf.Translate((distance / stepSum) * Delay, 0f, 0f);
        }
    }

    // 범위 안의 적 전부에게 넉백 피해
    void DealAreaDamage(Vector2 center, float radius, int damage)
    {
        int count = Physics2D.OverlapCircle(center, radius, areaFilter, areaHits);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = areaHits[i];
            if (hit.CompareTag("Enemy") && hit.TryGetComponent(out EnemyAnimController enemy))
            {
                enemy.TakeDamage(damage, DamageType.Knockback, center);
            }
            areaHits[i] = null;
        }
    }

    /// <summary>피해를 받았을 때 PlayerHud가 호출한다.</summary>
    public void OnHit(Vector3 damagePosition)
    {
        Invincible = true;

        if (Touch != TouchMode.Charging) // 차지 중에는 밀려나지 않는다
        {
            hitPosition = damagePosition;
            origin = tf.position;
            State = PlayerState.Knockback;
        }

        bodyAnimator.SetInteger(TypeInt, 1);
    }
}
