using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어가 뱉어낸 덩어리. 삼켰던 것이 전부 하나로 뭉쳐 날아가다가,
/// 처음 적에게 부딪히는 순간 크게 터지면서 낱개로 갈라져 각자 날아간다.
/// 속도는 1~5단계다. 적을 맞히면 (자기 질량 + 적의 질량) × 속도만큼 피해를 주고(Impact),
/// 벽에 튕길 때마다 속도를 1 잃어 0이 되면 멈춘다.
/// 삼켜졌던 적은 죽은 게 아니다: 부딪힐 때마다 자신도 피해를 입고(적과는 질량의 합 × 속도, 벽과는 자기 질량 × 속도),
/// 멈췄을 때 체력이 남아 있으면 그 자리에서 다시 활동한다.
/// 맞은 적은 밀려나고, 밀려난 적이 다른 적과 부딪히면 그쪽도 피해를 입는다(EnemyController.UpdateShove).
/// </summary>
[RequireComponent(typeof(MorselCluster))]
public class SpitProjectile : MonoBehaviour
{
    const int MaxFrames = 200;          // 이 프레임이 지나면 터진다
    const int MaxHits = 6;              // 적을 이만큼 맞히면 터진다
    const float ShoveShare = 0.7f;      // 맞은 적에게 넘겨주는 속도 비율
    const float SpinPerFrame = 20f;
    const float TrailWidthPerRadius = 1.4f;
    const float BurstSpread = 150f;     // 갈라진 조각들이 퍼지는 부채꼴 각도

    // 터지며 갈라지는 순간의 시간 늦춤
    const int BurstStopFrames = 5;
    const float BurstTimeScale = 0.25f;

    // 화면 흔들림 폭(월드 유닛): 속도 1 → 5
    const float ShakeMin = 0.03f;
    const float ShakeMax = 0.16f;
    const float WallShakeShare = 0.5f;  // 벽에 튕길 때는 적을 맞힐 때보다 약하게
    const float BurstShakeBonus = 2f;   // 터지며 갈라지는 순간은 더 크게

    static readonly Color Tint = new Color(0.55f, 1f, 1f, 1f); // 플레이어 편임을 알리는 색

    readonly List<Morsel> morsels = new List<Morsel>(8);

    Transform tf;
    MorselCluster cluster;
    TrailRenderer trail;
    SpitProjectile prefab;   // 갈라질 때 조각을 만드는 데 쓴다

    Vector2 direction;
    float radius;
    int speed;               // 1~5단계. 프레임당 이동량은 speed × Impact.UnitsPerSpeed
    int mass;                // 뭉친 것들의 질량의 합
    int frames;
    int hits;

    void Awake()
    {
        tf = transform;
        cluster = GetComponent<MorselCluster>();
        trail = GetComponent<TrailRenderer>();
    }

    /// <summary>삼켰던 것 전부를 한 덩어리로 발사한다. launchSpeed는 1~5단계다.</summary>
    public void Launch(IReadOnlyList<Morsel> contents, Vector2 launchDirection, int launchSpeed, SpitProjectile source)
    {
        morsels.Clear();
        morsels.AddRange(contents);
        prefab = source;
        direction = launchDirection.normalized;
        speed = Mathf.Clamp(launchSpeed, Impact.MinSpeed, Impact.MaxSpeed);
        for (int i = 0; i < morsels.Count; i++)
        {
            if (morsels[i].captive != null) morsels[i].captive.OnLaunched(); // 기절한 채 날아가는 상태
        }

        Refresh();
    }

    void FixedUpdate()
    {
        Vector2 position = (Vector2)tf.position + direction * (speed * Impact.UnitsPerSpeed);

        BounceOffWalls(ref position);
        bool hitEnemy = speed > 0 && morsels.Count > 0 && BounceOffEnemies(ref position);

        tf.position = position;
        tf.Rotate(0f, 0f, SpinPerFrame);

        if (hitEnemy && morsels.Count > 1)
        {
            Burst(position);
            return;
        }

        frames++;
        if (morsels.Count == 0 || speed <= 0 || hits >= MaxHits || frames >= MaxFrames)
        {
            Finish(position);
        }
    }

    // 멈췄을 때: 살아남은 적은 그 자리에서 다시 활동하고, 나머지(적 탄환)는 터져 사라진다
    void Finish(Vector2 position)
    {
        bool popped = morsels.Count == 0;
        for (int i = 0; i < morsels.Count; i++)
        {
            EnemyController captive = morsels[i].captive;
            if (captive != null)
            {
                captive.ReleaseAt(PlayField.Clamp(position, EnemyController.BodyRadius));
            }
            else
            {
                popped = true;
            }
        }

        if (popped)
        {
            FxSpawner.Instance.SpawnBulletHit(position);
        }
        Destroy(gameObject);
    }

