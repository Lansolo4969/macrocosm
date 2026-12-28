using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적의 이동과 행동. 모든 타이밍은 FixedUpdate 프레임 수 기준이다.
/// 적 정의(EnemyDefinition)를 받아 소환되면 그 설계도대로 움직이고(EnemyBrain),
/// 정의 없이 소환되면 예전부터 있던 바이러스의 고정된 행동 패턴을 쓴다.
/// </summary>
public class EnemyController : MonoBehaviour, IEatable
{
    // 행동 패턴. 1, 2는 애니메이터의 "Pattern" 파라미터 값과 같다.
    const int PatternEnter = -1;          // 화면 위에서 진입
    const int PatternWander = 0;          // 무작위 지점으로 이동
    const int PatternAttackSingle = 1;    // 조준 후 탄환 1발
    const int PatternAttackSpread = 2;    // 조준 후 탄환 3갈래
    const int PatternComboFollower = 3;   // 콤보: 주체에게 모이는 중
    const int PatternComboLeader = 4;     // 콤보: 주체로서 돌격
    const int PatternIdle = -100;         // 대기(콤보 주체가 끌고 다님)
    const int PatternWarded = -999;       // 공격 후 자세 고정

    const int WaitForever = 99999;
    const int MaxHp = 40;
    const int KillScore = 100;
    const int DefaultContactDamage = 5;
    const int DefaultContactSelfDamage = 10;
    const int ComboSize = 4;
    const int ComboGatherFrames = 120;    // 콤보 대상이 모일 때까지 기다리는 시간
    const int ComboRounds = 9;
    const float SpawnY = 6.5f;
    const float SpawnRangeX = 2.5f;

    /// <summary>몸통 반지름. 뱉은 오브젝트나 다른 적과 부딪히는 판정에 쓴다.</summary>
    public const float BodyRadius = 0.32f;
    const float ShoveDamping = 0.9f;          // 밀려난 속도가 프레임마다 줄어드는 비율
    const float ShoveStopSpeed = 0.01f;

    static readonly int PatternParam = Animator.StringToHash("Pattern");

