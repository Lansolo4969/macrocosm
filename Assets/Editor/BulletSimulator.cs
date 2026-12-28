using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 에디터 안에서 탄환을 실제로 날려 보는 시뮬레이터. 탄환 제작 툴과 적 에디터의 미리보기가 같이 쓴다.
/// 게임(DefinedBullet, PatternEmitter)과 같은 순서, 같은 계산으로 1/50초씩 진행한다.
/// 판은 게임 화면과 같은 크기(세로 10 유닛, 가로는 Game 뷰의 비율대로, 최대 5.625)이고, 가운데가 (0, 0)이다.
/// </summary>
public class BulletSimulator
{
    const float DesignHalfWidth = 2.8125f;   // PlayField.DesignHalfWidth와 같다

    /// <summary>
    /// 판의 가로 절반. 게임(PlayField.HalfWidth)처럼 Game 뷰의 화면 비율을 따르고, 넓은 화면에서도 5.625를 넘지 않는다.
    /// 그래서 미리보기 속 탄환이 화면에서 차지하는 크기가 게임과 같다.
    /// </summary>
    public static float FieldHalfWidth
    {
        get
        {
            Camera cam = Camera.main;
            float half = cam != null && cam.orthographic
                ? Mathf.Min(DesignHalfWidth, cam.orthographicSize * cam.aspect)
                : DesignHalfWidth;
            return half / ViewScale;
        }
    }
    /// <summary>
    /// 미리보기 배율. 1보다 크면 판(벽과 화면 밖 경계 포함)이 그만큼 좁아지고, 그 좁은 판이 미리보기 전체에 그려져 확대돼 보인다.
    /// 플레이어 원도 같은 비율로 작아진다. 미리보기를 쓰는 창이 진행하고 그리기 직전에 정한다.
    /// </summary>
    public static float ViewScale = 1f;

