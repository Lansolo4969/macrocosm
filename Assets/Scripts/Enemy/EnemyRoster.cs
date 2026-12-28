using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임에 등장하는 적의 목록. EnemySpawner가 여기서 비중에 따라 골라 소환한다.
/// 적 에디터의 '게임에 등장' 체크로 넣고 뺀다. 목록이 비어 있으면 예전 방식의 적이 나온다.
/// </summary>
[CreateAssetMenu(menuName = "Macrocosm/적 등장 목록", fileName = "EnemyRoster")]
public class EnemyRoster : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public EnemyDefinition enemy;
        [Min(0f)] public float weight = 1f;
    }

    public List<Entry> entries = new List<Entry>();

    [Serializable]
    public class WaveEntry
    {
        public EnemyWave wave;
        [Min(0f)] public float weight = 1f;
    }

    [Tooltip("켜면 게임이 아래 플레이 루프대로 진행된다(웨이브 무작위 등장보다 먼저다)")]
    public bool usePlayLoop;
    public PlayLoop playLoop;

    [Tooltip("켜면 게임에서 아래 등장 패턴(웨이브)을 차례로 연다")]
    public bool useWaves;
    [Tooltip("웨이브를 쓰면서도 예전처럼 적 하나씩 무작위 소환도 계속한다")]
    public bool keepRandomSpawns = true;
    [Tooltip("게임 시작 후 첫 웨이브까지의 프레임 수")]
    [Min(0)] public int firstWaveDelay = 150;
    [Tooltip("한 웨이브의 소환이 끝나고 다음 웨이브까지의 프레임 수")]
    [Min(0)] public int waveGap = 250;
    public List<WaveEntry> waves = new List<WaveEntry>();

    /// <summary>비중에 따라 웨이브 하나를 고른다. 없으면 null.</summary>
    public EnemyWave PickWave()
    {
        float total = 0f;
        foreach (WaveEntry e in waves) if (e.wave != null && e.weight > 0f) total += e.weight;
        if (total <= 0f) return null;
        float roll = UnityEngine.Random.value * total;
        EnemyWave last = null;
        foreach (WaveEntry e in waves)
        {
            if (e.wave == null || e.weight <= 0f) continue;
            last = e.wave;
            roll -= e.weight;
            if (roll <= 0f) break;
        }
        return last;
    }

    [Tooltip("게임에서 발동하는 줄지어 이동(궤적 패턴) 목록. 적 궤적 에디터의 '게임에 등장'으로 넣고 뺀다.")]
    public List<EnemyFormation> formations = new List<EnemyFormation>();

    [Tooltip("콤보 타임 목록. ComboDirector가 조건이 맞으면 여기서 골라 시전한다.")]
    public List<ComboDefinition> combos = new List<ComboDefinition>();

    /// <summary>비중에 따라 하나를 고른다. 고를 것이 없으면 null.</summary>
    public EnemyDefinition Pick()
    {
        float total = 0f;
        for (int i = 0; i < entries.Count; i++)
        {
            if (Usable(entries[i])) total += entries[i].weight;
        }
        if (total <= 0f) return null;

        float roll = UnityEngine.Random.value * total;
        EnemyDefinition last = null;
        for (int i = 0; i < entries.Count; i++)
        {
            if (!Usable(entries[i])) continue;
            last = entries[i].enemy;
            roll -= entries[i].weight;
            if (roll <= 0f) return last;
        }
        return last;
    }

    static bool Usable(Entry entry)
    {
        return entry.enemy != null && entry.enemy.prefab != null && entry.weight > 0f;
    }
}
