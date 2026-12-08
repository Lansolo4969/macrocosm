using UnityEngine;

/// <summary>
/// 적 정의(EnemyDefinition)대로 움직이고 행동하는 로직. 한 프레임씩 진행한다.
/// 유니티 오브젝트에 기대지 않아서, 게임(EnemyController)과 적 에디터의 미리보기가 똑같이 쓴다.
/// </summary>
public class EnemyBrain
{
    const float SpawnHeight = 6.5f;       // 화면 위쪽 밖
    const float ArriveDistance = 0.03f;
    const float SlowDownShare = 0.12f;    // 목표에 가까워지면 남은 거리의 이만큼씩만 가서 부드럽게 멈춘다
    const float SpriteForward = 90f;
    const float ComboSpeed = 0.07f;
    const int MinGlideFrames = 20;        // 아무리 가까워도 이만큼은 걸려 부드럽게 움직인다
    const float ChaseEase = 0.08f;        // 추격: 원하는 속도로 바뀌는 정도(프레임마다)       // 콤보 자리로 모일 때의 최소 속도      // 적 그림은 아래쪽이 앞이다

    enum Phase
    {
        Enter = 0,   // 등장해 자리 잡는 중
        Move = 1,    // 평소: 이동하며 다음 행동을 기다린다
        Act = 2,     // 행동 중
        Combo = 3,   // 콤보에 불려 가 정해진 자리를 지키는 중(ComboDirector가 붙잡고 놓는다)
    }

    EnemyDefinition definition;
    Phase phase;
    Vector2 target;
    int pause;            // 배회: 다음 이동까지 쉬는 프레임
    int patrolSign = 1;
    int actionWait;       // 다음 행동까지 남은 프레임
    int actionIndex = -1;
    int actionFrame;
    int bobFrame;
    Vector2 comboSpot;
    Vector2 comboFace;

    // 예전 바이러스의 이동 방식: 정해진 프레임 동안 한 프레임에 1칸씩 빨라지다가
    // 절반 지점부터 똑같이 느려져, 끝 프레임에 정확히 목표에 닿는다(가속 후 감속).
    // 위치가 아니라 이동량을 더하므로 도중에 밀려나도 그만큼은 그대로 남는다.
    bool gliding;
    Vector2 glideVector;
    int glideStep;
    int glideDelta;
    int glideHalf;
    int glideLeft;
    float glideTotal;
    Vector2 chaseVelocity;

    /// <summary>둥실거림을 뺀 위치.</summary>
    public Vector2 Position;
    /// <summary>둥실거림으로 위아래로 어긋난 정도.</summary>
    public float Bob { get; private set; }
    /// <summary>몸의 Z 회전(도). 0이면 그림 그대로 아래를 본다.</summary>
    public float Facing { get; private set; }
    /// <summary>지금 재생해야 할 애니메이션.</summary>
    public AnimationClip Clip { get; private set; }
    /// <summary>지금의 애니메이션을 재생하기 시작한 뒤 지난 프레임 수.</summary>
    public int ClipFrame { get; private set; }
    /// <summary>행동 중이면 그 행동, 아니면 null.</summary>
    public EnemyDefinition.Action CurrentAction => phase == Phase.Act ? definition.actions[actionIndex] : null;
    /// <summary>행동 중이면 그 행동의 번호(0부터), 아니면 -1.</summary>
    public int CurrentActionIndex => phase == Phase.Act ? actionIndex : -1;
    /// <summary>자리를 잡고 이동하며 다음 행동을 기다리는 중(패턴을 시전하지 않는다). 콤보에 불려 갈 수 있다.</summary>
    public bool Idle => phase == Phase.Move;
    /// <summary>콤보에 붙잡혀 있다.</summary>
    public bool InCombo => phase == Phase.Combo;
    /// <summary>콤보 자리에 도착했다.</summary>
    public bool AtComboSpot => phase == Phase.Combo && !gliding;

