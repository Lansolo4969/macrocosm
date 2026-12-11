using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 탄막 패턴 하나를 처음부터 끝까지 쏜다. 다 쏘면 스스로 사라진다.
/// 쏘는 주체(적)가 있으면 그 위치를 따라가며 쏘고, 주체가 죽으면 거기서 멈춘다.
/// </summary>
public class PatternEmitter : MonoBehaviour
{
    static readonly List<PatternShot> shots = new List<PatternShot>(64);

    BulletPattern pattern;
    Transform source;        // 따라갈 주체. 없으면 제자리에서 쏜다.
    bool hasSource;
    Transform playerTf;
    Vector2 origin;
    Vector2 aimAtStart;
    int frame;
    int lastFrame;

    /// <summary>source의 위치를 따라가며 패턴을 쏜다.</summary>
    public static PatternEmitter Fire(BulletPattern pattern, Transform source)
    {
        PatternEmitter emitter = Create(pattern, source.position);
        emitter.source = source;
        emitter.hasSource = true;
        return emitter;
    }

    /// <summary>position에서 패턴을 쏜다.</summary>
    public static PatternEmitter Fire(BulletPattern pattern, Vector2 position)
    {
        return Create(pattern, position);
    }

    static PatternEmitter Create(BulletPattern pattern, Vector2 position)
    {
        var go = new GameObject("Pattern_" + pattern.name);
        go.transform.SetParent(RuntimeGroup.Bullets, false);

        var emitter = go.AddComponent<PatternEmitter>();
        emitter.pattern = pattern;
        emitter.origin = position;
        emitter.lastFrame = pattern.LastFrame;
        emitter.playerTf = PlayerController.Instance.transform;
        emitter.aimAtStart = (Vector2)emitter.playerTf.position - position;
        return emitter;
    }

    void FixedUpdate()
    {
        if (hasSource)
        {
            if (source == null || !source.gameObject.activeInHierarchy) // 쏘던 적이 죽었거나 삼켜졌다
            {
                Destroy(gameObject);
                return;
            }
            origin = source.position;
        }

        // 쏘는 자리가 화면 밖이면 이번 프레임의 탄은 취소한다(패턴의 시간은 그대로 흐른다)
        bool onScreen = PlayField.Contains(origin);

        shots.Clear();
        if (onScreen) pattern.CollectShots(frame, origin, playerTf.position, aimAtStart, shots);
        for (int i = 0; i < shots.Count; i++)
        {
            PatternShot shot = shots[i];
            if (shot.bullet.prefab == null) continue;
            DefinedBullet.Spawn(shot.bullet, shot.position, shot.direction, shot.tuning);
        }

        frame++;
        if (frame > lastFrame)
        {
            Destroy(gameObject);
        }
    }
}
