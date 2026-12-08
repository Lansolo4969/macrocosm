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
