using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>탄환이 사라진 까닭. 어떤 경우에 다른 탄환을 방출할지 고르는 데도 쓴다.</summary>
[Flags]
public enum BulletEnd
{
    None = 0,
    Lifetime = 1,    // 정해진 시간이 지남
    HitPlayer = 2,   // 플레이어에게 명중
    Wall = 4,        // 벽에 닿아 소멸(벽 처리 방식이 '소멸'이거나 튕길 횟수를 다 썼을 때)
    Outside = 8,     // 화면 밖으로 나감
    Eaten = 16,      // 플레이어에게 삼켜짐
    Stopped = 32,    // 속도가 0이 됨(감속하는 탄환)
}

/// <summary>탄환이 화면 가장자리(벽)에 닿았을 때.</summary>
public enum BulletWall
{
    PassThrough = 0, // 그냥 지나간다(화면 밖 소멸 조건이 처리한다)
    Vanish = 1,      // 닿는 순간 사라진다
    Bounce = 2,      // 튕긴다
}

/// <summary>방출 목록의 한 줄이 언제 탄환을 내보내는지.</summary>
public enum EmissionTrigger
{
    OnEnd = 0,        // 사라질 때 한 번(어떤 까닭에 방출할지는 emitOn이 정한다)
    WhileMoving = 1,  // 날아가는 동안 일정한 간격으로 계속
}

/// <summary>방출하는 탄환의 기준 방향.</summary>
public enum BulletAim
{
    Forward = 0,     // 사라진 탄환이 날아가던 방향
    AtPlayer = 1,    // 플레이어 쪽
    Down = 2,        // 화면 아래쪽(고정)
}

/// <summary>
/// 탄환 한 발에 따로 얹는 조정값. 탄막 패턴이 같은 탄환을 조금씩 다르게 쏠 때 쓴다.
/// </summary>
[Serializable]
public struct BulletTuning
{
    public float speedScale;     // 속도 배율
    public float sizeScale;      // 크기 배율
    public float turnPerFrame;   // 탄환 정의의 휘어짐에 더하는 값(도/프레임)
    public float sideSpeed;      // 탄환 정의의 옆걸음 속도에 더하는 값

    public static readonly BulletTuning Default = new BulletTuning { speedScale = 1f, sizeScale = 1f };

    public static BulletTuning Speed(float scale)
    {
        BulletTuning tuning = Default;
        tuning.speedScale = scale;
        return tuning;
    }
}

/// <summary>
/// 탄환 한 종류의 설계도. 탄환 제작 툴(Tools/탄환 제작 툴)로 만들고 고친다.
/// 속도는 프레임당 월드 유닛, 시간은 FixedUpdate 프레임 수, 각도는 도 단위다.
/// </summary>
[CreateAssetMenu(menuName = "Macrocosm/탄환 정의", fileName = "Bullet")]
public class BulletDefinition : ScriptableObject
{
    [Serializable]
    public class Emission
    {
        public BulletDefinition bullet;
        [Tooltip("사라질 때 한 번 방출할지, 날아가는 동안 계속 방출할지")]
        public EmissionTrigger trigger = EmissionTrigger.OnEnd;
        [Tooltip("이동 중 방출: 몇 프레임마다 내보낼지")]
        [Min(1)] public int interval = 6;
        [Tooltip("이동 중 방출: 발사되고 이 프레임이 지난 뒤부터 내보낸다")]
        [Min(0)] public int startDelay;
        [Min(1)] public int count = 1;
        public BulletAim aim = BulletAim.Forward;
        [Tooltip("기준 방향에서 돌리는 각도(시계 반대 방향이 +)")]
        public float angle;
        [Tooltip("여러 발을 이 각도의 부채꼴에 고르게 편다. 360이면 사방으로 퍼진다.")]
        public float spread;
        [Tooltip("방출되는 탄환의 속도 배율")]
        public float speedScale = 1f;
    }

    // ---- 생김새 ----
    public string displayName = "새 탄환";
    public Sprite sprite;
    public Color color = Color.white;
    public float scale = 1f;
    [Tooltip("켜면 그림이 날아가는 방향을 향한다(그림은 아래쪽이 앞)")]
    public bool faceDirection = true;
    [Tooltip("프레임마다 도는 각도. 방향을 향하는 탄환에는 쓰지 않는다.")]
    public float spinPerFrame;

