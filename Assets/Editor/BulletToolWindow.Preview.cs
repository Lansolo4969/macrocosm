using UnityEditor;
using UnityEngine;

// 탄환 제작 툴의 미리보기.
// 플레이 모드에 들어가지 않고 툴 안에서 탄환(또는 탄막 패턴)을 실제로 쏴 본다.
// 계산과 그리기는 BulletSimulator가 맡고, 여기서는 언제 쏠지와 조작만 다룬다.
public partial class BulletToolWindow
{
    const string EnemySpritePath = "Assets/Sprites/Enemy/virus_1_1.png";
    const int RefireFrames = 30;          // 다 사라진 뒤 다시 쏘기까지 쉬는 프레임

    readonly BulletSimulator sim = new BulletSimulator();

    Vector2 previewStart = new Vector2(0f, 2.3f);   // 1.4배 판(세로 ±3.57) 안쪽
    bool previewAimAtTarget = true;
    bool previewPlaying = true;
    bool previewLoop = true;
    bool showPath = true;
    bool showEnemy = true;
    bool firedOnce;
    float previewSpeed = 1f;
    const float PreviewScale = 1.4f;   // 미리보기 배율: 판과 벽이 1/1.4로 좁아지고 1.4배로 확대돼 보인다
    float simTime;
    double lastTime;
    int refireWait;
    Sprite enemySprite;

    bool PatternMode => tab == 1;
    bool HasSubject => PatternMode ? selectedPattern != null : selected != null;

    void OnDisable()
    {
        sim.Clear();
    }

    // 고른 것이 바뀌었을 때: 처음부터 다시 쏜다
    void ResetPreview()
    {
        sim.Clear();
        firedOnce = false;
        refireWait = 0;
        simTime = 0f;
    }

    // 에디터가 한가할 때마다 불린다: 지난 실제 시간만큼 미리보기를 진행한다
    void Update()
    {
        double now = EditorApplication.timeSinceStartup;
        float elapsed = Mathf.Min((float)(now - lastTime), 0.25f); // 에디터가 드물게 불러도 게임과 같은 속도로 흐르게 한다
        lastTime = now;

        if (!previewPlaying || !HasSubject) return;

        simTime += elapsed * previewSpeed;
        bool stepped = false;
        while (simTime >= BulletSimulator.SimStep)
        {
            simTime -= BulletSimulator.SimStep;
            StepPreview();
            stepped = true;
        }
        if (stepped) Repaint();
    }

    void StepPreview()
    {
        BulletSimulator.ViewScale = PreviewScale;
        if (!HasSubject) return;

        // 다 쏘고 화면도 비면 잠깐 쉬었다가 다시 쏜다
        if (sim.Idle && (previewLoop || !firedOnce))
        {
            if (refireWait > 0)
            {
                refireWait--;
            }
            else
            {
                FirePreview();
            }
        }

        bool wasBusy = !sim.Idle;
        sim.Step();
        if (wasBusy && sim.Idle) refireWait = RefireFrames;
    }

    void FirePreview()
    {
        firedOnce = true;
        if (PatternMode)
        {
            sim.Fire(selectedPattern, previewStart);
        }
        else
        {
            Vector2 direction = previewAimAtTarget ? sim.Target - previewStart : Vector2.down;
            sim.Fire(selected, previewStart, direction, BulletTuning.Default);
        }
    }

    void RestartPreview()
    {
        ResetPreview();
        previewPlaying = true;
    }

