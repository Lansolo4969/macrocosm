using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>플레이 루프의 단계(상자) 하나가 하는 일.</summary>
public enum PlayNodeKind
{
    Wave = 0,     // 정해 둔 등장 패턴을 연다
    Enemies = 1,  // 적을 하나씩 소환한다(궤적 없이 적 정의대로 등장)
    Rest = 2,     // 쉰다
    Message = 3,  // 화면에 글자를 띄운다
}

/// <summary>화살표를 언제부터 지나갈 수 있는지.</summary>
public enum PlayArrowTiming
{
    AfterSpawn = 0,   // 이 단계의 소환(쉬기·글자는 시간)이 끝난 뒤
    WhenCleared = 1,  // 소환이 끝나고 플레이 루프가 소환한 적이 모두 사라진 뒤
    Anytime = 2,      // 단계 도중이라도 조건이 맞는 순간
}

/// <summary>화살표의 조건으로 쓸 수 있는 값. '이 단계'는 화살표가 나가는 단계에 들어온 뒤부터 센다.</summary>
public enum PlayFact
{
    NodeSeconds = 0,    // 이 단계에서 지난 시간(초)
    HitsTaken = 1,      // 이 단계에서 플레이어가 맞은 횟수
    Kills = 2,          // 이 단계에서 처치한 적의 수
    EnemiesEaten = 3,   // 이 단계에서 삼킨 적의 수
    BulletsEaten = 4,   // 이 단계에서 삼킨 탄환의 수
    Spits = 5,          // 이 단계에서 뱉은 횟수
    HpPercent = 6,      // 플레이어의 남은 체력(%)
    Alive = 7,          // 플레이 루프가 소환해 남아 있는 적의 수
    Lap = 8,            // 지금 몇 바퀴째인지
    Visits = 9,         // 이 단계에 들어온 횟수(지금 포함)
    TotalSeconds = 10,  // 플레이 루프를 시작하고 지난 시간(초)
    Score = 11,         // 점수
}

public enum PlayCompare
{
    AtLeast = 0,
    AtMost = 1,
    Equal = 2,
}

/// <summary>'끝'에 닿은 뒤 할 일.</summary>
public enum PlayLoopEnd
{
    Nothing = 0,       // 더 소환하지 않는다
    RandomSpawns = 1,  // 무작위 소환을 시작한다
    Restart = 2,       // 바퀴를 하나 올리고 '시작'으로 돌아간다
}

/// <summary>플레이어의 행동을 센 값(게임을 시작한 뒤의 합계).</summary>
public struct PlayStats
{
    public int hitsTaken;
    public int kills;
    public int enemiesEaten;
    public int bulletsEaten;
    public int spits;
    public float hpPercent;
    public int score;
}

/// <summary>
/// 게임 한 판의 흐름. 단계(Node)들을 화살표(Arrow)로 이어, '시작'에서 출발해 화살표를 따라 옮겨 간다.
/// 화살표마다 지나갈 수 있는 때, 조건(플레이어의 행동 등), 확률(비중)을 정한다.
/// 플레이 루프 에디터(Tools/플레이 루프 에디터)로 만든다. 시간은 FixedUpdate 프레임 수(50 = 1초).
/// </summary>
[CreateAssetMenu(menuName = "Macrocosm/플레이 루프", fileName = "PlayLoop")]
public class PlayLoop : ScriptableObject
{
    public const int StartId = 0;
    public const int EndId = -1;

    [Serializable]
    public class Node
    {
        public int id;
        public Vector2 position;   // 에디터 판 위의 자리(가운데)
        public string label = "";
        public PlayNodeKind kind;

        [Tooltip("열 등장 패턴")]
        public EnemyWave wave;

        [Tooltip("소환할 적. 비워 두면 '게임에 등장' 목록에서 비중에 따라 고른다.")]
        public EnemyDefinition enemy;
        [Min(1)] public int count = 3;
        [Tooltip("적과 적 사이의 소환 간격(프레임). 0이면 한꺼번에 나온다.")]
        [Min(0)] public int interval = 20;

        [Tooltip("이 단계의 소환을 되풀이하는 횟수")]
        [Min(1)] public int times = 1;
        [Tooltip("되풀이할 때, 앞의 소환이 끝나고 다음까지의 프레임 수")]
        [Min(0)] public int timesGap = 100;

        [Tooltip("쉬는 시간 또는 글자가 떠 있는 시간(프레임)")]
        [Min(1)] public int frames = 75;
        [Tooltip("띄울 글자. {웨이브}는 다음에 열릴 등장 패턴이 몇 번째인지, {바퀴}는 몇 바퀴째인지로 바뀐다.")]
        public string message = "WAVE {웨이브}";
        public Color messageColor = new Color(1f, 0.82f, 0.2f, 1f);
        [Min(0.1f)] public float messageScale = 2.2f;
        public Vector2 messagePosition = new Vector2(0f, 1.5f);

