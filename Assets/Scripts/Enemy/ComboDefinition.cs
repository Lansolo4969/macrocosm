using System;
using UnityEngine;

/// <summary>콤보가 실제로 하는 일. 메모는 아직 구현하지 않은 콤보(AI 설명만 적어 둔다).</summary>
public enum ComboKind
{
    Memo = 0,         // 구현 전: AI 작업 설명만 있다. 게임에서는 발동하지 않는다.
    GatherBlast = 1,  // 적들이 중심 둘레로 모여 기를 모은 뒤, 중심에서 탄막 패턴을 시전한다
}

/// <summary>모이는 모양.</summary>
public enum ComboFormation
{
    Cross = 0,    // 십자(위·오른쪽·아래·왼쪽)
    X = 1,        // X자(대각선)
    Random = 2,   // 매번 둘 중 하나
}

/// <summary>
/// 콤보 타임 하나. 적 등장 목록(EnemyRoster)에 들어 있고, 적 에디터의 '콤보 타임' 탭에서 만든다.
/// 시간은 FixedUpdate 프레임 수(50프레임 = 1초)다.
/// </summary>
[Serializable]
public class ComboDefinition
{
    public string name = "새 콤보";
    [Tooltip("게임에서 발동한다")]
    public bool enabled = true;
    public ComboKind kind = ComboKind.Memo;

    [Tooltip("이 콤보를 쓰는 적. 이 적이 쉬는(패턴을 시전하지 않는) 상태로 필요한 수만큼 있으면 발동한다. 비워 두면 같은 종류끼리면 어떤 적이든.")]
    public EnemyDefinition enemy;
    [Tooltip("패턴을 시전하고 있지 않은 같은 적이 이만큼 있으면 발동한다")]
    [Min(2)] public int enemyCount = 4;
    public ComboFormation formation = ComboFormation.Random;
    [Tooltip("모이는 자리의 중심(화면 가운데가 0,0)")]
    public Vector2 center = new Vector2(0f, 1.6f);
    [Tooltip("중심에서 적까지의 거리")]
    public float radius = 1.3f;
    [Tooltip("모두 모인 뒤 기를 모으는 프레임 수(100 = 2초)")]
    [Min(1)] public int chargeFrames = 100;
    [Tooltip("이만큼 지나도 다 모이지 못하면 그대로 기를 모으기 시작한다")]
    [Min(1)] public int gatherTimeout = 150;
    [Tooltip("기를 다 모으면 중심에서 시전할 탄막 패턴")]
    public BulletPattern pattern;
    public Color energyColor = new Color(1f, 0.8f, 0.2f, 1f);
    [Tooltip("한 번 발동한 뒤 다시 발동할 수 있을 때까지의 프레임 수")]
    [Min(0)] public int cooldown = 600;
    [Tooltip("여러 콤보가 가능할 때 고르는 비중")]
    [Min(0f)] public float weight = 1f;

    [TextArea(4, 12)]
    public string aiNotes;

    public bool Playable => enabled && kind != ComboKind.Memo && pattern != null && weight > 0f;
}
