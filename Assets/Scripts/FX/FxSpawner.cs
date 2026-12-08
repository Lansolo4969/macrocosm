using UnityEngine;

/// <summary>
/// 이펙트 소환 창구. 이펙트마다 전용 프리팹이 있다.
/// </summary>
public class FxSpawner : MonoBehaviour
{
    static FxSpawner instance;

    // 감독 오브젝트가 꺼져 있는 인트로 중에도 찾을 수 있게 비활성 오브젝트까지 검색한다
    public static FxSpawner Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<FxSpawner>(FindObjectsInactive.Include);
            }
            return instance;
        }
    }

    [Header("스프라이트 이펙트")]
    [Tooltip("돌진 시작: 발사 섬광")]
    [SerializeField] SpriteFx dashShot;
    [Tooltip("돌진 시작과 뱉는 순간의 충격파")]
    [SerializeField] SpriteFx dashWave;
    [Tooltip("적 탄환 발사 섬광")]
    [SerializeField] SpriteFx enemyMuzzle;

    [Header("파티클 이펙트")]
    [Tooltip("플레이어 탄환 명중, 삼키는 순간, 뱉은 오브젝트가 터질 때")]
    [SerializeField] ParticleFx bulletHit;

    [Tooltip("뭉쳐 뱉은 덩어리가 터지며 갈라질 때의 큰 폭발")]
    [SerializeField] ParticleFx burstImpact;

    [Header("피해량 숫자")]
    [SerializeField] DamageNumber damageNumber;

    [Header("피격 불꽃")]
    [Tooltip("적이 맞을 때 튀는 불꽃 조각")]
    [SerializeField] HitSpark hitSpark;

    void Awake()
    {
        instance = this;
    }

    /// <summary>돌진 시작 이펙트 두 개: 돌진 방향을 향한다.</summary>
    public void SpawnDashStart(Vector2 position, Vector2 direction)
    {
        Quaternion rotation = LookRotation(position, position + direction);
        Spawn(dashShot, position, rotation);
        Spawn(dashWave, position, rotation);
    }

    /// <summary>뱉는 순간의 충격파: 뱉는 방향을 향한다.</summary>
    public void SpawnSpit(Vector2 position, Vector2 direction)
    {
        Spawn(dashWave, position, LookRotation(position, position + direction));
    }

    /// <summary>적 탄환 발사 섬광: 플레이어를 향한다.</summary>
    public void SpawnEnemyMuzzle(Vector2 position)
    {
        Quaternion rotation = LookRotation(position, PlayerController.Instance.transform.position);
        Spawn(enemyMuzzle, position, rotation);
    }

    public void SpawnBurstImpact(Vector2 position)
    {
        Spawn(burstImpact, position, Quaternion.identity);
    }

    public void SpawnDamageNumber(Vector2 position, int amount)
    {
        Spawn(damageNumber, position, Quaternion.identity).Show(amount);
    }

    /// <summary>글씨를 띄운다(데미지 숫자와 같은 폰트).</summary>
    public DamageNumber SpawnText(Vector2 position, string message, Color color, float scale, int lifetime)
    {
        DamageNumber number = Spawn(damageNumber, position, Quaternion.identity);
        number.ShowText(message, color, scale, lifetime);
        return number;
    }

    public void SpawnBulletHit(Vector2 position)
    {
        Spawn(bulletHit, position, Quaternion.identity);
    }

    /// <summary>피격 불꽃 여러 조각: position에서 생겨 damagePosition 반대쪽으로 튄다.</summary>
    public void SpawnHitSparks(Color color, int count, Vector2 damagePosition, Vector2 position)
    {
        for (int i = 0; i < count; i++)
        {
            Spawn(hitSpark, position, Quaternion.identity).Play(color, damagePosition);
        }
    }

    // 이펙트는 모두 Runtime/Effects 아래에 생긴다
    static T Spawn<T>(T prefab, Vector3 position, Quaternion rotation) where T : Component
    {
        return Instantiate(prefab, position, rotation, RuntimeGroup.Effects);
    }

    // 스프라이트의 위쪽(+Y)이 target을 향하는 회전
    static Quaternion LookRotation(Vector2 from, Vector2 target)
    {
        float angle = Mathf.Atan2(target.y - from.y, target.x - from.x) * Mathf.Rad2Deg;
        return Quaternion.AngleAxis(angle - 90f, Vector3.forward);
    }
}
