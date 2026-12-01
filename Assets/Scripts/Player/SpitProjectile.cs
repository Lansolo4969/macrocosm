using UnityEngine;

/// <summary>
/// 플레이어가 뱉어낸 오브젝트. 빠르게 날아가 적과 벽에 당구공처럼 튕기며 피해를 준다.
/// 맞은 적은 밀려나고, 밀려난 적이 다른 적과 부딪히면 그쪽도 피해를 입는다(EnemyController.Shove).
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpitProjectile : MonoBehaviour
{
    const int MaxFrames = 150;          // 이 프레임이 지나면 터진다
    const int MaxHits = 6;              // 적을 이만큼 맞히면 터진다
    const float Restitution = 0.9f;     // 튕길 때 남는 속도 비율
    const float ShoveShare = 0.7f;      // 맞은 적에게 넘겨주는 속도 비율
    const float SpinPerFrame = 20f;
    const float TrailWidthPerRadius = 1.4f;

    static readonly Color Tint = new Color(0.55f, 1f, 1f, 1f); // 플레이어 편임을 알리는 색

    Transform tf;
    SpriteRenderer spriteRenderer;
    TrailRenderer trail;

    Vector2 velocity;
    float radius;
    int damage;
    int frames;
    int hits;

    void Awake()
    {
        tf = transform;
        spriteRenderer = GetComponent<SpriteRenderer>();
        trail = GetComponent<TrailRenderer>();
    }

    /// <summary>삼켰던 것의 모습으로 발사한다. velocity는 프레임당 이동량이다.</summary>
    public void Launch(Morsel morsel, Vector2 launchVelocity)
    {
        spriteRenderer.sprite = morsel.sprite;
        spriteRenderer.color = morsel.color * Tint;
        tf.localScale = morsel.scale;

        radius = morsel.radius;
        damage = morsel.damage;
        velocity = launchVelocity;

        if (trail != null)
        {
            trail.startWidth = radius * TrailWidthPerRadius;
        }
    }

    void FixedUpdate()
    {
        Vector2 position = (Vector2)tf.position + velocity;

        BounceOffWalls(ref position);
        BounceOffEnemies(ref position);

        tf.position = position;
        tf.Rotate(0f, 0f, SpinPerFrame);

        frames++;
        if (hits >= MaxHits || frames >= MaxFrames)
        {
            FxSpawner.Instance.SpawnBulletHit(position);
            Destroy(gameObject);
        }
    }

    void BounceOffWalls(ref Vector2 position)
    {
        float limitX = PlayField.HalfWidth - radius;
        float limitY = PlayField.HalfHeight - radius;

        if (position.x > limitX && velocity.x > 0f || position.x < -limitX && velocity.x < 0f)
        {
            position.x = Mathf.Clamp(position.x, -limitX, limitX);
            velocity.x = -velocity.x;
            velocity *= Restitution;
        }
        if (position.y > limitY && velocity.y > 0f || position.y < -limitY && velocity.y < 0f)
        {
            position.y = Mathf.Clamp(position.y, -limitY, limitY);
            velocity.y = -velocity.y;
            velocity *= Restitution;
        }
    }

    // 한 프레임에 한 마리만 맞힌다. 맞힌 적이 죽어 목록에서 빠질 수 있으므로 뒤에서부터 본다.
    void BounceOffEnemies(ref Vector2 position)
    {
        var enemies = EnemyController.Active;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyController enemy = enemies[i];
            Vector2 enemyPosition = enemy.Body.position;
            Vector2 offset = position - enemyPosition;
            float reach = radius + EnemyController.BodyRadius;
            float distance = offset.magnitude;
            if (distance >= reach) continue;

            Vector2 normal = distance > 0.0001f ? offset / distance : -velocity.normalized;
            float approach = -Vector2.Dot(velocity, normal);
            if (approach <= 0f) continue; // 이미 멀어지는 중

            Vector2 contact = enemyPosition + normal * EnemyController.BodyRadius;
            enemy.TakeImpact(damage, contact, -normal * (approach * ShoveShare));

            velocity = Vector2.Reflect(velocity, normal) * Restitution;
            position = enemyPosition + normal * reach;
            hits++;
            return;
        }
    }
}