        public bool Spawns => kind == PlayNodeKind.Wave || kind == PlayNodeKind.Enemies;
    }

    [Serializable]
    public class Condition
    {
        public PlayFact fact;
        public PlayCompare compare;
        public float value;

        public bool Test(float actual)
        {
            switch (compare)
            {
                case PlayCompare.AtLeast: return actual >= value;
                case PlayCompare.AtMost: return actual <= value;
                default: return Mathf.Approximately(actual, value);
            }
        }
    }

    [Serializable]
    public class Arrow
    {
        public int from;
        public int to;
        public PlayArrowTiming timing = PlayArrowTiming.WhenCleared;
        [Tooltip("모두 맞아야 지나간다. 조건이 있는 화살표가 맞으면 조건 없는 화살표보다 먼저 쓰인다.")]
        public List<Condition> conditions = new List<Condition>();
        [Tooltip("같은 때에 지나갈 수 있는 화살표가 여럿이면 이 비중에 따라 무작위로 하나를 고른다")]
        [Min(0f)] public float weight = 1f;
        [Tooltip("이 화살표로 정해진 뒤 다음 단계를 시작하기까지의 프레임 수")]
        [Min(0)] public int gap = 50;
        [Tooltip("이 화살표를 지나면 바퀴 수가 1 는다(적 체력 늘리기 등 '바퀴마다' 설정이 세진다)")]
        public bool nextLap;
    }

    public string displayName = "새 플레이 루프";
    [Tooltip("게임이 시작되고 첫 단계까지의 프레임 수")]
    [Min(0)] public int startDelay = 100;
    public Vector2 startPosition = new Vector2(0f, -200f);
    public Vector2 endPosition = new Vector2(0f, 200f);
    public List<Node> nodes = new List<Node>();
    public List<Arrow> arrows = new List<Arrow>();
    public PlayLoopEnd end = PlayLoopEnd.Restart;

    [Tooltip("바퀴마다 적 체력이 이만큼씩 늘어난다(0.2 = 20%)")]
    [Min(0f)] public float hpPerLap = 0.2f;
    [Tooltip("바퀴마다 단계 사이의 시간이 이만큼씩 줄어든다(0.1 = 10%, 원래의 20%까지)")]
    [Range(0f, 0.5f)] public float gapCutPerLap = 0.1f;

    [Tooltip("플레이 루프와 함께 무작위 소환도 계속한다")]
    public bool randomSpawns;
    [Tooltip("콤보 타임이 발동할 수 있다")]
    public bool combos = true;
    [Tooltip("줄지어 이동(궤적 패턴)이 발동할 수 있다")]
    public bool formations = true;
    [Tooltip("플레이 루프가 소환한 적이 이만큼 살아 있으면 다음 소환을 미룬다. 0이면 제한하지 않는다.")]
    [Min(0)] public int maxAlive = 30;

    [TextArea(4, 12)]
    public string aiNotes;

    public Node Find(int id)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].id == id) return nodes[i];
        }
        return null;
    }

    public int NewId()
    {
        int id = 1;
        foreach (Node node in nodes) id = Mathf.Max(id, node.id + 1);
        return id;
    }
}

/// <summary>플레이 루프를 실제로 펼치는 쪽. 게임(PlayLoopDirector)과 에디터의 미리보기가 각각 구현한다.</summary>
public interface IPlayLoopHost
{
    void SpawnWaveEnemy(EnemyWave.Spawn spawn, float hpScale);
    /// <summary>enemy가 null이면 등장 목록에서 고른다.</summary>
    void SpawnEnemy(EnemyDefinition enemy, float hpScale);
    void ShowMessage(string text, PlayLoop.Node node);
    /// <summary>플레이 루프가 소환해서 아직 살아 있는 적의 수.</summary>
    int AliveCount { get; }
    /// <summary>플레이어의 행동을 센 값.</summary>
    PlayStats Stats { get; }
}

/// <summary>
/// 플레이 루프의 진행. 한 프레임씩 진행하며 화살표를 골라 다음 단계로 옮긴다.
/// 유니티 오브젝트에 기대지 않아서 게임과 에디터 미리보기가 똑같이 쓴다.
/// </summary>
public class PlayLoopPlayer
{
    const float MinGapScale = 0.2f;
    const float FramesPerSecond = 50f;

