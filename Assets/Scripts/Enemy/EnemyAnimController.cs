using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Serialization;

/// <summary>피해 종류.</summary>
public enum DamageType
{
    Hit = 0,        // 탄환: 불꽃만 튄다
    Knockback = 1,  // 몸통 박치기: 불꽃이 더 많고 밀려난다
    Impact = 2,     // 뱉은 오브젝트나 다른 적과 충돌: 불꽃이 많다. 밀려나는 건 EnemyController.Shove가 맡는다
}

/// <summary>
/// 바이러스 적의 몸체: 피격 판정과 연출, 애니메이션 이벤트로 발동하는 공격.
/// </summary>
public class EnemyAnimController : MonoBehaviour
{
    const int FlashFrames = 10;
    const int FlashEndFrame = 3;      // 남은 프레임이 이 값일 때 원래 머티리얼로 돌아온다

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

    // 적 정의가 고른 애니메이션을 애니메이터의 상태와 상관없이 바로 재생하는 데 쓴다
    PlayableGraph clipGraph;
    AnimationClip playingClip;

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
    }

    /// <summary>적의 몸 색을 정한다.</summary>
    public void SetColor(Color color)
    {
        spriteRenderer.color = color;
    }

    /// <summary>
    /// 애니메이션 하나를 처음부터 재생한다(적 정의대로 움직이는 적).
    /// 클립에 들어 있는 예전 공격 이벤트는 정의된 적에서는 아무 일도 하지 않는다.
    /// </summary>
    public void PlayClip(AnimationClip clip)
    {
        playingClip = clip;
        if (clipGraph.IsValid())
        {
            clipGraph.Destroy();
        }
        if (clip != null && isActiveAndEnabled)
        {
            AnimationPlayableUtilities.PlayClip(animator, clip, out clipGraph);
        }
    }

    /// <summary>애니메이터 컨트롤러로 재생하는 적: 직접 재생을 멈추고 Pattern 값을 넘긴다(0 = 평소).</summary>
    public void SetPattern(int pattern)
    {
        playingClip = null;
        if (clipGraph.IsValid())
        {
            clipGraph.Destroy();
        }
        animator.SetInteger(PatternParam, pattern);
        // 공격 상태로 넘어가면 바로 0으로 되돌린다(공격이 끝나 평소로 돌아왔을 때 다시 공격으로 들어가지 않게)
        pendingPattern = pattern;
        pendingFromState = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
    }

    int pendingPattern;
    int pendingFromState;

    void Update()
    {
        if (pendingPattern == 0 || animator.runtimeAnimatorController == null) return;
        if (animator.IsInTransition(0) || animator.GetCurrentAnimatorStateInfo(0).fullPathHash != pendingFromState)
        {
            animator.SetInteger(PatternParam, 0);
            pendingPattern = 0;
        }
    }

    /// <summary>
    /// 애니메이션과 피격 연출을 처음 상태로 되돌린다(삼켜질 때와 뱉어져 다시 나올 때).
    /// 애니메이터는 기본 상태(평소)에서 다시 시작하고 Pattern은 0이 된다.
    /// </summary>
    public void ResetAnimation()
    {
        playingClip = null;
        if (clipGraph.IsValid())
        {
            clipGraph.Destroy();
        }
        pendingPattern = 0;
        flashDelay = 0;
        knockback = false;
        spriteRenderer.sharedMaterial = normalMaterial;
        if (animator.runtimeAnimatorController != null && animator.isActiveAndEnabled)
        {
            animator.Rebind();
            animator.SetInteger(PatternParam, 0);
            animator.Update(0f);
        }
    }

    void OnDestroy()
    {
        if (clipGraph.IsValid())
        {
            clipGraph.Destroy();
        }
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
            TakeDamage(enemy.ContactSelfDamage, DamageType.Knockback, other.transform.position);
            PlayerHud.Instance.TakeDamage(enemy.ContactDamage, tf.position);
        }
    }

    public void TakeDamage(int amount, DamageType type, Vector3 damagePosition)
    {
        if (enemy.IsDead || enemy.Invincible) return;

        Vector2 position = tf.position;
        enemy.Hp -= amount;
        bool lethal = enemy.Hp <= 0; // 체력이 바닥난 그 타격에 죽는다
        flashDelay = FlashFrames;
        spriteRenderer.sharedMaterial = flashMaterial; // 피격 시 하얗게 물들임

        FxSpawner fx = FxSpawner.Instance;
        fx.SpawnDamageNumber(damagePosition, amount);
        switch (type)
        {
            case DamageType.Hit:
                fx.SpawnHitSparks(SparkPurple, 6, damagePosition, position); // 보랏빛
                fx.SpawnHitSparks(Color.red, 4, damagePosition, position);   // 빨강
                break;

            case DamageType.Impact:
                fx.SpawnHitSparks(SparkPurple, 10, damagePosition, position);
                fx.SpawnHitSparks(Color.red, 10, damagePosition, position);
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
        if (enemy.IsDefined) return; // 정의된 적은 탄막 패턴으로 쏜다

        Vector3 position = enemyTf.position;
        if (!PlayField.Contains(position)) return; // 화면 밖에서 쏜 탄은 취소
        Instantiate(bulletPrefab, position, enemyTf.rotation, RuntimeGroup.Bullets).Launch(0.08f, 3);
        FxSpawner.Instance.SpawnEnemyMuzzle(position);
    }

    // 바라보는 방향으로 작은 탄환 세 갈래로 발사
    public void Attack_one_2()
    {
        if (enemy.IsDefined) return;

        Vector3 position = tf.position;
        if (!PlayField.Contains(position)) return; // 화면 밖에서 쏜 탄은 취소
        float baseAngle = enemyTf.eulerAngles.z;

        for (int i = -1; i < 2; i++)
        {
            EnemyBullet bullet = Instantiate(bulletPrefab, position, Quaternion.Euler(0f, 0f, baseAngle + 50 * i), RuntimeGroup.Bullets);
            bullet.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
            bullet.Launch(0.04f, 2);
        }
    }

    // 행동을 멈추고 각도를 원래대로 고정
    public void ward()
    {
        if (enemy.IsDefined) return;

        enemy.Ward();
    }

    // 정의된 적의 애니메이션 이벤트: 시점 표시용(실제 발사·끝내기는 적 정의가 이 이벤트 시간을 읽어 맞춘다)
    public void Attack() { }
    public void Fire() { }

    public void Ani_End()
    {
        if (enemy.IsDefined) return;

        animator.SetInteger(PatternParam, 0);
        enemy.EndAttack();
    }
}
