using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 에디터 안의 작은 게임 화면: 적들이 게임과 같은 로직(EnemyBrain)으로 움직이고 탄막을 쏜다.
/// 적 궤적 에디터와 플레이 루프 에디터의 미리보기가 같이 쓴다.
/// </summary>
public class EnemyPreviewStage
{
    const float Zoom = 0.72f;      // 화면 밖의 등장 지점까지 보이도록 조금 축소해 보여 준다

    public class Enemy
    {
        public EnemyBrain brain;
        public EnemyDefinition definition;
        public int age;
    }

    public readonly BulletSimulator sim = new BulletSimulator();
    public readonly List<Enemy> enemies = new List<Enemy>();
    public bool showBullets = true;

    readonly Dictionary<AnimationClip, ObjectReferenceKeyframe[]> spriteKeys = new Dictionary<AnimationClip, ObjectReferenceKeyframe[]>();

    public void Clear()
    {
        sim.Clear();
        enemies.Clear();
    }

    public void Add(EnemyWave.Spawn spawn)
    {
        var brain = new EnemyBrain();
        brain.BeginPath(spawn.group.enemy, spawn.group, spawn.index);
        enemies.Add(new Enemy { brain = brain, definition = spawn.group.enemy });
    }

    public void Add(EnemyDefinition definition)
    {
        var brain = new EnemyBrain();
        brain.Begin(definition);
        enemies.Add(new Enemy { brain = brain, definition = definition });
    }

    /// <summary>적과 탄환을 한 프레임 움직인다.</summary>
    public void Step()
    {
        BulletSimulator.ViewScale = 1f;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            Enemy enemy = enemies[i];
            enemy.age++;
            BulletPattern fired = enemy.brain.Step(sim.Target);
            if (fired != null && showBullets) sim.Fire(fired, enemy.brain.Position);
            if (enemy.brain.WantsDespawn) enemies.RemoveAt(i);
        }
        sim.Step();
    }

    /// <summary>미리보기 판의 자리를 잡는다. 이 뒤로 BulletSimulator.ToPreview/ToWorld를 쓸 수 있다.</summary>
    public Rect Layout(float maxWidth, float maxHeight)
    {
        BulletSimulator.ViewScale = 1f;
        float ratio = BulletSimulator.FieldHalfHeight / BulletSimulator.FieldHalfWidth;
        float height = Mathf.Max(120f, Mathf.Min(maxWidth * ratio, maxHeight));
        float width = height / ratio;
        Rect rect = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(false));
        EditorGUI.DrawRect(rect, new Color(0.03f, 0.03f, 0.05f, 1f));
        BulletSimulator.SetView(Zoom, new Vector2(0f, 0.4f));
        return rect;
    }

    /// <summary>실제 게임 화면의 자리(밝은 테두리).</summary>
    public static void DrawField(Rect local)
    {
        Vector2 min = BulletSimulator.ToPreview(local, new Vector2(-BulletSimulator.FieldHalfWidth, BulletSimulator.FieldHalfHeight));
        Vector2 max = BulletSimulator.ToPreview(local, new Vector2(BulletSimulator.FieldHalfWidth, -BulletSimulator.FieldHalfHeight));
        Handles.color = Color.white;
        Handles.DrawSolidRectangleWithOutline(new Rect(min, max - min), new Color(0.07f, 0.07f, 0.12f, 1f), new Color(1f, 1f, 1f, 0.35f));
    }

    public void DrawActors(Rect local)
    {
        foreach (Enemy e in enemies)
        {
            Sprite sprite = SpriteAt(e.definition, e.brain.Clip, e.brain.ClipFrame);
            Vector2 position = e.brain.Position + new Vector2(0f, e.brain.Bob);
            if (sprite != null) BulletSimulator.DrawSprite(local, sprite, position, 1f, e.brain.Facing, e.definition.color);
            else BulletSimulator.DrawDot(local, position, e.definition.color, 10f);
        }
        sim.DrawPlayer(local);
        if (showBullets) sim.DrawBullets(local);
    }

    /// <summary>누르거나 끌면 플레이어를 옮긴다. 옮겼으면 true.</summary>
    public bool DragPlayer(Rect rect)
    {
        Event e = Event.current;
        if (e.button != 0 || !rect.Contains(e.mousePosition) || (e.type != EventType.MouseDown && e.type != EventType.MouseDrag)) return false;
        sim.Target = BulletSimulator.ToWorld(rect, e.mousePosition);
        e.Use();
        return true;
    }

    // 애니메이션의 frame 프레임째 스프라이트. 없으면 프리팹의 그림.
    Sprite SpriteAt(EnemyDefinition definition, AnimationClip clip, int frame)
    {
        if (clip != null)
        {
            if (!spriteKeys.TryGetValue(clip, out ObjectReferenceKeyframe[] keys))
            {
                keys = null;
                foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    if (binding.type == typeof(SpriteRenderer) && binding.propertyName == "m_Sprite")
                    {
                        keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                        break;
                    }
                }
                spriteKeys[clip] = keys;
            }
            if (keys != null && keys.Length > 0)
            {
                float time = frame * BulletSimulator.SimStep;
                if (clip.isLooping && clip.length > 0f) time %= clip.length;
                Sprite sprite = keys[0].value as Sprite;
                for (int i = 0; i < keys.Length && keys[i].time <= time; i++) sprite = keys[i].value as Sprite;
                if (sprite != null) return sprite;
            }
        }
        if (definition != null && definition.prefab != null)
        {
            var renderer = definition.prefab.GetComponentInChildren<SpriteRenderer>(true);
            if (renderer != null) return renderer.sprite;
        }
        return null;
    }
}
