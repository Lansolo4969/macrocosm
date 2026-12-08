using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>적이 자리를 잡은 뒤 움직이는 방식.</summary>
public enum EnemyMove
{
    Wander = 0,   // 구역 안의 아무 곳으로 옮겨 다닌다
    Chase = 1,    // 플레이어를 쫓아간다
    Patrol = 2,   // 좌우로 왕복한다
    Stay = 3,     // 자리를 지킨다
}

/// <summary>다음 행동을 고르는 방식.</summary>
public enum EnemyActionOrder
{
    Random = 0,     // 비중에 따라 무작위
    Sequence = 1,   // 목록 순서대로 반복
}

/// <summary>
/// 적 한 종류의 설계도. 적 에디터(Tools/적 에디터)로 만들고 고친다.
/// 속도는 프레임당 월드 유닛, 시간은 FixedUpdate 프레임 수다.
/// 이 설계도대로 움직이는 로직은 EnemyBrain에 있고, 게임과 에디터의 미리보기가 같이 쓴다.
/// </summary>
[CreateAssetMenu(menuName = "Macrocosm/적 정의", fileName = "Enemy")]
public class EnemyDefinition : ScriptableObject
{
    /// <summary>행동 하나: 애니메이션을 재생하고, 그 도중의 정해진 순간에 탄막 패턴을 시전한다.</summary>
    [Serializable]
    public class Action
    {
        public string label = "공격";
        [Tooltip("이 행동 동안 재생할 애니메이션. 비워 두면 기본 애니메이션이 계속 나온다.")]
        public AnimationClip animation;
        [Tooltip("시전할 탄막 패턴. 비워 두면 애니메이션만 재생한다.")]
        public BulletPattern pattern;
        [Tooltip("행동을 시작하고 이 프레임이 지났을 때 패턴을 시전한다(애니메이션의 발사 동작에 맞춘다)")]
        [Min(0)] public int fireFrame = 20;
        [Tooltip("행동 전체의 길이. 이 프레임이 지나면 평소 상태로 돌아간다.")]
        [Min(1)] public int duration = 60;
        [Tooltip("행동하는 동안 플레이어 쪽으로 몸을 돌린다")]
        public bool facePlayer = true;
        [Tooltip("행동하는 동안 이동을 멈춘다")]
        public bool stopMoving = true;
        [Tooltip("무작위로 고를 때의 비중. 클수록 자주 나온다.")]
        [Min(0f)] public float weight = 1f;
        [Tooltip("켜면 시전 시점과 행동 길이를 애니메이션 이벤트에서 읽는다. Attack…/Fire 이벤트 = 패턴 시전, Ani_End 이벤트 = 행동 끝. 이벤트가 없으면 아래 프레임 값을 쓴다.")]
        public bool timingFromEvents;

        /// <summary>실제로 쓰는 패턴 시전 시점(프레임).</summary>
        public int FireFrame
        {
            get
            {
                if (timingFromEvents && FindEvent(true, out float time)) return Mathf.RoundToInt(time / Time.fixedDeltaTime);
                return fireFrame;
            }
        }

        /// <summary>실제로 쓰는 행동 길이(프레임).</summary>
        public int Duration
        {
            get
            {
                if (timingFromEvents && FindEvent(false, out float time)) return Mathf.Max(1, Mathf.RoundToInt(time / Time.fixedDeltaTime));
                return duration;
            }
        }

        // fire면 첫 발사 이벤트(Attack…, Fire), 아니면 Ani_End 이벤트의 시간(초)
        bool FindEvent(bool fire, out float time)
        {
            time = 0f;
            if (animation == null) return false;
            foreach (AnimationEvent e in animation.events)
            {
                string name = e.functionName;
                bool match = fire ? (name == "Fire" || name.StartsWith("Attack")) : name == "Ani_End";
                if (match) { time = e.time; return true; }
            }
            return false;
        }
    }

    // ---- 생김새 ----
    public string displayName = "새 적";
    [Tooltip("이 적의 몸이 되는 프리팹(EnemyController가 붙어 있어야 한다)")]
    public EnemyController prefab;
    public Color color = Color.white;
    [Tooltip("평소에 반복 재생하는 애니메이션")]
    public AnimationClip idleAnimation;
    [Tooltip("켜면 프리팹 Animator의 컨트롤러로 재생한다(행동을 시작하면 Pattern = 행동 번호(1부터), 끝나면 0). 컨트롤러의 전환·속도 설정이 그대로 쓰인다. 끄면 위·아래의 애니메이션을 직접 재생한다.")]
    public bool useAnimator;

    // ---- 스탯 ----
    public int maxHp = 40;
    [Tooltip("삼켰다 뱉을 때와 부딪힐 때의 질량(충돌 피해 = 질량의 합 × 속도)")]
    public int mass = 2;
    public int killScore = 100;
    [Tooltip("몸이 닿았을 때 플레이어가 입는 피해")]
    public int contactDamage = 5;
    [Tooltip("몸이 닿았을 때 이 적이 입는 피해")]
    public int contactSelfDamage = 10;

    // ---- 등장 ----
    [Tooltip("화면 위쪽 밖에서 나타나 이 속도로 구역 안에 자리를 잡는다")]
    public float enterSpeed = 0.06f;

    // ---- 이동 ----
    public EnemyMove move = EnemyMove.Wander;
    public float moveSpeed = 0.035f;
    [Tooltip("움직일 수 있는 구역의 중심(화면 가운데가 0,0 · 화면은 가로 5.6, 세로 10)")]
    public Vector2 areaCenter = new Vector2(0f, 1.35f);
    public Vector2 areaSize = new Vector2(5.4f, 4.7f);
    [Tooltip("한 번 옮긴 뒤 쉬는 시간의 범위(배회)")]
    public Vector2Int pauseFrames = new Vector2Int(0, 40);
    [Tooltip("플레이어와 이만큼의 거리를 두려 한다(추격)")]
    public float keepDistance = 2.5f;
    [Tooltip("위아래로 둥실거리는 폭")]
    public float bobHeight = 0.08f;
    [Tooltip("둥실거림 한 번에 걸리는 프레임 수")]
    [Min(1)] public int bobFrames = 120;

    // ---- 행동 ----
    public EnemyActionOrder actionOrder = EnemyActionOrder.Random;
    [Tooltip("자리를 잡은 뒤 첫 행동까지 기다리는 프레임 수")]
    [Min(0)] public int firstActionDelay = 60;
    [Tooltip("행동과 행동 사이에 쉬는 프레임 수의 범위")]
    public Vector2Int actionGap = new Vector2Int(80, 200);
    public List<Action> actions = new List<Action>();

    // ---- AI 작업 메모 ----
    [TextArea(4, 12)]
    public string aiNotes;

    public Rect Area => new Rect(areaCenter - areaSize * 0.5f, areaSize);
}
