using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>궤적을 한 번 다 돈 뒤 어떻게 다시 도는지.</summary>
public enum PathRepeat
{
    Once = 0,      // 한 번만
    Loop = 1,      // 끝점에서 시작점으로 이어 다시 돈다(궤적이 자동으로 닫힌다)
    PingPong = 2,  // 끝점에서 되돌아간다
}

/// <summary>궤적(반복 포함)을 다 마친 뒤 할 일.</summary>
public enum PathEnd
{
    Normal = 0,    // 그 자리부터 적 정의대로 평소처럼 움직이고 공격한다
    Leave = 1,     // 마지막 방향으로 계속 날아가 화면 밖에서 사라진다
    Stay = 2,      // 그 자리에 멈춰 공격만 한다
    Despawn = 3,   // 그 자리에서 바로 사라진다
}

/// <summary>궤적을 따라가는 속도 배율 곡선을 어떻게 쓰는지.</summary>
public enum PathSpeedMode
{
    WholePath = 0,      // 시작부터 끝까지 곡선 하나(가로축 0 = 시작, 1 = 끝)
    SameEachSegment = 1, // 점과 점 사이마다 같은 곡선 하나를 되풀이(가로축 0 = 앞 점, 1 = 다음 점)
    PerSegment = 2,     // 점과 점 사이마다 곡선을 따로
}

/// <summary>묶음 안의 적들이 궤적을 나눠 쓰는 방식.</summary>
public enum WaveMirror
{
    None = 0,       // 모두 같은 궤적
    Alternate = 1,  // 홀수 번째 적은 좌우를 뒤집은 궤적
    All = 2,        // 모두 좌우를 뒤집은 궤적
}

/// <summary>
/// 적 등장 패턴(웨이브) 하나. 여러 묶음(Group)으로 되어 있고, 묶음마다 어떤 적이 몇 마리,
/// 어떤 궤적을 어떤 속도로 따라가는지 정한다. 적 궤적 에디터(Tools/적 궤적 에디터)로 만든다.
/// 좌표는 화면 가운데가 (0,0)인 월드 좌표(화면은 가로 약 5.6, 세로 10), 시간은 FixedUpdate 프레임 수(50 = 1초).
/// </summary>
[CreateAssetMenu(menuName = "Macrocosm/적 등장 패턴", fileName = "Wave")]
public class EnemyWave : ScriptableObject
{
    [Serializable]
    public class Group
    {
        public string label = "묶음";
        public EnemyDefinition enemy;

        // ---- 몇 마리, 언제 ----
        [Tooltip("이 묶음으로 소환하는 적의 수")]
        [Min(1)] public int count = 5;
        [Tooltip("웨이브가 시작되고 이 프레임이 지난 뒤 첫 적이 나온다")]
        [Min(0)] public int startDelay;
        [Tooltip("적과 적 사이의 소환 간격(프레임). 0이면 한꺼번에 나온다.")]
        [Min(0)] public int spawnInterval = 15;
        [Tooltip("적마다 궤적 전체를 이만큼씩 더 옮긴다(나란히 줄 세우기)")]
        public Vector2 memberOffset;
        public WaveMirror mirror = WaveMirror.None;

        // ---- 궤적 ----
        [Tooltip("궤적의 점들. 첫 점에서 나타나 차례로 지나간다.")]
        public List<Vector2> points = new List<Vector2> { new Vector2(0f, 6f), new Vector2(0f, 2f), new Vector2(0f, -6.5f) };
        [Tooltip("켜면 마지막 점과 첫 점을 이어 닫힌 고리 궤적이 된다(한 번 돌면 첫 점으로 돌아온다)")]
        public bool closed;
        [Tooltip("꼭짓점이 휘어지는 정도(전체). 0 = 직선으로 뾰족하게 꺾임, 1 = 보통 곡선, 2 = 크게 부풀어 휨")]
        [Range(0f, 2f)] public float curvature = 1f;
        [Tooltip("점마다의 휘어짐 배율(전체 값에 곱한다). 0번 = 점 1 … 없는 점은 1.")]
        public List<float> bends = new List<float>();
        [HideInInspector] public bool smooth = true; // 예전 값(꺼져 있었으면 휘어짐 0으로 옮긴다)

