using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 돌진 게이지. 칸 하나가 돌진 한 번이고, PlayerController의 LungeCharge를 그대로 보여 준다.
/// 다 찬 칸은 밝게 빛나고, 차오르는 중인 칸은 아래에서부터 흐리게 채워진다.
/// 칸이 모자라 돌진하지 못하면 잠깐 붉게 깜빡인다.
/// </summary>
public class LungeGauge : MonoBehaviour
{
    const float ChargingAlpha = 0.4f;     // 차오르는 중인 칸의 밝기
    const float PulseSpeed = 0.12f;       // 프레임당 위상 변화(라디안)
    const float PulseDepth = 0.25f;       // 빛이 숨 쉬듯 변하는 폭
    const int DenyFrames = 14;

    static readonly Color DenyColor = new Color(1f, 0.25f, 0.2f, 1f);

    [Tooltip("아래 칸부터 순서대로. 각 칸의 채워지는 부분(부모 칸 안에서 아래에 붙어 위로 늘어난다)")]
    [SerializeField] RectTransform[] fills;
    [Tooltip("칸마다 뒤에서 번지는 빛")]
    [SerializeField] Graphic[] glows;
    [SerializeField] Color color = new Color(0.25f, 0.75f, 1f, 1f);
    [SerializeField] Color glowColor = new Color(0.2f, 0.6f, 1f, 0.7f);

    Graphic[] fillGraphics;
    PlayerController player;
    float pulse;
    int seenDenied;
    int deny;

    void Awake()
    {
        fillGraphics = new Graphic[fills.Length];
        for (int i = 0; i < fills.Length; i++)
        {
            fillGraphics[i] = fills[i].GetComponent<Graphic>();
        }
    }

    void Start()
    {
        player = PlayerController.Instance;
        seenDenied = player.LungeDenied;
    }

    void FixedUpdate()
    {
        if (player.LungeDenied != seenDenied)
        {
            seenDenied = player.LungeDenied;
            deny = DenyFrames;
        }

        pulse += PulseSpeed;
        float breath = 1f - PulseDepth * (0.5f + 0.5f * Mathf.Sin(pulse));
        bool denyFlash = deny > 0 && deny / 3 % 2 == 0;
        if (deny > 0) deny--;

        float charge = player.LungeCharge;
        for (int i = 0; i < fills.Length; i++)
        {
            float amount = Mathf.Clamp01(charge - i);
            bool full = amount >= 1f;

            fills[i].anchorMax = new Vector2(1f, amount);

            Color c = denyFlash ? DenyColor : color;
            c.a = full ? 1f : ChargingAlpha;
            fillGraphics[i].color = c;

            Color g = denyFlash ? DenyColor : glowColor;
            g.a = full ? glowColor.a * breath : 0f;
            glows[i].color = g;
        }
    }
}
