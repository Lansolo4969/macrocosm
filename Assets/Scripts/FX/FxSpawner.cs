using UnityEngine;

/// <summary>
/// 이펙트 소환 창구. 이펙트마다 전용 프리팹을 풀에서 꺼내 쓴다.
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
    [Tooltip("차지 중 플레이어 주변에 튀는 번개(무작위로 하나)")]
    [SerializeField] SpriteFx[] chargeLightning;
    [Tooltip("차지 완료 시 터치 위치에 뜨는 표시")]
    [SerializeField] SpriteFx chargeReady;
    [Tooltip("대쉬 시작: 발사 섬광")]
    [SerializeField] SpriteFx dashShot;
    [Tooltip("대쉬 시작: 충격파")]
    [SerializeField] SpriteFx dashWave;
    [Tooltip("적 탄환 발사 섬광")]
    [SerializeField] SpriteFx enemyMuzzle;

    [Header("파티클 이펙트")]
    [Tooltip("차지 중 플레이어에 붙는 기 모으기")]
    [SerializeField] ParticleFx chargeAura;
    [Tooltip("차지 대쉬 도착 폭발")]
    [SerializeField] ParticleFx dashImpact;
    [Tooltip("플레이어 탄환 명중")]
    [SerializeField] ParticleFx bulletHit;

    [Header("피격 불꽃")]
    [SerializeField] HitSpark hitSpark;

    void Awake()
    {
        instance = this;
    }

    /// <summary>자주 쓰는 이펙트를 미리 만들어 둔다.</summary>
    public void Prewarm()
    {
        for (int i = 0; i < chargeLightning.Length; i++)
        {
            Pool.Prewarm(chargeLightning[i], 2);
        }
        Pool.Prewarm(chargeReady, 1);
        Pool.Prewarm(dashShot, 1);
        Pool.Prewarm(dashWave, 1);
        Pool.Prewarm(enemyMuzzle, 4);
        Pool.Prewarm(chargeAura, 1);
        Pool.Prewarm(dashImpact, 1);
        Pool.Prewarm(bulletHit, 4);
        Pool.Prewarm(hitSpark, 40);
    }

    /// <summary>차지 중 번개: 크기와 방향이 무작위.</summary>
    public void SpawnChargeLightning(Vector2 position)
    {
        SpriteFx prefab = chargeLightning[Random.Range(0, chargeLightning.Length)];
        Quaternion rotation = Quaternion.Euler(0f, 0f, Random.Range(0, 359));
        SpriteFx fx = Pool.Spawn(prefab, position, rotation);
        fx.transform.localScale = new Vector2(Random.Range(0.3f, 1.5f), Random.Range(0.3f, 1.5f));
    }

    /// <summary>차지 완료 표시: 재생되는 동안 터치 위치를 따라간다.</summary>
    public void SpawnChargeReady(Vector2 position)
    {
        Pool.Spawn(chargeReady, position, Quaternion.identity);
    }

    /// <summary>대쉬 시작 이펙트 두 개: 터치 방향을 향한다.</summary>
    public void SpawnDashStart(Vector2 position)
    {
        Quaternion rotation = LookRotation(position, PlayerController.Instance.Pointer);
        Pool.Spawn(dashShot, position, rotation);
        Pool.Spawn(dashWave, position, rotation);
    }

    /// <summary>적 탄환 발사 섬광: 플레이어를 향한다.</summary>
    public void SpawnEnemyMuzzle(Vector2 position)
    {
        Quaternion rotation = LookRotation(position, PlayerController.Instance.transform.position);
        Pool.Spawn(enemyMuzzle, position, rotation);
    }

    /// <summary>기 모으기: 대상에 붙어 따라다닌다. 끝낼 때 Release()를 호출해야 한다.</summary>
    public ParticleFx SpawnChargeAura(Transform target)
    {
        ParticleFx fx = Pool.Spawn(chargeAura, target.position, Quaternion.identity);
        fx.AttachTo(target);
        fx.Play();
        return fx;
    }

    public void SpawnDashImpact(Vector2 position)
    {
        Pool.Spawn(dashImpact, position, Quaternion.identity).Play();
    }

    public void SpawnBulletHit(Vector2 position)
    {
        Pool.Spawn(bulletHit, position, Quaternion.identity).Play();
    }

    /// <summary>피격 불꽃 여러 조각: position에서 생겨 damagePosition 반대쪽으로 튄다.</summary>
    public void SpawnHitSparks(Color color, int count, Vector2 damagePosition, Vector2 position)
    {
        for (int i = 0; i < count; i++)
        {
            Pool.Spawn(hitSpark, position, Quaternion.identity).Play(color, damagePosition);
        }
    }

    // 스프라이트의 위쪽(+Y)이 target을 향하는 회전
    static Quaternion LookRotation(Vector2 from, Vector2 target)
    {
        float angle = Mathf.Atan2(target.y - from.y, target.x - from.x) * Mathf.Rad2Deg;
        return Quaternion.AngleAxis(angle - 90f, Vector3.forward);
    }
}
