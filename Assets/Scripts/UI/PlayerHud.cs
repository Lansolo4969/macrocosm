using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이어 체력/점수와 피격 연출(화면 붉어짐, 슬로모션, 화면 흔들림).
/// </summary>
public class PlayerHud : MonoBehaviour
{
    const int MaxHp = 20;
    const int HitStunFrames = 25;
    const int ShakeUntilFrame = 19;   // 남은 프레임이 이보다 클 때만 흔든다
    const float ShakeRange = 0.1f;
    const float HitTimeScale = 0.5f;

    static readonly Vector3 CameraHome = new Vector3(0f, 0f, -10f);

    static PlayerHud instance;
    public static PlayerHud Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<PlayerHud>(FindObjectsInactive.Include);
            }
            return instance;
        }
    }

    [SerializeField] PlayerController player;
    [Tooltip("피격 시 화면 전체를 붉게 덮는 UI 이미지")]
    [SerializeField] Graphic damageFlash;
    [SerializeField] Slider hpSlider;
    [SerializeField] Text scoreText;

    public int Hp { get; private set; }
    public int Score { get; private set; }

    Transform cameraTf;
    bool hitStun;
    int delay;

    void Awake()
    {
        instance = this;
        cameraTf = Camera.main.transform;
    }

    void Start()
    {
        Hp = MaxHp;
        hitStun = false;
        hpSlider.maxValue = MaxHp;
        hpSlider.value = MaxHp;
        hpSlider.interactable = false;
        damageFlash.enabled = false; // 피격 중에만 그린다
    }

    void FixedUpdate()
    {
        if (hitStun)
        {
            UpdateHitStun();
        }

        Score++; // 버틴 시간만큼 점수
        scoreText.text = "score:" + Score.ToString();

        if (Hp < 1)
        {
            Time.timeScale = 0f; // 게임 오버
        }
    }

    void UpdateHitStun()
    {
        damageFlash.color = new Color(1f, 1f, 1f, delay * 6f / 255f);

        if (delay > ShakeUntilFrame)
        {
            cameraTf.position = new Vector3(Random.Range(-ShakeRange, ShakeRange), 0f, -10f);
        }
        else if (delay == 0)
        {
            Time.timeScale = 1f;
            hitStun = false;
            damageFlash.enabled = false;
            if (player.State == PlayerState.Knockback)
            {
                player.State = PlayerState.Normal;
            }
            cameraTf.position = CameraHome;
            return;
        }

        delay--;
    }

    public void AddScore(int amount)
    {
        Score += amount;
    }

    /// <summary>플레이어가 무적이 아니면 피해를 입힌다.</summary>
    public void TakeDamage(int amount, Vector3 damagePosition)
    {
        if (player.Invincible) return;

        player.OnHit(damagePosition);
        Time.timeScale = HitTimeScale;
        hitStun = true;
        delay = HitStunFrames;
        damageFlash.enabled = true;
        Hp -= amount;
        hpSlider.value = Hp;
    }
}
