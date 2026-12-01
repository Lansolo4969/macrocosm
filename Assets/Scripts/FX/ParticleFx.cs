using UnityEngine;

/// <summary>
/// 파티클 이펙트 하나. 정해진 프레임이 지나면 사라진다.
/// </summary>
public class ParticleFx : MonoBehaviour
{
    [Tooltip("유지되는 FixedUpdate 프레임 수. 0 이하면 Stop()을 부를 때까지 유지된다.")]
    [SerializeField] int lifetimeFrames = 30;
    [Tooltip("부모가 회전해도 월드 회전을 고정한다.")]
    [SerializeField] bool keepUpright;

    Transform tf;
    int remaining;

    void Awake()
    {
        tf = transform;
        remaining = lifetimeFrames;
    }

    /// <summary>대상에 붙어 따라다니게 한다.</summary>
    public void AttachTo(Transform parent)
    {
        tf.SetParent(parent, true);
    }

    /// <summary>즉시 끝낸다.</summary>
    public void Stop()
    {
        Destroy(gameObject);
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
            Destroy(gameObject);
        }
        else
        {
            remaining--;
        }
    }
}
