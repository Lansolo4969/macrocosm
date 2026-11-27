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
    const int PrewarmCount = 12;

    [SerializeField] EnemyController enemyPrefab;
    [Tooltip("미리 만들어 둘 적 탄환(비워 두면 생략)")]
    [SerializeField] EnemyBullet enemyBulletPrefab;
    [SerializeField] int enemyBulletPrewarm = 16;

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

    public void Prewarm()
    {
        Pool.Prewarm(enemyPrefab, PrewarmCount);
        Pool.Prewarm(enemyBulletPrefab, enemyBulletPrewarm);
    }

    void Spawn()
    {
        Pool.Spawn(enemyPrefab, Vector3.zero, Quaternion.identity).Init(); // 위치는 Init에서 정한다
    }
}