    // ---- 궤적(트레일) ----
    public bool trail = true;
    [Tooltip("궤적이 남아 있는 시간(초). 길수록 꼬리가 길다.")]
    [Min(0.01f)] public float trailTime = 0.2f;
    [Tooltip("탄환 쪽 궤적 굵기(크기 배율 1일 때, 월드 유닛)")]
    [Min(0f)] public float trailStartWidth = 0.1f;
    [Tooltip("꼬리 끝의 궤적 굵기")]
    [Min(0f)] public float trailEndWidth = 0.01f;
    [Tooltip("탄환 쪽(왼쪽)에서 꼬리 끝(오른쪽)까지의 색과 투명도")]
    public Gradient trailGradient = DefaultTrailGradient();
    [Tooltip("켜면 위 색에 탄환의 색을 곱한다(흰 그라디언트 + 탄환 색 = 탄환 색 궤적)")]
    public bool trailTint = true;
    [Tooltip("궤적 머티리얼. 비워 두면 공용 프리팹의 머티리얼을 쓴다.")]
    public Material trailMaterial;

    static Gradient DefaultTrailGradient()
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 0.9f) });
        return gradient;
    }

    /// <summary>나이 t(0 = 탄환 쪽, 1 = 꼬리 끝)에서의 궤적 색.</summary>
    public Color TrailColorAt(float t)
    {
        Color c = trailGradient != null ? trailGradient.Evaluate(t) : Color.white;
        return trailTint ? c * color : c;
    }

    // ---- 판정 ----
    public int damage = 3;
    public float hitRadius = 0.06f;
    public bool edible = true;
    [Tooltip("삼켰다 뱉을 때의 질량(충돌 피해 = 질량의 합 × 속도)")]
    public int mass = 1;

    // ---- 이동 ----
    public float speed = 0.08f;
    [Tooltip("프레임마다 더해지는 속도. 음수면 점점 느려진다.")]
    public float acceleration;
    public float minSpeed;
    public float maxSpeed = 1f;
    [Tooltip("프레임마다 진행 방향이 꺾이는 각도. +는 왼쪽(시계 반대), -는 오른쪽으로 휘어 원을 그린다.")]
    public float turnPerFrame;
    [Tooltip("진행 방향의 옆으로 미끄러지는 속도(유닛/프레임). +는 왼쪽, -는 오른쪽. 그림의 방향은 바뀌지 않는다.")]
    public float sideSpeed;
    [Tooltip("프레임마다 옆걸음 속도에 더해지는 값. 처음엔 곧게 가다 점점 옆으로 휘게 할 때 쓴다.")]
    public float sideAcceleration;

    // ---- 유도 ----
    public bool homing;
    [Tooltip("프레임마다 플레이어 쪽으로 꺾을 수 있는 최대 각도. 클수록 강하게 따라온다.")]
    public float turnRate = 1f;
    [Tooltip("발사 후 이 프레임이 지나야 유도를 시작한다")]
    public int homingDelay;
    [Tooltip("유도가 지속되는 프레임 수. 0이면 사라질 때까지 따라온다.")]
    public int homingFrames;

    // ---- 사라지는 조건 ----
    public bool despawnOutside = true;
    [Tooltip("화면 밖으로 이만큼 더 나가야 사라진다")]
    public float outsideMargin = 1f;
    [Tooltip("이 프레임이 지나면 사라진다. 0이면 시간으로는 사라지지 않는다.")]
    public int lifetimeFrames;
    public bool despawnOnHit = true;
    [Tooltip("속도가 0이 되면 사라진다. 가속이 음수인 탄환에 쓴다(최저 속도가 0이어야 한다).")]
    public bool despawnWhenStopped;
    public BulletWall wall = BulletWall.PassThrough;
    [Tooltip("튕길 수 있는 횟수. 다 쓰면 다음 벽에서 사라진다.")]
    public int wallBounces = 1;

    // ---- 사라질 때 방출 ----
    [Tooltip("어떤 까닭으로 사라질 때 아래 탄환들을 방출할지")]
    public BulletEnd emitOn = BulletEnd.Lifetime | BulletEnd.HitPlayer | BulletEnd.Wall | BulletEnd.Stopped;
    public List<Emission> emissions = new List<Emission>();

    // ---- 사라질 때 이펙트 ----
    [Tooltip("사라지는 자리에 생기는 이펙트 프리팹(Assets/Prefabs/FX). 비워 두면 없다.")]
    public GameObject endEffect;
    [Tooltip("이펙트 전체의 색을 바꾸는 방식. 없음이면 프리팹 색 그대로.")]
    public FxTintMode endEffectTintMode = FxTintMode.None;
    [Tooltip("이펙트에 입힐 색(곱하기: 원래 색에 곱함 · 색 바꾸기: 밝기는 두고 색만 바꿈)")]
    public Color endEffectTint = Color.white;
    [Tooltip("어떤 까닭으로 사라질 때 이펙트를 낼지")]
    public BulletEnd effectOn = BulletEnd.Lifetime | BulletEnd.HitPlayer | BulletEnd.Wall | BulletEnd.Stopped;

    // ---- AI 작업 메모 ----
    [TextArea(4, 12)]
    public string aiNotes;

    [Tooltip("모든 탄환이 함께 쓰는 프리팹")]
    public DefinedBullet prefab;

    /// <summary>
    /// 한 프레임 동안의 방향과 속도 변화(유도, 휘어짐, 가속). 게임과 툴의 미리보기가 같이 쓴다.
    /// extraTurn은 탄막 패턴이 얹는 휘어짐이다.
    /// </summary>
    public void Steer(ref Vector2 direction, ref float currentSpeed, ref float currentSide, int frame, Vector2 position, Vector2 target, float extraTurn)
    {
        bool homingNow = homing && frame >= homingDelay && (homingFrames <= 0 || frame < homingDelay + homingFrames);
        if (homingNow)
        {
            float current = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Vector2 toTarget = target - position;
            float wanted = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            float turned = (current + Mathf.Clamp(Mathf.DeltaAngle(current, wanted), -turnRate, turnRate)) * Mathf.Deg2Rad;
            direction = new Vector2(Mathf.Cos(turned), Mathf.Sin(turned));
        }

        float turn = turnPerFrame + extraTurn;
        if (turn != 0f)
        {
            float radians = turn * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            direction = new Vector2(direction.x * cos - direction.y * sin, direction.x * sin + direction.y * cos);
        }

        currentSpeed = Mathf.Clamp(currentSpeed + acceleration, minSpeed, Mathf.Max(minSpeed, maxSpeed));
        currentSide += sideAcceleration;
    }

    /// <summary>한 프레임의 이동량: 진행 방향으로 speed, 그 왼쪽으로 side.</summary>
    public static Vector2 Velocity(Vector2 direction, float speed, float side)
    {
        return direction * speed + new Vector2(-direction.y, direction.x) * side;
    }

    /// <summary>reason으로 사라질 때 이펙트를 내는지.</summary>
    public bool ShowsEffect(BulletEnd reason)
    {
        return endEffect != null && (effectOn & reason) != 0;
    }

    /// <summary>reason으로 사라질 때 방출할 탄환과 방향들을 results에 담는다.</summary>
    public void CollectEmissions(BulletEnd reason, Vector2 direction, Vector2 position, Vector2 target,
        List<(BulletDefinition bullet, Vector2 direction, float speedScale)> results)
    {
        if ((emitOn & reason) == 0) return;

        for (int i = 0; i < emissions.Count; i++)
        {
            Emission emission = emissions[i];
            if (emission.bullet == null || emission.trigger != EmissionTrigger.OnEnd) continue;
            AddEmission(emission, direction, position, target, results);
        }
    }

    /// <summary>
    /// 날아가는 동안 frame 프레임째(발사 직후가 0)에 방출할 탄환과 방향들을 results에 담는다.
    /// 게임과 툴의 미리보기가 같이 쓴다.
    /// </summary>
    public void CollectMovingEmissions(int frame, Vector2 direction, Vector2 position, Vector2 target,
        List<(BulletDefinition bullet, Vector2 direction, float speedScale)> results)
    {
        for (int i = 0; i < emissions.Count; i++)
        {
            Emission emission = emissions[i];
            if (emission.bullet == null || emission.trigger != EmissionTrigger.WhileMoving) continue;
            if (frame < emission.startDelay || (frame - emission.startDelay) % Mathf.Max(1, emission.interval) != 0) continue;
            AddEmission(emission, direction, position, target, results);
        }
    }

    /// <summary>날아가는 동안 방출하는 줄이 있는지.</summary>
    public bool EmitsWhileMoving
    {
        get
        {
            for (int i = 0; i < emissions.Count; i++)
            {
                if (emissions[i].bullet != null && emissions[i].trigger == EmissionTrigger.WhileMoving) return true;
            }
            return false;
        }
    }

    static void AddEmission(Emission emission, Vector2 direction, Vector2 position, Vector2 target,
        List<(BulletDefinition bullet, Vector2 direction, float speedScale)> results)
    {
        {
            Vector2 basis;
            switch (emission.aim)
            {
                case BulletAim.AtPlayer: basis = target - position; break;
                case BulletAim.Down: basis = Vector2.down; break;
                default: basis = direction; break;
            }
            float baseAngle = Mathf.Atan2(basis.y, basis.x) * Mathf.Rad2Deg + emission.angle;

            int count = Mathf.Max(1, emission.count);
            // 360도로 펼 때는 처음과 끝이 겹치지 않게 한 칸을 비운다
            float step = count > 1 ? emission.spread / (emission.spread >= 360f ? count : count - 1) : 0f;
            float start = count > 1 ? -emission.spread * 0.5f : 0f;

            for (int n = 0; n < count; n++)
            {
                float angle = (baseAngle + start + step * n) * Mathf.Deg2Rad;
                results.Add((emission.bullet, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), emission.speedScale));
            }
        }
    }
}