    // 소환(또는 시간)이 진행 중인 단계. 도중에 다음 단계로 넘어가도 뒤에서 끝까지 소환한다.
    class Run
    {
        public PlayLoop.Node node;
        public float hpScale;
        public int timesLeft;
        public int frame;
        public int wait;       // 되풀이 사이의 쉬는 시간
        public bool done;
    }

    readonly PlayLoop loop;
    readonly IPlayLoopHost host;
    readonly List<Run> runs = new List<Run>();
    readonly List<EnemyWave.Spawn> spawns = new List<EnemyWave.Spawn>(32);
    readonly List<PlayLoop.Arrow> ready = new List<PlayLoop.Arrow>(8);
    readonly Dictionary<int, int> visits = new Dictionary<int, int>();
    Run current;
    PlayStats entryStats;   // 지금 단계에 들어온 순간의 값
    int nodeFrame;
    int wavesStarted;
    int next;               // 옮겨 갈 단계(Moving일 때)
    int wait;

    /// <summary>지금 단계의 id(시작 = PlayLoop.StartId, 끝 = PlayLoop.EndId).</summary>
    public int NodeId { get; private set; } = PlayLoop.StartId;
    /// <summary>마지막으로 지나온 화살표(없으면 null).</summary>
    public PlayLoop.Arrow LastArrow { get; private set; }
    /// <summary>지금 몇 바퀴째인지(1부터).</summary>
    public int Lap { get; private set; } = 1;
    /// <summary>끝에 닿아 더 진행하지 않는다.</summary>
    public bool Finished { get; private set; }
    /// <summary>시작한 뒤 지난 프레임 수.</summary>
    public int Frame { get; private set; }
    /// <summary>화살표를 골라 다음 단계로 가는 중.</summary>
    public bool Moving { get; private set; }
    /// <summary>지금 단계의 소환(또는 시간)이 끝났다.</summary>
    public bool NodeDone => current == null || current.done;

    /// <summary>startNode: 이 단계부터 시작한다(시험용). StartId면 처음부터.</summary>
    public PlayLoopPlayer(PlayLoop loop, IPlayLoopHost host, int startNode = PlayLoop.StartId)
    {
        this.loop = loop;
        this.host = host;
        entryStats = host.Stats;
        if (startNode != PlayLoop.StartId && loop.Find(startNode) != null)
        {
            Moving = true;
            next = startNode;
        }
        else
        {
            wait = loop.startDelay;
        }
    }

    public void Step()
    {
        Frame++;
        if (!Finished) StepCursor();

        for (int i = runs.Count - 1; i >= 0; i--)
        {
            StepRun(runs[i]);
            if (runs[i].done) runs.RemoveAt(i);
        }
    }

    // ---- 어디로 갈지 ----

    void StepCursor()
    {
        if (wait > 0)
        {
            wait--;
            return;
        }
        if (Moving)
        {
            Arrive();
            return;
        }

        nodeFrame++;
        PlayLoop.Arrow arrow = PickArrow(out bool deadEnd);
        if (arrow != null)
        {
            LastArrow = arrow;
            if (arrow.nextLap) Lap++;
            MoveTo(arrow.to, ScaledGap(arrow.gap));
        }
        else if (deadEnd)
        {
            MoveTo(PlayLoop.EndId, 0);
        }
    }

    void MoveTo(int id, int gap)
    {
        Moving = true;
        next = id;
        wait = gap;
    }

    void Arrive()
    {
        if (next == PlayLoop.EndId)
        {
            Moving = false;
            current = null;
            NodeId = PlayLoop.EndId;
            if (loop.end != PlayLoopEnd.Restart)
            {
                Finished = true;
                return;
            }
            Lap++;
            NodeId = PlayLoop.StartId;
            nodeFrame = 0;
            entryStats = host.Stats;
            wait = ScaledGap(loop.startDelay);
            return;
        }

        PlayLoop.Node node = loop.Find(next);
        if (node == null)
        {
            next = PlayLoop.EndId; // 지워진 단계로 가는 화살표
            return;
        }
        if (node.Spawns && loop.maxAlive > 0 && host.AliveCount >= loop.maxAlive) return; // 적이 줄 때까지 기다린다

        Moving = false;
        Enter(node);
    }

