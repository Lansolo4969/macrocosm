using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 풀에서 관리되는 오브젝트의 기반 클래스. Destroy 대신 Release()를 호출한다.
/// </summary>
public abstract class PooledBehaviour : MonoBehaviour
{
    internal Stack<PooledBehaviour> pool;
    internal Vector3 defaultScale;
    internal bool inPool;

    public bool IsReleased => inPool;

    public void Release()
    {
        if (inPool) return;

        if (pool == null) // 풀을 거치지 않고 씬에 직접 놓인 경우
        {
            Destroy(gameObject);
            return;
        }

        inPool = true;
        OnRelease();
        gameObject.SetActive(false);
        pool.Push(this);
    }

    /// <summary>풀로 돌아가기 직전에 호출된다.</summary>
    protected virtual void OnRelease() { }
}
