using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 삼킨 것 여러 개를 한 덩어리로 뭉쳐 보여 준다.
/// 조준 중에 당겨지는 덩어리와 뱉어낸 발사체가 같은 모습을 쓴다.
/// </summary>
public class MorselCluster : MonoBehaviour
{
    const float PieceScale = 0.8f;        // 여럿이 뭉칠 때 조각 하나를 줄이는 비율
    const float RingBase = 0.45f;         // 조각들이 둘러서는 원의 반지름(가장 큰 조각의 반지름 대비)
    const float RingPerPiece = 0.1f;

    [SerializeField] int sortingOrder = 3;

    readonly List<SpriteRenderer> pieces = new List<SpriteRenderer>(8);

    /// <summary>덩어리 전체를 감싸는 원의 반지름.</summary>
    public float Radius { get; private set; }

    public void Show(IReadOnlyList<Morsel> morsels, Color tint)
    {
        int count = morsels.Count;
        float largest = 0f;
        for (int i = 0; i < count; i++)
        {
            largest = Mathf.Max(largest, morsels[i].radius);
        }

        bool single = count == 1;
        float ring = single ? 0f : largest * (RingBase + RingPerPiece * count);
        float scale = single ? 1f : PieceScale;
        Radius = ring + largest * scale;

        for (int i = 0; i < count; i++)
        {
            if (i == pieces.Count)
            {
                var piece = new GameObject("Piece", typeof(SpriteRenderer));
                piece.transform.SetParent(transform, false);
                pieces.Add(piece.GetComponent<SpriteRenderer>());
            }

            Morsel morsel = morsels[i];
            float angle = (90f + 360f * i / count) * Mathf.Deg2Rad;

            SpriteRenderer renderer = pieces[i];
            renderer.sprite = morsel.sprite;
            renderer.color = morsel.color * tint;
            renderer.sortingOrder = sortingOrder;
            renderer.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * ring;
            renderer.transform.localScale = morsel.scale * scale;
            renderer.enabled = true;
        }

        for (int i = count; i < pieces.Count; i++)
        {
            pieces[i].enabled = false;
        }
    }

    public void Hide()
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            pieces[i].enabled = false;
        }
    }
}
