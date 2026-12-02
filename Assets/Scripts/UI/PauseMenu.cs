using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 일시정지 버튼과, 일시정지 중에 뜨는 개발자 메뉴.
/// 메뉴의 버튼들은 씬에서 이 컴포넌트의 public 메서드에 연결돼 있다.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    const int DevSpawnCount = 3;

    /// <summary>일시정지 중인지. 조작 쪽에서 입력을 무시하는 데 쓴다.</summary>
    public static bool Paused { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Paused = false;
    }

    [Tooltip("일시정지 중에만 보이는 메뉴")]
    [SerializeField] GameObject panel;
    [Tooltip("무적 버튼의 글자: 켜짐/꺼짐을 보여 준다")]
    [SerializeField] Text godModeLabel;
    [SerializeField] EnemySpawner enemySpawner;

    float timeScaleBeforePause = 1f;

    void Start()
    {
        panel.SetActive(false);
        RefreshGodModeLabel();
    }

    // ---- 일시정지 ----

    public void TogglePause()
    {
        if (Paused)
        {
            Resume();
        }
        else
        {
            Pause();
        }
    }

    public void Pause()
    {
        if (Paused) return;

        Paused = true;
        timeScaleBeforePause = Time.timeScale;
        Time.timeScale = 0f;
        panel.SetActive(true);
    }

    public void Resume()
    {
        if (!Paused) return;

        Paused = false;
        // 게임 오버로 멈춰 있던 것을 체력 회복으로 되살린 경우에도 다시 흐르게 한다
        Time.timeScale = timeScaleBeforePause > 0f ? timeScaleBeforePause : 1f;
        panel.SetActive(false);
    }

    // ---- 개발자 전용 커맨드 ----

    public void SpawnEnemies()
    {
        for (int i = 0; i < DevSpawnCount; i++)
        {
            enemySpawner.Spawn();
        }
    }

    public void KillAllEnemies()
    {
        // Die가 목록에서 자신을 빼므로 뒤에서부터 돈다
        var enemies = EnemyController.Active;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            enemies[i].Die();
        }
    }

    public void HealPlayer()
    {
        PlayerHud.Instance.HealFull();
    }

    public void RefillLunge()
    {
        PlayerController.Instance.RefillLunge();
    }

    public void ToggleGodMode()
    {
        PlayerHud hud = PlayerHud.Instance;
        hud.GodMode = !hud.GodMode;
        RefreshGodModeLabel();
    }

    void RefreshGodModeLabel()
    {
        godModeLabel.text = PlayerHud.Instance.GodMode ? "무적: 켜짐" : "무적: 꺼짐";
    }
}
