using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>탄막 패턴의 기준 방향.</summary>
public enum PatternAim
{
    AtPlayer = 0,   // 플레이어 쪽
    Down = 1,       // 화면 아래쪽(고정)
}

/// <summary>패턴이 한 프레임에 쏘라고 내놓는 탄환 하나.</summary>
public struct PatternShot
{
    public BulletDefinition bullet;
    public Vector2 position;
    public Vector2 direction;
    public BulletTuning tuning;
}

/// <summary>
/// 탄막 패턴: 어떤 탄환을, 언제, 어느 각도로, 몇 발씩 쏠지의 설계도.
/// 탄환 제작 툴(Tools/탄환 제작 툴)의 '탄막 패턴' 탭에서 만들고 고친다.
/// 패턴은 '발사 묶음' 여러 개로 이루어지고, 묶음마다 따로 시간이 흐른다.
/// 시간은 FixedUpdate 프레임 수, 각도는 도 단위다.
/// </summary>
[CreateAssetMenu(menuName = "Macrocosm/탄막 패턴", fileName = "Pattern")]
public class BulletPattern : ScriptableObject
{
    /// <summary>발사 묶음: 같은 탄환을 부채꼴로 펴서 한 번 또는 여러 번 쏜다.</summary>
    [Serializable]
    public class Volley
    {
        public string label = "발사 묶음";
        public BulletDefinition bullet;

        // ---- 언제 ----
        [Tooltip("패턴이 시작되고 이 프레임이 지난 뒤 첫 발사")]
        [Min(0)] public int startDelay;
        [Tooltip("몇 번 발사할지. 여러 번이면 간격을 두고 계속 쏜다.")]
        [Min(1)] public int shots = 1;
        [Tooltip("발사와 발사 사이의 프레임 수")]
        [Min(1)] public int interval = 10;
        [Tooltip("한 번의 발사 안에서 탄환을 한 발씩 차례로 내보낼 때의 간격. 0이면 동시에 나간다.")]
        [Min(0)] public int bulletDelay;

        // ---- 어디로 ----
        public PatternAim aim = PatternAim.AtPlayer;
        [Tooltip("켜면 발사할 때마다 플레이어를 다시 겨눈다. 끄면 패턴을 시작한 순간의 방향을 끝까지 쓴다.")]
        public bool aimEveryShot = true;
        [Tooltip("기준 방향에서 돌리는 각도(시계 반대 방향이 +)")]
        public float angle;
        [Tooltip("한 번에 쏘는 탄환 수")]
        [Min(1)] public int count = 1;
        [Tooltip("탄환들을 이 각도의 부채꼴에 고르게 편다. 360이면 사방으로 퍼진다.")]
        public float spread;
        [Tooltip("발사할 때마다 더 돌리는 각도. 소용돌이 모양을 만든다.")]
        public float anglePerShot;
        [Tooltip("쏘는 곳에서 벗어난 발사 위치")]
        public Vector2 offset;

        // ---- 탄환 조정 ----
        public float speedScale = 1f;
        [Tooltip("같은 발사 안에서 탄환마다 더해지는 속도 배율(0.1이면 1, 1.1, 1.2 ...)")]
        public float speedPerBullet;
        [Tooltip("발사할 때마다 더해지는 속도 배율")]
        public float speedPerShot;
        public float sizeScale = 1f;
        [Tooltip("탄환이 프레임마다 꺾이는 각도(탄환 자체의 휘어짐에 더한다). +는 왼쪽, -는 오른쪽.")]
        public float turnPerFrame;
        [Tooltip("켜면 탄환마다 꺾이는 방향을 번갈아 뒤집는다(좌우 대칭으로 휘는 탄막)")]
        public bool mirrorTurn;
        [Tooltip("탄환의 옆걸음 속도에 더하는 값")]
        public float sideSpeed;

        /// <summary>이 묶음의 마지막 탄환이 나가는 프레임.</summary>
        public int LastFrame => startDelay + (shots - 1) * interval + (count - 1) * bulletDelay;
    }

    public string displayName = "새 패턴";
    public List<Volley> volleys = new List<Volley>();
    [TextArea(4, 12)]
    public string aiNotes;

    /// <summary>패턴의 마지막 탄환이 나가는 프레임.</summary>
    public int LastFrame
    {
        get
        {
            int last = 0;
            for (int i = 0; i < volleys.Count; i++)
            {
                last = Mathf.Max(last, volleys[i].LastFrame);
            }
            return last;
        }
    }

    /// <summary>
    /// 패턴이 시작된 지 frame 프레임째에 쏠 탄환들을 results에 담는다. 게임과 툴의 미리보기가 같이 쓴다.
    /// aimAtStart는 패턴을 시작한 순간 쏘는 곳에서 플레이어를 향하던 방향이다.
    /// </summary>
    public void CollectShots(int frame, Vector2 origin, Vector2 target, Vector2 aimAtStart, List<PatternShot> results)
    {
        for (int v = 0; v < volleys.Count; v++)
        {
            Volley volley = volleys[v];
            if (volley.bullet == null || frame < volley.startDelay) continue;

            int count = Mathf.Max(1, volley.count);
            int interval = Mathf.Max(1, volley.interval);
            Vector2 position = origin + volley.offset;

            for (int shot = 0; shot < volley.shots; shot++)
            {
                int shotFrame = volley.startDelay + shot * interval;
                if (shotFrame > frame) break;

                if (volley.bulletDelay <= 0)
                {
                    if (shotFrame != frame) continue;
                    for (int n = 0; n < count; n++)
                    {
                        results.Add(MakeShot(volley, shot, n, count, position, target, aimAtStart));
                    }
                }
                else
                {
                    int since = frame - shotFrame;
                    if (since % volley.bulletDelay != 0) continue;
                    int n = since / volley.bulletDelay;
                    if (n < count)
                    {
                        results.Add(MakeShot(volley, shot, n, count, position, target, aimAtStart));
                    }
                }
            }
        }
    }

    static PatternShot MakeShot(Volley volley, int shot, int n, int count, Vector2 position, Vector2 target, Vector2 aimAtStart)
    {
        Vector2 basis;
        if (volley.aim == PatternAim.Down)
        {
            basis = Vector2.down;
        }
        else
        {
            basis = volley.aimEveryShot ? target - position : aimAtStart;
        }
        if (basis.sqrMagnitude < 0.000001f) basis = Vector2.down;

        // 360도로 펼 때는 처음과 끝이 겹치지 않게 한 칸을 비운다
        float step = count > 1 ? volley.spread / (volley.spread >= 360f ? count : count - 1) : 0f;
        float start = count > 1 ? -volley.spread * 0.5f : 0f;
        float angle = (Mathf.Atan2(basis.y, basis.x) * Mathf.Rad2Deg + volley.angle + volley.anglePerShot * shot + start + step * n) * Mathf.Deg2Rad;

        return new PatternShot
        {
            bullet = volley.bullet,
            position = position,
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
            tuning = new BulletTuning
            {
                speedScale = volley.speedScale + volley.speedPerBullet * n + volley.speedPerShot * shot,
                sizeScale = volley.sizeScale,
                turnPerFrame = volley.mirrorTurn && n % 2 == 1 ? -volley.turnPerFrame : volley.turnPerFrame,
                sideSpeed = volley.sideSpeed,
            },
        };
    }
}
