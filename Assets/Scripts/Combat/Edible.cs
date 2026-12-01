using UnityEngine;

/// <summary>삼켜졌을 때 스스로 정리해야 하는 오브젝트가 구현한다(점수 처리, 제거 등).</summary>
public interface IEatable
{
    void OnEaten();
}

/// <summary>플레이어 뱃속에 들어 있는 것 하나. 뱉을 때 이 모습과 위력으로 날아간다.</summary>
public struct Morsel
{
    public Sprite sprite;
    public Color color;
    public Vector3 scale;
    public int damage;
    public float radius;
}

/// <summary>
/// 플레이어가 돌진 중에 잡아먹을 수 있는 오브젝트에 붙인다.
/// 적과 적 탄환에 붙어 있고, 운석 같은 새 오브젝트도 이 컴포넌트만 붙이면 먹을 수 있다.
/// </summary>
public class Edible : MonoBehaviour
{
    [Tooltip("뱉었을 때 보일 모습. 비워 두면 자식에서 찾는다.")]
    [SerializeField] SpriteRenderer visual;
    [Tooltip("뱉어서 적에게 맞혔을 때의 피해량")]
    [SerializeField] int spitDamage = 10;
    [Tooltip("뱉었을 때의 충돌 반지름")]
    [SerializeField] float spitRadius = 0.2f;

    bool eaten;

    public bool CanBeEaten => !eaten;

    void Awake()
    {
        if (visual == null)
        {
            visual = GetComponentInChildren<SpriteRenderer>();
        }
    }

    /// <summary>삼킨다. 오브젝트는 사라지고, 뱉을 때 쓸 정보가 돌아온다.</summary>
    public Morsel Eat()
    {
        eaten = true;

        var morsel = new Morsel
        {
            sprite = visual != null ? visual.sprite : null,
            color = visual != null ? visual.color : Color.white,
            scale = visual != null ? visual.transform.lossyScale : Vector3.one,
            damage = spitDamage,
            radius = spitRadius,
        };

        if (TryGetComponent(out IEatable owner))
        {
            owner.OnEaten();
        }
        else
        {
            Destroy(gameObject);
        }
        return morsel;
    }
}
