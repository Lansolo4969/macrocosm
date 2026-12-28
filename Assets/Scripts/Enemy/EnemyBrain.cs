using UnityEngine;

/// <summary>
/// 적의 상태. 한 순간에 하나만 해당한다. EnemyController.State로 읽는다.
/// </summary>
public enum EnemyState
{
    Normal = 0,      // 평소: 돌아다니며 다음 공격을 기다린다
    Attacking = 1,   // 공격 중(공격 애니메이션 재생, 탄막 시전)
    Captured = 2,    // 플레이어에게 붙잡혀 삼켜져 있다(꺼져 있음)
    Launched = 3,    // 뱉어져 기절한 채 날아가는 중(꺼져 있음, 덩어리 그림으로 보인다)
    Entering = 4,    // 등장 중: 화면 밖에서 들어오거나 등장 궤적을 따라가는 중(공격하지 않을 때)
    Combo = 5,       // 콤보 타임에 불려 가 자리를 지키는 중
    Recovering = 6,  // 뱉어져 멈춘 뒤 정신을 차리는 중: 잠깐 공격하지 않는다
    Dead = 7,        // 죽어서 사라지는 중
    Formation = 8,   // 줄지어 이동 중: 무리와 함께 줄을 서서 궤적을 따라가는 중(공격하지 않을 때)
}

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
    const int MinGlideFrames = 20;
    const float LeaveBoundX = 4.5f;       // 궤적을 마치고 떠나는 적이 이 밖으로 나가면 사라진다
    const float LeaveBoundY = 7.5f;
    const float MinLeaveSpeed = 0.03f;        // 아무리 가까워도 이만큼은 걸려 부드럽게 움직인다
    const float ChaseEase = 0.08f;        // 추격: 원하는 속도로 바뀌는 정도(프레임마다)
    const int RecoverFrames = 40;
    const float JoinTurn = 8f;            // 줄을 서러 가며 몸을 돌리는 정도(도/프레임)
    const float JoinTolerance = 0.15f;
    const float BobFade = 0.05f;
    const float ScreenHalfWidth = PlayField.DesignHalfWidth; // 이 밖(화면 밖)에서는 패턴을 시작하지도, 쏘지도 않는다
    const float ScreenHalfHeight = PlayField.HalfHeight;         // 뱉어져 멈춘 뒤 다시 공격할 수 있을 때까지

    enum Phase
    {
        Enter = 0,   // 등장해 자리 잡는 중
        Move = 1,    // 평소: 이동하며 다음 행동을 기다린다
        Act = 2,     // 행동 중
        Combo = 3,   // 콤보에 불려 가 정해진 자리를 지키는 중(ComboDirector가 붙잡고 놓는다)
        Held = 4,    // 삼켜졌거나 뱉어져 날아가는 중: 두뇌가 멈춰 있다
        Recover = 5, // 풀려난 직후 정신 차리는 중
        Join = 6,    // 줄지어 이동: 궤적의 첫 점으로 모이는 중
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
    bool launched;        // Held 중 뱉어져 날아가는 중인지(아니면 뱃속)
    int recoverLeft;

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

    // 등장 패턴(EnemyWave)의 궤적을 따라가는 중
    EnemyWave.Group pathGroup;
    EnemyPath path;
    bool onPath;
    float pathDistance;
    float pathSpeed;
    int pathDirection = 1;
    int lapsLeft;
    Vector2 pathHeading = Vector2.down;
    float pathStep;
    bool leaving;          // 궤적을 마치고 화면 밖으로 날아가는 중
    Vector2 leaveVelocity;
    bool stayPut;          // 궤적을 마치고 그 자리를 지키는 중
    bool inFormation;      // 지금 궤적이 줄지어 이동(EnemyFormation)의 것인지
    float bobWeight;       // 둥실거림의 세기. 궤적에 들고 날 때 서서히 바뀐다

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
    /// <summary>애니메이션을 (다시) 처음부터 틀어야 할 때마다 1씩 는다. 바뀌었으면 재생기에 다시 넘긴다.</summary>
    public int ClipVersion { get; private set; }

    /// <summary>지금 상태(죽음은 EnemyController가 따로 본다).</summary>
    public EnemyState State
    {
        get
        {
            switch (phase)
            {
                case Phase.Held: return launched ? EnemyState.Launched : EnemyState.Captured;
                case Phase.Recover: return EnemyState.Recovering;
                case Phase.Combo: return EnemyState.Combo;
                case Phase.Act: return EnemyState.Attacking;
                case Phase.Enter: return EnemyState.Entering;
                case Phase.Join: return EnemyState.Formation;
                default: return !onPath ? EnemyState.Normal : inFormation ? EnemyState.Formation : EnemyState.Entering;
            }
        }
    }

    /// <summary>
    /// 삼켜졌다: 하던 공격·이동·궤적·콤보를 모두 그만두고 멈춘다.
    /// 다시 나왔을 때 공격을 이어 하지 않도록 공격 상태를 여기서 완전히 끝낸다.
    /// </summary>
    public void Capture()
    {
        phase = Phase.Held;
        launched = false;
        actionIndex = -1;
        actionFrame = 0;
        gliding = false;
        chaseVelocity = Vector2.zero;
        onPath = false;
        inFormation = false;
        leaving = false;
        stayPut = false;
        Facing = 0f;
        Bob = 0f;
        SetClip(definition.idleAnimation, true);
    }

    /// <summary>뱉어져 기절한 채 날아가기 시작했다.</summary>
    public void Launch()
    {
        if (phase == Phase.Held) launched = true;
    }

    /// <summary>뱉어져 멈췄다: position에서 잠깐 정신을 차린 뒤 평소처럼 활동한다.</summary>
    public void Release(Vector2 position)
    {
        Position = position;
        phase = Phase.Recover;
        launched = false;
        recoverLeft = RecoverFrames;
        pause = RecoverFrames;
        bobFrame = 0;
        Facing = 0f;
        Bob = 0f;
        SetClip(definition.idleAnimation, true); // 애니메이션을 평소 것으로 처음부터 다시
    }
    /// <summary>행동 중이면 그 행동, 아니면 null.</summary>
    public EnemyDefinition.Action CurrentAction => phase == Phase.Act ? definition.actions[actionIndex] : null;
    /// <summary>등장 패턴의 궤적을 따라가는 중(반복 포함).</summary>
    public bool OnPath => onPath;
    /// <summary>줄지어 이동 중(첫 점으로 모이는 중 포함).</summary>
    public bool InFormation => inFormation;
    /// <summary>궤적이 끝나 사라져야 한다(화면 밖으로 나갔거나 '사라짐'으로 끝났다).</summary>
    public bool WantsDespawn { get; private set; }
    /// <summary>지금 따라가는 궤적(없으면 null).</summary>
    public EnemyPath Path => onPath ? path : null;

    /// <summary>
    /// 등장 패턴으로 나타난다: group의 index번째 적으로서 궤적의 첫 점에서 시작해 궤적을 따라간다.
    /// </summary>
    public void BeginPath(EnemyDefinition enemyDefinition, EnemyWave.Group group, int index)
    {
        path = group.BuildPath(index);
        Begin(enemyDefinition, path.Evaluate(0f, out pathHeading));
        bobWeight = 0f;
        StartPath(group);
    }

    /// <summary>줄지어 이동에 끼었다: frames 동안 궤적의 첫 점으로 간 뒤, 줄의 index번째로 궤적을 따라간다.</summary>
    public void JoinFormation(EnemyWave.Group group, int index, int frames)
    {
        path = group.BuildPath(index);
        pathGroup = group;
        phase = Phase.Join;
        inFormation = true;
        stayPut = false;
        chaseVelocity = Vector2.zero;
        SetClip(definition.idleAnimation);
        GlideOver(path.Evaluate(0f, out pathHeading), frames);
    }

    // path를 처음부터 따라가기 시작한다
    void StartPath(EnemyWave.Group group)
    {
        phase = Phase.Move;
        gliding = false;
        pathGroup = group;
        onPath = true;
        pathDistance = 0f;
        pathSpeed = group.speed;
        pathDirection = 1;
        lapsLeft = Mathf.Max(1, group.laps);
        if (group.firstActionDelay >= 0) actionWait = group.firstActionDelay;
        if (group.facePath) Facing = HeadingAngle(pathHeading);
    }

    /// <summary>행동 중이면 그 행동의 번호(0부터), 아니면 -1.</summary>
    public int CurrentActionIndex => phase == Phase.Act ? actionIndex : -1;
    /// <summary>자리를 잡고 이동하며 다음 행동을 기다리는 중(패턴을 시전하지 않는다). 콤보에 불려 갈 수 있다.</summary>
    public bool Idle => phase == Phase.Move && !onPath && !leaving;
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
        onPath = false;
        inFormation = false;
        bobWeight = 1f;
        leaving = false;
        stayPut = false;
        WantsDespawn = false;
        BeginGlide(target, definition.enterSpeed);
        SetClip(definition.idleAnimation);
    }

    /// <summary>한 프레임 진행한다. 이번 프레임에 시전할 탄막 패턴이 있으면 돌려준다.</summary>
    public BulletPattern Step(Vector2 player)
    {
        BulletPattern fired = null;
        if (phase == Phase.Held) return null; // 삼켜져 있거나 날아가는 중: 아무것도 하지 않는다
        ClipFrame++;

        switch (phase)
        {
            case Phase.Recover:
                recoverLeft--;
                if (recoverLeft <= 0)
                {
                    phase = Phase.Move;
                    actionWait = Random.Range(definition.actionGap.x, Mathf.Max(definition.actionGap.x, definition.actionGap.y) + 1);
                }
                break;

            case Phase.Enter:
                if (StepGlide())
                {
                    phase = Phase.Move;
                    NewMoveTarget(player);
                }
                break;

            case Phase.Join:
                if (pathGroup.facePath) Facing = Mathf.MoveTowardsAngle(Facing, HeadingAngle(gliding ? glideVector : pathHeading), JoinTurn);
                if (!StepGlide()) break;
                Vector2 first = path.Evaluate(0f, out _);
                if ((first - Position).sqrMagnitude > JoinTolerance * JoinTolerance) BeginGlide(first, ComboSpeed); // 오는 길에 밀려났으면 다시 간다
                else StartPath(pathGroup);
                break;

            case Phase.Move:
                StepMove(player);
                if (definition.actions.Count > 0)
                {
                    if (actionWait > 0) actionWait--;
                    else if (onPath && !pathGroup.actOnPath) { } // 궤적 중에는 행동하지 않는 묶음
                    else if (!gliding || definition.move != EnemyMove.Wander || onPath || leaving) StartAction(); // 이동을 끝까지 마친 뒤에 행동한다(도중에 뚝 멈추지 않게)
                }
                break;

            case Phase.Act:
                EnemyDefinition.Action action = definition.actions[actionIndex];
                if (!action.stopMoving || onPath || leaving) StepMove(player); // 궤적 중에는 멈추지 않는다
                if (action.facePlayer)
                {
                    Vector2 toPlayer = player - Position;
                    Facing = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg + SpriteForward;
                }
                if (actionFrame == action.FireFrame && OnScreen) fired = action.pattern; // 화면 밖에서 쏘려던 탄은 취소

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
        float bob = Mathf.Sin(bobFrame * (2f * Mathf.PI) / Mathf.Max(1, definition.bobFrames)) * definition.bobHeight;
        bobWeight = Mathf.MoveTowards(bobWeight, onPath || leaving || phase == Phase.Join ? 0f : 1f, BobFade); // 궤적을 따라갈 때는 둥실거리지 않는다
        Bob = bob * bobWeight;
        return fired;
    }

    /// <summary>몸이 화면 안에 있는지. 화면 밖에서는 패턴을 시작하지 않고, 쏘려던 탄도 취소된다.</summary>
    public bool OnScreen => Mathf.Abs(Position.x) <= ScreenHalfWidth && Mathf.Abs(Position.y + Bob) <= ScreenHalfHeight;

    void StartAction()
    {
        if (!OnScreen) return; // 화면 밖: 들어올 때까지 기다린다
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

    // restart: 같은 애니메이션이어도 처음부터 다시 튼다
    void SetClip(AnimationClip clip, bool restart = false)
    {
        if (clip == Clip && !restart) return;
        Clip = clip;
        ClipFrame = 0;
        ClipVersion++;
    }

    // ---- 이동 ----

    void StepMove(Vector2 player)
    {
        if (leaving)
        {
            Position += leaveVelocity;
            if (Mathf.Abs(Position.x) > LeaveBoundX || Mathf.Abs(Position.y) > LeaveBoundY) WantsDespawn = true;
            return;
        }
        if (onPath)
        {
            StepPath();
            return;
        }
        if (stayPut) return;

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

    // ---- 궤적 ----

    void StepPath()
    {
        EnemyWave.Group g = pathGroup;
        pathSpeed = Mathf.Clamp(pathSpeed + g.acceleration, g.minSpeed, Mathf.Max(g.minSpeed, g.maxSpeed));
        pathStep = pathSpeed * g.SpeedScale(path, pathDistance);
        if (pathStep < 0.0005f) pathStep = 0.0005f; // 배율이 0이어도 멈춰 버리지 않게
        pathDistance += pathStep * pathDirection;

        bool finished = false;
        if (pathDirection > 0 && pathDistance >= path.Length)
        {
            bool more = lapsLeft > 1 || g.laps == 0; // 0바퀴 = 끝없이
            if (g.repeat == PathRepeat.Loop && more) { lapsLeft--; pathDistance -= path.Length; }
            else if (g.repeat == PathRepeat.PingPong && more) { lapsLeft--; pathDistance = 2f * path.Length - pathDistance; pathDirection = -1; }
            else { pathDistance = path.Length; finished = true; }
        }
        else if (pathDirection < 0 && pathDistance <= 0f)
        {
            if (lapsLeft > 1 || g.laps == 0) { lapsLeft--; pathDistance = -pathDistance; pathDirection = 1; }
            else { pathDistance = 0f; finished = true; }
        }

        Position = path.Evaluate(pathDistance, out Vector2 heading);
        pathHeading = heading * pathDirection;
        if (g.facePath && CurrentAction == null) Facing = HeadingAngle(pathHeading);
        if (finished) FinishPath();
    }

    void FinishPath()
    {
        onPath = false;
        inFormation = false;
        switch (pathGroup.end)
        {
            case PathEnd.Normal:
                Facing = 0f;
                target = RandomPoint();
                break;
            case PathEnd.Leave:
                leaving = true;
                leaveVelocity = pathHeading * Mathf.Max(pathStep, MinLeaveSpeed);
                break;
            case PathEnd.Stay:
                stayPut = true;
                break;
            case PathEnd.Despawn:
                WantsDespawn = true;
                break;
        }
    }

    static float HeadingAngle(Vector2 heading)
    {
        return Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg + SpriteForward;
    }

    // goal까지 가는 이동을 준비한다. averageSpeed는 평균 속도(프레임당)이고, 최고 속도는 그 약 2배다.
    void BeginGlide(Vector2 goal, float averageSpeed)
    {
        float distance = (goal - Position).magnitude;
        GlideOver(goal, Mathf.Max(MinGlideFrames, Mathf.RoundToInt(distance / Mathf.Max(0.001f, averageSpeed))));
    }

    // frames 동안 goal까지 가는 이동을 준비한다
    void GlideOver(Vector2 goal, int frames)
    {
        glideVector = goal - Position;
        glideHalf = (frames + 1) / 2;
        glideLeft = glideHalf * 2 - 1;     // 1, 2, …, half, half-1, …, 1
        glideTotal = glideHalf * glideHalf; // 위 칸 수의 합
        glideStep = 0;
        glideDelta = 1;
        gliding = true;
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