    void DrawPreview()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(PreviewWidth));
        EditorGUILayout.LabelField("미리보기", headerStyle);

        BulletSimulator.ViewScale = PreviewScale;
        float height = (PreviewWidth - 10f) * BulletSimulator.FieldHalfHeight / BulletSimulator.FieldHalfWidth;
        Rect rect = GUILayoutUtility.GetRect(PreviewWidth - 10f, height, GUILayout.ExpandWidth(false));
        EditorGUI.DrawRect(rect, new Color(0.05f, 0.05f, 0.08f, 1f));
        BulletSimulator.ViewScale = PreviewScale;
        BulletSimulator.SetView(1f, Vector2.zero);

        HandlePreviewInput(rect);

        if (HasSubject && Event.current.type == EventType.Repaint)
        {
            GUI.BeginClip(rect);
            var local = new Rect(0f, 0f, rect.width, rect.height);

            if (showPath && !PatternMode)
            {
                Vector2 direction = previewAimAtTarget ? sim.Target - previewStart : Vector2.down;
                sim.DrawPath(local, selected, previewStart, direction);
            }

            DrawEmitter(local);
            sim.DrawPlayer(local);
            sim.DrawBullets(local);
            GUI.EndClip();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(previewPlaying ? "일시정지" : "재생")) previewPlaying = !previewPlaying;
        if (GUILayout.Button("다시 쏘기")) RestartPreview();
        using (new EditorGUI.DisabledScope(previewPlaying))
        {
            if (GUILayout.Button("한 프레임")) { StepPreview(); Repaint(); }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUIUtility.labelWidth = 70f;
        previewSpeed = EditorGUILayout.Slider("재생 속도", previewSpeed, 0.1f, 2f);
        EditorGUIUtility.labelWidth = 0f;
        showEnemy = EditorGUILayout.ToggleLeft("쏘는 곳에 적 표시", showEnemy);
        previewLoop = EditorGUILayout.ToggleLeft("다 사라지면 다시 쏘기", previewLoop);
        if (!PatternMode)
        {
            previewAimAtTarget = EditorGUILayout.ToggleLeft("플레이어를 겨냥해 발사", previewAimAtTarget);
            showPath = EditorGUILayout.ToggleLeft("예상 궤적 선 표시", showPath);
        }
        EditorGUILayout.LabelField("하늘색 원: 플레이어(드래그로 이동)\n쏘는 곳: 우클릭 드래그로 이동\n탄환 " + sim.BulletCount + "발", EditorStyles.wordWrappedMiniLabel);

        EditorGUILayout.Space(6f);
        bool canFire = Application.isPlaying && HasSubject && (PatternMode || selected.prefab != null);
        using (new EditorGUI.DisabledScope(!canFire))
        {
            if (GUILayout.Button("실행 중인 게임에 쏘기"))
            {
                FireInGame();
            }
        }

        EditorGUILayout.EndVertical();
    }

    void HandlePreviewInput(Rect rect)
    {
        Event e = Event.current;
        if ((e.type != EventType.MouseDown && e.type != EventType.MouseDrag) || !rect.Contains(e.mousePosition)) return;

        Vector2 point = BulletSimulator.ToWorld(rect, e.mousePosition);
        if (e.button == 1)
        {
            previewStart = point;
        }
        else
        {
            sim.Target = point;
        }
        e.Use();
        Repaint();
    }

    // 쏘는 곳: 게임 속 적과 같은 크기의 적 그림. 숨기면 분홍 점만 남는다.
    void DrawEmitter(Rect rect)
    {
        if (showEnemy)
        {
            if (enemySprite == null)
            {
                enemySprite = AssetDatabase.LoadAssetAtPath<Sprite>(EnemySpritePath);
            }
            if (enemySprite != null)
            {
                BulletSimulator.DrawSprite(rect, enemySprite, previewStart, 1f, 0f, Color.white);
                return;
            }
        }
        BulletSimulator.DrawDot(rect, previewStart, new Color(1f, 0.4f, 0.9f, 1f), 5f);
    }

    void FireInGame()
    {
        var from = new Vector2(0f, PlayField.HalfHeight - 1f);
        if (PatternMode)
        {
            PatternEmitter.Fire(selectedPattern, from);
        }
        else
        {
            Vector2 toPlayer = (Vector2)PlayerController.Instance.transform.position - from;
            DefinedBullet.Spawn(selected, from, toPlayer);
        }
    }
}
