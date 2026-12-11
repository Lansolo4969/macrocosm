using UnityEngine;

/// <summary>
/// 플레이 영역의 경계. 카메라가 원점에 있을 때 화면에 보이는 범위다.
/// 플레이어와 튕겨 다니는 오브젝트가 화면 밖으로 나가지 않게 하는 데 쓴다.
/// </summary>
public static class PlayField
{
    public const float HalfHeight = 5f;             // 카메라 orthographicSize
    public const float DesignHalfWidth = 2.8125f;   // 9:16 화면의 절반 너비

    static float halfWidth = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        halfWidth = -1f;
    }

    /// <summary>화면이 9:16보다 좁으면 실제 화면 너비를 따른다.</summary>
    public static float HalfWidth
    {
        get
        {
            if (halfWidth < 0f)
            {
                Camera cam = Camera.main;
                halfWidth = cam != null
                    ? Mathf.Min(DesignHalfWidth, cam.orthographicSize * cam.aspect)
                    : DesignHalfWidth;
            }
            return halfWidth;
        }
    }

    /// <summary>position이 화면 안에 있는지(가장자리 포함).</summary>
    public static bool Contains(Vector2 position)
    {
        return Mathf.Abs(position.x) <= HalfWidth && Mathf.Abs(position.y) <= HalfHeight;
    }

    /// <summary>가장자리에서 margin만큼 안쪽으로 위치를 제한한다.</summary>
    public static Vector3 Clamp(Vector3 position, float margin)
    {
        float x = HalfWidth - margin;
        float y = HalfHeight - margin;
        position.x = Mathf.Clamp(position.x, -x, x);
        position.y = Mathf.Clamp(position.y, -y, y);
        return position;
    }
}
