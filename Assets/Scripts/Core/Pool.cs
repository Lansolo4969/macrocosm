using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 프리팹별 오브젝트 풀. Instantiate/Destroy 대신 Spawn/Release를 쓴다.
/// </summary>
public static class Pool
{
    static readonly Dictionary<PooledBehaviour, Stack<PooledBehaviour>> pools =
        new Dictionary<PooledBehaviour, Stack<PooledBehaviour>>();

    // 도메인 리로드를 꺼 둔 상태로 플레이해도 이전 플레이의 찌꺼기가 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        pools.Clear();
    }

    static Stack<PooledBehaviour> GetStack(PooledBehaviour prefab)
    {
        if (!pools.TryGetValue(prefab, out Stack<PooledBehaviour> stack))
        {
            stack = new Stack<PooledBehaviour>();
            pools.Add(prefab, stack);
        }
        return stack;
    }

    /// <summary>풀에서 꺼내거나, 비어 있으면 새로 만든다. 스케일은 프리팹 값으로 되돌린다.</summary>
    public static T Spawn<T>(T prefab, Vector3 position, Quaternion rotation) where T : PooledBehaviour
    {
        Stack<PooledBehaviour> stack = GetStack(prefab);

        PooledBehaviour instance = null;
        while (stack.Count > 0 && instance == null)
        {
            instance = stack.Pop(); // 씬 전환으로 파괴된 항목은 건너뛴다
        }

        if (instance == null)
        {
            instance = Object.Instantiate(prefab, position, rotation);
            instance.pool = stack;
            instance.defaultScale = instance.transform.localScale;
        }
        else
        {
            Transform tf = instance.transform;
            tf.SetPositionAndRotation(position, rotation);
            tf.localScale = instance.defaultScale;
            instance.gameObject.SetActive(true);
        }

        instance.inPool = false;
        return (T)instance;
    }

    /// <summary>플레이 도중 끊김이 없도록 미리 만들어 둔다.</summary>
    public static void Prewarm(PooledBehaviour prefab, int count)
    {
        if (prefab == null) return;

        Stack<PooledBehaviour> stack = GetStack(prefab);
        for (int i = stack.Count; i < count; i++)
        {
            PooledBehaviour instance = Object.Instantiate(prefab);
            instance.pool = stack;
            instance.defaultScale = instance.transform.localScale;
            instance.inPool = true;
            instance.gameObject.SetActive(false);
            stack.Push(instance);
        }
    }
}
