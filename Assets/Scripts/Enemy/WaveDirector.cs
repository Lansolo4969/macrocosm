using UnityEngine;

/// <summary>
/// 게임에서 등장 패턴을 차례로 연다. 등장 목록(EnemyRoster)의 웨이브 목록에서 비중에 따라 하나씩 골라,
/// 앞 웨이브의 소환이 끝나고 waveGap 프레임이 지나면 다음 웨이브를 시작한다.
/// </summary>
public class WaveDirector : MonoBehaviour
{
    EnemyRoster roster;
    WaveRunner current;
    int wait;

    public static WaveDirector Create(Transform parent, EnemyRoster roster)
    {
        var go = new GameObject("WaveDirector");
        go.transform.SetParent(parent, false);
        var director = go.AddComponent<WaveDirector>();
        director.roster = roster;
        director.wait = roster.firstWaveDelay;
        return director;
    }

    void FixedUpdate()
    {
        if (PlayLoopDirector.Current != null) return; // 에디터에서 플레이 루프를 시험하는 중
        if (current != null) return; // 소환 중
        if (wait > 0)
        {
            wait--;
            return;
        }

        EnemyWave wave = roster.PickWave();
        if (wave == null) return;
        current = WaveRunner.Play(wave);
        wait = roster.waveGap;
    }
}
