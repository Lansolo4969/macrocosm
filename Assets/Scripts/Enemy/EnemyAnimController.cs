using UnityEngine;
using UnityEngine.Serialization;

/// <summary>피해 종류.</summary>
public enum DamageType
{
    Hit = 0,        // 탄환: 불꽃만 튄다
    Knockback = 1,  // 몸통 박치기/범위 공격: 불꽃이 더 많고 밀려난다
}

/// <summary>
/// 바이러스 적의 몸체: 피격 판정과 연출, 애니메이션 이벤트로 발동하는 공격.
/// </summary>
public class EnemyAnimController : MonoBehaviour
{
    const int FlashFrames = 10;
    const int FlashEndFrame = 3;      // 남은 프레임이 이 값일 때 원래 머티리얼로 돌아온다
    const int ContactDamageToEnemy = 10;
    const int ContactDamageToPlayer = 5;

    static readonly int PatternParam = Animator.StringToHash("Pattern");
    static readonly Color SparkPurple = new Color(204f / 255f, 110f / 255f, 204f / 255f);

    [SerializeField] EnemyBullet bulletPrefab;
    [FormerlySerializedAs("White_Material")]
    [SerializeField] Material flashMaterial; // 피격 시 하얗게 물들이는 머티리얼

    Transform tf;
    EnemyController enemy;
    Transform enemyTf;
    Animator animator;
    SpriteRenderer spriteRenderer;

    Material normalMaterial;
    Sprite defaultSprite;
    Vector3 defaultLocalPosition;
    Quaternion defaultLocalRotation;

    int flashDelay;
    bool knockback;
    Vector2 knockbackStep;

    void Awake()
    {
        tf = transform;
        enemy = GetComponentInParent<EnemyController>(true);
        enemyTf = enemy.transform;
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        // sharedMaterial을 써서 적마다 머티리얼이 복제되지 않게 한다(배칭 유지)
        normalMaterial = spriteRenderer.sharedMaterial;
        defaultSprite = spriteRenderer.sprite;
        defaultLocalPosition = tf.localPosition;
        defaultLocalRotation = tf.localRotation;
    }

    /// <summary>풀에서 재사용될 때 이전 상태(피격 플래시, 공격 자세)를 지운다.</summary>
    public void ResetState()
    {
        flashDelay = 0;
        knockback = false;
        spriteRenderer.sharedMaterial = normalMaterial;
        spriteRenderer.sprite = defaultSprite;
        tf.SetLocalPositionAndRotation(defaultLocalPosition, defaultLocalRotation);
    }

    void FixedUpdate()
    {
        if (flashDelay == 0)
        {
            knockback = false;
            return;
        }

        if (knockback)
        {
            enemy.Push(knockbackStep);
        }

        if (flashDelay == FlashEndFrame)
        {
            spriteRenderer.sharedMaterial = normalMaterial;
        }
        flashDelay--;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // 플레이어와 몸이 닿으면 서로 피해를 입는다
        if (other.CompareTag("Player_ani"))
        {
            TakeDamage(ContactDamageToEnemy, DamageType.Knockback, other.transform.position);
            PlayerHud.Instance.TakeDamage(ContactDamageToPlayer, tf.position);
        }
    }

    public void TakeDamage(int amount, DamageType type, Vector3 damagePosition)
    {
        if (enemy.IsReleased) return;

        // 체력이 0 이하인 상태에서 한 번 더 맞아야 죽는다(원래 동작 그대로)
        bool lethal = enemy.Hp <= 0;

        Vector2 position = tf.position;
        enemy.Hp -= amount;
        flashDelay = FlashFrames;
        spriteRenderer.sharedMaterial = flashMaterial; // 피격 시 하얗게 물들임

        FxSpawner fx = FxSpawner.Instance;
        switch (type)
        {
            case DamageType.Hit:
                fx.SpawnHitSparks(SparkPurple, 6, damagePosition, position); // 보랏빛
                fx.SpawnHitSparks(Color.red, 4, damagePosition, position);   // 빨강
                break;

            case DamageType.Knockback:
                fx.SpawnHitSparks(SparkPurple, 10, damagePosition, position);
                fx.SpawnHitSparks(Color.red, 10, damagePosition, position);

                // 맞은 지점의 반대쪽으로, 가까이서 맞을수록 세게 밀려난다
                knockback = true;
                float dx = damagePosition.x - position.x;
                float dy = damagePosition.y - position.y;
                knockbackStep = new Vector2(
                    Mathf.Sign(dx) * 0.05f / Mathf.Clamp(Mathf.Abs(dx), 0.4f, 2f),
                    Mathf.Sign(dy) * 0.05f / Mathf.Clamp(Mathf.Abs(dy), 0.4f, 2f));
                break;
        }

        if (lethal)
        {
            enemy.Die();
        }
    }

    // ---- 애니메이션 이벤트 (One_Degree_Attack1 / One_Degree_Attack2) ----

    // 바라보는 방향으로 중간 크기 탄환 한 개 발사
    public void Attack_one_1()
    {
        Vector3 position = enemyTf.position;
        Pool.Spawn(bulletPrefab, position, enemyTf.rotation).Launch(0.08f, 3);
        FxSpawner.Instance.SpawnEnemyMuzzle(position);
    }

    // 바라보는 방향으로 작은 탄환 세 갈래로 발사
    public void Attack_one_2()
    {
        Vector3 position = tf.position;
        float baseAngle = enemyTf.eulerAngles.z;

        for (int i = -1; i < 2; i++)
        {
            EnemyBullet bullet = Pool.Spawn(bulletPrefab, position, Quaternion.Euler(0f, 0f, baseAngle + 50 * i));
            bullet.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
            bullet.Launch(0.04f, 2);
        }
    }

    // 행동을 멈추고 각도를 원래대로 고정
    public void ward()
    {
        enemy.Ward();
    }

    public void Ani_End()
    {
        animator.SetInteger(PatternParam, 0);
        enemy.EndAttack();
    }
}
