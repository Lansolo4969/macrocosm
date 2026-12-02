using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이어가 삼키고 있는 것을 HUD 왼쪽 아래의 원형 체력 게이지 안에 보여 준다.
/// 아이콘들은 원 안을 천천히 떠다니다가 가장자리에 닿으면 튕겨 돌아온다.
/// </summary>
public class StomachView : MonoBehaviour
{
    const float DriftMinSpeed = 0.25f;   // 프레임당 이동량(캔버스 단위)
    const float DriftMaxSpeed = 0.6f;
    const float SpinMax = 1.5f;          // 프레임당 회전(도)
    const float UnitsPerWorld = 100f;    // 캔버스 단위: 월드 1유닛 = 100
    const float IconScale = 0.8f;        // 게임 속 실제 크기 대비 아이콘 크기
    const float MinLimit = 6f;           // 큰 아이콘도 이만큼은 떠다닐 수 있게 한다

    [SerializeField] Image[] slots;
    [Tooltip("아이콘이 떠다닐 수 있는 원의 반지름(캔버스 단위)")]
    [SerializeField] float floatRadius = 46f;

    public int Capacity => slots.Length;

    Vector2[] positions;
    Vector2[] velocities;
    float[] spins;
    float[] limits;   // 아이콘마다 중심이 벗어나지 않는 반지름(큰 아이콘일수록 좁다)

    void Awake()
    {
        positions = new Vector2[slots.Length];
        velocities = new Vector2[slots.Length];
        spins = new float[slots.Length];
        limits = new float[slots.Length];

        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].enabled = false;
        }
    }

    public void Show(IReadOnlyList<Morsel> stomach)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            Image slot = slots[i];
            if (i >= stomach.Count || stomach[i].sprite == null)
            {
                slot.enabled = false;
                continue;
            }

            // 게임 속에서 보이던 크기와 비슷하게 그린다
            Vector2 size = (Vector2)stomach[i].sprite.bounds.size * (UnitsPerWorld * IconScale);
            slot.rectTransform.sizeDelta = size;
            limits[i] = Mathf.Max(MinLimit, floatRadius - Mathf.Max(size.x, size.y) * 0.5f);

            if (!slot.enabled)
            {
                // 새로 삼킨 것: 가운데 근처에서 아무 방향으로나 떠다니기 시작한다
                positions[i] = Random.insideUnitCircle * (limits[i] * 0.5f);
                velocities[i] = Random.insideUnitCircle.normalized * Random.Range(DriftMinSpeed, DriftMaxSpeed);
                spins[i] = Random.Range(-SpinMax, SpinMax);
                slot.rectTransform.anchoredPosition = positions[i];
            }

            slot.sprite = stomach[i].sprite;
            slot.color = stomach[i].color;
            slot.enabled = true;
        }
    }

    void FixedUpdate()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].enabled) continue;

            Vector2 position = positions[i] + velocities[i];
            float distance = position.magnitude;
            if (distance > limits[i])
            {
                // 원의 가장자리에서 튕긴다
                Vector2 normal = position / distance;
                velocities[i] = Vector2.Reflect(velocities[i], normal);
                position = normal * limits[i];
            }
            positions[i] = position;

            RectTransform rect = slots[i].rectTransform;
            rect.anchoredPosition = position;
            rect.Rotate(0f, 0f, spins[i]);
        }
    }
}
