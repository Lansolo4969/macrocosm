using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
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
/// - 플레이어에게서 먼 곳을 누르면 곧바로 그쪽으로 입을 벌리고 돌진해, 닿는 것(Edible)을 삼킨다.
///   돌진은 게이지 한 칸을 쓰고, 게이지는 천천히 다시 찬다.
///   삼킨 것이 있는 채로 계속 누르고 있으면 돌진이 끝나자마자 조준으로 이어진다.
/// - 삼킨 것이 없을 때: 플레이어를 누르고 움직이면 따라오고, 휙 움직이며 떼면 그 방향으로 돌진한다.
/// - 삼킨 것이 있을 때: 플레이어를 누르고 당기면 움직이지 않고 반대쪽을 조준하며,
///   떼면 삼킨 것 전부를 한 덩어리로 뱉고 그 반동으로 살짝 밀려난다. 멀리 당길수록 세게 나간다.
///   조준 표시는 화면 프레임마다 손가락을 따라간다.
/// </summary>
[DefaultExecutionOrder(-10)]
public class PlayerController : MonoBehaviour
{
    // 드래그 이동
    const int MoveDivisor = 6;              // 터치 지점까지 거리의 1/6씩 따라간다
    const float DragStartRadius = 1f;       // 이 안쪽을 누르면 잡히고, 바깥쪽을 누르면 그리로 돌진한다

    // 플릭: 떼는 순간의 손가락 속도(최근 프레임 평균, 프레임당 월드 유닛)
    const int VelocitySamples = 4;
    const float FlickSpeed = 0.22f;

    // 돌진
    const int LungeFrames = 14;
    const int LungeStepSum = 105;           // 14+13+...+1: 빠르게 튀어나가 감속하며 정확히 목표 거리에 도착
    const float LungeMaxDistance = 4.5f;    // 누른 곳이 이보다 멀면 여기까지만 간다
    const float FlickLungeMinDistance = 2.5f;
    const float LungeDistancePerSpeed = 9f; // 휙 떼는 돌진은 세게 움직일수록 멀리 간다
    const int LungeCharges = 5;             // 돌진 게이지 칸 수: 돌진 한 번에 한 칸
    const int LungeRegenFrames = 150;       // 한 칸이 다시 차는 데 걸리는 프레임 수
    const float MouthOffset = 0.35f;        // 입의 중심이 몸 중심보다 앞에 있는 정도
    const float MouthRadius = 0.75f;
    const float EdgeMargin = 0.25f;

    // 조준과 뱉기
    const float AimCancelDistance = 0.45f;  // 이보다 적게 당긴 채로 떼면 뱉지 않는다
    const float AimMaxPull = 3.5f;          // 이만큼 당기면 세기가 최대
    const float AimMaxStep = 3f;            // 화면이 끊겼을 때 조준 연출이 한 번에 건너뛰는 최대 프레임 수
    const int SpitFaceFrames = 18;          // 뱉은 뒤 이만큼은 뱉은 방향을 계속 본다

