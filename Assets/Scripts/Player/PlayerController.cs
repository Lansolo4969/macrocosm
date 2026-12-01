using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>플레이어의 이동 상태.</summary>
public enum PlayerState
{
    Normal = 0,      // 기본(드래그 이동 또는 조준)
    Lunge = 1,       // 입을 벌리고 돌진하는 중
    Knockback = 3,   // 피격 후 밀려나는 중
}

/// <summary>터치가 어떻게 해석되고 있는지.</summary>
public enum TouchMode
{
    None = 0,   // 터치 없음
    Drag = 1,   // 플레이어를 눌러 끌고 다니는 중(삼킨 것이 없을 때)
    Aim = 2,    // 플레이어를 눌러 당기며 조준하는 중(삼킨 것이 있을 때)
}

/// <summary>
/// 플레이어 조작. 모든 타이밍은 FixedUpdate 프레임 수 기준이다.
/// 삼킨 것이 없을 때:
/// - 플레이어를 누르고 움직이면 따라온다.
/// - 휙 움직이며 떼면 그 방향으로 입을 벌리고 돌진해, 닿는 것(Edible)을 삼킨다.
/// 삼킨 것이 있을 때:
/// - 플레이어를 누르고 당기면 움직이지 않고 반대쪽으로 조준선이 생기며, 떼면 하나를 뱉는다.
/// </summary>
[DefaultExecutionOrder(-10)]
public class PlayerController : MonoBehaviour
{
    // 드래그 이동
    const int MoveDivisor = 6;              // 터치 지점까지 거리의 1/6씩 따라간다
    const float DragStartRadius = 1f;       // 이 안쪽을 눌러야 잡힌다

    // 플릭: 떼는 순간의 손가락 속도(최근 프레임 평균, 프레임당 월드 유닛)
    const int VelocitySamples = 4;
    const float FlickSpeed = 0.22f;

    // 돌진
    const int LungeFrames = 14;
    const int LungeStepSum = 105;           // 14+13+...+1: 빠르게 튀어나가 감속하며 정확히 목표 거리에 도착
    const float LungeMinDistance = 2.5f;
    const float LungeMaxDistance = 4.5f;
    const float LungeDistancePerSpeed = 9f; // 세게 휙 움직일수록 멀리 간다
    const float MouthOffset = 0.35f;        // 입의 중심이 몸 중심보다 앞에 있는 정도
    const float MouthRadius = 0.75f;
    const float EdgeMargin = 0.25f;

    // 조준과 뱉기
    const float AimCancelDistance = 0.45f;  // 이보다 적게 당긴 채로 떼면 뱉지 않는다
    const float AimMaxPull = 2.5f;
    const float AimLineStart = 0.35f;
    const float AimLineMin = 1.2f;
    const float AimLineMax = 3.5f;
    const float SpitMinSpeed = 0.22f;
    const float SpitMaxSpeed = 0.42f;
    const int SpitFaceFrames = 12;          // 뱉은 뒤 이만큼은 뱉은 방향을 계속 본다

    const float TrailTime = 0.5f;
    const float TrailDecay = 0.008f;
    const float KnockbackDivisor = 15f;

    static readonly int TypeInt = Animator.StringToHash("Type_Int");
    static readonly Collider2D[] biteHits = new Collider2D[32];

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
    [Tooltip("조준 중에 보이는 선")]
    [SerializeField] LineRenderer aimLine;
    [Tooltip("삼킨 것을 보여 주는 HUD 아이콘들. 칸 수가 곧 삼킬 수 있는 최대 개수다.")]
    [SerializeField] StomachView stomachView;
    [SerializeField] SpitProjectile spitPrefab;

    /// <summary>무적 여부.</summary>
    public bool Invincible { get; set; }
    /// <summary>터치 지점의 월드 좌표.</summary>
    public Vector3 Pointer { get; private set; }
    public PlayerState State { get; set; }
    public TouchMode Touch { get; private set; }
    /// <summary>돌진을 시작한 뒤 지난 프레임 수.</summary>
    public int LungeFrame { get; private set; }
    /// <summary>조준선이 떠 있는지(뱉을 만큼 당겼는지).</summary>
    public bool Aiming => Touch == TouchMode.Aim && aimLine.enabled;
    /// <summary>지금까지 뱉은 횟수. 연출 쪽에서 뱉는 순간을 알아채는 데 쓴다.</summary>
    public int SpitCount { get; private set; }
    public int StomachCount => stomach.Count;

