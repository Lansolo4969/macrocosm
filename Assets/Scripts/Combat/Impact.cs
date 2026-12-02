using UnityEngine;

/// <summary>
/// 충돌 피해의 규칙: 피해량 = 부딪힌 둘의 질량의 합 × 속도.
/// 속도는 1~5단계이고, 뱉은 것은 벽에 튕길 때마다 한 단계씩 잃는다.
/// </summary>
public static class Impact
{
    public const int MinSpeed = 1;
    public const int MaxSpeed = 5;
    public const float UnitsPerSpeed = 0.15f;   // 속도 1단계의 프레임당 이동량(월드 유닛)
    public const int EnemyMass = 2;             // 적 한 마리의 질량(적 탄환은 1: Edible에서 정한다)

    public static int Damage(int massA, int massB, float speed)
    {
        return Mathf.RoundToInt((massA + massB) * Mathf.Min(speed, MaxSpeed));
    }

    /// <summary>프레임당 이동량을 속도 단위로 바꾼다(단계로 끊지 않은 값).</summary>
    public static float SpeedOf(float unitsPerFrame)
    {
        return unitsPerFrame / UnitsPerSpeed;
    }
}