    /// <summary>콤보: 하던 일을 멈추고 spot으로 가서 face 쪽을 바라보며 기다린다.</summary>
    public void HoldForCombo(Vector2 spot, Vector2 face)
    {
        phase = Phase.Combo;
        comboSpot = spot;
        comboFace = face;
        BeginGlide(spot, Mathf.Max(definition.moveSpeed, ComboSpeed));
        SetClip(definition.idleAnimation);
    }

    /// <summary>콤보가 끝났다: 평소 상태로 돌아간다.</summary>
    public void ReleaseFromCombo()
    {
        if (phase != Phase.Combo) return;
        phase = Phase.Move;
        Facing = 0f;
        gliding = false;
        actionWait = Random.Range(definition.actionGap.x, Mathf.Max(definition.actionGap.x, definition.actionGap.y) + 1);
    }

    /// <summary>화면 위쪽 밖의 아무 곳에서 등장한다.</summary>
    public void Begin(EnemyDefinition enemyDefinition)
    {
        Rect area = enemyDefinition.Area;
        Begin(enemyDefinition, new Vector2(Random.Range(area.xMin, area.xMax), SpawnHeight));
    }

    public void Begin(EnemyDefinition enemyDefinition, Vector2 spawn)
    {
        definition = enemyDefinition;
        Position = spawn;
        phase = Phase.Enter;
        target = RandomPoint();
        actionIndex = -1;
        actionWait = definition.firstActionDelay;
        pause = 0;
        bobFrame = 0;
        Facing = 0f;
        chaseVelocity = Vector2.zero;
        BeginGlide(target, definition.enterSpeed);
        SetClip(definition.idleAnimation);
    }

    /// <summary>한 프레임 진행한다. 이번 프레임에 시전할 탄막 패턴이 있으면 돌려준다.</summary>
    public BulletPattern Step(Vector2 player)
    {
        BulletPattern fired = null;
        ClipFrame++;

        switch (phase)
        {
            case Phase.Enter:
                if (StepGlide())
                {
                    phase = Phase.Move;
                    NewMoveTarget(player);
                }
                break;

            case Phase.Move:
                StepMove(player);
                if (definition.actions.Count > 0)
                {
                    if (actionWait > 0) actionWait--;
                    else if (!gliding || definition.move != EnemyMove.Wander) StartAction(); // 이동을 끝까지 마친 뒤에 행동한다(도중에 뚝 멈추지 않게)
                }
                break;

            case Phase.Act:
                EnemyDefinition.Action action = definition.actions[actionIndex];
                if (!action.stopMoving) StepMove(player);
                if (action.facePlayer)
                {
                    Vector2 toPlayer = player - Position;
                    Facing = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg + SpriteForward;
                }
                if (actionFrame == action.FireFrame) fired = action.pattern;

                actionFrame++;
                if (actionFrame >= action.Duration)
                {
                    phase = Phase.Move;
                    Facing = 0f;
                    actionWait = Random.Range(definition.actionGap.x, Mathf.Max(definition.actionGap.x, definition.actionGap.y) + 1);
                    SetClip(definition.idleAnimation);
                }
                break;

            case Phase.Combo:
                if (gliding) StepGlide();
                else if ((comboSpot - Position).sqrMagnitude > 0.04f) BeginGlide(comboSpot, Mathf.Max(definition.moveSpeed, ComboSpeed)); // 밀려났으면 돌아간다
                Vector2 look = comboFace - Position;
                if (look.sqrMagnitude > 0.0001f) Facing = Mathf.Atan2(look.y, look.x) * Mathf.Rad2Deg + SpriteForward;
                break;
        }

        bobFrame++;
        Bob = Mathf.Sin(bobFrame * (2f * Mathf.PI) / Mathf.Max(1, definition.bobFrames)) * definition.bobHeight;
        return fired;
    }

    void StartAction()
    {
        actionIndex = PickAction();
        if (actionIndex < 0) return;

        phase = Phase.Act;
        actionFrame = 0;
        EnemyDefinition.Action action = definition.actions[actionIndex];
        if (action.animation != null) SetClip(action.animation);
    }