        /// <summary>궤적이 닫혀 있는지(닫기를 켰거나 고리 반복).</summary>
        public bool IsClosed => closed || repeat == PathRepeat.Loop;

        /// <summary>index번째 점의 휘어짐(전체 값 × 점의 배율).</summary>
        public float BendAt(int index) => (smooth ? curvature : 0f) * (index < bends.Count ? Mathf.Max(0f, bends[index]) : 1f);

        // ---- 속도 ----
        [Tooltip("처음 속도(프레임당 월드 유닛)")]
        public float speed = 0.05f;
        [Tooltip("프레임마다 더하는 속도(음수면 점점 느려진다)")]
        public float acceleration;
        public float minSpeed = 0.005f;
        public float maxSpeed = 0.2f;
        [Tooltip("속도 배율 곡선을 궤적 전체에 하나 / 점 사이마다 같은 것 / 점 사이마다 따로 쓸지")]
        public PathSpeedMode speedMode = PathSpeedMode.WholePath;
        [Tooltip("궤적 진행도(0 = 시작, 1 = 끝)에 따른 속도 배율. 가로축 0~1, 세로축 배율.")]
        public AnimationCurve speedCurve = AnimationCurve.Constant(0f, 1f, 1f);
        [Tooltip("점과 점 사이(0 = 앞 점, 1 = 다음 점)에서의 속도 배율. 모든 구간에 같이 쓴다.")]
        public AnimationCurve segmentCurve = AnimationCurve.Constant(0f, 1f, 1f);
        [Tooltip("구간마다의 속도 배율. 0번 = 점 1→2, 1번 = 점 2→3 … (없는 구간은 배율 1)")]
        public List<AnimationCurve> segmentCurves = new List<AnimationCurve>();

        /// <summary>궤적의 구간 수(점과 점 사이의 수. 고리 반복이면 끝→시작 구간도 센다).</summary>
        public int SegmentCount => Mathf.Max(1, IsClosed ? points.Count : points.Count - 1);

        /// <summary>path 위 distance 지점의 속도 배율.</summary>
        public float SpeedScale(EnemyPath path, float distance)
        {
            AnimationCurve curve;
            float t;
            switch (speedMode)
            {
                case PathSpeedMode.SameEachSegment:
                    path.SegmentAt(distance, out t);
                    curve = segmentCurve;
                    break;
                case PathSpeedMode.PerSegment:
                    int segment = path.SegmentAt(distance, out t);
                    curve = segment < segmentCurves.Count ? segmentCurves[segment] : null;
                    break;
                default:
                    t = path.Length > 0f ? distance / path.Length : 1f;
                    curve = speedCurve;
                    break;
            }
            return curve != null && curve.length > 0 ? Mathf.Max(0f, curve.Evaluate(t)) : 1f;
        }

        // ---- 반복 ----
        public PathRepeat repeat = PathRepeat.Once;
        [Tooltip("궤적을 도는 횟수(반복할 때). 1이면 한 번, 0이면 끝없이 돈다.")]
        [Min(0)] public int laps = 1;
        public PathEnd end = PathEnd.Leave;

        // ---- 궤적 중 행동 ----
        [Tooltip("궤적을 따라 가는 방향으로 몸을 돌린다")]
        public bool facePath;
        [Tooltip("궤적을 따라 가는 동안에도 적 정의의 행동(탄막 패턴)을 한다. 이동은 멈추지 않는다.")]
        public bool actOnPath = true;
        [Tooltip("궤적에 들어선 뒤 첫 행동까지 기다리는 프레임 수(-1이면 적 정의의 값)")]
        public int firstActionDelay = -1;

