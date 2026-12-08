using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 탄환 정의(BulletDefinition)대로 움직이는 적 탄환. 모든 정의가 이 프리팹 하나를 같이 쓴다.
/// 이동, 유도, 벽 처리, 사라지는 조건, 사라질 때의 방출을 정의에서 읽는다.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class DefinedBullet : MonoBehaviour, IEatable
{
    const int MaxGeneration = 4;        // 방출이 방출을 부르는 깊이의 한계(서로를 방출하는 정의가 끝없이 불어나지 않게)
    const float SpriteForward = 90f;    // 그림은 아래쪽(-Y)이 앞이다
    const float PlayerRadius = 0.25f;
    const float ClearMargin = 0.1f;     // 플레이어 몸에서 이만큼 더 벗어나야 다시 맞을 수 있다

    static readonly List<(BulletDefinition bullet, Vector2 direction, float speedScale)> emitBuffer
        = new List<(BulletDefinition, Vector2, float)>(32);

    [SerializeField] SpriteRenderer body;
    [SerializeField] TrailRenderer trail;
    [SerializeField] Edible edible;

    Transform tf;
    Transform playerTf;
    CircleCollider2D hit;
    BulletDefinition definition;

    Vector2 direction;
    float speed;
    float side;          // 진행 방향의 왼쪽으로 미끄러지는 속도
    float extraTurn;     // 탄막 패턴이 얹은 휘어짐(도/프레임)
    int frame;
    int bouncesLeft;
    int generation;
    bool ended;
    bool insidePlayer;   // 플레이어에 맞아 터진 자리에서 태어났다: 몸 밖으로 나갈 때까지는 맞지 않는다

    /// <summary>정의대로 탄환 하나를 쏜다. direction은 날아갈 방향이다.</summary>
    public static DefinedBullet Spawn(BulletDefinition definition, Vector2 position, Vector2 direction)
    {
        return Spawn(definition, position, direction, BulletTuning.Default, 0);
    }

    /// <summary>조정값(속도·크기 배율, 휘어짐 등)을 얹어 쏜다.</summary>
    public static DefinedBullet Spawn(BulletDefinition definition, Vector2 position, Vector2 direction, BulletTuning tuning, int generation = 0)
    {
        DefinedBullet bullet = Instantiate(definition.prefab, position, Quaternion.identity, RuntimeGroup.Bullets);
        bullet.Launch(definition, direction, tuning, generation);
        return bullet;
    }

    void Awake()
    {
        tf = transform;
        hit = GetComponent<CircleCollider2D>();
    }

    void Launch(BulletDefinition bulletDefinition, Vector2 launchDirection, BulletTuning tuning, int bulletGeneration)
    {
        float size = bulletDefinition.scale * tuning.sizeScale;
        extraTurn = tuning.turnPerFrame;
        side = bulletDefinition.sideSpeed + tuning.sideSpeed;

        definition = bulletDefinition;
        generation = bulletGeneration;
        direction = launchDirection.sqrMagnitude > 0.000001f ? launchDirection.normalized : Vector2.down;
        speed = definition.speed * tuning.speedScale;
        bouncesLeft = definition.wallBounces;
        playerTf = PlayerController.Instance.transform;

        body.sprite = definition.sprite;
        body.color = definition.color;
        tf.localScale = new Vector3(size, size, 1f);
        hit.radius = definition.hitRadius / Mathf.Max(definition.scale, 0.0001f); // 크기 배율은 판정에도 그대로 곱해진다

        ApplyTrail(size);

        edible.Configure(definition.mass, definition.edible);
        FaceDirection();
    }

    // 궤적: 길이, 굵기, 색, 머티리얼을 정의에서 가져온다
    void ApplyTrail(float size)
    {
        trail.Clear();
        trail.enabled = definition.trail;
        if (!definition.trail) return;

        trail.time = definition.trailTime;
        trail.widthMultiplier = 1f;
        trail.widthCurve = AnimationCurve.Linear(0f, definition.trailStartWidth * size, 1f, definition.trailEndWidth * size);

        Gradient source = definition.trailGradient;
        if (source == null || !definition.trailTint)
        {
            trail.colorGradient = source ?? new Gradient();
        }
        else
        {
            // 색 키마다 탄환 색을 곱하고, 투명도에도 탄환 색의 투명도를 곱한다
            GradientColorKey[] colors = source.colorKeys;
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i].color *= definition.color;
            }
            GradientAlphaKey[] alphas = source.alphaKeys;
            for (int i = 0; i < alphas.Length; i++)
            {
                alphas[i].alpha *= definition.color.a;
            }
            var tinted = new Gradient { mode = source.mode };
            tinted.SetKeys(colors, alphas);
            trail.colorGradient = tinted;
        }

        if (definition.trailMaterial != null)
        {
            trail.sharedMaterial = definition.trailMaterial;
        }
    }

    // 날아가는 동안 정해진 간격으로 다른 탄환을 내보낸다
    void EmitWhileMoving(Vector2 position)
    {
        if (generation >= MaxGeneration) return;

        emitBuffer.Clear();
        definition.CollectMovingEmissions(frame, direction, position, playerTf.position, emitBuffer);
        for (int i = 0; i < emitBuffer.Count; i++)
        {
            var emission = emitBuffer[i];
            if (emission.bullet.prefab == null) continue;
            Spawn(emission.bullet, position, emission.direction, BulletTuning.Speed(emission.speedScale), generation + 1);
        }
    }

    void FixedUpdate()
    {
        if (ended) return;

        Vector2 position = tf.position;
        if (insidePlayer)
        {
            float clear = definition.hitRadius * tf.localScale.x / Mathf.Max(definition.scale, 0.0001f) + PlayerRadius + ClearMargin;
            if (((Vector2)playerTf.position - position).sqrMagnitude > clear * clear)
            {
                insidePlayer = false;
            }
        }
        definition.Steer(ref direction, ref speed, ref side, frame, position, playerTf.position, extraTurn);
        position += BulletDefinition.Velocity(direction, speed, side);

        if (definition.wall != BulletWall.PassThrough && TouchWall(ref position))
        {
            if (definition.wall == BulletWall.Vanish || bouncesLeft <= 0)
            {
                tf.position = position;
                End(BulletEnd.Wall);
                return;
            }
            bouncesLeft--;
        }

        tf.position = position;
        if (definition.faceDirection)
        {
            FaceDirection();
        }
        else if (definition.spinPerFrame != 0f)
        {
            tf.Rotate(0f, 0f, definition.spinPerFrame);
        }

        EmitWhileMoving(position);
        frame++;
        if (definition.lifetimeFrames > 0 && frame >= definition.lifetimeFrames)
        {
            End(BulletEnd.Lifetime);
        }
        else if (definition.despawnWhenStopped && speed <= 0f)
        {
            End(BulletEnd.Stopped);
        }
        else if (definition.despawnOutside && IsOutside(position))
        {
            End(BulletEnd.Outside);
        }
    }

    void FaceDirection()
    {
        if (!definition.faceDirection) return;
        tf.rotation = Quaternion.AngleAxis(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + SpriteForward, Vector3.forward);
    }

    // 화면 가장자리에 닿았으면 안쪽으로 되돌리고 방향을 뒤집는다
    bool TouchWall(ref Vector2 position)
    {
        float limitX = PlayField.HalfWidth - definition.hitRadius;
        float limitY = PlayField.HalfHeight - definition.hitRadius;
        bool touched = false;

        if (position.x > limitX && direction.x > 0f || position.x < -limitX && direction.x < 0f)
        {
            position.x = Mathf.Clamp(position.x, -limitX, limitX);
            direction.x = -direction.x;
            touched = true;
        }
        if (position.y > limitY && direction.y > 0f || position.y < -limitY && direction.y < 0f)
        {
            position.y = Mathf.Clamp(position.y, -limitY, limitY);
            direction.y = -direction.y;
            touched = true;
        }
        return touched;
    }

    bool IsOutside(Vector2 position)
    {
        return Mathf.Abs(position.x) > PlayField.HalfWidth + definition.outsideMargin
            || Mathf.Abs(position.y) > PlayField.HalfHeight + definition.outsideMargin;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (ended || insidePlayer || !other.CompareTag("Player_ani")) return;

        PlayerHud.Instance.TakeDamage(definition.damage, tf.position);
        if (definition.despawnOnHit)
        {
            End(BulletEnd.HitPlayer);
        }
    }

    // 삼켜졌을 때(IEatable)
    public void OnEaten(ref Morsel morsel)
    {
        End(BulletEnd.Eaten);
    }

    // 사라진다. 정의에 따라 이펙트를 내고 다른 탄환들을 방출한다.
    void End(BulletEnd reason)
    {
        if (ended) return;
        ended = true;
        hit.enabled = false;

        Vector2 position = tf.position;
        if (definition.ShowsEffect(reason))
        {
            GameObject effect = Instantiate(definition.endEffect, position, Quaternion.identity, RuntimeGroup.Effects);
            FxTint.Apply(effect, definition.endEffectTintMode, definition.endEffectTint);
        }

        if (generation < MaxGeneration)
        {
            emitBuffer.Clear();
            definition.CollectEmissions(reason, direction, position, playerTf.position, emitBuffer);
            for (int i = 0; i < emitBuffer.Count; i++)
            {
                var emission = emitBuffer[i];
                if (emission.bullet.prefab == null) continue;
                DefinedBullet child = Spawn(emission.bullet, position, emission.direction, BulletTuning.Speed(emission.speedScale), generation + 1);
                // 플레이어 몸 안에서 태어난 탄환이 곧바로 다시 맞아 사라지지 않게 한다
                child.insidePlayer = reason == BulletEnd.HitPlayer;
            }
        }

        Destroy(gameObject);
    }
}