    // 뱉은 반동: 뱉은 반대쪽으로 튕겨나며 프레임마다 감속한다
    const float RecoilMinSpeed = 0.06f;
    const float RecoilMaxSpeed = 0.16f;
    const float RecoilDamping = 0.82f;
    const float RecoilStopSpeed = 0.005f;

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
    [Tooltip("조준 중에 보이는 화살표, 당겨지는 덩어리, 궤도 이펙트")]
    [SerializeField] AimView aimView;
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
    /// <summary>조준 표시가 떠 있는지(뱉을 만큼 당겼는지).</summary>
    public bool Aiming => Touch == TouchMode.Aim && aimView.Visible;
    /// <summary>조준 중 당긴 세기(0~1).</summary>
    public float AimPower { get; private set; }
    /// <summary>지금까지 뱉은 횟수. 연출 쪽에서 뱉는 순간을 알아채는 데 쓴다.</summary>
    public int SpitCount { get; private set; }
    /// <summary>지금까지 삼킨 적의 수.</summary>
    public int EnemiesEaten { get; private set; }
    /// <summary>지금까지 삼킨 탄환의 수.</summary>
    public int BulletsEaten { get; private set; }
    public int StomachCount => stomach.Count;
    /// <summary>돌진 게이지(0~칸 수). 1 이상이어야 돌진할 수 있고, 시간이 지나면 천천히 찬다.</summary>
    public float LungeCharge { get; private set; } = LungeCharges;
    /// <summary>게이지가 모자라 돌진하지 못한 횟수. HUD가 깜빡임으로 알리는 데 쓴다.</summary>
    public int LungeDenied { get; private set; }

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
    Vector2 recoil;        // 뱉은 반동으로 밀려나는 속도(프레임당)
    bool pressOnUi;        // 지금 누르고 있는 것이 UI 버튼인지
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
    }

    void FixedUpdate()
    {
        bool held = Input.GetMouseButton(0);
        if (held && !wasHeld && PointerOverUi())
        {
            pressOnUi = true; // 버튼을 누른 것이다: 뗄 때까지 조작으로 치지 않는다
        }
        if (!held)
        {
            pressOnUi = false;
        }
        if (pressOnUi)
        {
            held = false;
        }

        Vector3 mouse = Input.mousePosition;
        Vector3 pointer = cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, 0f));
        TrackPointer(pointer, held);
        Pointer = pointer;

        LungeCharge = Mathf.Min(LungeCharges, LungeCharge + 1f / LungeRegenFrames);

        switch (State)
        {
            case PlayerState.Normal:
                UpdateNormal(held);
                break;
            case PlayerState.Lunge:
                UpdateLunge(held);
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

    static bool PointerOverUi()
    {
        EventSystem events = EventSystem.current;
        if (events == null) return false;

        return Input.touchCount > 0
            ? events.IsPointerOverGameObject(Input.GetTouch(0).fingerId)
            : events.IsPointerOverGameObject();
    }

    /// <summary>돌진 게이지를 끝까지 채운다(개발자 메뉴).</summary>
    public void RefillLunge()
    {
        LungeCharge = LungeCharges;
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
        if (recoil != Vector2.zero)
        {
            tf.position = PlayField.Clamp(tf.position + (Vector3)recoil, EdgeMargin);
            recoil *= RecoilDamping;
            if (recoil.sqrMagnitude < RecoilStopSpeed * RecoilStopSpeed)
            {
                recoil = Vector2.zero;
            }
        }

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
                    else if (!wasHeld)
                    {
                        // 먼 곳을 누르는 순간: 누른 곳까지 돌진한다
                        StartLunge(toPointer / pointerDistance, Mathf.Min(pointerDistance, LungeMaxDistance));
                    }
                    break;

                case TouchMode.Drag:
                    Face(toPointer);
                    tf.Translate(pointerDistance / MoveDivisor, 0f, 0f);
                    break;

                case TouchMode.Aim:
                    // 조준 자체는 Update에서 화면 프레임마다 갱신한다(UpdateAim)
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
            aimView.Hide();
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

    // 조준 표시가 손가락을 부드럽게 따라가도록, 조준만은 FixedUpdate가 아니라 화면 프레임마다 갱신한다
    void Update()
    {
        if (PauseMenu.Paused) return;
        if (State != PlayerState.Normal || Touch != TouchMode.Aim || !Input.GetMouseButton(0)) return;

        Vector3 mouse = Input.mousePosition;
        Pointer = cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, 0f));
        UpdateAim(Mathf.Min(Time.unscaledDeltaTime / 0.02f, AimMaxStep));
    }

    // step: 지난 실제 시간을 프레임 수로 센 값(1 = 1/50초)
    void UpdateAim(float step)
    {
        Vector3 position = tf.position;
        Vector2 toPointer = Pointer - position;
        float pointerDistance = toPointer.magnitude;

        if (pointerDistance < AimCancelDistance)
        {
            aimView.Hide();
            return;
        }

        // 당기는 쪽의 반대 방향을 겨눈다
        Vector2 direction = -toPointer / pointerDistance;
        Face(direction);
        AimPower = PullPower(pointerDistance);
        aimView.Show(position, direction, AimPower, stomach, step);
    }

    // 손을 뗐을 때: 조준 중이었으면 뱉기, 끌고 다니다 휙 움직이며 뗐으면 돌진
    void Release(Vector3 position, Vector2 toPointer, float pointerDistance)
    {
        if (Touch == TouchMode.Aim)
        {
            if (stomach.Count > 0 && pointerDistance > AimCancelDistance)
            {
                Spit(position, -toPointer / pointerDistance, PullPower(pointerDistance));
            }
            return;
        }

        Vector2 flick = FlickVelocity();
        float flickSpeed = flick.magnitude;
        if (flickSpeed >= FlickSpeed)
        {
            float distance = Mathf.Clamp(flickSpeed * LungeDistancePerSpeed, FlickLungeMinDistance, LungeMaxDistance);
            StartLunge(flick / flickSpeed, distance);
        }
    }

    void Face(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.000001f) return;
        tf.rotation = Quaternion.AngleAxis(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, Vector3.forward);
    }

    // ---- 돌진과 삼키기 ----

    // 돌진 게이지 한 칸을 쓴다. 한 칸이 안 되면 돌진하지 않는다.
    void StartLunge(Vector2 direction, float distance)
    {
        if (LungeCharge < 1f)
        {
            LungeDenied++;
            return;
        }
        LungeCharge -= 1f;

        Face(direction);
        lungeDistance = distance;
        LungeFrame = 0;
        State = PlayerState.Lunge;
        recoil = Vector2.zero;
        aimView.Hide();

        Invincible = true;
        bodyTrail.enabled = true;
        bodyTrail.time = TrailTime;
        FxSpawner.Instance.SpawnDashStart(tf.position, direction);
    }

    void UpdateLunge(bool held)
    {
        if (LungeFrame == LungeFrames)
        {
            State = PlayerState.Normal;

            // 아직 누르고 있으면: 삼킨 것이 있을 때는 그대로 조준, 없을 때는 끌려다니기로 이어진다
            if (!held)
            {
                Touch = TouchMode.None;
            }
            else
            {
                Touch = stomach.Count > 0 ? TouchMode.Aim : TouchMode.Drag;
            }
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
            if (morsel.captive != null) EnemiesEaten++;
            else BulletsEaten++;
            if (stomach.Count < stomachView.Capacity)
            {
                stomach.Add(morsel);
                changed = true;
            }
            else
            {
                morsel.Discard(at);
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
    static float PullPower(float pullDistance)
    {
        return Mathf.InverseLerp(AimCancelDistance, AimMaxPull, pullDistance);
    }

    // 삼킨 것 전부를 한 덩어리로 뱉고, 반동으로 반대쪽으로 밀려난다.
    // 덩어리는 조준하며 당겨 두었던 자리에서 출발해 플레이어를 지나 날아간다.
    void Spit(Vector3 position, Vector2 direction, float power)
    {
        Face(direction);
        Vector3 mouth = position + (Vector3)direction * MouthOffset;
        Vector3 from = aimView.Visible ? aimView.ClumpPosition : mouth;

        SpitProjectile projectile = Instantiate(spitPrefab, from, Quaternion.identity, RuntimeGroup.Bullets);
        // 당긴 세기 → 속도 1~5단계
        int speed = Mathf.RoundToInt(Mathf.Lerp(Impact.MinSpeed, Impact.MaxSpeed, power));
        projectile.Launch(stomach, direction, speed, spitPrefab);

        stomach.Clear();
        stomachView.Show(stomach);

        recoil = -direction * Mathf.Lerp(RecoilMinSpeed, RecoilMaxSpeed, power);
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
        recoil = Vector2.zero;
        aimView.Hide();

        bodyAnimator.SetInteger(TypeInt, 1);
    }
}