        // ---- 특수 효과 ----
        [Tooltip("나타날 때 그 자리에 생기는 이펙트")]
        public GameObject spawnEffect;
        [Tooltip("궤적을 따라 가는 동안 무적이고 먹히지도 않는다")]
        public bool invincibleOnPath;
        [Tooltip("궤적을 따라 가는 동안 꼬리(트레일)를 남긴다")]
        public bool trail;
        public Color trailColor = new Color(1f, 0.4f, 0.9f, 0.8f);
        [Min(0.01f)] public float trailTime = 0.3f;
        [Min(0f)] public float trailWidth = 0.25f;

        /// <summary>index번째 적이 쓸 궤적.</summary>
        public EnemyPath BuildPath(int index)
        {
            bool flip = mirror == WaveMirror.All || (mirror == WaveMirror.Alternate && index % 2 == 1);
            var bendList = new List<float>(points.Count);
            for (int i = 0; i < points.Count; i++) bendList.Add(BendAt(i));
            return new EnemyPath(points, bendList, IsClosed, memberOffset * index, flip);
        }
    }

    public string displayName = "새 등장 패턴";
    [Tooltip("웨이브 전체를 몇 번 반복할지")]
    [Min(1)] public int repeatCount = 1;
    [Tooltip("반복할 때 다음 반복이 시작되기까지의 프레임 수(이전 반복의 시작 기준)")]
    [Min(1)] public int repeatInterval = 300;
    public List<Group> groups = new List<Group>();

    [TextArea(4, 12)]
    public string aiNotes;

    /// <summary>소환 한 번: 어느 묶음의 몇 번째 적인지.</summary>
    public struct Spawn
    {
        public EnemyWave wave;
        public Group group;
        public int index;
    }

    /// <summary>웨이브 시작 후 frame 프레임째에 소환할 적들을 모은다.</summary>
    public void CollectSpawns(int frame, List<Spawn> result)
    {
        for (int r = 0; r < repeatCount; r++)
        {
            int repeatStart = r * repeatInterval;
            if (frame < repeatStart) break;
            for (int g = 0; g < groups.Count; g++)
            {
                Group group = groups[g];
                if (group == null || group.enemy == null) continue;
                for (int i = 0; i < group.count; i++)
                {
                    if (repeatStart + group.startDelay + i * group.spawnInterval == frame)
                    {
                        result.Add(new Spawn { wave = this, group = group, index = i });
                    }
                }
            }
        }
    }

    /// <summary>마지막 적이 소환되는 프레임.</summary>
    public int LastSpawnFrame
    {
        get
        {
            int last = 0;
            foreach (Group group in groups)
            {
                if (group == null) continue;
                last = Mathf.Max(last, group.startDelay + (group.count - 1) * group.spawnInterval);
            }
            return (repeatCount - 1) * repeatInterval + last;
        }
    }
}

/// <summary>
/// 점들로 만든 궤적. 거리(월드 유닛)로 위치와 방향을 묻는다.
/// 부드러운 곡선은 Catmull-Rom으로 촘촘히 나눈 꺾은선으로 바꿔 둔다.
/// </summary>
public class EnemyPath
{
    const int Subdivisions = 16;

    readonly List<Vector2> line = new List<Vector2>();
    readonly List<float> lengths = new List<float>(); // 각 점까지의 누적 거리
    readonly List<float> segmentStarts = new List<float>(); // 각 조절점(구간의 시작)까지의 누적 거리. 끝에 전체 길이

    public float Length { get; private set; }
    public bool Closed { get; }
    public int PointCount => line.Count;
    public Vector2 PointAt(int index) => line[index];

