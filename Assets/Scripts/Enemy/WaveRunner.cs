using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 등장 패턴(EnemyWave) 하나를 처음부터 끝까지 소환한다. 다 소환하면 스스로 사라진다.
/// 적 등장 에디터의 '실행 중인 게임에서 실행' 버튼과 WaveDirector가 쓴다.
/// </summary>
public class WaveRunner : MonoBehaviour
{
    static readonly List<EnemyWave.Spawn> spawns = new List<EnemyWave.Spawn>(32);

    EnemyWave wave;
    int frame;
    int lastFrame;

    /// <summary>지금 진행 중인지(다 소환했으면 false).</summary>
    public bool Running => this != null && frame <= lastFrame;

    public static WaveRunner Play(EnemyWave wave)
    {
        var go = new GameObject("Wave_" + wave.name);
        go.transform.SetParent(RuntimeGroup.Enemies, false);
        var runner = go.AddComponent<WaveRunner>();
        runner.wave = wave;
        runner.lastFrame = wave.LastSpawnFrame;
        return runner;
    }

    void FixedUpdate()
    {
        spawns.Clear();
        wave.CollectSpawns(frame, spawns);
        for (int i = 0; i < spawns.Count; i++)
        {
            EnemyWave.Spawn spawn = spawns[i];
            if (spawn.group.enemy == null || spawn.group.enemy.prefab == null) continue;
            EnemyController enemy = Instantiate(spawn.group.enemy.prefab, Vector3.zero, Quaternion.identity, RuntimeGroup.Enemies);
            enemy.InitOnPath(spawn.group.enemy, spawn.group, spawn.index);
        }

        frame++;
        if (frame > lastFrame) Destroy(gameObject);
    }
}
