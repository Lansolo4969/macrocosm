using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임에서 플레이 루프를 진행한다. 순서는 PlayLoopPlayer가 정하고, 여기서는 실제로 소환하고 글자를 띄운다.
/// 등장 목록(EnemyRoster)에서 플레이 루프를 켜 두면 EnemySpawner가 게임 시작 때 만든다.
/// </summary>
public class PlayLoopDirector : MonoBehaviour, IPlayLoopHost
{
    /// <summary>지금 진행 중인 플레이 루프. 없으면 null.</summary>
    public static PlayLoopDirector Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Current = null;
    }

    readonly List<EnemyController> spawned = new List<EnemyController>(64);
    EnemyRoster roster;

    public PlayLoop Loop { get; private set; }
    public PlayLoopPlayer Player { get; private set; }

    /// <summary>무작위 소환을 해도 되는지.</summary>
    public bool AllowsRandomSpawns => Loop.randomSpawns || (Player.Finished && Loop.end == PlayLoopEnd.RandomSpawns);

    /// <summary>플레이 루프를 시작한다. 이미 진행 중인 것이 있으면 바꾼다.</summary>
    public static PlayLoopDirector Play(PlayLoop loop, EnemyRoster roster, int startNode = PlayLoop.StartId)
    {
        if (Current != null) Destroy(Current.gameObject);

        var director = new GameObject("PlayLoop_" + loop.name).AddComponent<PlayLoopDirector>();
        director.Loop = loop;
        director.roster = roster;
        director.Player = new PlayLoopPlayer(loop, director, startNode);
        Current = director;
        return director;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void FixedUpdate()
    {
        Player.Step();
    }

    // ---- IPlayLoopHost ----

    // 삼켜졌거나 뱉어져 날아가는 적은 세지 않는다(마지막 적을 물고 있어도 다음으로 넘어가게)
    public int AliveCount
    {
        get
        {
            spawned.RemoveAll(e => e == null || e.IsDead);
            int alive = 0;
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i].gameObject.activeSelf) alive++;
            }
            return alive;
        }
    }

    public PlayStats Stats
    {
        get
        {
            PlayerHud hud = PlayerHud.Instance;
            PlayerController player = PlayerController.Instance;
            return new PlayStats
            {
                hitsTaken = hud.HitCount,
                kills = hud.KillCount,
                hpPercent = hud.HpPercent,
                score = hud.Score,
                enemiesEaten = player.EnemiesEaten,
                bulletsEaten = player.BulletsEaten,
                spits = player.SpitCount,
            };
        }
    }

    public void SpawnWaveEnemy(EnemyWave.Spawn spawn, float hpScale)
    {
        Register(EnemySpawner.Spawn(spawn), hpScale);
    }

    public void SpawnEnemy(EnemyDefinition enemy, float hpScale)
    {
        if (enemy == null && roster != null) enemy = roster.Pick();
        if (enemy == null || enemy.prefab == null) return;
        Register(EnemySpawner.Spawn(enemy), hpScale);
    }

    public void ShowMessage(string text, PlayLoop.Node node)
    {
        FxSpawner.Instance.SpawnText(node.messagePosition, text, node.messageColor, node.messageScale, node.frames);
    }

    void Register(EnemyController enemy, float hpScale)
    {
        if (enemy == null) return;
        enemy.Hp = Mathf.Max(1, Mathf.RoundToInt(enemy.Hp * hpScale));
        spawned.Add(enemy);
    }
}
