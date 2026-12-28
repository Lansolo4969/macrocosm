using UnityEngine;

/// <summary>어떤 적들이 쌓였을 때 줄지어 움직이는지.</summary>
public enum FormationTrigger
{
    SameEnemy = 0,  // 같은 종류의 적
    SameWave = 1,   // 같은 등장 패턴으로 나온 적(종류가 섞여 있어도 된다)
}

/// <summary>
/// 줄지어 이동(궤적 패턴) 하나. 화면을 돌아다니는 같은 무리의 적이 정해진 수 이상 쌓이면,
/// 확률로 줄을 서서 정해진 궤적을 함께 따라 움직인다.
/// 적 궤적 에디터(Tools/적 궤적 에디터)의 '줄지어 이동' 탭에서 만든다. 시간은 FixedUpdate 프레임 수(50 = 1초).
/// </summary>
[CreateAssetMenu(menuName = "Macrocosm/줄지어 이동", fileName = "Formation")]
public class EnemyFormation : ScriptableObject
{
    public string displayName = "새 줄지어 이동";

    public FormationTrigger trigger = FormationTrigger.SameEnemy;
    [Tooltip("이 적이 쌓였을 때 발동한다. 비워 두면 같은 종류끼리면 어떤 적이든.")]
    public EnemyDefinition enemy;
    [Tooltip("이 등장 패턴으로 나온 적이 쌓였을 때 발동한다. 비워 두면 같은 등장 패턴끼리면 무엇이든.")]
    public EnemyWave wave;
    [Tooltip("화면 안을 돌아다니는 적이 이만큼 이상이면 발동할 수 있다(공격 중이거나 등장 중인 적은 세지 않는다)")]
    [Min(2)] public int minCount = 4;
    [Tooltip("한 번에 줄을 서는 최대 수. 0이면 모인 적 모두.")]
    [Min(0)] public int maxCount = 8;

    [Tooltip("조건이 맞는지 이 프레임마다 한 번 살핀다")]
    [Min(1)] public int checkInterval = 50;
    [Tooltip("조건이 맞을 때 발동할 확률(살필 때마다)")]
    [Range(0f, 1f)] public float chance = 0.5f;
    [Tooltip("한 번 발동한 뒤 다시 발동할 수 있을 때까지의 프레임 수")]
    [Min(0)] public int cooldown = 600;

    [Tooltip("맨 앞의 적이 궤적의 첫 점까지 가는 프레임 수. 뒤의 적은 '적 사이 간격'만큼씩 늦게 닿아 자연스럽게 줄이 된다.")]
    [Min(1)] public int gatherFrames = 60;
    [Tooltip("따라갈 궤적")]
    public EnemyWave.Group path = new EnemyWave.Group { label = "궤적", end = PathEnd.Normal };

    [TextArea(4, 12)]
    public string aiNotes;

    /// <summary>줄의 index번째 적이 첫 점에 닿기까지의 프레임 수.</summary>
    public int JoinFrames(int index) => gatherFrames + index * path.spawnInterval;
}