    readonly List<Morsel> stomach = new List<Morsel>(8);
    readonly Vector2[] pointerDeltas = new Vector2[VelocitySamples];
    int deltaIndex;
    bool wasHeld;

    Transform tf;
    Camera cam;
    Animator bodyAnimator;
    TrailRenderer bodyTrail;
    ContactFilter2D biteFilter;

    Vector3 origin;        // 넉백을 시작한 위치
    Vector3 hitPosition;
    float lungeDistance;
    int faceLock;          // 0보다 크면 터치 쪽으로 돌아보지 않는다

    void Awake()
    {
        instance = this;
        tf = transform;
        cam = Camera.main;
        bodyAnimator = playerAni.GetComponent<Animator>();
        bodyTrail = playerAni.GetComponent<TrailRenderer>();

        // 적 탄환의 판정은 트리거라서 트리거도 포함해 찾는다
        biteFilter = new ContactFilter2D { useTriggers = true };
    }

    void Start()
    {
        Invincible = false;
        State = PlayerState.Normal;
        Touch = TouchMode.None;
        aimLine.enabled = false;
    }

    void FixedUpdate()
    {
        bool held = Input.GetMouseButton(0);
        Vector3 mouse = Input.mousePosition;
        Vector3 pointer = cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, 0f));
        TrackPointer(pointer, held);
        Pointer = pointer;

        switch (State)
        {
            case PlayerState.Normal:
                UpdateNormal(held);
                break;
            case PlayerState.Lunge:
                UpdateLunge();
                break;
            case PlayerState.Knockback:
                tf.Translate(new Vector3(
                    -((hitPosition.x - origin.x) / KnockbackDivisor),
                    -((hitPosition.y - origin.y) / KnockbackDivisor),
                    0f), Space.World);
                tf.position = PlayField.Clamp(tf.position, EdgeMargin);
                break;
        }

        wasHeld = held;
    }

    // 누르고 있는 동안 손가락이 프레임마다 움직인 양을 기록한다
    void TrackPointer(Vector3 pointer, bool held)
    {
        if (!held) return; // 뗀 프레임에는 기록을 그대로 둔다: 떼기 직전의 속도를 읽어야 한다

        if (!wasHeld)
        {
            for (int i = 0; i < VelocitySamples; i++)
            {
                pointerDeltas[i] = Vector2.zero;
            }
            deltaIndex = 0;
            return;
        }

        pointerDeltas[deltaIndex] = pointer - Pointer;
        deltaIndex = (deltaIndex + 1) % VelocitySamples;
    }

    Vector2 FlickVelocity()
    {
        Vector2 sum = Vector2.zero;
        for (int i = 0; i < VelocitySamples; i++)
        {
            sum += pointerDeltas[i];
        }
        return sum / VelocitySamples;
    }

    void UpdateNormal(bool held)
    {
        Vector3 position = tf.position;
        Vector2 toPointer = Pointer - position;
        float pointerDistance = toPointer.magnitude;

        if (held)
        {
            switch (Touch)
            {
                case TouchMode.None:
                    faceLock = 0;
                    Face(toPointer);
                    if (pointerDistance < DragStartRadius)
                    {
                        // 삼킨 것이 있으면 끌려가지 않고 그 자리에서 조준만 한다
                        if (stomach.Count > 0)
                        {
                            Touch = TouchMode.Aim;
                        }
                        else
                        {
                            tf.Translate(pointerDistance / MoveDivisor, 0f, 0f);
                            Touch = TouchMode.Drag;
                        }
                    }
                    break;

                case TouchMode.Drag:
                    Face(toPointer);
                    tf.Translate(pointerDistance / MoveDivisor, 0f, 0f);
                    break;

                case TouchMode.Aim:
                    if (pointerDistance < AimCancelDistance)
                    {
                        aimLine.enabled = false;
                    }
                    else
                    {
                        // 당기는 쪽의 반대 방향을 겨눈다
                        Vector2 direction = -toPointer / pointerDistance;
                        Face(direction);
                        ShowAimLine(position, direction, AimPower(pointerDistance));
                    }
                    break;
            }
        }
        else
        {
            if (Touch != TouchMode.None)
            {
                Release(position, toPointer, pointerDistance);
            }
            else if (faceLock > 0)
            {
                faceLock--;
            }
            else
            {
                Face(toPointer);
            }
            Touch = TouchMode.None;
            aimLine.enabled = false;
        }

        // 돌진 궤적이 사라지면 돌진 무적도 끝난다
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

    // 손을 뗐을 때: 조준 중이었으면 뱉기, 끌고 다니다 휙 움직이며 뗐으면 돌진
    void Release(Vector3 position, Vector2 toPointer, float pointerDistance)
    {
        if (Touch == TouchMode.Aim)
        {
            if (stomach.Count > 0 && pointerDistance > AimCancelDistance)
            {
                Spit(position, -toPointer / pointerDistance, AimPower(pointerDistance));
            }
            return;
        }

        Vector2 flick = FlickVelocity();
        float flickSpeed = flick.magnitude;
        if (flickSpeed >= FlickSpeed)
        {
            StartLunge(flick / flickSpeed, flickSpeed);
        }
    }

    void Face(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.000001f) return;
        tf.rotation = Quaternion.AngleAxis(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, Vector3.forward);
    }

    // ---- 돌진과 삼키기 ----

    void StartLunge(Vector2 direction, float flickSpeed)
    {
        Face(direction);
        lungeDistance = Mathf.Clamp(flickSpeed * LungeDistancePerSpeed, LungeMinDistance, LungeMaxDistance);
        LungeFrame = 0;
        State = PlayerState.Lunge;

        Invincible = true;
        bodyTrail.enabled = true;
        bodyTrail.time = TrailTime;
        FxSpawner.Instance.SpawnDashStart(tf.position, direction);
    }

    void UpdateLunge()
    {
        if (LungeFrame == LungeFrames)
        {
            State = PlayerState.Normal;
            Touch = TouchMode.None;
            return;
        }

        tf.Translate(lungeDistance * (LungeFrames - LungeFrame) / LungeStepSum, 0f, 0f);
        tf.position = PlayField.Clamp(tf.position, EdgeMargin);
        LungeFrame++;

        Bite();
    }

    // 입에 닿은 것을 전부 삼킨다. 뱃속이 가득 차 있으면 먹어 치우기만 하고 담아 두지는 않는다.
    void Bite()
    {
        Vector2 mouth = tf.position + tf.right * MouthOffset;
        int count = Physics2D.OverlapCircle(mouth, MouthRadius, biteFilter, biteHits);
        bool changed = false;

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = biteHits[i];
            biteHits[i] = null;

            Edible edible = hit.GetComponentInParent<Edible>();
            if (edible == null || !edible.CanBeEaten) continue;

            Vector2 at = hit.transform.position;
            Morsel morsel = edible.Eat();
            if (stomach.Count < stomachView.Capacity)
            {
                stomach.Add(morsel);
                changed = true;
            }
            FxSpawner.Instance.SpawnBulletHit(at);
        }

        if (changed)
        {
            stomachView.Show(stomach);
        }
    }

    // ---- 조준과 뱉기 ----

    // 당긴 거리 → 0~1의 세기
    static float AimPower(float pullDistance)
    {
        return Mathf.InverseLerp(AimCancelDistance, AimMaxPull, pullDistance);
    }

    void ShowAimLine(Vector3 position, Vector2 direction, float power)
    {
        Vector3 forward = direction;
        aimLine.SetPosition(0, position + forward * AimLineStart);
        aimLine.SetPosition(1, position + forward * Mathf.Lerp(AimLineMin, AimLineMax, power));
        aimLine.enabled = true;
    }

    // 가장 나중에 삼킨 것부터 뱉는다
    void Spit(Vector3 position, Vector2 direction, float power)
    {
        int last = stomach.Count - 1;
        Morsel morsel = stomach[last];
        stomach.RemoveAt(last);
        stomachView.Show(stomach);

        Face(direction);
        Vector3 mouth = position + (Vector3)direction * MouthOffset;
        SpitProjectile projectile = Instantiate(spitPrefab, mouth, Quaternion.identity, RuntimeGroup.Bullets);
        projectile.Launch(morsel, direction * Mathf.Lerp(SpitMinSpeed, SpitMaxSpeed, power));

        SpitCount++;
        faceLock = SpitFaceFrames;
        FxSpawner.Instance.SpawnSpit(mouth, direction);
    }

    /// <summary>피해를 받았을 때 PlayerHud가 호출한다.</summary>
    public void OnHit(Vector3 damagePosition)
    {
        Invincible = true;

        hitPosition = damagePosition;
        origin = tf.position;
        State = PlayerState.Knockback;
        Touch = TouchMode.None;
        aimLine.enabled = false;

        bodyAnimator.SetInteger(TypeInt, 1);
    }
}