    // 지금 지나갈 수 있는 화살표 하나. 조건이 있는 것이 먼저고, 여럿이면 비중에 따라 고른다.
    // deadEnd: 나가는 화살표가 하나도 없는 단계를 다 마쳤다('끝'으로 간 것으로 본다).
    PlayLoop.Arrow PickArrow(out bool deadEnd)
    {
        bool atStart = NodeId == PlayLoop.StartId;
        bool spawned = NodeDone;
        bool cleared = spawned && runs.Count == 0 && host.AliveCount == 0;
        PlayStats stats = host.Stats;

        bool any = false;
        bool conditional = false;
        ready.Clear();
        for (int i = 0; i < loop.arrows.Count; i++)
        {
            PlayLoop.Arrow arrow = loop.arrows[i];
            if (arrow.from != NodeId) continue;
            any = true;
            if (arrow.weight <= 0f) continue;
            if (!atStart && arrow.timing == PlayArrowTiming.AfterSpawn && !spawned) continue;
            if (!atStart && arrow.timing == PlayArrowTiming.WhenCleared && !cleared) continue;
            if (!Passes(arrow, stats)) continue;

            bool hasConditions = arrow.conditions.Count > 0;
            if (hasConditions && !conditional)
            {
                conditional = true;
                ready.Clear();
            }
            if (hasConditions == conditional) ready.Add(arrow);
        }
        deadEnd = !any && cleared;
        if (ready.Count == 0) return null;

        float total = 0f;
        for (int i = 0; i < ready.Count; i++) total += ready[i].weight;
        float roll = UnityEngine.Random.value * total;
        for (int i = 0; i < ready.Count; i++)
        {
            roll -= ready[i].weight;
            if (roll <= 0f) return ready[i];
        }
        return ready[ready.Count - 1];
    }

    bool Passes(PlayLoop.Arrow arrow, PlayStats stats)
    {
        for (int i = 0; i < arrow.conditions.Count; i++)
        {
            if (!arrow.conditions[i].Test(Value(arrow.conditions[i].fact, stats))) return false;
        }
        return true;
    }

    float Value(PlayFact fact, PlayStats stats)
    {
        switch (fact)
        {
            case PlayFact.NodeSeconds: return nodeFrame / FramesPerSecond;
            case PlayFact.HitsTaken: return stats.hitsTaken - entryStats.hitsTaken;
            case PlayFact.Kills: return stats.kills - entryStats.kills;
            case PlayFact.EnemiesEaten: return stats.enemiesEaten - entryStats.enemiesEaten;
            case PlayFact.BulletsEaten: return stats.bulletsEaten - entryStats.bulletsEaten;
            case PlayFact.Spits: return stats.spits - entryStats.spits;
            case PlayFact.HpPercent: return stats.hpPercent;
            case PlayFact.Alive: return host.AliveCount;
            case PlayFact.Lap: return Lap;
            case PlayFact.Visits: return visits.TryGetValue(NodeId, out int count) ? count : 0;
            case PlayFact.TotalSeconds: return Frame / FramesPerSecond;
            default: return stats.score;
        }
    }

    int ScaledGap(int frames)
    {
        return Mathf.RoundToInt(frames * Mathf.Max(MinGapScale, 1f - loop.gapCutPerLap * (Lap - 1)));
    }

    // ---- 단계 하나 ----

    void Enter(PlayLoop.Node node)
    {
        NodeId = node.id;
        nodeFrame = 0;
        entryStats = host.Stats;
        visits.TryGetValue(node.id, out int count);
        visits[node.id] = count + 1;

        current = new Run
        {
            node = node,
            hpScale = 1f + loop.hpPerLap * (Lap - 1),
            timesLeft = Mathf.Max(1, node.times),
        };
        runs.Add(current);
        if (node.kind == PlayNodeKind.Wave) wavesStarted++;
        if (node.kind == PlayNodeKind.Message)
        {
            host.ShowMessage(node.message.Replace("{바퀴}", Lap.ToString()).Replace("{웨이브}", (wavesStarted + 1).ToString()), node);
        }
    }

    void StepRun(Run run)
    {
        PlayLoop.Node node = run.node;
        if (!node.Spawns)
        {
            run.frame++;
            run.done = run.frame >= node.frames;
            return;
        }
        if (run.wait > 0)
        {
            run.wait--;
            return;
        }

        int last;
        if (node.kind == PlayNodeKind.Enemies)
        {
            for (int i = 0; i < node.count; i++)
            {
                if (i * node.interval == run.frame) host.SpawnEnemy(node.enemy, run.hpScale);
            }
            last = (node.count - 1) * node.interval;
        }
        else
        {
            if (node.wave == null)
            {
                run.done = true; // 등장 패턴을 아직 고르지 않은 단계는 그냥 지나간다
                return;
            }
            spawns.Clear();
            node.wave.CollectSpawns(run.frame, spawns);
            for (int i = 0; i < spawns.Count; i++) host.SpawnWaveEnemy(spawns[i], run.hpScale);
            last = node.wave.LastSpawnFrame;
        }

        run.frame++;
        if (run.frame <= last) return;

        run.timesLeft--;
        run.frame = 0;
        run.wait = node.timesGap;
        run.done = run.timesLeft <= 0;
    }
}
