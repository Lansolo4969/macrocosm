using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// 타이틀 → 인트로 연출 → 게임 시작의 흐름과, 홀드 차지 게이지를 담당한다.
/// 차지 해제를 PlayerController보다 먼저 처리해야 하므로 가장 먼저 실행된다.
/// </summary>
[DefaultExecutionOrder(-20)]
public class TouchInputController : MonoBehaviour
{
    enum Stage
    {
        Title = 0,   // 타이틀: 플레이어를 탭하면 시작
        Intro = 1,   // 인트로 연출
        Starting = 2,
        Playing = 3,
    }

    const float StartTapRadius = 1f;
    const float ChargePerFrame = 0.015f;
    const int ChargeReadyInterval = 55;   // 차지 완료 표시를 다시 띄우는 간격

    // 인트로 타임라인(FixedUpdate 프레임)
    const int IntroHidePlayerFrame = 102;
    const int IntroTeleportFrame = 249;
    const int IntroDecelerateFrame = 350;
    const int IntroPlayerReturnFrame = 400;
    const int IntroEndFrame = 450;

    [FormerlySerializedAs("Charging_Gauge")]
    [SerializeField] Slider chargeGauge;
    [FormerlySerializedAs("dir")]
    [SerializeField] GameObject director;
    [FormerlySerializedAs("Start_EFT")]
    [SerializeField] GameObject startEffectPrefab;
    [SerializeField] GameObject player;
    [FormerlySerializedAs("Title")]
    [SerializeField] GameObject title;
    [FormerlySerializedAs("background_dir")]
    [SerializeField] BackgroundDirector backgroundDirector;

    RectTransform rectTransform;
    Camera cam;
    Transform cameraTf;
    Transform playerTf;
    Transform titleTf;
    PlayerController playerController;
    FxSpawner fx;

    Stage stage;
    int introFrame;
    int introSpeed;       // 인트로에서 카메라/플레이어 속도로 쓰는 값
    int startTap;         // 0: 없음, 1: 플레이어 위를 누르는 중, -1: 다른 곳을 눌렀음
    GameObject startEffect;

    float charge;
    int chargeReadyDelay;
    ParticleFx chargeAura;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        cam = Camera.main;
        cameraTf = cam.transform;
        playerTf = player.transform;
        titleTf = title.transform;
        playerController = player.GetComponent<PlayerController>();
        fx = director.GetComponent<FxSpawner>();
    }

    void Start()
    {
        charge = 0f;
        chargeReadyDelay = 0;
        introFrame = 0;
        stage = Stage.Title;

        // 플레이 중 끊기지 않도록 풀을 미리 채워 둔다
        fx.Prewarm();
        if (director.TryGetComponent(out EnemySpawner enemySpawner))
        {
            enemySpawner.Prewarm();
        }
    }

    void FixedUpdate()
    {
        switch (stage)
        {
            case Stage.Title:
                UpdateTitle();
                break;
            case Stage.Intro:
                UpdateIntro();
                break;
            case Stage.Starting:
                stage = Stage.Playing;
                break;
        }

        UpdateCharge();
        chargeGauge.value = charge;
    }

    // 플레이어 위에서 눌렀다 떼면 인트로가 시작된다
    void UpdateTitle()
    {
        Vector2 pointer = cam.ScreenToWorldPoint((Vector2)Input.mousePosition);

        if (Input.GetMouseButton(0))
        {
            float distance = Vector2.Distance(pointer, playerTf.position);
            if (distance > StartTapRadius && startTap == 0)
            {
                startTap = -1;
            }
            if (distance <= StartTapRadius && startTap >= 0)
            {
                startTap = 1;
            }
        }
        else
        {
            if (startTap == 1)
            {
                introSpeed = 1;
                stage = Stage.Intro;
                startEffect = Instantiate(startEffectPrefab);
                startEffect.transform.position = playerTf.position;
            }
            startTap = 0;
        }
    }

    void UpdateIntro()
    {
        if (introFrame == IntroHidePlayerFrame)
        {
            playerTf.position = new Vector2(0f, -11f);
            player.SetActive(false);
        }

        if (introFrame < IntroHidePlayerFrame)
        {
            // 타이틀이 옆으로 빠져나간다
            titleTf.Translate(-0.001f * introFrame, 0f, 0f);
        }
        else if (introFrame < IntroPlayerReturnFrame)
        {
            // 카메라가 가속하며 상승하고, 그만큼 배경을 더 뿌린다
            cameraTf.Translate(0f, 0.01f * introSpeed, 0f);
            for (int i = 0; i < introSpeed / 30; i++)
            {
                backgroundDirector.Produce(BackgroundDirector.SpawnArea.Above);
            }

            if (introFrame < IntroDecelerateFrame)
            {
                introSpeed++;
            }
            else
            {
                introSpeed -= 5;
            }
        }
        else if (introFrame == IntroPlayerReturnFrame)
        {
            player.SetActive(true);
            introSpeed = 50;
        }
        else if (introFrame < IntroEndFrame)
        {
            // 플레이어가 아래에서 감속하며 올라온다
            introSpeed--;
            playerTf.Translate(0f, 0.007f * introSpeed, 0f);
        }
        else if (introFrame == IntroEndFrame)
        {
            director.SetActive(true);
            playerController.enabled = true;
            stage = Stage.Starting; // 시작
        }

        if (introFrame == IntroTeleportFrame)
        {
            // 화면이 빠르게 지나가는 사이에 카메라를 되돌리고 배경을 새로 채운다
            Destroy(startEffect);
            cameraTf.position = new Vector3(0f, -261.75f, -10f);
            for (int i = 0; i < 90; i++)
            {
                backgroundDirector.Produce(BackgroundDirector.SpawnArea.Everywhere);
            }
        }

        introFrame++;
    }

    // 홀드 중에는 게이지가 차고, 다 찬 뒤 떼면 차지 대쉬가 나간다
    void UpdateCharge()
    {
        if (playerController.Touch != TouchMode.Charging) return;

        Vector3 pointer = playerController.Pointer;
        rectTransform.anchoredPosition = new Vector3(pointer.x, pointer.y, 0f);

        if (Input.GetMouseButton(0))
        {
            if (charge < 1f)
            {
                if (charge == 0f)
                {
                    chargeAura = fx.SpawnChargeAura(playerTf);
                }
                charge += ChargePerFrame;
            }
            else
            {
                charge = 1f;
                if (chargeReadyDelay == 0)
                {
                    fx.SpawnChargeReady(transform.position);
                    chargeReadyDelay = ChargeReadyInterval;
                }
                else
                {
                    chargeReadyDelay--;
                }
            }
        }
        else
        {
            if (chargeAura != null)
            {
                chargeAura.Release();
                chargeAura = null;
            }

            // 다 못 채우고 떼면 취소, 다 채웠으면 차지 대쉬
            playerController.State = charge < 1f ? PlayerState.Normal : PlayerState.ChargeDash;
            playerController.Touch = TouchMode.None;
            if (charge >= 1f)
            {
                playerController.Delay = 0;
            }

            charge = 0f;
            chargeReadyDelay = 0;
        }
    }
}
