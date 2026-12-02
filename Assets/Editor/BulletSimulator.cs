using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 에디터 안에서 탄환을 실제로 날려 보는 시뮬레이터. 탄환 제작 툴과 적 에디터의 미리보기가 같이 쓴다.
/// 게임(DefinedBullet, PatternEmitter)과 같은 순서, 같은 계산으로 1/50초씩 진행한다.
/// 판은 게임 화면과 같은 크기(가로 5.625, 세로 10 유닛)이고, 가운데가 (0, 0)이다.
/// </summary>
public class BulletSimulator
{
    public const float FieldHalfWidth = 2.8125f;
    public const float FieldHalfHeight = 5f;
    public const float PlayerRadius = 0.25f;
    public const float SimStep = 0.02f;   // 게임의 FixedUpdate 한 번
    public const int MaxGeneration = 4;

    const int MaxBullets = 600;
    const int EffectFrames = 14;          // 이펙트 자리 표시가 남는 프레임
    const int HitFlashFrames = 8;
    const int PathMaxFrames = 900;        // 예상 궤적 선을 따라가는 최대 프레임

    public struct Bullet
    {
        public BulletDefinition definition;
        public Vector2 position;
        public Vector2 direction;
        public float speed;
        public float side;
        public float extraTurn;
        public float size;
        public float spin;
        public int frame;
        public int bounces;
        public int generation;
        public bool insidePlayer;   // 플레이어에 맞아 터진 자리에서 태어났다: 몸 밖으로 나갈 때까지는 맞지 않는다
    }

    // 쏘는 중인 탄막 패턴 하나
    struct Emitter
    {
        public BulletPattern pattern;
        public Vector2 origin;
        public Vector2 aimAtStart;
        public int frame;
    }

    readonly List<Bullet> bullets = new List<Bullet>();
    readonly List<Emitter> emitters = new List<Emitter>();
    readonly List<(Vector2 position, int frame)> effects = new List<(Vector2, int)>();
    readonly List<(BulletDefinition bullet, Vector2 direction, float speedScale)> emitted
        = new List<(BulletDefinition, Vector2, float)>();
    readonly List<PatternShot> shots = new List<PatternShot>();
    int hitFlash;

    /// <summary>플레이어의 위치. 유도와 명중 판정의 대상이다.</summary>
    public Vector2 Target = new Vector2(0.8f, -3f);

    public int BulletCount => bullets.Count;
    /// <summary>탄환도 없고 쏘는 중인 패턴도 없는지.</summary>
    public bool Idle => bullets.Count == 0 && emitters.Count == 0;
    public bool PlayerHit => hitFlash > 0;

    public void Clear()
    {
        bullets.Clear();
        emitters.Clear();
        effects.Clear();
        hitFlash = 0;
    }

    public void Fire(BulletDefinition definition, Vector2 position, Vector2 direction, BulletTuning tuning)
    {
        if (definition == null || bullets.Count >= MaxBullets) return;
        bullets.Add(NewBullet(definition, position, direction, tuning, 0));
    }

    /// <summary>origin에서 패턴을 쏘기 시작한다. 패턴의 시간표대로 프레임마다 탄환이 나간다.</summary>
    public void Fire(BulletPattern pattern, Vector2 origin)
    {
        if (pattern == null) return;
        emitters.Add(new Emitter { pattern = pattern, origin = origin, aimAtStart = Target - origin });
    }

    /// <summary>쏘는 중인 패턴들의 발사 위치를 옮긴다(움직이는 적을 따라가게 할 때).</summary>
    public void MoveEmitters(Vector2 origin)
    {
        for (int i = 0; i < emitters.Count; i++)
        {
            Emitter emitter = emitters[i];
            emitter.origin = origin;
            emitters[i] = emitter;
        }
    }

    /// <summary>한 프레임 진행한다.</summary>
    public void Step()
    {
        if (hitFlash > 0) hitFlash--;
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            var effect = effects[i];
            effect.frame++;
            if (effect.frame >= EffectFrames) effects.RemoveAt(i);
            else effects[i] = effect;
        }

        for (int i = emitters.Count - 1; i >= 0; i--)
        {
            Emitter emitter = emitters[i];
            shots.Clear();
            emitter.pattern.CollectShots(emitter.frame, emitter.origin, Target, emitter.aimAtStart, shots);
            foreach (PatternShot shot in shots)
            {
                Fire(shot.bullet, shot.position, shot.direction, shot.tuning);
            }

            emitter.frame++;
            if (emitter.frame > emitter.pattern.LastFrame) emitters.RemoveAt(i);
            else emitters[i] = emitter;
        }

        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            Bullet bullet = bullets[i];
            BulletEnd end = StepBullet(ref bullet, true);
            if (end == BulletEnd.None)
            {
                bullets[i] = bullet;
                continue;
            }

            bullets.RemoveAt(i);
            if (bullet.definition.ShowsEffect(end)) effects.Add((bullet.position, 0));
            if (bullet.generation >= MaxGeneration) continue;

