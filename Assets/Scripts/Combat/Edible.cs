using UnityEngine;

/// <summary>삼켜졌을 때 스스로 정리해야 하는 오브젝트가 구현한다(점수 처리, 제거 등).</summary>
public interface IEatable
{
    /// <summary>삼켜진 순간. 뱉어진 뒤에도 살아 있어야 하는 것은 morsel에 자신을 맡겨 둔다.</summary>
    void OnEaten(ref Morsel morsel);
}

/// <summary>플레이어 뱃속에 들어 있는 것 하나. 뱉을 때 이 모습과 위력으로 날아간다.</summary>
public struct Morsel
{
    public Sprite sprite;
    public Color color;
    public Vector3 scale;
    public int mass;     // 충돌 피해 = 질량의 합 × 속도 (Impact)

    /// <summary>
    /// 삼켜진 적 본체(꺼 둔 상태). 체력을 그대로 지닌 채 뱉어지고, 부딪힐 때마다 피해를 입다가
    /// 멈췄을 때 체력이 남아 있으면 다시 활동한다. 적 탄환처럼 그냥 사라지는 것은 null이다.
    /// </summary>
    public EnemyController captive;

    /// <summary>담아 두지 못하고 먹어 치울 때: 맡겨 둔 적이 있으면 그 자리에서 죽는다.</summary>
    public void Discard(Vector2 position)
    {
        if (captive != null)
        {
            captive.KillCaptive(position);
        }
    }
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
    [Tooltip("질량. 뱉어서 맞혔을 때의 피해가 여기에 비례한다(적 탄환 1, 적 2).")]
    [SerializeField] int mass = 1;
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

    /// <summary>생성 직후 질량과 먹을 수 있는지를 정한다(정의로 만드는 탄환).</summary>
    public void Configure(int newMass, bool canBeEaten)
    {
        mass = newMass;
        eaten = !canBeEaten;
    }

    /// <summary>뱉어진 뒤 다시 활동하게 됐을 때: 다시 삼켜질 수 있다.</summary>
    public void Restore()
    {
        eaten = false;
    }

    /// <summary>삼킨다. 오브젝트는 화면에서 사라지고, 뱉을 때 쓸 정보가 돌아온다.</summary>
    public Morsel Eat()
    {
        eaten = true;

        var morsel = new Morsel
        {
            sprite = visual != null ? visual.sprite : null,
            color = visual != null ? visual.color : Color.white,
            scale = visual != null ? visual.transform.lossyScale : Vector3.one,
            mass = mass,
            radius = spitRadius,
        };

        if (TryGetComponent(out IEatable owner))
        {
            owner.OnEaten(ref morsel);
        }
        else
        {
            Destroy(gameObject);
        }
        return morsel;
    }
}