    int PickAction()
    {
        int count = definition.actions.Count;
        if (definition.actionOrder == EnemyActionOrder.Sequence)
        {
            return (actionIndex + 1) % count;
        }

        float total = 0f;
        for (int i = 0; i < count; i++) total += definition.actions[i].weight;
        if (total <= 0f) return -1;

        float roll = Random.value * total;
        for (int i = 0; i < count; i++)
        {
            roll -= definition.actions[i].weight;
            if (roll <= 0f) return i;
        }
        return count - 1;
    }

    void SetClip(AnimationClip clip)
    {
        if (clip == Clip) return;
        Clip = clip;
        ClipFrame = 0;
    }

    // ---- 이동 ----

    void StepMove(Vector2 player)
    {
        switch (definition.move)
        {
            case EnemyMove.Wander:
                if (pause > 0)
                {
                    pause--;
                }
                else
                {
                    if (!gliding) BeginGlide(RandomPoint(), definition.moveSpeed);
                    if (StepGlide())
                    {
                        pause = Random.Range(definition.pauseFrames.x, Mathf.Max(definition.pauseFrames.x, definition.pauseFrames.y) + 1);
                    }
                }
                break;

            case EnemyMove.Chase:
                // 플레이어에게서 keepDistance만큼 떨어진 자리를 향한다(구역 밖으로는 나가지 않는다)
                Vector2 away = Position - player;
                Vector2 spot = player + (away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up) * definition.keepDistance;
                // 목표가 계속 바뀌므로 속도를 서서히 바꿔 부드럽게 따라간다
                Vector2 offset = ClampToArea(spot) - Position;
                float distance = offset.magnitude;
                Vector2 wanted = distance > ArriveDistance ? offset / distance * Mathf.Min(definition.moveSpeed, distance * SlowDownShare) : Vector2.zero;
                chaseVelocity = Vector2.Lerp(chaseVelocity, wanted, ChaseEase);
                Position += chaseVelocity;
                break;

            case EnemyMove.Patrol:
                Rect area = definition.Area;
                if (!gliding) BeginGlide(new Vector2(patrolSign > 0 ? area.xMax : area.xMin, Position.y), definition.moveSpeed);
                if (StepGlide()) patrolSign = -patrolSign;
                break;
        }
    }

    void NewMoveTarget(Vector2 player)
    {
        target = RandomPoint();
        patrolSign = Position.x < definition.areaCenter.x ? 1 : -1;
    }

    // goal까지 가는 이동을 준비한다. averageSpeed는 평균 속도(프레임당)이고, 최고 속도는 그 약 2배다.
    void BeginGlide(Vector2 goal, float averageSpeed)
    {
        glideVector = goal - Position;
        float distance = glideVector.magnitude;
        int frames = Mathf.Max(MinGlideFrames, Mathf.RoundToInt(distance / Mathf.Max(0.001f, averageSpeed)));
        glideHalf = (frames + 1) / 2;
        glideLeft = glideHalf * 2 - 1;     // 1, 2, …, half, half-1, …, 1
        glideTotal = glideHalf * glideHalf; // 위 칸 수의 합
        glideStep = 0;
        glideDelta = 1;
        gliding = distance > 0.0001f;
    }

    // 한 프레임 이동한다. 이동이 끝났으면(또는 이동 중이 아니면) true.
    bool StepGlide()
    {
        if (!gliding) return true;

        glideStep += glideDelta;
        Position += glideVector * (glideStep / glideTotal);
        if (glideStep == glideHalf) glideDelta = -1;

        glideLeft--;
        if (glideLeft <= 0) gliding = false;
        return !gliding;
    }

    Vector2 RandomPoint()
    {
        Rect area = definition.Area;
        return new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
    }

    Vector2 ClampToArea(Vector2 point)
    {
        Rect area = definition.Area;
        return new Vector2(Mathf.Clamp(point.x, area.xMin, area.xMax), Mathf.Clamp(point.y, area.yMin, area.yMax));
    }
}
