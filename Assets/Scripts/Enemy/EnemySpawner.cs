using UnityEngine;

/// <summary>
/// 적 소환. 시작할 때 5마리, 이후 간격이 300프레임에서 30프레임까지 점점 짧아진다.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    const int InitialCount = 5;
    const int InitialInterval = 300;
    const int MinInterval = 30;
    const int IntervalStep = 10;

    [SerializeField] EnemyController enemyPrefab;

    int interval;
    int delay;

    void Start()
    {
        interval = InitialInterval;
        delay = interval;
        for (int i = 0; i < InitialCount; i++)
        {
            Spawn();
        }
    }

    void FixedUpdate()
    {
        if (delay != 0)
        {
            delay--;
            return;
        }

        Spawn();
        if (interval != MinInterval)
        {
            interval -= IntervalStep;
        }
        delay = interval;
    }

    void Spawn()
    {
        // 위치는 Init에서 정한다
        Instantiate(enemyPrefab, Vector3.zero, Quaternion.identity, RuntimeGroup.Enemies).Init();
    }
}
