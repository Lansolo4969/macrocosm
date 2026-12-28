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
    [Tooltip("게임에 등장하는 적의 목록. 비어 있으면 예전 방식의 적(enemyPrefab)이 나온다.")]
    [SerializeField] EnemyRoster roster;

    int interval;
    int delay;

    void Start()
    {
        interval = InitialInterval;
        delay = interval;
        if (roster != null)
        {
            ComboDirector.Create(transform, roster.combos);
            FormationDirector.Create(transform, roster.formations);
            if (roster.usePlayLoop && roster.playLoop != null)
            {
                PlayLoopDirector.Play(roster.playLoop, roster);
            }
            else if (roster.useWaves)
            {
                WaveDirector.Create(transform, roster);
            }
        }
        if (!RandomSpawns) return;
        for (int i = 0; i < InitialCount; i++)
        {
            Spawn();
        }
    }

    /// <summary>게임에 등장하는 적의 목록(없으면 null).</summary>
    public EnemyRoster Roster => roster;

    // 플레이 루프나 웨이브만 쓰도록 했으면 하나씩 무작위로 소환하지 않는다
    bool RandomSpawns => PlayLoopDirector.Current != null
        ? PlayLoopDirector.Current.AllowsRandomSpawns
        : roster == null || !roster.useWaves || roster.keepRandomSpawns;

    void FixedUpdate()
    {
        if (!RandomSpawns) return;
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

    /// <summary>적 정의대로 한 마리를 소환한다.</summary>
    public static EnemyController Spawn(EnemyDefinition definition)
    {
        EnemyController enemy = Instantiate(definition.prefab, Vector3.zero, Quaternion.identity, RuntimeGroup.Enemies);
        enemy.Init(definition);
        return enemy;
    }

    /// <summary>등장 패턴의 적 한 마리를 소환한다. 소환할 적이 정해져 있지 않으면 null.</summary>
    public static EnemyController Spawn(EnemyWave.Spawn spawn)
    {
        EnemyDefinition definition = spawn.group.enemy;
        if (definition == null || definition.prefab == null) return null;
        EnemyController enemy = Instantiate(definition.prefab, Vector3.zero, Quaternion.identity, RuntimeGroup.Enemies);
        enemy.InitOnPath(definition, spawn);
        return enemy;
    }

    /// <summary>적 한 마리를 소환한다(개발자 메뉴에서도 쓴다). 등장 목록이 있으면 거기서 고른다.</summary>
    public void Spawn()
    {
        EnemyDefinition definition = roster != null ? roster.Pick() : null;
        if (definition != null)
        {
            Spawn(definition);
            return;
        }

        // 위치는 Init에서 정한다
        Instantiate(enemyPrefab, Vector3.zero, Quaternion.identity, RuntimeGroup.Enemies).Init();
    }
}
