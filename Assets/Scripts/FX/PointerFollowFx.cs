using UnityEngine;

/// <summary>
/// 재생되는 동안 터치 위치를 따라다니는 스프라이트 이펙트(차지 완료 표시).
/// </summary>
public class PointerFollowFx : SpriteFx
{
    Transform tf;

    void Awake()
    {
        tf = transform;
    }

    void FixedUpdate()
    {
        Vector3 pointer = PlayerController.Instance.Pointer;
        tf.position = new Vector3(pointer.x, pointer.y, 0f);
    }
}