            emitted.Clear();
            bullet.definition.CollectEmissions(end, bullet.direction, bullet.position, Target, emitted);
            foreach (var emission in emitted)
            {
                if (bullets.Count >= MaxBullets) break;
                Bullet child = NewBullet(emission.bullet, bullet.position, emission.direction, BulletTuning.Speed(emission.speedScale), bullet.generation + 1);
                child.insidePlayer = end == BulletEnd.HitPlayer;
                bullets.Add(child);
            }
        }
    }

    static Bullet NewBullet(BulletDefinition definition, Vector2 position, Vector2 direction, BulletTuning tuning, int generation)
    {
        return new Bullet
        {
            definition = definition,
            position = position,
            direction = direction.sqrMagnitude > 0.000001f ? direction.normalized : Vector2.down,
            speed = definition.speed * tuning.speedScale,
            side = definition.sideSpeed + tuning.sideSpeed,
            extraTurn = tuning.turnPerFrame,
            size = definition.scale * tuning.sizeScale,
            bounces = definition.wallBounces,
            generation = generation,
        };
    }

    // 탄환 하나를 한 프레임 진행한다. 사라졌으면 그 까닭을 돌려준다.
    BulletEnd StepBullet(ref Bullet bullet, bool hitsPlayer)
    {
        BulletDefinition definition = bullet.definition;
        definition.Steer(ref bullet.direction, ref bullet.speed, ref bullet.side, bullet.frame, bullet.position, Target, bullet.extraTurn);
        bullet.position += BulletDefinition.Velocity(bullet.direction, bullet.speed, bullet.side);
        bullet.spin += definition.spinPerFrame;

        if (definition.wall != BulletWall.PassThrough)
        {
            float limitX = FieldHalfWidth - definition.hitRadius;
            float limitY = FieldHalfHeight - definition.hitRadius;
            bool touched = false;
            if (bullet.position.x > limitX && bullet.direction.x > 0f || bullet.position.x < -limitX && bullet.direction.x < 0f)
            {
                bullet.position.x = Mathf.Clamp(bullet.position.x, -limitX, limitX);
                bullet.direction.x = -bullet.direction.x;
                touched = true;
            }
            if (bullet.position.y > limitY && bullet.direction.y > 0f || bullet.position.y < -limitY && bullet.direction.y < 0f)
            {
                bullet.position.y = Mathf.Clamp(bullet.position.y, -limitY, limitY);
                bullet.direction.y = -bullet.direction.y;
                touched = true;
            }
            if (touched)
            {
                if (definition.wall == BulletWall.Vanish || bullet.bounces <= 0) return BulletEnd.Wall;
                bullet.bounces--;
            }
        }

        bullet.frame++;
        float playerDistance = Vector2.Distance(bullet.position, Target);
        if (bullet.insidePlayer && playerDistance > definition.hitRadius + PlayerRadius + 0.1f)
        {
            bullet.insidePlayer = false;
        }
        if (hitsPlayer && !bullet.insidePlayer && playerDistance < definition.hitRadius + PlayerRadius)
        {
            hitFlash = HitFlashFrames;
            if (definition.despawnOnHit) return BulletEnd.HitPlayer;
        }
        if (definition.lifetimeFrames > 0 && bullet.frame >= definition.lifetimeFrames) return BulletEnd.Lifetime;
        if (definition.despawnWhenStopped && bullet.speed <= 0f) return BulletEnd.Stopped;
        if (definition.despawnOutside
            && (Mathf.Abs(bullet.position.x) > FieldHalfWidth + definition.outsideMargin
                || Mathf.Abs(bullet.position.y) > FieldHalfHeight + definition.outsideMargin))
        {
            return BulletEnd.Outside;
        }
        return BulletEnd.None;
    }

    // ---- 그리기(판의 왼쪽 위가 (0,0)인 rect 안에 그린다: GUI.BeginClip 안에서 부른다) ----

    public static Vector2 ToPreview(Rect rect, Vector2 world)
    {
        return new Vector2(
            Mathf.InverseLerp(-FieldHalfWidth, FieldHalfWidth, world.x) * rect.width,
            Mathf.InverseLerp(FieldHalfHeight, -FieldHalfHeight, world.y) * rect.height);
    }

    /// <summary>판 위의 마우스 위치(rect 기준이 아닌 GUI 좌표)를 월드 좌표로 바꾼다.</summary>
    public static Vector2 ToWorld(Rect rect, Vector2 mouse)
    {
        return new Vector2(
            Mathf.Lerp(-FieldHalfWidth, FieldHalfWidth, (mouse.x - rect.x) / rect.width),
            Mathf.Lerp(FieldHalfHeight, -FieldHalfHeight, (mouse.y - rect.y) / rect.height));
    }

    public static float PixelsPerUnit(Rect rect)
    {
        return rect.width / (FieldHalfWidth * 2f);
    }

    public static void DrawDot(Rect rect, Vector2 world, Color color, float size)
    {
        Vector2 p = ToPreview(rect, world);
        EditorGUI.DrawRect(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), color);
    }

    /// <summary>스프라이트를 월드 좌표와 크기 그대로 판 위에 그린다. angle은 시계 반대 방향 회전(도).</summary>
    public static void DrawSprite(Rect rect, Sprite sprite, Vector2 world, float scale, float angle, Color color)
    {
        // 돌려 그리는 그림은 판 밖으로 삐져나와도 잘리지 않으므로, 판을 벗어난 것은 그리지 않는다
        Vector2 p = ToPreview(rect, world);
        if (!rect.Contains(p)) return;

        Vector2 size = (Vector2)sprite.bounds.size * (scale * PixelsPerUnit(rect));
        var area = new Rect(p.x - size.x * 0.5f, p.y - size.y * 0.5f, size.x, size.y);

        Rect tr = sprite.textureRect;
        Texture2D texture = sprite.texture;
        var uv = new Rect(tr.x / texture.width, tr.y / texture.height, tr.width / texture.width, tr.height / texture.height);

        Matrix4x4 matrix = GUI.matrix;
        Color old = GUI.color;
        GUIUtility.RotateAroundPivot(-angle, p); // GUI는 y가 아래로 자라므로 부호가 반대다
        GUI.color = color;
        GUI.DrawTextureWithTexCoords(area, texture, uv);
        GUI.color = old;
        GUI.matrix = matrix;
    }

    /// <summary>플레이어: 실제 크기(지름 0.5)의 원. 맞으면 잠깐 붉어진다.</summary>
    public void DrawPlayer(Rect rect)
    {
        Handles.color = hitFlash > 0 ? new Color(1f, 0.25f, 0.2f, 1f) : new Color(0.3f, 1f, 1f, 1f);
        Handles.DrawSolidDisc(ToPreview(rect, Target), Vector3.forward, PlayerRadius * PixelsPerUnit(rect));
    }

    /// <summary>날아가는 탄환들과 이펙트 자리를 그린다.</summary>
    public void DrawBullets(Rect rect)
    {
        for (int i = 0; i < bullets.Count; i++)
        {
            Bullet bullet = bullets[i];
            BulletDefinition definition = bullet.definition;
            if (definition.sprite == null)
            {
                if (rect.Contains(ToPreview(rect, bullet.position)))
                {
                    DrawDot(rect, bullet.position, definition.color, Mathf.Max(3f, definition.hitRadius * 2f * PixelsPerUnit(rect)));
                }
                continue;
            }

            // 그림은 아래쪽이 앞이다
            float angle = definition.faceDirection
                ? Mathf.Atan2(bullet.direction.y, bullet.direction.x) * Mathf.Rad2Deg + 90f
                : bullet.spin;
            DrawSprite(rect, definition.sprite, bullet.position, bullet.size, angle, definition.color);
        }

        for (int i = 0; i < effects.Count; i++)
        {
            // 이펙트가 나는 자리: 번지며 흐려지는 고리
            float t = effects[i].frame / (float)EffectFrames;
            Handles.color = new Color(1f, 0.9f, 0.3f, 1f - t);
            Handles.DrawWireDisc(ToPreview(rect, effects[i].position), Vector3.forward, Mathf.Lerp(4f, 22f, t));
        }
    }

    /// <summary>예상 궤적: 한 발의 일생을 끝까지 따라가며 선으로 긋고, 사라질 때의 방출도 이어서 긋는다.</summary>
    public void DrawPath(Rect rect, BulletDefinition definition, Vector2 position, Vector2 direction)
    {
        int budget = 300;
        DrawPath(rect, NewBullet(definition, position, direction, BulletTuning.Default, 0), ref budget);
    }

    void DrawPath(Rect rect, Bullet bullet, ref int budget)
    {
        if (budget <= 0 || bullet.definition == null) return;
        budget--;

        int savedFlash = hitFlash;
        var points = new List<Vector3> { ToPreview(rect, bullet.position) };
        BulletEnd end = BulletEnd.None;
        for (int frame = 0; frame < PathMaxFrames && end == BulletEnd.None; frame++)
        {
            end = StepBullet(ref bullet, false);
            points.Add(ToPreview(rect, bullet.position));
        }
        hitFlash = savedFlash;

        // 세대가 깊을수록 흐리게
        Color color = bullet.definition.color;
        color.a = Mathf.Lerp(0.45f, 0.15f, bullet.generation / (float)MaxGeneration);
        Handles.color = color;
        Handles.DrawAAPolyLine(2f, points.ToArray());

        if (end == BulletEnd.None || bullet.generation >= MaxGeneration) return;

        var pathEmitted = new List<(BulletDefinition bullet, Vector2 direction, float speedScale)>();
        bullet.definition.CollectEmissions(end, bullet.direction, bullet.position, Target, pathEmitted);
        foreach (var emission in pathEmitted)
        {
            DrawPath(rect, NewBullet(emission.bullet, bullet.position, emission.direction, BulletTuning.Speed(emission.speedScale), bullet.generation + 1), ref budget);
        }
    }
}
