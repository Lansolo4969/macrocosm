using UnityEngine;

/// <summary>
/// 파티클 이펙트 하나. 정해진 프레임이 지나면 풀로 돌아간다.
/// </summary>
public class ParticleFx : PooledBehaviour
{
    [Tooltip("유지되는 FixedUpdate 프레임 수. 0 이하면 직접 Release할 때까지 유지된다.")]
    [SerializeField] int lifetimeFrames = 30;
    [Tooltip("부모가 회전해도 월드 회전을 고정한다.")]
    [SerializeField] bool keepUpright;

    Transform tf;
    ParticleSystem[] systems;
    int remaining;

    void Awake()
    {
        tf = transform;
        systems = GetComponentsInChildren<ParticleSystem>(true);
    }

    /// <summary>처음부터 다시 재생한다.</summary>
    public void Play()
    {
        remaining = lifetimeFrames;
        for (int i = 0; i < systems.Length; i++)
        {
            systems[i].Clear(false);
            systems[i].Play(false);
        }
    }

    public void AttachTo(Transform parent)
    {
        tf.SetParent(parent, true);
    }

    void FixedUpdate()
    {
        if (keepUpright)
        {
            tf.rotation = Quaternion.identity;
        }

        if (lifetimeFrames <= 0) return;

        if (remaining == 0)
        {
            Release();
        }
        else
        {
            remaining--;
        }
    }

    protected override void OnRelease()
    {
        if (tf.parent != null)
        {
            tf.SetParent(null, true);
        }
    }
}
