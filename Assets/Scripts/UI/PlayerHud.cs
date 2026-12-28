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
    const float ImpactShakeDamping = 0.8f;   // 충돌 흔들림이 프레임마다 줄어드는 비율
    const float ImpactShakeStop = 0.01f;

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

    public int Hp { get; private set; }
    public int Score { get; private set; }
    /// <summary>남은 체력의 비율(%).</summary>
    public float HpPercent => Mathf.Max(0f, Hp * 100f / MaxHp);
    /// <summary>이번 판에 맞은 횟수.</summary>
    public int HitCount { get; private set; }
    /// <summary>이번 판에 처치한 적의 수.</summary>
    public int KillCount { get; private set; }
    /// <summary>개발자용 무적: 켜져 있으면 피해를 전혀 입지 않는다.</summary>
    public bool GodMode { get; set; }

    Transform cameraTf;
    bool hitStun;
    int delay;
    float impactShake;
    int hitStop;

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

    /// <summary>시간을 잠깐 늦춘다(큰 충돌의 묵직함). frames는 느려진 상태로 지나갈 FixedUpdate 수.</summary>
    public void HitStop(int frames, float timeScale)
    {
        if (hitStun) return; // 피격 연출이 시간을 쥐고 있는 동안에는 건드리지 않는다

        hitStop = frames;
        Time.timeScale = timeScale;
    }

    /// <summary>화면을 잠깐 흔든다. strength는 흔들리는 폭(월드 유닛)이고 프레임마다 줄어든다.</summary>
    public void Shake(float strength)
    {
        impactShake = Mathf.Max(impactShake, strength);
    }

    void FixedUpdate()
    {
        if (hitStop > 0 && !hitStun)
        {
            hitStop--;
            if (hitStop == 0)
            {
                Time.timeScale = 1f;
            }
        }

        if (hitStun)
        {
            UpdateHitStun();
        }
        else if (impactShake > 0f)
        {
            // 충돌 흔들림: 피격 흔들림과 달리 위아래로도 흔들린다
            impactShake *= ImpactShakeDamping;
            if (impactShake < ImpactShakeStop)
            {
                impactShake = 0f;
                cameraTf.position = CameraHome;
            }
            else
            {
                Vector2 offset = Random.insideUnitCircle * impactShake;
                cameraTf.position = new Vector3(offset.x, offset.y, CameraHome.z);
            }
        }

        Score++; // 버틴 시간만큼 점수(화면에는 표시하지 않는다)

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

    /// <summary>체력을 끝까지 채운다(개발자 메뉴).</summary>
    public void HealFull()
    {
        Hp = MaxHp;
        hpSlider.value = Hp;
    }

    public void AddScore(int amount)
    {
        Score += amount;
    }

    /// <summary>적을 처치했다.</summary>
    public void AddKill(int score)
    {
        KillCount++;
        AddScore(score);
    }

    /// <summary>플레이어가 무적이 아니면 피해를 입힌다.</summary>
    public void TakeDamage(int amount, Vector3 damagePosition)
    {
        if (player.Invincible || GodMode) return;

        HitCount++;
        player.OnHit(damagePosition);
        Time.timeScale = HitTimeScale;
        hitStun = true;
        delay = HitStunFrames;
        damageFlash.enabled = true;
        Hp -= amount;
        hpSlider.value = Hp;
    }
}
