using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 줄지어 이동(EnemyFormation)을 발동시킨다. 정해진 간격으로 화면의 적을 살펴,
/// 같은 무리가 필요한 수만큼 쌓였으면 확률로 줄을 세운다. EnemySpawner가 등장 목록의 것들로 만든다.
/// </summary>
public class FormationDirector : MonoBehaviour
{
    static readonly List<EnemyController> candidates = new List<EnemyController>(32);

    List<EnemyFormation> formations;
    readonly Dictionary<EnemyFormation, int> waits = new Dictionary<EnemyFormation, int>();

    public static FormationDirector Create(Transform parent, List<EnemyFormation> list)
    {
        var go = new GameObject("FormationDirector");
        go.transform.SetParent(parent, false);
        var director = go.AddComponent<FormationDirector>();
        director.formations = list;
        return director;
    }

    void FixedUpdate()
    {
        if (PlayLoopDirector.Current != null && !PlayLoopDirector.Current.Loop.formations) return;

        for (int i = 0; i < formations.Count; i++)
        {
            EnemyFormation formation = formations[i];
            if (formation == null) continue;
            if (!waits.TryGetValue(formation, out int wait)) wait = formation.checkInterval;
            if (wait > 0)
            {
                waits[formation] = wait - 1;
                continue;
            }

            bool started = CollectCandidates(formation) && Random.value < formation.chance;
            if (started) Begin(formation);
            waits[formation] = started ? Mathf.Max(formation.cooldown, formation.checkInterval) : formation.checkInterval;
        }
    }

    /// <summary>확률과 쉬는 시간을 건너뛰고 지금 발동시킨다(시험용). 모인 적이 모자라면 false.</summary>
    public static bool Play(EnemyFormation formation)
    {
        if (!CollectCandidates(formation)) return false;
        Begin(formation);
        return true;
    }

    // 줄을 설 수 있는 가장 큰 무리를 candidates에 모은다. 필요한 수가 안 되면 false.
    static bool CollectCandidates(EnemyFormation formation)
    {
        candidates.Clear();
        List<EnemyController> active = EnemyController.Active;
        Object bestKey = null;
        int bestCount = 0;
        for (int i = 0; i < active.Count; i++)
        {
            Object key = KeyOf(formation, active[i]);
            if (key == null || key == bestKey) continue;
            int count = 0;
            for (int j = i; j < active.Count; j++)
            {
                if (KeyOf(formation, active[j]) == key) count++;
            }
            if (count > bestCount)
            {
                bestCount = count;
                bestKey = key;
            }
        }
        if (bestCount < formation.minCount) return false;

        for (int i = 0; i < active.Count; i++)
        {
            if (KeyOf(formation, active[i]) == bestKey) candidates.Add(active[i]);
        }
        return true;
    }

    // 이 적이 속한 무리(적 종류 또는 등장 패턴). 줄을 설 수 없는 적이면 null.
    static Object KeyOf(EnemyFormation formation, EnemyController enemy)
    {
        if (enemy == null || enemy.IsDead || enemy.Brain == null || !enemy.Brain.Idle || !enemy.Brain.OnScreen) return null;
        if (formation.trigger == FormationTrigger.SameWave)
        {
            if (enemy.SourceWave == null) return null;
            return formation.wave == null || enemy.SourceWave == formation.wave ? enemy.SourceWave : null;
        }
        return formation.enemy == null || enemy.Definition == formation.enemy ? enemy.Definition : null;
    }

    // 첫 점에 가까운 적부터 줄을 선다
    static void Begin(EnemyFormation formation)
    {
        Vector2 start = formation.path.BuildPath(0).Evaluate(0f, out _);
        candidates.Sort((a, b) =>
            ((Vector2)a.transform.position - start).sqrMagnitude.CompareTo(((Vector2)b.transform.position - start).sqrMagnitude));
        int count = formation.maxCount > 0 ? Mathf.Min(formation.maxCount, candidates.Count) : candidates.Count;
        for (int i = 0; i < count; i++)
        {
            candidates[i].JoinFormation(formation, i);
        }
        candidates.Clear();
    }
}