    /// <summary>bends: 점마다의 휘어짐(0 = 뾰족, 1 = Catmull-Rom 곡선, 2 = 크게 부풂).</summary>
    public EnemyPath(List<Vector2> points, List<float> bends, bool closed, Vector2 offset, bool flipX)
    {
        Closed = closed;
        var source = new List<Vector2>(points.Count + 1);
        foreach (Vector2 p in points)
        {
            source.Add(new Vector2(flipX ? -p.x : p.x, p.y) + offset);
        }
        if (source.Count == 0) source.Add(offset);
        if (source.Count == 1) source.Add(source[0]);

        int count = source.Count;
        if (closed && count > 2 && (source[0] - source[count - 1]).sqrMagnitude < 0.0001f)
        {
            source.RemoveAt(--count); // 첫 점과 끝 점이 겹친 닫힌 궤적: 겹친 점은 하나로
        }
        int segments = closed ? count : count - 1;

        // 점마다의 접선: (다음 점 - 앞 점) / 2 × 휘어짐. 열린 궤적의 양 끝은 이웃 점 쪽으로.
        var tangents = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 prev, next;
            if (closed)
            {
                prev = source[(i - 1 + count) % count];
                next = source[(i + 1) % count];
            }
            else
            {
                prev = i > 0 ? source[i - 1] : source[i] * 2f - source[Mathf.Min(i + 1, count - 1)];
                next = i < count - 1 ? source[i + 1] : source[i] * 2f - source[Mathf.Max(i - 1, 0)];
            }
            float bend = bends != null && i < bends.Count ? bends[i] : 1f;
            tangents[i] = (next - prev) * 0.5f * bend;
        }

        var segmentLineStarts = new List<int>(segments + 1);
        line.Add(source[0]);
        for (int s = 0; s < segments; s++)
        {
            segmentLineStarts.Add(line.Count - 1);
            int a = s, b = (s + 1) % count;
            if (tangents[a].sqrMagnitude < 0.000001f && tangents[b].sqrMagnitude < 0.000001f)
            {
                line.Add(source[b]); // 양쪽 다 휘어짐 0: 곧은 선
                continue;
            }
            for (int k = 1; k <= Subdivisions; k++)
            {
                line.Add(Hermite(source[a], tangents[a], source[b], tangents[b], k / (float)Subdivisions));
            }
        }

        lengths.Add(0f);
        for (int i = 1; i < line.Count; i++)
        {
            lengths.Add(lengths[i - 1] + Vector2.Distance(line[i - 1], line[i]));
        }
        Length = lengths[lengths.Count - 1];
        foreach (int start in segmentLineStarts) segmentStarts.Add(lengths[start]);
        segmentStarts.Add(Length);
    }

    /// <summary>구간(조절점과 다음 조절점 사이)의 수.</summary>
    public int SegmentCount => segmentStarts.Count - 1;

    /// <summary>distance가 몇 번째 구간인지와, 그 구간 안에서의 진행도 t(0~1).</summary>
    public int SegmentAt(float distance, out float t)
    {
        int count = SegmentCount;
        for (int s = 0; s < count; s++)
        {
            float end = segmentStarts[s + 1];
            if (distance < end || s == count - 1)
            {
                float span = end - segmentStarts[s];
                t = span > 0.000001f ? Mathf.Clamp01((distance - segmentStarts[s]) / span) : 1f;
                return s;
            }
        }
        t = 1f;
        return 0;
    }

    static Vector2 Hermite(Vector2 p1, Vector2 m1, Vector2 p2, Vector2 m2, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * p1 + (t3 - 2f * t2 + t) * m1 + (-2f * t3 + 3f * t2) * p2 + (t3 - t2) * m2;
    }

    /// <summary>시작점에서 distance만큼 간 자리와 그 자리의 진행 방향.</summary>
    public Vector2 Evaluate(float distance, out Vector2 direction)
    {
        distance = Mathf.Clamp(distance, 0f, Length);
        int hi = lengths.BinarySearch(distance);
        if (hi < 0) hi = ~hi;
        hi = Mathf.Clamp(hi, 1, line.Count - 1);
        int lo = hi - 1;
        Vector2 a = line[lo], b = line[hi];
        float span = lengths[hi] - lengths[lo];
        direction = (b - a).sqrMagnitude > 0.000001f ? (b - a).normalized : Vector2.down;
        return span > 0.000001f ? Vector2.Lerp(a, b, (distance - lengths[lo]) / span) : a;
    }
}
