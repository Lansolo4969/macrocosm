using UnityEngine;

/// <summary>
/// 스프라이트 애니메이션 이펙트 하나. 애니메이션이 끝나면 풀로 돌아간다.
/// 이펙트 종류마다 전용 프리팹(전용 애니메이터)이 있어 분기나 비활성 자식이 없다.
/// </summary>
public class SpriteFx : PooledBehaviour
{
    // 애니메이션 이벤트: 클립 끝
    public void End()
    {
        Release();
    }
}
