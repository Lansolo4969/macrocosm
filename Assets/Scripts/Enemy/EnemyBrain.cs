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
    const float SpriteForward = 90f;      // 적 그림은 아래쪽이 앞이다

    enum Phase
    {
        Enter = 0,   // 등장해 자리 잡는 중
        Move = 1,    // 평소: 이동하며 다음 행동을 기다린다
        Act = 2,     // 행동 중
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
                if (MoveTowards(target, definition.enterSpeed))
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
                    else StartAction();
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
                if (actionFrame == action.fireFrame) fired = action.pattern;

                actionFrame++;
                if (actionFrame >= action.duration)
                {
                    phase = Phase.Move;
                    Facing = 0f;
                    actionWait = Random.Range(definition.actionGap.x, Mathf.Max(definition.actionGap.x, definition.actionGap.y) + 1);
                    SetClip(definition.idleAnimation);
                }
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
                else if (MoveTowards(target, definition.moveSpeed))
                {
                    pause = Random.Range(definition.pauseFrames.x, Mathf.Max(definition.pauseFrames.x, definition.pauseFrames.y) + 1);
                    target = RandomPoint();
                }
                break;

            case EnemyMove.Chase:
                // 플레이어에게서 keepDistance만큼 떨어진 자리를 향한다(구역 밖으로는 나가지 않는다)
                Vector2 away = Position - player;
                Vector2 spot = player + (away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up) * definition.keepDistance;
                MoveTowards(ClampToArea(spot), definition.moveSpeed);
                break;

            case EnemyMove.Patrol:
                Rect area = definition.Area;
                target = new Vector2(patrolSign > 0 ? area.xMax : area.xMin, Position.y);
                if (MoveTowards(target, definition.moveSpeed)) patrolSign = -patrolSign;
                break;
        }
    }

    void NewMoveTarget(Vector2 player)
    {
        target = RandomPoint();
        patrolSign = Position.x < definition.areaCenter.x ? 1 : -1;
    }

    // goal 쪽으로 한 프레임 움직인다. 가까워지면 느려지며 멈춘다. 도착했으면 true.
    bool MoveTowards(Vector2 goal, float speed)
    {
        Vector2 offset = goal - Position;
        float distance = offset.magnitude;
        if (distance <= ArriveDistance) return true;

        float step = Mathf.Min(speed, distance * SlowDownShare + ArriveDistance * 0.5f);
        Position += offset / distance * Mathf.Min(step, distance);
        return false;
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