    /// <summary>현재 살아 있는 적 전체. 태그 검색 대신 이 목록을 쓴다.</summary>
    public static readonly List<EnemyController> Active = new List<EnemyController>(64);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Active.Clear();
    }

    [SerializeField] Animator animator;
    [Tooltip("지금 상태(보기 전용). 플레이 중 인스펙터에서 확인한다.")]
    [SerializeField] EnemyState currentState;

    /// <summary>스프라이트/콜라이더가 붙은 자식. 조준 대상 위치로 쓴다.</summary>
    public Transform Body { get; private set; }
    public int Hp { get; set; }

    Transform tf;
    Transform playerTf;
    EnemyAnimController anim;
    Vector2 shove;        // 얻어맞아 밀려나는 속도(프레임당 이동량)

    int degree;           // 적 등급(현재는 1뿐)
    int pattern;
    int delay;            // 현재 패턴의 남은 프레임. 0이 되면 다음 패턴을 고른다
    int speed;            // 이동에 걸리는 프레임 수(짝수)
    float facing;         // Z 회전 각도

    // 가속 후 감속하는 이동: 프레임마다 moveStep이 1씩 늘다가 절반 지점부터 줄어든다
    Vector3 moveVector;
    float moveStep;
    float moveStepDelta;
    float moveStepTotal;

    // 위아래로 둥실거리는 움직임
    int bob;
    int bobDelta;
    int bobLimit;
    int bobDivisor;

    // 콤보
    readonly EnemyController[] comboMembers = new EnemyController[ComboSize];
    readonly float[] comboDistances = new float[ComboSize];
    int comboRoundsLeft;

    // 적 정의대로 움직이는 경우
    EnemyDefinition definition;
    EnemyBrain brain;
    // applied: 지난 프레임에 brain이 놓은 위치. 그 뒤 밀려난 만큼을 알아내는 데 쓴다

    Vector2 applied;
    int appliedClipVersion = -1; // 재생기에 마지막으로 넘긴 brain.ClipVersion

    bool dead;
    bool captured;        // 플레이어에게 삼켜져 꺼져 있는 중
    bool launched;        // 뱉어져 날아가는 중(captured와 함께 켜진다)

    /// <summary>
    /// 지금 상태. 0 평소, 1 공격 중, 2 삼켜짐, 3 뱉어져 기절한 채 날아감,
    /// 4 등장 중, 5 콤보, 6 정신 차리는 중, 7 죽음, 8 줄지어 이동.
    /// </summary>
    public EnemyState State
    {
        get
        {
            if (dead) return EnemyState.Dead;
            if (captured) return launched ? EnemyState.Launched : EnemyState.Captured;
            if (brain != null) return brain.State;
            switch (pattern) // 예전 방식의 적
            {
                case PatternEnter: return EnemyState.Entering;
                case PatternAttackSingle:
                case PatternAttackSpread:
                case PatternWarded: return EnemyState.Attacking;
                case PatternComboFollower:
                case PatternComboLeader:
                case PatternIdle: return EnemyState.Combo;
                default: return EnemyState.Normal;
            }
        }
    }

    /// <summary>이 적이 나온 등장 패턴(등장 패턴으로 나오지 않았으면 null).</summary>
    public EnemyWave SourceWave { get; private set; }
    /// <summary>적 정의대로 움직이는 적인지.</summary>
    public bool IsDefined => definition != null;
    /// <summary>무적(등장 패턴의 '궤적 중 무적'). 피해를 입지 않고 먹히지도 않는다.</summary>
    public bool Invincible { get; private set; }

    // 등장 패턴으로 나왔을 때의 궤적 중 효과
    EnemyWave.Group waveGroup;
    TrailRenderer waveTrail;
    bool waveEffectsOn;

    /// <summary>적 정의대로 움직이는 적의 두뇌(예전 방식의 적은 null).</summary>
    public EnemyBrain Brain => brain;
    /// <summary>이 적의 정의(예전 방식의 적은 null).</summary>
    public EnemyDefinition Definition => definition;
    /// <summary>질량. 충돌 피해 = 질량의 합 × 속도.</summary>
    public int Mass => definition != null ? definition.mass : Impact.EnemyMass;
    /// <summary>몸이 닿았을 때 플레이어가 입는 피해.</summary>
    public int ContactDamage => definition != null ? definition.contactDamage : DefaultContactDamage;
    /// <summary>몸이 닿았을 때 이 적이 입는 피해.</summary>
    public int ContactSelfDamage => definition != null ? definition.contactSelfDamage : DefaultContactSelfDamage;

    /// <summary>이미 죽어서 제거를 기다리는 중인지.</summary>
    public bool IsDead => dead;

    void Awake()
    {
        tf = transform;
        Body = animator.transform;
        anim = animator.GetComponent<EnemyAnimController>();
    }

    void OnDisable()
    {
        Active.Remove(this);
    }

    /// <summary>생성 직후 호출한다. 화면 위쪽에서 등장한다.</summary>
    public void Init()
    {
        if (playerTf == null)
        {
            playerTf = PlayerController.Instance.transform;
        }

        tf.SetPositionAndRotation(
            new Vector3(Random.Range(-SpawnRangeX, SpawnRangeX), SpawnY, 0f), Quaternion.identity);

        degree = 1;
        Hp = MaxHp;
        facing = 0f;
        delay = 0;
        bob = 0;
        bobDelta = 1;

        Active.Add(this);
        StartPattern(PatternEnter);
    }

    /// <summary>생성 직후 호출한다. 적 정의대로 등장하고 움직인다.</summary>
    public void Init(EnemyDefinition enemyDefinition)
    {
        if (playerTf == null)
        {
            playerTf = PlayerController.Instance.transform;
        }

        definition = enemyDefinition;
        brain = new EnemyBrain();
        brain.Begin(definition);
        applied = brain.Position;
        tf.SetPositionAndRotation(applied, Quaternion.identity);

        degree = 0;            // 예전 방식의 콤보 대상에서 빠진다
        pattern = PatternIdle;
        Hp = definition.maxHp;
        GetComponent<Edible>().Configure(definition.mass, true);
        anim.SetColor(definition.color);
        ApplyAnimation();

        Active.Add(this);
    }

    /// <summary>생성 직후 호출한다. 등장 패턴의 적으로서 궤적을 따라 나타난다.</summary>
    public void InitOnPath(EnemyDefinition enemyDefinition, EnemyWave.Spawn spawn)
    {
        EnemyWave.Group group = spawn.group;
        Init(enemyDefinition);
        SourceWave = spawn.wave;
        brain.BeginPath(enemyDefinition, group, spawn.index);
        applied = brain.Position;
        tf.SetPositionAndRotation(applied, Quaternion.AngleAxis(brain.Facing, Vector3.forward));

        waveGroup = group;
        if (group.spawnEffect != null)
        {
            Instantiate(group.spawnEffect, applied, Quaternion.identity, RuntimeGroup.Effects);
        }
        SetWaveEffects(true);
    }

    /// <summary>줄지어 이동에 낀다: 줄의 index번째로 궤적을 따라간다.</summary>
    public void JoinFormation(EnemyFormation formation, int index)
    {
        waveGroup = formation.path;
        brain.JoinFormation(formation.path, index, formation.JoinFrames(index));
        if (waveGroup.spawnEffect != null)
        {
            Instantiate(waveGroup.spawnEffect, tf.position, Quaternion.identity, RuntimeGroup.Effects);
        }
    }

    // 궤적 중 효과(무적·꼬리)를 켜고 끈다
    void SetWaveEffects(bool on)
    {
        if (waveGroup == null || waveEffectsOn == on) return;
        waveEffectsOn = on;

        if (waveGroup.invincibleOnPath)
        {
            Invincible = on;
            GetComponent<Edible>().Configure(definition.mass, !on);
        }
        if (waveGroup.trail)
        {
            if (waveTrail == null)
            {
                waveTrail = Body.gameObject.AddComponent<TrailRenderer>();
                waveTrail.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                waveTrail.endWidth = 0f;
                waveTrail.sortingOrder = Body.GetComponent<SpriteRenderer>().sortingOrder - 1;
            }
            if (on)
            {
                // 등장할 때와 줄지어 이동할 때의 꼬리가 다를 수 있다
                waveTrail.time = waveGroup.trailTime;
                waveTrail.startWidth = waveGroup.trailWidth;
                Color end = waveGroup.trailColor;
                end.a = 0f;
                waveTrail.startColor = waveGroup.trailColor;
                waveTrail.endColor = end;
            }
            waveTrail.emitting = on;
        }
    }

    // 적 정의대로 한 프레임: 이동, 애니메이션, 탄막 패턴 시전
    void UpdateDefined()
    {
        // 얻어맞아 밀려났거나 넉백된 만큼은 그대로 받아들인다
        brain.Position += (Vector2)tf.position - applied;

        BulletPattern fired = brain.Step(playerTf.position);
        SetWaveEffects(brain.OnPath); // 궤적에 들어서거나 마쳤으면 바뀐다
        if (brain.WantsDespawn)
        {
            // 등장 패턴의 궤적을 마치고 떠났다: 점수 없이 사라진다
            dead = true;
            Active.Remove(this);
            Destroy(gameObject);
            return;
        }
        if (brain.ClipVersion != appliedClipVersion) ApplyAnimation();

        applied = brain.Position + new Vector2(0f, brain.Bob);
        tf.SetPositionAndRotation(applied, Quaternion.AngleAxis(brain.Facing, Vector3.forward));

        if (fired != null)
        {
            // 애니메이션이 몸(Body)을 움직였으면 그 자리에서 쏜다
            PatternEmitter.Fire(fired, Body);
            FxSpawner.Instance.SpawnEnemyMuzzle(Body.position);
        }
    }

    // 두뇌가 고른 애니메이션을 처음부터 튼다(애니메이터를 쓰는 적은 Pattern 값: 0 평소, N = N번째 공격)
    void ApplyAnimation()
    {
        appliedClipVersion = brain.ClipVersion;
        if (definition.useAnimator) anim.SetPattern(brain.CurrentActionIndex + 1);
        else anim.PlayClip(brain.Clip);
    }

    void FixedUpdate()
    {
        currentState = State;
        UpdateShove();

        if (brain != null)
        {
            UpdateDefined();
            return;
        }

        if (delay == 0)
        {
            ChooseNextPattern();
        }
        else
        {
            switch (pattern)
            {
                case PatternEnter:
                case PatternWander:
                    StepMove();
                    break;

                case PatternAttackSingle: // 공격 시 플레이어를 바라본다
                case PatternAttackSpread:
                    Vector3 target = playerTf.position;
                    Vector3 position = tf.position;
                    facing = Mathf.Atan2(target.y - position.y, target.x - position.x) * Mathf.Rad2Deg + 90f;
                    break;

                case PatternComboFollower: // 콤보 주체의 위치로 이동한 뒤 멈춘다
                    StepMove();
                    if (delay == 1)
                    {
                        delay = WaitForever;
                        pattern = PatternIdle;
                    }
                    break;

                case PatternComboLeader:
                    if (UpdateComboLeader()) return; // 콤보가 끝난 프레임은 여기서 마친다
                    break;
            }
            delay--;
        }

        tf.rotation = Quaternion.AngleAxis(facing, Vector3.forward);

        bob += bobDelta;
        if (bob == bobLimit || bob == -bobLimit)
        {
            bobDelta *= -1;
        }
        tf.Translate(0f, (float)bob / bobDivisor, 0f);
    }

    void ChooseNextPattern()
    {
        int roll = Random.Range(1, 21);
        if (!PlayField.Contains(tf.position) && roll < 6) roll = 10; // 화면 밖에서는 공격 패턴을 쓰지 않는다
        if (roll < 4)
        {
            StartPattern(PatternAttackSingle);
        }
        else if (roll < 6)
        {
            StartPattern(PatternAttackSpread);
        }
        else if (roll == 20)
        {
            delay = 1; // 콤보 대상을 못 찾으면 한 프레임 뒤 다시 고른다
            StartPattern(PatternComboFollower); // 콤보타임!
        }
        else
        {
            StartPattern(PatternWander);
        }
    }

    void StartPattern(int type)
    {
        switch (type)
        {
            case PatternEnter:
                speed = RandomEven(60, 111);
                BeginMove(new Vector3(Random.Range(-2.7f, 2.7f), Random.Range(2f, 3.7f), 0f));
                bobLimit = 30;
                bobDivisor = 800;
                break;

            case PatternWander:
                speed = RandomEven(60, 111);
                BeginMove(new Vector3(Random.Range(-2.7f, 2.7f), Random.Range(-1f, 3.7f), 0f));
                bobLimit = 30;
                bobDivisor = 800;
                break;

            case PatternAttackSingle:
            case PatternAttackSpread:
                delay = WaitForever; // 애니메이션 이벤트(Ani_End)가 끝낸다
                bob = 0;
                bobLimit = 20;
                bobDivisor = 1800;
                animator.SetInteger(PatternParam, type);
                break;

            case PatternComboFollower:
                pattern = PatternComboFollower; // 대상 검색에서 자신이 빠지도록 먼저 바꾼다
                if (!FindComboMembers())
                {
                    pattern = PatternIdle;
                    return; // 불만족 시 리턴
                }

                for (int i = 0; i < ComboSize; i++)
                {
                    comboMembers[i].JoinCombo(this);
                }

                type = PatternComboLeader;
                speed = RandomEven(30, 61);
                BeginMove(new Vector3(Random.Range(-2.7f, 2.7f), Random.Range(-3.7f, 0.5f), 0f));
                delay += ComboGatherFrames; // 콤보 받은 애들이 본인에게 올 때까지 기다리기
                bobLimit = 40;
                bobDivisor = 1000;
                comboRoundsLeft = ComboRounds;
                break;
        }
        pattern = type;
    }

    // 콤보 주체: 돌격을 반복하며 대상들을 끌고 다닌다. 콤보가 끝났으면 true.
    bool UpdateComboLeader()
    {
        if (delay < speed - 1)
        {
            StepMove();

            Vector3 position = tf.position;
            for (int i = 0; i < ComboSize; i++)
            {
                if (!IsMemberAlive(i)) continue;

                Transform memberTf = comboMembers[i].tf;
                Vector3 memberPosition = memberTf.position;
                float divisor = 7 * (i + 1); // 가까운 순서대로 빨리 끌려온다
                memberTf.Translate(
                    (position.x - memberPosition.x) / divisor,
                    (position.y - memberPosition.y) / divisor,
                    0f);
            }
        }

        if (delay == 1)
        {
            comboRoundsLeft--;
            if (comboRoundsLeft == 0) // 8번 반복 뒤 끝내기
            {
                delay = 0;
                FreeComboMembers();
                return true;
            }

            speed = RandomEven(30, 61);
            BeginMove(new Vector3(Random.Range(-2.7f, 2.7f), Random.Range(-3.7f, 0.5f), 0f));
        }
        return false;
    }

    // speed 프레임에 걸쳐 target까지 이동하도록 준비한다
    void BeginMove(Vector3 target)
    {
        Vector3 position = tf.position;
        moveVector = new Vector3(target.x - position.x, target.y - position.y, 0f);
        delay = speed - 1;
        moveStepDelta = 1f;
        moveStep = 0f;

        int half = speed / 2;
        moveStepTotal = half * (1 + half) - half;
    }

    void StepMove()
    {
        moveStep += moveStepDelta;
        tf.Translate(
            (moveVector.x / moveStepTotal) * moveStep,
            (moveVector.y / moveStepTotal) * moveStep,
            0f);

        if (moveStep == speed / 2)
        {
            moveStepDelta *= -1f;
        }
    }

    // [min, maxExclusive) 범위의 짝수
    static int RandomEven(int min, int maxExclusive)
    {
        int value = Random.Range(min, maxExclusive);
        while (value % 2 != 0)
        {
            value = Random.Range(min, maxExclusive);
        }
        return value;
    }

    // ---- 콤보 ----

    // 가까운 순서로, 돌아다니는 중인 1등급 적 4마리를 고른다. 다 채우면 true.
    bool FindComboMembers()
    {
        ClearCombo();
        if (Active.Count < ComboSize) return false;

        Vector3 position = tf.position;
        int found = 0;

        for (int i = 0; i < Active.Count; i++)
        {
            EnemyController other = Active[i];
            if (other.degree != 1 || other.pattern != PatternWander) continue;

            float distance = (other.Body.position - position).sqrMagnitude;

            // 거리순으로 정렬된 상위 4개에 끼워 넣는다
            int slot = found < ComboSize ? found : ComboSize - 1;
            if (found == ComboSize && distance >= comboDistances[slot]) continue;

            while (slot > 0 && comboDistances[slot - 1] > distance)
            {
                comboMembers[slot] = comboMembers[slot - 1];
                comboDistances[slot] = comboDistances[slot - 1];
                slot--;
            }
            comboMembers[slot] = other;
            comboDistances[slot] = distance;
            if (found < ComboSize) found++;
        }

        if (found < ComboSize)
        {
            ClearCombo();
            return false;
        }

        return true;
    }

    // 콤보 대상이 됨: 주체의 위치로 모인다
    void JoinCombo(EnemyController leader)
    {
        bob = 0;
        bobDelta = 0; // 둥실거림을 잠시 멈춘다. 풀려날 때 반드시 되돌린다

        speed = RandomEven(50, 111);
        BeginMove(leader.tf.position);
        pattern = PatternComboFollower;
    }

    // 이미 죽은 대상은 건드리지 않는다
    bool IsMemberAlive(int index)
    {
        EnemyController member = comboMembers[index];
        return member != null && !member.dead && !member.captured;
    }

    void FreeComboMembers()
    {
        for (int i = 0; i < ComboSize; i++)
        {
            if (!IsMemberAlive(i)) continue;
            comboMembers[i].delay = 0;
            comboMembers[i].bobDelta = 1;
        }
    }

    void ClearCombo()
    {
        for (int i = 0; i < ComboSize; i++)
        {
            comboMembers[i] = null;
        }
    }

    // ---- EnemyAnimController에서 호출 ----

    /// <summary>행동을 멈추고 각도를 원래대로 고정한다.</summary>
    public void Ward()
    {
        pattern = PatternWarded;
        facing = 0f;
    }

    /// <summary>공격 애니메이션이 끝나 다음 패턴을 고를 차례.</summary>
    public void EndAttack()
    {
        facing = 0f;
        delay = 0;
    }

    public void Push(Vector3 offset)
    {
        tf.position -= offset;
    }

    // ---- 당구식 충돌 ----

    /// <summary>뱉은 오브젝트에 맞았을 때: 피해를 입고 velocity만큼 밀려나기 시작한다.</summary>
    public void TakeImpact(int damage, Vector2 point, Vector2 velocity)
    {
        if (Invincible) return;
        shove += velocity;
        anim.TakeDamage(damage, DamageType.Impact, point);
    }

    // ---- 삼켜짐과 뱉어짐 ----

    // 삼켜졌을 때(IEatable): 죽지 않는다. 체력을 그대로 지닌 채 꺼져서 플레이어 뱃속(morsel)에 맡겨진다.
    public void OnEaten(ref Morsel morsel)
    {
        if (pattern == PatternComboLeader)
        {
            FreeComboMembers();
        }

        captured = true;
        launched = false;
        shove = Vector2.zero;
        morsel.captive = this;

        // 하던 공격·궤적을 여기서 끝낸다. 다시 나왔을 때 공격을 이어 하거나 공격 애니메이션이 도중부터 다시 나오지 않게.
        SetWaveEffects(false);
        waveGroup = null;
        Invincible = false;
        if (brain != null) brain.Capture();
        else pattern = PatternIdle;
        anim.ResetAnimation();

        gameObject.SetActive(false); // OnDisable에서 Active 목록에서도 빠진다
    }

    /// <summary>뱃속에서 뱉어져 기절한 채 날아가기 시작했다(SpitProjectile이 부른다).</summary>
    public void OnLaunched()
    {
        if (!captured) return;
        launched = true;
        if (brain != null) brain.Launch();
    }

    /// <summary>뱉어져 날아다니다 멈췄을 때 체력이 남아 있으면: 그 자리에서 다시 활동한다.</summary>
    public void ReleaseAt(Vector2 position)
    {
        captured = false;
        launched = false;
        tf.SetPositionAndRotation(position, Quaternion.identity);
        gameObject.SetActive(true);
        GetComponent<Edible>().Restore();
        anim.ResetAnimation(); // 애니메이터를 처음(평소) 상태로

        facing = 0f;
        if (brain != null)
        {
            // 잠깐 정신을 차린 뒤 평소처럼 활동한다. 평소 애니메이션을 처음부터 튼다.
            brain.Release(position);
            applied = position;
            ApplyAnimation();
        }
        else
        {
            pattern = PatternWander;
            bob = 0;
            bobDelta = 1;
            delay = 0; // 다음 FixedUpdate에서 새 행동을 고른다
        }
        Active.Add(this);
    }

    /// <summary>삼켜진 채로(또는 뱉어져 날아다니다) 체력이 바닥났을 때: position에서 죽는다.</summary>
    public void KillCaptive(Vector2 position)
    {
        captured = false;
        tf.position = position;
        Die();
    }

    // 밀려나는 동안 벽에 튕기고, 다른 적과 부딪히면 속도를 넘겨주며 피해를 준다
    void UpdateShove()
    {
        if (shove == Vector2.zero) return;

        if (shove.sqrMagnitude < ShoveStopSpeed * ShoveStopSpeed)
        {
            shove = Vector2.zero;

            // 밀려난 만큼 원래 가려던 곳에서 어긋났으므로, 이동 중이었다면 지금 자리에서 다음 행동을 새로 고른다
            if (pattern == PatternEnter || pattern == PatternWander)
            {
                delay = 0;
            }
            return;
        }

        Vector3 position = tf.position + (Vector3)shove;
        float limitX = PlayField.HalfWidth - BodyRadius;
        float limitY = PlayField.HalfHeight - BodyRadius;
        if (position.x > limitX && shove.x > 0f || position.x < -limitX && shove.x < 0f)
        {
            position.x = Mathf.Clamp(position.x, -limitX, limitX);
            shove.x = -shove.x;
        }
        if (position.y > limitY && shove.y > 0f || position.y < -limitY && shove.y < 0f)
        {
            position.y = Mathf.Clamp(position.y, -limitY, limitY);
            shove.y = -shove.y;
        }
        tf.position = position;

        // 맞은 적이 죽어 목록에서 빠질 수 있으므로 뒤에서부터 본다
        Vector2 center = Body.position;
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            EnemyController other = Active[i];
            if (other == this) continue;

            Vector2 offset = (Vector2)other.Body.position - center;
            float distance = offset.magnitude;
            if (distance >= BodyRadius * 2f || distance < 0.0001f) continue;

            Vector2 normal = offset / distance;
            float closing = Vector2.Dot(shove - other.shove, normal);
            if (closing <= 0f) continue; // 서로 멀어지는 중

            // 같은 무게의 공끼리 부딪힌 것처럼 부딪힌 방향의 속도를 주고받는다
            shove -= normal * closing;
            other.shove += normal * closing;
            other.tf.position += (Vector3)(normal * (BodyRadius * 2f - distance));

            // 밀려난 적끼리 부딪힌 피해: 둘의 질량의 합 × 부딪힌 속도
            int damage = Impact.Damage(Mass, other.Mass, Impact.SpeedOf(closing));
            if (damage > 0)
            {
                other.anim.TakeDamage(damage, DamageType.Impact, center + normal * BodyRadius);
            }
        }

        shove *= ShoveDamping;
    }

    public void Die()
    {
        if (dead) return;
        dead = true;

        if (pattern == PatternComboLeader) // 콤보 주체였으면 다른 애들을 콤보에서 해방
        {
            FreeComboMembers();
        }

        PlayerHud.Instance.AddKill(definition != null ? definition.killScore : KillScore);
        Active.Remove(this); // Destroy는 프레임 끝에 처리되므로 조준 대상에서는 바로 뺀다
        Destroy(gameObject);
    }

    // ---- 조준 ----

    /// <summary>position에서 가장 가까운 적. 없으면 null.</summary>
    public static EnemyController FindClosest(Vector3 position)
    {
        EnemyController closest = null;
        float closestDistance = float.MaxValue;

        for (int i = 0; i < Active.Count; i++)
        {
            float distance = (Active[i].Body.position - position).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = Active[i];
            }
        }
        return closest;
    }
}