    public static float FieldHalfHeight => 5f / ViewScale;
    public static float PlayerRadius => 0.25f / ViewScale;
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
        public bool hit;            // 맞아도 사라지지 않는 탄환을 프레임마다 다시 세지 않게
        public Vector2[] trail;     // 지나온 자리(최근 것부터). 궤적을 그리는 데 쓴다
        public int trailCount;
    }

    const int MaxTrailPoints = 40;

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
    /// <summary>Clear 뒤로 플레이어가 맞은 탄환의 수.</summary>
    public int HitCount { get; private set; }
    /// <summary>Clear 뒤로 플레이어가 입은 피해의 합.</summary>
    public int DamageTaken { get; private set; }

    public void Clear()
    {
        bullets.Clear();
        emitters.Clear();
        effects.Clear();
        hitFlash = 0;
        HitCount = 0;
        DamageTaken = 0;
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
            Vector2 before = bullet.position;
            BulletEnd end = StepBullet(ref bullet, true);
            if (end != BulletEnd.Wall)
            {
                // 날아가는 동안의 방출: 게임처럼 이동한 뒤, 프레임 번호를 올리기 전의 번호로 센다
                EmitWhileMoving(bullet, bullet.frame - 1);
            }
            if (end == BulletEnd.None)
            {
                PushTrail(ref bullet, before);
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

    void EmitWhileMoving(Bullet bullet, int frame)
    {
        if (bullet.generation >= MaxGeneration || !bullet.definition.EmitsWhileMoving) return;

        emitted.Clear();
        bullet.definition.CollectMovingEmissions(frame, bullet.direction, bullet.position, Target, emitted);
        foreach (var emission in emitted)
        {
            if (bullets.Count >= MaxBullets) break;
            bullets.Add(NewBullet(emission.bullet, bullet.position, emission.direction, BulletTuning.Speed(emission.speedScale), bullet.generation + 1));
        }
    }

    // 지나온 자리를 기록한다. 궤적 길이(초)만큼만 남긴다.
    static void PushTrail(ref Bullet bullet, Vector2 previous)
    {
        BulletDefinition definition = bullet.definition;
        if (!definition.trail) return;

        int keep = Mathf.Clamp(Mathf.CeilToInt(definition.trailTime / SimStep), 1, MaxTrailPoints);
        if (bullet.trail == null) bullet.trail = new Vector2[MaxTrailPoints];
        if (bullet.trailCount == 0)
        {
            bullet.trail[0] = previous;
            bullet.trailCount = 1;
        }
        int count = Mathf.Min(bullet.trailCount + 1, keep);
        for (int i = count - 1; i > 0; i--)
        {
            bullet.trail[i] = bullet.trail[i - 1];
        }
        bullet.trail[0] = bullet.position;
        bullet.trailCount = count;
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
            if (!bullet.hit)
            {
                bullet.hit = true;
                HitCount++;
                DamageTaken += definition.damage;
            }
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

    /// <summary>미리보기의 확대 배율(1 = 화면 전체). 그리기 전에 창이 정한다.</summary>
    public static float ViewZoom = 1f;
    /// <summary>확대했을 때 판 한가운데에 오는 월드 좌표.</summary>
    public static Vector2 ViewCenter;

    /// <summary>확대 배율과 중심을 정한다. 확대해도 화면 밖이 보이지 않도록 중심을 판 안쪽으로 당긴다.</summary>
    public static void SetView(float zoom, Vector2 focus)
    {
        if (zoom < 1f)
        {
            // 축소: 화면 밖(등장 지점 등)까지 보여 준다
            ViewZoom = Mathf.Max(0.2f, zoom);
            ViewCenter = focus;
            return;
        }
        ViewZoom = zoom;
        float spanX = FieldHalfWidth * (1f - 1f / ViewZoom);
        float spanY = FieldHalfHeight * (1f - 1f / ViewZoom);
        ViewCenter = new Vector2(Mathf.Clamp(focus.x, -spanX, spanX), Mathf.Clamp(focus.y, -spanY, spanY));
    }

    public static Vector2 ToPreview(Rect rect, Vector2 world)
    {
        float ppu = PixelsPerUnit(rect);
        return new Vector2(
            rect.width * 0.5f + (world.x - ViewCenter.x) * ppu,
            rect.height * 0.5f - (world.y - ViewCenter.y) * ppu);
    }

    /// <summary>판 위의 마우스 위치(rect 기준이 아닌 GUI 좌표)를 월드 좌표로 바꾼다.</summary>
    public static Vector2 ToWorld(Rect rect, Vector2 mouse)
    {
        float ppu = PixelsPerUnit(rect);
        return new Vector2(
            ViewCenter.x + (mouse.x - rect.x - rect.width * 0.5f) / ppu,
            ViewCenter.y - (mouse.y - rect.y - rect.height * 0.5f) / ppu);
    }

    public static float PixelsPerUnit(Rect rect)
    {
        return rect.width / (FieldHalfWidth * 2f) * ViewZoom;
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

        // 투명한 테두리를 잘라 낸 그림(Tight)은 textureRect가 칸보다 작다: 잘린 부분만 제자리에 제 크기로 그린다
        Rect tr = sprite.textureRect;
        float unit = scale * PixelsPerUnit(rect) / sprite.pixelsPerUnit;   // 그림 1픽셀이 판 위에서 차지하는 크기
        Vector2 fromPivot = sprite.textureRectOffset - sprite.pivot;        // 잘린 그림의 왼쪽 아래가 기준점에서 떨어진 정도(그림 픽셀)
        var area = new Rect(
            p.x + fromPivot.x * unit,
            p.y - (fromPivot.y + tr.height) * unit,                       // GUI는 y가 아래로 자란다
            tr.width * unit,
            tr.height * unit);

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
        // 궤적을 먼저 그려 탄환 그림 밑에 깔리게 한다
        float pixelsPerUnit = PixelsPerUnit(rect);
        for (int i = 0; i < bullets.Count; i++)
        {
            Bullet bullet = bullets[i];
            if (!bullet.definition.trail || bullet.trailCount < 2) continue;

            BulletDefinition definition = bullet.definition;
            float span = Mathf.Max(1f, definition.trailTime / SimStep);
            Vector2 a = ToPreview(rect, bullet.trail[0]);
            for (int n = 1; n < bullet.trailCount; n++)
            {
                float t = (n - 0.5f) / span;  // 0: 탄환 쪽, 1: 꼬리 끝
                Vector2 b = ToPreview(rect, bullet.trail[n]);
                float width = Mathf.Lerp(definition.trailStartWidth, definition.trailEndWidth, t) * bullet.size * pixelsPerUnit;
                Handles.color = definition.TrailColorAt(t);
                Handles.DrawAAPolyLine(Mathf.Max(1f, width), a, b);
                a = b;
            }
        }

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
