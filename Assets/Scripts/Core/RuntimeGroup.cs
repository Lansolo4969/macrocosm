using UnityEngine;

/// <summary>
/// 플레이 중에 생기는 오브젝트를 종류별로 모아 두는 빈 부모.
/// 하이어라키 루트에 적/탄환/이펙트가 흩어지지 않게 한다.
/// </summary>
public static class RuntimeGroup
{
    static Transform root;
    static Transform enemies;
    static Transform bullets;
    static Transform effects;

    public static Transform Enemies => Get(ref enemies, "Enemies");
    public static Transform Bullets => Get(ref bullets, "Bullets");
    public static Transform Effects => Get(ref effects, "Effects");

    // 도메인 리로드를 꺼 둔 상태로 플레이해도 이전 플레이의 참조가 남지 않게 한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        root = null;
        enemies = null;
        bullets = null;
        effects = null;
    }

    static Transform Get(ref Transform group, string name)
    {
        if (group == null)
        {
            if (root == null)
            {
                root = new GameObject("Runtime").transform;
            }
            group = new GameObject(name).transform;
            group.SetParent(root, false);
        }
        return group;
    }
}
