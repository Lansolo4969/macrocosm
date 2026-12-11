using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 적 등장 에디터: 적 몇 마리를 한 묶음으로, 어떤 궤적을 어떤 속도로 따라 등장시킬지 만든다.
/// 오른쪽 미리보기에서 궤적의 점을 끌어 옮기고, 게임과 같은 로직(EnemyBrain)으로 움직임을 바로 본다.
/// </summary>
public class WaveToolWindow : EditorWindow
{
    const string WaveFolder = "Assets/Data/Waves";
    const string RosterPath = "Assets/Data/Enemies/EnemyRoster.asset";
    const float ListWidth = 210f;
    const float PreviewWidth = 330f;
    const float PreviewZoom = 0.72f;      // 화면 밖의 등장 지점까지 보이도록 조금 축소해 보여 준다
    const float PointHandle = 9f;
    const int RestartWait = 40;

    static readonly string[] MirrorLabels = { "모두 같은 궤적", "번갈아 좌우 뒤집기", "모두 좌우 뒤집기" };
    static readonly string[] RepeatLabels = { "한 번", "고리처럼 반복(끝→시작)", "왕복" };
    static readonly string[] EndLabels = { "평소대로 활동(적 정의의 이동·공격)", "그대로 날아가 화면 밖에서 사라짐", "그 자리에 멈춰 공격만", "그 자리에서 바로 사라짐" };
    static readonly Color[] GroupColors =
    {
        new Color(1f, 0.55f, 0.85f), new Color(0.45f, 0.85f, 1f), new Color(1f, 0.85f, 0.35f),
        new Color(0.55f, 1f, 0.55f), new Color(1f, 0.55f, 0.45f), new Color(0.75f, 0.6f, 1f),
    };

    // 궤적 미리 만들기
    static readonly string[] PresetLabels = { "궤적 미리 만들기…", "위→아래 직선", "S자로 내려가기", "왼쪽→오른쪽 가로지르기", "내려왔다 U턴", "원 돌기(고리 반복)", "옆에서 들어와 자리 잡기" };

    readonly List<EnemyWave> waves = new List<EnemyWave>();
    EnemyWave selected;
    SerializedObject serialized;
    EnemyRoster roster;
    int editGroup;
    Vector2 listScroll;
    Vector2 editScroll;
    GUIStyle headerStyle;

    // 미리보기
    class PreviewEnemy
    {
        public EnemyBrain brain;
        public EnemyDefinition definition;
        public Color color;
    }
    readonly BulletSimulator sim = new BulletSimulator();
    readonly List<PreviewEnemy> enemies = new List<PreviewEnemy>();
    readonly List<EnemyWave.Spawn> spawns = new List<EnemyWave.Spawn>();
    readonly Dictionary<AnimationClip, ObjectReferenceKeyframe[]> spriteKeys = new Dictionary<AnimationClip, ObjectReferenceKeyframe[]>();
    int waveFrame;
    int restartWait;
    bool playing = true;
    bool loopPreview = true;
    bool showBullets = true;
    float previewSpeed = 1f;
    float simTime;
    double lastTime;
    int dragPoint = -1;

    [MenuItem("Tools/적 등장 에디터")]
    static void Open()
    {
        GetWindow<WaveToolWindow>("적 등장 에디터").minSize = new Vector2(ListWidth + 380f + PreviewWidth, 600f);
    }

    void OnEnable()
    {
        Reload();
        lastTime = EditorApplication.timeSinceStartup;
    }

    void OnProjectChange()
    {
        Reload();
        Repaint();
    }

    void Reload()
    {
        waves.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:EnemyWave"))
        {
            var wave = AssetDatabase.LoadAssetAtPath<EnemyWave>(AssetDatabase.GUIDToAssetPath(guid));
            if (wave != null) waves.Add(wave);
        }
        roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>(RosterPath);
        if (selected == null && waves.Count > 0) Select(waves[0]);
        if (selected != null && !waves.Contains(selected)) Select(waves.Count > 0 ? waves[0] : null);
    }

    void Select(EnemyWave wave)
    {
        selected = wave;
        serialized = wave != null ? new SerializedObject(wave) : null;
        editGroup = 0;
        GUI.FocusControl(null);
        RestartPreview();
    }

    void OnGUI()
    {
        if (headerStyle == null) headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };

        EditorGUILayout.BeginHorizontal();
        DrawList();
        DrawEditor();
        DrawPreview();
        EditorGUILayout.EndHorizontal();
    }

    // ================= 왼쪽: 목록 =================

    void DrawList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(ListWidth));
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("새 등장 패턴", EditorStyles.toolbarButton)) Create(null);
        using (new EditorGUI.DisabledScope(selected == null))
        {
            if (GUILayout.Button("복제", EditorStyles.toolbarButton)) Create(selected);
            if (GUILayout.Button("삭제", EditorStyles.toolbarButton)) DeleteSelected();
        }
        EditorGUILayout.EndHorizontal();

        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        foreach (EnemyWave wave in waves.ToArray())
        {
            if (wave == null) continue;
            Rect row = GUILayoutUtility.GetRect(ListWidth - 20f, 52f);
            if (wave == selected) EditorGUI.DrawRect(row, new Color(0.24f, 0.48f, 0.9f, 0.45f));

            int total = 0;
            foreach (EnemyWave.Group g in wave.groups) if (g != null) total += g.count;
            GUI.Label(new Rect(row.x + 6f, row.y + 2f, row.width - 8f, 18f), wave.displayName, EditorStyles.boldLabel);
            GUI.Label(new Rect(row.x + 6f, row.y + 19f, row.width - 8f, 16f),
                "묶음 " + wave.groups.Count + " · 적 " + total * wave.repeatCount + "마리" + (InRoster(wave) ? " · 게임 등장" : ""), EditorStyles.miniLabel);
            Color old = GUI.contentColor;
            GUI.contentColor = new Color(0.6f, 0.8f, 1f, 1f);
            GUI.Label(new Rect(row.x + 6f, row.y + 34f, row.width - 8f, 16f), wave.name + ".asset", EditorStyles.miniLabel);
            GUI.contentColor = old;

            if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
            {
                Select(wave);
                Event.current.Use();
                Repaint();
            }
        }
        EditorGUILayout.EndScrollView();

        DrawGameSettings();
        EditorGUILayout.EndVertical();
    }

    // 게임에서 웨이브를 어떻게 쓸지(등장 목록의 설정)
    void DrawGameSettings()
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("게임 설정(등장 목록)", EditorStyles.boldLabel);
        if (roster == null)
        {
            EditorGUILayout.HelpBox("등장 목록(EnemyRoster)이 없어요.", MessageType.Warning);
            return;
        }
        var so = new SerializedObject(roster);
        so.Update();
        EditorGUIUtility.labelWidth = 120f;
        EditorGUILayout.PropertyField(so.FindProperty("useWaves"), new GUIContent("웨이브로 등장", "켜면 게임에서 '게임 등장'으로 표시된 등장 패턴을 차례로 연다"));
        using (new EditorGUI.DisabledScope(!roster.useWaves))
        {
            EditorGUILayout.PropertyField(so.FindProperty("keepRandomSpawns"), new GUIContent("무작위 소환도 계속", "웨이브와 함께 예전처럼 하나씩 무작위 소환도 한다"));
            EditorGUILayout.PropertyField(so.FindProperty("firstWaveDelay"), new GUIContent("첫 웨이브까지", "게임 시작 후 첫 웨이브까지의 프레임 수"));
            EditorGUILayout.PropertyField(so.FindProperty("waveGap"), new GUIContent("웨이브 간격", "한 웨이브의 소환이 끝나고 다음 웨이브까지의 프레임 수"));
        }
        EditorGUIUtility.labelWidth = 0f;
        so.ApplyModifiedProperties();
    }

    void Create(EnemyWave source)
    {
        if (!AssetDatabase.IsValidFolder(WaveFolder)) AssetDatabase.CreateFolder("Assets/Data", "Waves");
        EnemyWave wave;
        if (source != null)
        {
            wave = Instantiate(source);
            wave.displayName = source.displayName + " 복사본";
        }
        else
        {
            wave = CreateInstance<EnemyWave>();
            var group = new EnemyWave.Group { label = "묶음 1", enemy = FirstEnemy() };
            ApplyPreset(group, 2);
            wave.groups.Add(group);
        }
        string path = AssetDatabase.GenerateUniqueAssetPath(WaveFolder + "/" + (source != null ? source.name : "Wave") + ".asset");
        AssetDatabase.CreateAsset(wave, path);
        AssetDatabase.SaveAssets();
        Reload();
        Select(wave);
    }

    static EnemyDefinition FirstEnemy()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:EnemyDefinition"))
        {
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (d != null) return d;
        }
        return null;
    }

    void DeleteSelected()
    {
        if (!EditorUtility.DisplayDialog("등장 패턴 삭제", "'" + selected.displayName + "' 등장 패턴을 지울까요?", "삭제", "취소")) return;
        SetInRoster(selected, false);
        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(selected));
        selected = null;
        Reload();
    }

    bool InRoster(EnemyWave wave)
    {
        return roster != null && roster.waves.Exists(e => e.wave == wave);
    }

    void SetInRoster(EnemyWave wave, bool include)
    {
        if (roster == null || include == InRoster(wave)) return;
        Undo.RecordObject(roster, "웨이브 등장");
        if (include) roster.waves.Add(new EnemyRoster.WaveEntry { wave = wave });
        else roster.waves.RemoveAll(e => e.wave == wave);
        EditorUtility.SetDirty(roster);
        AssetDatabase.SaveAssets();
    }

    // ================= 가운데: 편집 =================

    void DrawEditor()
    {
        EditorGUILayout.BeginVertical();
        if (selected == null)
        {
            EditorGUILayout.HelpBox("왼쪽에서 등장 패턴을 고르거나 '새 등장 패턴'을 누르세요.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        if (serialized == null || serialized.targetObject != selected) serialized = new SerializedObject(selected); // 스크립트를 다시 불러온 뒤
        serialized.Update();
        EditorGUIUtility.labelWidth = 190f;
        EditorGUIUtility.wideMode = true;
        editScroll = EditorGUILayout.BeginScrollView(editScroll);

        Header("등장 패턴");
        Field(serialized, "displayName", "이름");
        AssetNameField(selected);
        bool inRoster = InRoster(selected);
        bool want = EditorGUILayout.Toggle(new GUIContent("게임에 등장", "켜면 게임에서 이 등장 패턴이 열린다(왼쪽 아래 '웨이브로 등장'도 켜야 한다)"), inRoster);
        if (want != inRoster) SetInRoster(selected, want);
        if (want)
        {
            EnemyRoster.WaveEntry entry = roster.waves.Find(e => e.wave == selected);
            float weight = EditorGUILayout.FloatField(new GUIContent("등장 비중", "여러 웨이브 중에서 고를 때의 비중"), entry.weight);
            if (!Mathf.Approximately(weight, entry.weight))
            {
                Undo.RecordObject(roster, "웨이브 비중");
                entry.weight = Mathf.Max(0f, weight);
                EditorUtility.SetDirty(roster);
            }
        }
        Field(serialized, "repeatCount", "웨이브 반복 횟수");
        using (new EditorGUI.DisabledScope(selected.repeatCount <= 1))
        {
            Field(serialized, "repeatInterval", "반복 간격(프레임)");
        }
        int last = selected.LastSpawnFrame;
        EditorGUILayout.LabelField("마지막 소환", last + "프레임 (" + (last / 50f).ToString("0.##") + "초)");

        Header("묶음");
        EditorGUILayout.LabelField("묶음 하나가 '같은 적 여러 마리가 같은 궤적을 따라 차례로 등장'이에요. 묶음들은 동시에, 각자의 시간표대로 나와요.", EditorStyles.wordWrappedMiniLabel);
        DrawGroups(serialized.FindProperty("groups"));

        Header("AI 작업 메모");
        SerializedProperty notes = serialized.FindProperty("aiNotes");
        notes.stringValue = EditorGUILayout.TextArea(notes.stringValue, new GUIStyle(EditorStyles.textArea) { wordWrap = true }, GUILayout.MinHeight(90f));

        EditorGUILayout.EndScrollView();
        EditorGUIUtility.labelWidth = 0f;
        if (serialized.ApplyModifiedProperties()) RestartPreviewSoft();
        EditorGUILayout.EndVertical();
    }

    void DrawGroups(SerializedProperty list)
    {
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty group = list.GetArrayElementAtIndex(i);
            Color color = GroupColors[i % GroupColors.Length];

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            Rect swatch = GUILayoutUtility.GetRect(10f, 16f, GUILayout.Width(10f));
            EditorGUI.DrawRect(new Rect(swatch.x, swatch.y + 3f, 10f, 10f), color);
            group.isExpanded = EditorGUILayout.Foldout(group.isExpanded, group.FindPropertyRelative("label").stringValue, true);
            bool editing = editGroup == i;
            if (GUILayout.Toggle(editing, new GUIContent("궤적 편집", "미리보기에서 이 묶음의 점을 끌어 옮긴다"), EditorStyles.miniButton, GUILayout.Width(64f)) && !editing)
            {
                editGroup = i;
            }
            if (GUILayout.Button("복제", GUILayout.Width(44f))) { list.InsertArrayElementAtIndex(i); EditorGUILayout.EndHorizontal(); EditorGUILayout.EndVertical(); break; }
            if (GUILayout.Button("X", GUILayout.Width(24f))) { list.DeleteArrayElementAtIndex(i); EditorGUILayout.EndHorizontal(); EditorGUILayout.EndVertical(); break; }
            EditorGUILayout.EndHorizontal();

            if (group.isExpanded)
            {
                Field(group, "label", "묶음 이름");
                Field(group, "enemy", "등장할 적");

                SubHeader("몇 마리, 언제");
                Field(group, "count", "적의 수");
                Field(group, "startDelay", "시작 지연(프레임)");
                Field(group, "spawnInterval", "적 사이 간격(프레임)");
                Field(group, "memberOffset", "적마다 궤적 옮기기");
                Popup(group.FindPropertyRelative("mirror"), "좌우 뒤집기", MirrorLabels);

                SubHeader("궤적");
                int preset = EditorGUILayout.Popup(0, PresetLabels);
                if (preset > 0)
                {
                    serialized.ApplyModifiedProperties();
                    Undo.RecordObject(selected, "궤적 미리 만들기");
                    ApplyPreset(selected.groups[i], preset);
                    EditorUtility.SetDirty(selected);
                    serialized.Update();
                    editGroup = i;
                }
                bool loopRepeat = group.FindPropertyRelative("repeat").enumValueIndex == (int)PathRepeat.Loop;
                SerializedProperty closed = group.FindPropertyRelative("closed");
                using (new EditorGUI.DisabledScope(loopRepeat))
                {
                    bool on = EditorGUILayout.Toggle(new GUIContent("처음 점과 마지막 점 잇기", "켜면 마지막 점에서 첫 점으로 이어지는 닫힌 고리 궤적이 된다. '고리처럼 반복'이면 늘 켜진다."), closed.boolValue || loopRepeat);
                    if (!loopRepeat) closed.boolValue = on;
                }
                EditorGUILayout.BeginHorizontal();
                SerializedProperty curvature = group.FindPropertyRelative("curvature");
                EditorGUILayout.Slider(curvature, 0f, 2f, new GUIContent("꼭짓점 휘어짐(전체)", "0 = 직선으로 뾰족하게 꺾임, 1 = 보통 곡선, 2 = 크게 부풀어 휨. 점마다의 배율과 곱해진다."));
                int bendPick = EditorGUILayout.Popup(0, BendTemplateLabels, GUILayout.Width(70f));
                if (bendPick > 0) curvature.floatValue = BendTemplates[bendPick];
                EditorGUILayout.EndHorizontal();
                DrawPoints(group);

                SubHeader("속도와 가속도");
                Field(group, "speed", "처음 속도(유닛/프레임)");
                Field(group, "acceleration", "가속도(프레임마다)");
                Field(group, "minSpeed", "최저 속도");
                Field(group, "maxSpeed", "최고 속도");
                DrawSpeedCurves(group);

                SubHeader("반복과 끝");
                Popup(group.FindPropertyRelative("repeat"), "궤적 반복", RepeatLabels);
                using (new EditorGUI.DisabledScope(group.FindPropertyRelative("repeat").enumValueIndex == 0))
                {
                    Field(group, "laps", "도는 횟수(0 = 끝없이)");
                }
                Popup(group.FindPropertyRelative("end"), "궤적을 마치면", EndLabels);

                SubHeader("궤적 중 행동");
                Field(group, "facePath", "가는 방향으로 몸을 돌림");
                Field(group, "actOnPath", "궤적 중에도 공격");
                Field(group, "firstActionDelay", "첫 공격까지(프레임, -1 = 적 설정)");

                SubHeader("특수 효과");
                Field(group, "spawnEffect", "나타날 때 이펙트");
                Field(group, "invincibleOnPath", "궤적 중 무적(먹히지도 않음)");
                Field(group, "trail", "궤적 중 꼬리(트레일)");
                if (group.FindPropertyRelative("trail").boolValue)
                {
                    EditorGUI.indentLevel++;
                    Field(group, "trailColor", "꼬리 색");
                    Field(group, "trailTime", "꼬리 길이(초)");
                    Field(group, "trailWidth", "꼬리 굵기");
                    EditorGUI.indentLevel--;
                }
            }
            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("+ 묶음 추가"))
        {
            serialized.ApplyModifiedProperties();
            Undo.RecordObject(selected, "묶음 추가");
            var group = new EnemyWave.Group { label = "묶음 " + (selected.groups.Count + 1), enemy = FirstEnemy() };
            ApplyPreset(group, 1);
            selected.groups.Add(group);
            EditorUtility.SetDirty(selected);
            serialized.Update();
            editGroup = selected.groups.Count - 1;
            list.GetArrayElementAtIndex(list.arraySize - 1).isExpanded = true;
        }
    }

    static readonly string[] SpeedModeLabels = { "궤적 전체에 곡선 하나", "점 사이마다 같은 곡선", "점 사이마다 곡선 따로" };

    // 속도 배율 곡선: 궤적 전체 하나 / 점 사이마다 같은 것 / 점 사이마다 따로
    void DrawSpeedCurves(SerializedProperty group)
    {
        SerializedProperty mode = group.FindPropertyRelative("speedMode");
        Popup(mode, "속도 곡선 방식", SpeedModeLabels);
        switch ((PathSpeedMode)mode.enumValueIndex)
        {
            case PathSpeedMode.WholePath:
                CurveField(group.FindPropertyRelative("speedCurve"), new GUIContent("속도 배율(0 시작 ~ 1 끝)"));
                break;

            case PathSpeedMode.SameEachSegment:
                CurveField(group.FindPropertyRelative("segmentCurve"), new GUIContent("속도 배율(0 앞 점 ~ 1 다음 점)"));
                break;

            case PathSpeedMode.PerSegment:
                SerializedProperty curves = group.FindPropertyRelative("segmentCurves");
                int points = group.FindPropertyRelative("points").arraySize;
                bool loop = group.FindPropertyRelative("repeat").enumValueIndex == (int)PathRepeat.Loop || group.FindPropertyRelative("closed").boolValue;
                int segments = Mathf.Max(1, loop ? points : points - 1);
                // 점 수에 맞춰 구간 곡선 수를 맞춘다(새 구간은 배율 1)
                while (curves.arraySize < segments)
                {
                    curves.InsertArrayElementAtIndex(curves.arraySize);
                    curves.GetArrayElementAtIndex(curves.arraySize - 1).animationCurveValue = AnimationCurve.Constant(0f, 1f, 1f);
                }
                while (curves.arraySize > segments) curves.DeleteArrayElementAtIndex(curves.arraySize - 1);

                for (int i = 0; i < segments; i++)
                {
                    int from = i + 1;
                    int to = i + 2 > points ? 1 : i + 2; // 고리 반복의 마지막 구간은 끝 점 → 첫 점
                    CurveField(curves.GetArrayElementAtIndex(i), new GUIContent("점 " + from + " → " + to, "이 구간에서의 속도 배율(0 앞 점 ~ 1 다음 점)"));
                }
                if (GUILayout.Button(new GUIContent("첫 구간 곡선을 모든 구간에 복사")))
                {
                    AnimationCurve first = curves.GetArrayElementAtIndex(0).animationCurveValue;
                    for (int i = 1; i < segments; i++) curves.GetArrayElementAtIndex(i).animationCurveValue = new AnimationCurve(first.keys);
                }
                break;
        }
        EditorGUILayout.LabelField("세로축 = 속도 배율(1 = 그대로, 2 = 두 배, 0.5 = 절반). 가속도로 바뀐 속도에 곱해져요.", EditorStyles.wordWrappedMiniLabel);
    }

    // 속도 곡선 템플릿(가로축 0~1, 세로축 배율)
    static readonly string[] CurveTemplateLabels =
    {
        "템플릿", "일정하게", "느리게→빠르게→느리게", "빠르게→느리게→빠르게", "점점 빠르게", "점점 느리게", "가운데서 멈칫",
    };

    static AnimationCurve CurveTemplate(int index)
    {
        switch (index)
        {
            case 1: return AnimationCurve.Constant(0f, 1f, 1f);
            case 2: return new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.5f, 1.6f), new Keyframe(1f, 0.5f));
            case 3: return new AnimationCurve(new Keyframe(0f, 1.6f), new Keyframe(0.5f, 0.4f), new Keyframe(1f, 1.6f));
            case 4: return AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.6f);
            case 5: return AnimationCurve.EaseInOut(0f, 1.6f, 1f, 0.4f);
            case 6: return new AnimationCurve(new Keyframe(0f, 1.4f), new Keyframe(0.4f, 0.08f), new Keyframe(0.6f, 0.08f), new Keyframe(1f, 1.4f));
        }
        return null;
    }

    // 곡선 칸 + 오른쪽에 템플릿 고르기
    static void CurveField(SerializedProperty curve, GUIContent label)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PropertyField(curve, label);
        int pick = EditorGUILayout.Popup(0, CurveTemplateLabels, GUILayout.Width(70f));
        if (pick > 0) curve.animationCurveValue = CurveTemplate(pick);
        EditorGUILayout.EndHorizontal();
    }

    static readonly string[] BendTemplateLabels = { "템플릿", "뾰족하게 (0)", "살짝 둥글게 (0.5)", "보통 (1)", "크게 휘게 (1.5)", "아주 크게 (2)" };
    static readonly float[] BendTemplates = { 0f, 0f, 0.5f, 1f, 1.5f, 2f };

    // 점 목록. 점마다 위치와 휘어짐 배율(1 = 전체 값 그대로, 0 = 이 점에서만 뾰족하게)
    void DrawPoints(SerializedProperty group)
    {
        SerializedProperty points = group.FindPropertyRelative("points");
        SerializedProperty bends = group.FindPropertyRelative("bends");
        while (bends.arraySize < points.arraySize)
        {
            bends.InsertArrayElementAtIndex(bends.arraySize);
            bends.GetArrayElementAtIndex(bends.arraySize - 1).floatValue = 1f;
        }
        while (bends.arraySize > points.arraySize) bends.DeleteArrayElementAtIndex(bends.arraySize - 1);

        for (int p = 0; p < points.arraySize; p++)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(points.GetArrayElementAtIndex(p), new GUIContent(p == 0 ? "점 1 (등장)" : "점 " + (p + 1)));
            float oldWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 42f;
            SerializedProperty bend = bends.GetArrayElementAtIndex(p);
            bend.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField(new GUIContent("휘어짐", "이 점의 휘어짐 배율. 1 = 전체 값 그대로, 0 = 이 점에서 뾰족하게 꺾임, 2 = 두 배로 휨"), bend.floatValue, GUILayout.Width(84f)));
            EditorGUIUtility.labelWidth = oldWidth;
            using (new EditorGUI.DisabledScope(points.arraySize <= 2))
            {
                if (GUILayout.Button("X", GUILayout.Width(22f)))
                {
                    points.DeleteArrayElementAtIndex(p);
                    bends.DeleteArrayElementAtIndex(p);
                    EditorGUILayout.EndHorizontal();
                    break;
                }
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ 점 추가(끝에)"))
        {
            int n = points.arraySize;
            Vector2 lastPoint = n > 0 ? points.GetArrayElementAtIndex(n - 1).vector2Value : Vector2.zero;
            points.InsertArrayElementAtIndex(n);
            points.GetArrayElementAtIndex(n).vector2Value = lastPoint + new Vector2(0f, -1f);
            bends.InsertArrayElementAtIndex(n);
            bends.GetArrayElementAtIndex(n).floatValue = 1f;
        }
        if (GUILayout.Button(new GUIContent("점 휘어짐 모두 1로", "점마다의 휘어짐 배율을 모두 1(전체 값 그대로)로 되돌린다"), GUILayout.Width(130f)))
        {
            for (int p = 0; p < bends.arraySize; p++) bends.GetArrayElementAtIndex(p).floatValue = 1f;
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField("미리보기에서: 점 끌기 = 옮기기 · 빈 곳 더블클릭 = 끝에 점 추가 · 점 오른쪽 클릭 = 지우기", EditorStyles.wordWrappedMiniLabel);
    }

    static void ApplyPreset(EnemyWave.Group g, int preset)
    {
        g.points = new List<Vector2>();
        g.bends = new List<float>();
        g.smooth = true;
        g.closed = false;
        g.curvature = 1f;
        switch (preset)
        {
            case 1: // 위→아래 직선
                g.points.AddRange(new[] { new Vector2(0f, 6f), new Vector2(0f, -6.5f) });
                g.repeat = PathRepeat.Once; g.end = PathEnd.Leave; g.curvature = 0f;
                break;
            case 2: // S자
                g.points.AddRange(new[] { new Vector2(-1.8f, 6f), new Vector2(1.8f, 3f), new Vector2(-1.8f, 0f), new Vector2(1.8f, -3f), new Vector2(-1.8f, -6.5f) });
                g.repeat = PathRepeat.Once; g.end = PathEnd.Leave;
                break;
            case 3: // 가로지르기
                g.points.AddRange(new[] { new Vector2(-3.6f, 3.8f), new Vector2(0f, 2.2f), new Vector2(3.6f, 3.8f) });
                g.repeat = PathRepeat.Once; g.end = PathEnd.Leave;
                break;
            case 4: // U턴
                g.points.AddRange(new[] { new Vector2(-1.5f, 6f), new Vector2(-1.5f, 0.5f), new Vector2(0f, -1f), new Vector2(1.5f, 0.5f), new Vector2(1.5f, 6f) });
                g.repeat = PathRepeat.Once; g.end = PathEnd.Leave;
                break;
            case 5: // 원 돌기
                for (int k = 0; k < 8; k++)
                {
                    float a = (90f + k * 45f) * Mathf.Deg2Rad;
                    g.points.Add(new Vector2(0f, 2f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.6f);
                }
                g.repeat = PathRepeat.Loop; g.laps = 3; g.end = PathEnd.Normal; g.closed = true;
                break;
            case 6: // 옆에서 들어와 자리 잡기
                g.points.AddRange(new[] { new Vector2(-3.6f, 4.2f), new Vector2(-2f, 3.2f), new Vector2(-0.8f, 2.6f) });
                g.repeat = PathRepeat.Once; g.end = PathEnd.Normal;
                g.memberOffset = new Vector2(0.55f, -0.25f);
                break;
        }
    }

    // ================= 오른쪽: 미리보기 =================

    void RestartPreview()
    {
        sim.Clear();
        enemies.Clear();
        waveFrame = 0;
        restartWait = 0;
        simTime = 0f;
    }

    // 값을 고쳤을 때: 진행 중인 미리보기는 처음부터 다시
    void RestartPreviewSoft()
    {
        RestartPreview();
        Repaint();
    }

    void Update()
    {
        double now = EditorApplication.timeSinceStartup;
        float elapsed = Mathf.Min((float)(now - lastTime), 0.25f);
        lastTime = now;
        if (!playing || selected == null) return;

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
        BulletSimulator.ViewScale = 1f;
        if (selected == null) return;

        // 소환
        if (waveFrame <= selected.LastSpawnFrame)
        {
            spawns.Clear();
            selected.CollectSpawns(waveFrame, spawns);
            foreach (EnemyWave.Spawn spawn in spawns)
            {
                var brain = new EnemyBrain();
                brain.BeginPath(spawn.group.enemy, spawn.group, spawn.index);
                enemies.Add(new PreviewEnemy { brain = brain, definition = spawn.group.enemy, color = spawn.group.enemy.color });
            }
        }
        waveFrame++;

        // 이동과 공격
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            EnemyBrain brain = enemies[i].brain;
            BulletPattern fired = brain.Step(sim.Target);
            if (fired != null && showBullets) sim.Fire(fired, brain.Position);
            if (brain.WantsDespawn) enemies.RemoveAt(i);
        }
        sim.Step();

        // 다 끝났으면 다시
        bool done = waveFrame > selected.LastSpawnFrame && AllSettled();
        if (done && loopPreview)
        {
            restartWait++;
            if (restartWait >= RestartWait) RestartPreview();
        }
    }

    // 남은 적이 모두 궤적을 마쳤는지(평소 활동/멈춤으로 남은 적은 끝난 것으로 본다)
    bool AllSettled()
    {
        foreach (PreviewEnemy e in enemies)
        {
            if (e.brain.OnPath) return false;
        }
        foreach (PreviewEnemy e in enemies)
        {
            Vector2 p = e.brain.Position;
            if (Mathf.Abs(p.x) < 4.5f && Mathf.Abs(p.y) < 7.5f && !e.brain.Idle && e.brain.CurrentAction == null) return false; // 떠나는 중
        }
        return true;
    }

    void DrawPreview()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(PreviewWidth));
        EditorGUILayout.LabelField("미리보기", headerStyle);

        BulletSimulator.ViewScale = 1f;
        // 창 높이에 맞춘다(아래 버튼들이 가려지지 않게)
        float ratio = BulletSimulator.FieldHalfHeight / BulletSimulator.FieldHalfWidth;
        float height = Mathf.Min((PreviewWidth - 10f) * ratio, position.height - 190f);
        float width = height / ratio;
        Rect rect = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(false));
        EditorGUI.DrawRect(rect, new Color(0.03f, 0.03f, 0.05f, 1f));
        BulletSimulator.SetView(PreviewZoom, new Vector2(0f, 0.4f));

        HandleMouse(rect);

        if (Event.current.type == EventType.Repaint && selected != null)
        {
            GUI.BeginClip(rect);
            var local = new Rect(0f, 0f, rect.width, rect.height);

            // 실제 게임 화면의 테두리
            Vector2 min = BulletSimulator.ToPreview(local, new Vector2(-BulletSimulator.FieldHalfWidth, BulletSimulator.FieldHalfHeight));
            Vector2 max = BulletSimulator.ToPreview(local, new Vector2(BulletSimulator.FieldHalfWidth, -BulletSimulator.FieldHalfHeight));
            Handles.DrawSolidRectangleWithOutline(new Rect(min, max - min), new Color(0.07f, 0.07f, 0.12f, 1f), new Color(1f, 1f, 1f, 0.35f));

            DrawPaths(local);

            foreach (PreviewEnemy e in enemies)
            {
                Sprite sprite = SpriteAt(e.definition, e.brain.Clip, e.brain.ClipFrame);
                Vector2 position = e.brain.Position + new Vector2(0f, e.brain.Bob);
                if (sprite != null) BulletSimulator.DrawSprite(local, sprite, position, 1f, e.brain.Facing, e.color);
                else BulletSimulator.DrawDot(local, position, e.color, 10f);
            }
            sim.DrawPlayer(local);
            if (showBullets) sim.DrawBullets(local);
            GUI.EndClip();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(playing ? "일시정지" : "재생")) playing = !playing;
        if (GUILayout.Button("처음부터")) { RestartPreview(); playing = true; }
        using (new EditorGUI.DisabledScope(playing))
        {
            if (GUILayout.Button("한 프레임")) { StepPreview(); Repaint(); }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUIUtility.labelWidth = 70f;
        previewSpeed = EditorGUILayout.Slider("재생 속도", previewSpeed, 0.1f, 3f);
        EditorGUIUtility.labelWidth = 0f;
        loopPreview = EditorGUILayout.ToggleLeft("끝나면 다시 재생", loopPreview);
        showBullets = EditorGUILayout.ToggleLeft("탄막도 보기", showBullets);
        EditorGUILayout.LabelField("밝은 테두리: 실제 게임 화면 · 하늘색 원: 플레이어(Shift+드래그로 이동)\n" +
            (waveFrame / 50f).ToString("0.0") + "초 · 적 " + enemies.Count + "마리 · 탄환 " + sim.BulletCount + "발", EditorStyles.wordWrappedMiniLabel);

        EditorGUILayout.Space(6f);
        using (new EditorGUI.DisabledScope(!Application.isPlaying || selected == null))
        {
            if (GUILayout.Button("실행 중인 게임에서 실행")) WaveRunner.Play(selected);
        }
        EditorGUILayout.EndVertical();
    }

    // 묶음마다 궤적을 그린다. 편집 중인 묶음은 진하게, 점도 보여 준다.
    void DrawPaths(Rect local)
    {
        for (int g = 0; g < selected.groups.Count; g++)
        {
            EnemyWave.Group group = selected.groups[g];
            if (group == null) continue;
            bool editing = g == editGroup;
            Color color = GroupColors[g % GroupColors.Length];

            int shown = group.mirror == WaveMirror.Alternate || group.memberOffset != Vector2.zero ? Mathf.Min(group.count, 6) : 1;
            for (int m = 0; m < shown; m++)
            {
                EnemyPath path = group.BuildPath(m);
                var line = new Vector3[path.PointCount];
                for (int k = 0; k < line.Length; k++) line[k] = BulletSimulator.ToPreview(local, path.PointAt(k));
                Color c = color;
                c.a = m == 0 ? (editing ? 0.95f : 0.45f) : 0.2f;
                Handles.color = c;
                Handles.DrawAAPolyLine(m == 0 && editing ? 3f : 2f, line);

                if (m == 0 && line.Length > 1)
                {
                    // 진행 방향 화살표(끝 부분)
                    Vector2 end = path.Evaluate(path.Length, out Vector2 dir);
                    Vector2 tip = BulletSimulator.ToPreview(local, end);
                    Vector2 back = new Vector2(-dir.x, dir.y) * 9f;
                    Vector2 side = new Vector2(dir.y, dir.x) * 5f;
                    Handles.DrawAAConvexPolygon(tip, tip + back + side, tip + back - side);
                }
            }

            if (!editing) continue;
            for (int p = 0; p < group.points.Count; p++)
            {
                Vector2 at = BulletSimulator.ToPreview(local, group.points[p]);
                var box = new Rect(at.x - PointHandle * 0.5f, at.y - PointHandle * 0.5f, PointHandle, PointHandle);
                EditorGUI.DrawRect(box, p == dragPoint ? Color.white : color);
                GUI.Label(new Rect(at.x + 6f, at.y - 8f, 24f, 16f), (p + 1).ToString(), EditorStyles.miniBoldLabel);
            }
        }
    }

    void HandleMouse(Rect rect)
    {
        if (selected == null || editGroup >= selected.groups.Count) return;
        EnemyWave.Group group = selected.groups[editGroup];
        Event e = Event.current;
        if (!rect.Contains(e.mousePosition) && e.type != EventType.MouseUp && dragPoint < 0) return;

        if (e.shift && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0)
        {
            sim.Target = BulletSimulator.ToWorld(rect, e.mousePosition);
            e.Use();
            Repaint();
            return;
        }

        int hit = -1;
        for (int p = 0; p < group.points.Count; p++)
        {
            Vector2 at = rect.position + BulletSimulator.ToPreview(rect, group.points[p]);
            if ((at - e.mousePosition).sqrMagnitude <= PointHandle * PointHandle) { hit = p; break; }
        }

        switch (e.type)
        {
            case EventType.MouseDown when e.button == 0 && e.clickCount == 2 && hit < 0:
                Undo.RecordObject(selected, "궤적 점 추가");
                group.points.Add(Snap(BulletSimulator.ToWorld(rect, e.mousePosition)));
                Changed();
                e.Use();
                break;
            case EventType.MouseDown when e.button == 0 && hit >= 0:
                Undo.RecordObject(selected, "궤적 점 옮기기");
                dragPoint = hit;
                e.Use();
                break;
            case EventType.MouseDown when e.button == 1 && hit >= 0:
                if (group.points.Count > 2)
                {
                    Undo.RecordObject(selected, "궤적 점 지우기");
                    group.points.RemoveAt(hit);
                    if (hit < group.bends.Count) group.bends.RemoveAt(hit);
                    Changed();
                }
                e.Use();
                break;
            case EventType.MouseDrag when dragPoint >= 0:
                group.points[dragPoint] = Snap(BulletSimulator.ToWorld(rect, e.mousePosition));
                EditorUtility.SetDirty(selected);
                serialized.Update();
                e.Use();
                Repaint();
                break;
            case EventType.MouseUp when dragPoint >= 0:
                dragPoint = -1;
                Changed();
                e.Use();
                break;
        }
    }

    void Changed()
    {
        EditorUtility.SetDirty(selected);
        serialized.Update();
        RestartPreviewSoft();
    }

    static Vector2 Snap(Vector2 world)
    {
        return new Vector2(Mathf.Round(world.x * 20f) / 20f, Mathf.Round(world.y * 20f) / 20f);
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

    // ---- 작은 도우미 ----

    void Header(string title)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField(title, headerStyle);
        Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(line, new Color(1f, 1f, 1f, 0.15f));
    }

    static void SubHeader(string title)
    {
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
    }

    static void Field(SerializedObject so, string property, string label)
    {
        SerializedProperty p = so.FindProperty(property);
        EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip));
    }

    static void Field(SerializedProperty parent, string property, string label)
    {
        SerializedProperty p = parent.FindPropertyRelative(property);
        EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip), true);
    }

    static void Popup(SerializedProperty p, string label, string[] labels)
    {
        p.enumValueIndex = EditorGUILayout.Popup(new GUIContent(label, p.tooltip), p.enumValueIndex, labels);
    }

    void AssetNameField(Object asset)
    {
        string current = asset.name;
        string typed = EditorGUILayout.DelayedTextField(new GUIContent("파일 이름", "프로젝트 창에 보이는 에셋 이름. 고치고 Enter를 누르면 파일 이름이 바뀐다."), current);
        if (typed != current && !string.IsNullOrWhiteSpace(typed))
        {
            string error = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(asset), typed.Trim());
            if (!string.IsNullOrEmpty(error)) Debug.LogWarning("이름을 바꾸지 못했어요: " + error);
            GUI.FocusControl(null);
        }
    }
}