    // 부딪힌 충격으로 안에 든 적들이 피해를 입는다. otherMass는 부딪힌 상대의 질량(벽은 0).
    // 체력이 바닥난 적은 그 자리에서 죽어 덩어리에서 빠진다.
    void DamageContents(int otherMass, Vector2 position)
    {
        FxSpawner fx = FxSpawner.Instance;
        bool changed = false;

        for (int i = morsels.Count - 1; i >= 0; i--)
        {
            EnemyController captive = morsels[i].captive;
            if (captive == null) continue;

            int damage = Impact.Damage(morsels[i].mass, otherMass, speed);
            captive.Hp -= damage;
            fx.SpawnDamageNumber(position, damage);

            if (captive.Hp <= 0)
            {
                captive.KillCaptive(position);
                fx.SpawnBulletHit(position);
                morsels.RemoveAt(i);
                changed = true;
            }
        }

        if (changed && morsels.Count > 0)
        {
            Refresh();
        }
    }

    // 덩어리의 모습, 크기, 질량을 지금 든 것에 맞춘다
    void Refresh()
    {
        cluster.Show(morsels, Tint);
        radius = cluster.Radius;

        mass = 0;
        for (int i = 0; i < morsels.Count; i++)
        {
            mass += morsels[i].mass;
        }

        if (trail != null)
        {
            trail.startWidth = radius * TrailWidthPerRadius;
        }
    }

    // 뭉쳐 있던 것들이 크게 터지며 낱개로 갈라진다: 튕겨 나가는 방향을 중심으로 부채꼴로 퍼진다
    void Burst(Vector2 position)
    {
        float baseAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        int count = morsels.Count;
        var single = new List<Morsel>(1) { default };

        for (int i = 0; i < count; i++)
        {
            float angle = (baseAngle + BurstSpread * (i / (count - 1f) - 0.5f)) * Mathf.Deg2Rad;

            single[0] = morsels[i];
            SpitProjectile piece = Instantiate(prefab, position, Quaternion.identity, RuntimeGroup.Bullets);
            piece.Launch(single, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), speed, prefab);
        }

        FxSpawner fx = FxSpawner.Instance;
        fx.SpawnBurstImpact(position);
        fx.SpawnBulletHit(position);

        PlayerHud hud = PlayerHud.Instance;
        hud.Shake(ShakeStrength() * BurstShakeBonus);
        hud.HitStop(BurstStopFrames, BurstTimeScale);

        Destroy(gameObject);
    }

    float ShakeStrength()
    {
        return Mathf.Lerp(ShakeMin, ShakeMax, Mathf.InverseLerp(Impact.MinSpeed, Impact.MaxSpeed, speed));
    }

    // 벽에 튕길 때마다 속도를 1 잃는다(한 프레임에 모서리의 두 벽에 닿아도 한 번으로 친다)
    void BounceOffWalls(ref Vector2 position)
    {
        float limitX = PlayField.HalfWidth - radius;
        float limitY = PlayField.HalfHeight - radius;
        bool bounced = false;

        if (position.x > limitX && direction.x > 0f || position.x < -limitX && direction.x < 0f)
        {
            position.x = Mathf.Clamp(position.x, -limitX, limitX);
            direction.x = -direction.x;
            bounced = true;
        }
        if (position.y > limitY && direction.y > 0f || position.y < -limitY && direction.y < 0f)
        {
            position.y = Mathf.Clamp(position.y, -limitY, limitY);
            direction.y = -direction.y;
            bounced = true;
        }

        if (bounced)
        {
            PlayerHud.Instance.Shake(ShakeStrength() * WallShakeShare);
            DamageContents(0, position);
            speed--;
        }
    }

    // 한 프레임에 한 마리만 맞힌다. 맞힌 적이 죽어 목록에서 빠질 수 있으므로 뒤에서부터 본다.
    bool BounceOffEnemies(ref Vector2 position)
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

            Vector2 normal = distance > 0.0001f ? offset / distance : -direction;
            float approach = -Vector2.Dot(direction, normal) * speed * Impact.UnitsPerSpeed;
            if (approach <= 0f) continue; // 이미 멀어지는 중

            Vector2 contact = enemyPosition + normal * EnemyController.BodyRadius;
            int damage = Impact.Damage(mass, enemy.Mass, speed);
            enemy.TakeImpact(damage, contact, -normal * (approach * ShoveShare));
            DamageContents(enemy.Mass, contact);

            direction = Vector2.Reflect(direction, normal);
            position = enemyPosition + normal * reach;
            hits++;
            PlayerHud.Instance.Shake(ShakeStrength());
            return true;
        }
        return false;
    }
}
