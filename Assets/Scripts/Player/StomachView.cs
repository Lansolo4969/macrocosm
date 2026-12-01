using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이어가 삼키고 있는 것을 HUD 왼쪽 아래의 원형 게이지 안에 아이콘으로 보여 준다.
/// 가장 나중에 삼킨 것(다음에 뱉을 것)이 조금 더 크게 보인다.
/// </summary>
public class StomachView : MonoBehaviour
{
    const float NextScale = 1.35f;   // 다음에 뱉을 아이콘의 확대 배율

    [SerializeField] Image[] slots;

    public int Capacity => slots.Length;

    Vector2 iconSize;

    void Awake()
    {
        iconSize = slots[0].rectTransform.sizeDelta;
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].enabled = false;
        }
    }

    public void Show(List<Morsel> stomach)
    {
        int last = stomach.Count - 1;
        for (int i = 0; i < slots.Length; i++)
        {
            Image slot = slots[i];
            if (i > last || stomach[i].sprite == null)
            {
                slot.enabled = false;
                continue;
            }

            Morsel morsel = stomach[i];
            slot.sprite = morsel.sprite;
            slot.color = morsel.color;
            slot.rectTransform.sizeDelta = i == last ? iconSize * NextScale : iconSize;
            slot.enabled = true;
        }
    }
}
