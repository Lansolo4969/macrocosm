using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 플레이 루프 에디터: 등장 패턴 같은 단계들을 화살표로 이어 게임 한 판의 흐름(PlayLoop)을 만든다.
/// 왼쪽은 고른 것의 설정, 가운데는 단계와 화살표의 판(PlayLoopWindow.Graph.cs), 오른쪽은 미리보기다.
/// 미리보기는 게임과 같은 진행 로직(PlayLoopPlayer)으로 움직이고, 플레이어의 행동은 버튼으로 흉내 낸다.
/// </summary>
public partial class PlayLoopWindow : EditorWindow, IPlayLoopHost
{
    const string LoopFolder = "Assets/Data/PlayLoops";
    const string RosterPath = "Assets/Data/Enemies/EnemyRoster.asset";
    const float SideWidth = 320f;
    const float PreviewWidth = 270f;
    const int RestartWait = 60;
    const int PlayerMaxHp = 20;   // PlayerHud의 체력과 같다(미리보기의 체력 % 계산)

    static readonly string[] KindLabels = { "등장 패턴", "적 소환", "쉬기", "글자" };
    static readonly Color[] KindColors =
    {
        new Color(1f, 0.55f, 0.85f), new Color(0.45f, 0.85f, 1f), new Color(0.65f, 0.65f, 0.7f), new Color(1f, 0.85f, 0.35f),
    };
    static readonly string[] SpawnTimingLabels = { "소환이 다 끝나면", "적이 모두 사라지면", "아무 때나(조건이 맞는 순간)" };
    static readonly string[] TimeTimingLabels = { "시간이 다 되면", "시간이 다 되고 적도 모두 사라지면", "아무 때나(조건이 맞는 순간)" };
    static readonly string[] EndLabels = { "더 소환하지 않음", "무작위 소환 시작", "처음부터 다시(바퀴 +1)" };
    static readonly string[] CompareLabels = { "이상", "이하", "정확히" };

    // PlayFact 순서와 같다
    static readonly string[] FactLabels =
    {
        "이 단계에서 지난 시간(초)", "이 단계에서 맞은 횟수", "이 단계에서 처치한 적", "이 단계에서 삼킨 적",
        "이 단계에서 삼킨 탄환", "이 단계에서 뱉은 횟수", "남은 체력(%)", "남아 있는 적",
        "바퀴", "이 단계에 온 횟수", "게임 시작 후 시간(초)", "점수",
    };
    static readonly string[] FactShort = { "시간(초)", "맞음", "처치", "적 삼킴", "탄환 삼킴", "뱉음", "체력%", "남은 적", "바퀴", "온 횟수", "총 시간(초)", "점수" };
    static readonly string[] FactMenu =
    {
        "상황/이 단계에서 지난 시간", "플레이어/맞은 횟수", "플레이어/처치한 적", "플레이어/삼킨 적",
        "플레이어/삼킨 탄환", "플레이어/뱉은 횟수", "플레이어/남은 체력", "상황/남아 있는 적",
        "상황/바퀴", "상황/이 단계에 온 횟수", "상황/게임 시작 후 시간", "플레이어/점수",
    };
    static readonly PlayLoop.Condition[] FactDefaults =
    {
        new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 20f }, new PlayLoop.Condition { compare = PlayCompare.AtMost, value = 0f },
        new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 5f }, new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 1f },
        new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 5f }, new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 1f },
        new PlayLoop.Condition { compare = PlayCompare.AtMost, value = 30f }, new PlayLoop.Condition { compare = PlayCompare.AtMost, value = 2f },
        new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 2f }, new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 2f },
        new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 60f }, new PlayLoop.Condition { compare = PlayCompare.AtLeast, value = 1000f },
    };

    readonly List<PlayLoop> loops = new List<PlayLoop>();
    PlayLoop loop;
    SerializedObject serialized;
    EnemyRoster roster;
    int selectedNode = int.MinValue;
    int selectedArrow = -1;
    Vector2 sideScroll;
    GUIStyle headerStyle;

    // 미리보기
    readonly EnemyPreviewStage stage = new EnemyPreviewStage();
    PlayLoopPlayer player;
    int startNode = PlayLoop.StartId;
    PlayStats fake;                 // 버튼으로 흉내 낸 플레이어의 행동
    float fakeHp = 100f;
    int seenDamage;
    float killAfter = 8f;
    bool playing = true;
    bool replay = true;
    float speed = 1f;
    float simTime;
    double lastTime;
    int restartWait;
    string message;
    PlayLoop.Node messageNode;
    int messageLeft;

    [MenuItem("Tools/플레이 루프 에디터")]
    static void Open()
    {
        GetWindow<PlayLoopWindow>("플레이 루프 에디터").minSize = new Vector2(SideWidth + 340f + PreviewWidth, 600f);
    }

    void OnEnable()
    {
        wantsMouseMove = true;
        Undo.undoRedoPerformed += OnUndo;
        Reload();
        lastTime = EditorApplication.timeSinceStartup;
    }

    void OnDisable()
    {
        Undo.undoRedoPerformed -= OnUndo;
    }

    void OnUndo()
    {
        if (serialized != null && loop != null) serialized.Update();
        if (loop != null && selectedArrow >= loop.arrows.Count) selectedArrow = -1;
        RestartPreview();
        Repaint();
    }

    void OnProjectChange()
    {
        Reload();
        Repaint();
    }

    void Reload()
    {
        loops.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:PlayLoop"))
        {
            var asset = AssetDatabase.LoadAssetAtPath<PlayLoop>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null) loops.Add(asset);
        }
        loops.Sort((a, b) => EditorUtility.NaturalCompare(a.displayName, b.displayName));
        roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>(RosterPath);
        if (loop == null || !loops.Contains(loop))
        {
            bool gameLoop = roster != null && roster.playLoop != null && loops.Contains(roster.playLoop);
            Select(gameLoop ? roster.playLoop : loops.Count > 0 ? loops[0] : null);
        }
    }

    static List<EnemyWave> AllWaves()
    {
        var waves = new List<EnemyWave>();
        foreach (string guid in AssetDatabase.FindAssets("t:EnemyWave"))
        {
            var wave = AssetDatabase.LoadAssetAtPath<EnemyWave>(AssetDatabase.GUIDToAssetPath(guid));
            if (wave != null) waves.Add(wave);
        }
        waves.Sort((a, b) => EditorUtility.NaturalCompare(a.displayName, b.displayName));
        return waves;
    }

    void Select(PlayLoop picked)
    {
        loop = picked;
        serialized = picked != null ? new SerializedObject(picked) : null;
        linkFrom = int.MinValue;
        frameAllNext = true;
        startNode = PlayLoop.StartId;
        SelectNothing();
        RestartPreview();
    }

    void SelectNode(int id)
    {
        selectedNode = id;
        selectedArrow = -1;
        GUI.FocusControl(null);
        Repaint();
    }

    void SelectArrow(int index)
    {
        selectedNode = int.MinValue;
        selectedArrow = index;
        GUI.FocusControl(null);
        Repaint();
    }

    void SelectNothing()
    {
        SelectNode(int.MinValue);
    }

    void OnGUI()
    {
        if (headerStyle == null) headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
        if (loop != null && (serialized == null || serialized.targetObject != loop)) serialized = new SerializedObject(loop); // 스크립트를 다시 불러온 뒤

        DrawToolbar();
        EditorGUILayout.BeginHorizontal();
        DrawSide();
        DrawCanvas();
        DrawPreview();
        EditorGUILayout.EndHorizontal();
    }

    void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        var names = new string[loops.Count];
        for (int i = 0; i < names.Length; i++)
        {
            bool used = roster != null && roster.usePlayLoop && roster.playLoop == loops[i];
            names[i] = loops[i].displayName.Replace("/", "∕") + (used ? " (게임에서 사용 중)" : "");
        }
        int index = loops.IndexOf(loop);
        int picked = EditorGUILayout.Popup(index, names, EditorStyles.toolbarPopup, GUILayout.Width(230f));
        if (picked != index && picked >= 0) Select(loops[picked]);
        if (GUILayout.Button("새 플레이 루프", EditorStyles.toolbarButton)) Create(null);
        using (new EditorGUI.DisabledScope(loop == null))
        {
            if (GUILayout.Button("복제", EditorStyles.toolbarButton)) Create(loop);
            if (GUILayout.Button("삭제", EditorStyles.toolbarButton)) DeleteLoop();
            GUILayout.Space(12f);
            if (GUILayout.Button("루프 설정", EditorStyles.toolbarButton)) SelectNothing();
            if (GUILayout.Button("+ 단계 추가", EditorStyles.toolbarDropDown)) AddMenu(view, int.MinValue);
            if (GUILayout.Button(new GUIContent("자동 정렬", "'시작'에서 이어진 순서대로 위에서 아래로 늘어놓는다"), EditorStyles.toolbarButton)) ArrangeNodes();
            if (GUILayout.Button(new GUIContent("전체 보기", "단축키 F"), EditorStyles.toolbarButton)) frameAllNext = true;
        }
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
    }

    void Create(PlayLoop source)
    {
        if (!AssetDatabase.IsValidFolder(LoopFolder)) AssetDatabase.CreateFolder("Assets/Data", "PlayLoops");
        PlayLoop asset;
        if (source != null)
        {
            asset = Instantiate(source);
            asset.displayName = source.displayName + " 복사본";
        }
        else
        {
            asset = CreateInstance<PlayLoop>();
        }
        AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(LoopFolder + "/PlayLoop.asset"));
        AssetDatabase.SaveAssets();
        Reload();
        Select(asset);
    }

    void DeleteLoop()
    {
        if (!EditorUtility.DisplayDialog("플레이 루프 삭제", "'" + loop.displayName + "' 플레이 루프를 지울까요?", "삭제", "취소")) return;
        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(loop));
        loop = null;
        Reload();
        GUIUtility.ExitGUI();
    }

    // ================= 왼쪽: 고른 것의 설정 =================

    void DrawSide()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(SideWidth));
        if (loop == null)
        {
            EditorGUILayout.HelpBox("왼쪽 위 '새 플레이 루프'를 눌러 시작하세요.", MessageType.Info);
        }
        else
        {
            serialized.Update();
            EditorGUIUtility.labelWidth = 150f;
            EditorGUIUtility.wideMode = true;
            sideScroll = EditorGUILayout.BeginScrollView(sideScroll);

            int nodeIndex = loop.nodes.FindIndex(n => n.id == selectedNode);
            if (nodeIndex >= 0) DrawNodeSettings(serialized.FindProperty("nodes").GetArrayElementAtIndex(nodeIndex), loop.nodes[nodeIndex]);
            else if (selectedArrow >= 0 && selectedArrow < loop.arrows.Count) DrawArrowSettings(serialized.FindProperty("arrows").GetArrayElementAtIndex(selectedArrow), loop.arrows[selectedArrow]);
            else if (selectedNode == PlayLoop.StartId) DrawStartSettings();
            else if (selectedNode == PlayLoop.EndId) DrawEndSettings();
            else DrawLoopSettings();

            EditorGUILayout.EndScrollView();
            EditorGUIUtility.labelWidth = 0f;
            if (serialized.ApplyModifiedProperties()) RestartPreview();
        }
        DrawGameSettings();
        EditorGUILayout.EndVertical();
    }

    void DrawGameSettings()
    {
        if (roster == null) return;
        Header("게임 설정");
        var so = new SerializedObject(roster);
        so.Update();
        EditorGUIUtility.labelWidth = 130f;
        EditorGUILayout.PropertyField(so.FindProperty("usePlayLoop"), new GUIContent("플레이 루프로 진행", "켜면 게임이 아래 플레이 루프대로 진행된다"));
        TitledAssetField.Layout(so.FindProperty("playLoop"), new GUIContent("쓸 플레이 루프"));
        EditorGUIUtility.labelWidth = 0f;
        so.ApplyModifiedProperties();
        if (roster.usePlayLoop && roster.playLoop == null) EditorGUILayout.HelpBox("쓸 플레이 루프를 골라 주세요. 비어 있으면 예전 방식으로 진행돼요.", MessageType.Warning);
        EditorGUILayout.Space(4f);
    }

    void DrawLoopSettings()
    {
        Header("루프 설정");
        Field(serialized, "displayName", "이름");
        EditorGUILayout.LabelField("단계 " + loop.nodes.Count + "개 · 화살표 " + loop.arrows.Count + "개", EditorStyles.miniLabel);

        Header("바퀴마다 어려워지기");
        EditorGUILayout.LabelField("'끝'에서 처음부터 다시 돌거나, '바퀴 +1'을 켠 화살표를 지나면 바퀴가 늘어요.", EditorStyles.wordWrappedMiniLabel);
        PercentField(serialized.FindProperty("hpPerLap"), "적 체력 늘리기(%)", 500f);
        PercentField(serialized.FindProperty("gapCutPerLap"), "단계 사이 시간 줄이기(%)", 50f);

        Header("함께 나오는 것");
        Field(serialized, "randomSpawns", "무작위 소환도 계속");
        Field(serialized, "combos", "콤보 타임 허용");
        Field(serialized, "formations", "줄지어 이동 허용");
        Field(serialized, "maxAlive", "적 수 제한(0 = 없음)");

        Header("AI 작업 메모");
        SerializedProperty notes = serialized.FindProperty("aiNotes");
        notes.stringValue = EditorGUILayout.TextArea(notes.stringValue, new GUIStyle(EditorStyles.textArea) { wordWrap = true }, GUILayout.MinHeight(80f));
    }

    void DrawStartSettings()
    {
        Header("시작");
        FramesField(serialized.FindProperty("startDelay"), "첫 단계까지");
        WarningBox(PlayLoop.StartId);
        DrawOutgoing(PlayLoop.StartId);
    }

    void DrawEndSettings()
    {
        Header("끝");
        Popup(serialized.FindProperty("end"), "여기에 닿으면", EndLabels);
        EditorGUILayout.LabelField("나가는 화살표가 없는 단계를 마쳐도(적이 모두 사라지면) 여기에 온 것과 같아요.", EditorStyles.wordWrappedMiniLabel);
    }

    void DrawNodeSettings(SerializedProperty node, PlayLoop.Node data)
    {
        Header("단계");
        Popup(node.FindPropertyRelative("kind"), "하는 일", KindLabels);
        Field(node, "label", "메모(상자에 보임)");
        switch (data.kind)
        {
            case PlayNodeKind.Wave:
                Field(node, "wave", "등장 패턴");
                using (new EditorGUI.DisabledScope(data.wave == null))
                {
                    if (GUILayout.Button("적 궤적 에디터에서 열기")) WaveToolWindow.Open(data.wave);
                }
                break;
            case PlayNodeKind.Enemies:
                Field(node, "enemy", "적(없음 = 등장 목록)");
                Field(node, "count", "적의 수");
                FramesField(node.FindPropertyRelative("interval"), "적 사이 간격");
                break;
            case PlayNodeKind.Rest:
                FramesField(node.FindPropertyRelative("frames"), "쉬는 시간");
                break;
            case PlayNodeKind.Message:
                Field(node, "message", "글자");
                EditorGUILayout.LabelField("{웨이브} = 몇 번째 등장 패턴인지 · {바퀴} = 몇 바퀴째인지", EditorStyles.wordWrappedMiniLabel);
                Field(node, "messageColor", "색");
                Field(node, "messageScale", "크기");
                Field(node, "messagePosition", "위치");
                FramesField(node.FindPropertyRelative("frames"), "떠 있는 시간");
                break;
        }
        if (data.Spawns)
        {
            Field(node, "times", "되풀이 횟수");
            if (data.times > 1) FramesField(node.FindPropertyRelative("timesGap"), "되풀이 사이");
        }
        WarningBox(data.id);
        if (GUILayout.Button("여기서부터 미리보기")) PreviewFrom(data.id);
        DrawOutgoing(data.id);
    }

    // 이 단계에서 나가는 화살표 목록(누르면 그 화살표를 고른다)
    void DrawOutgoing(int id)
    {
        Header("여기서 나가는 화살표");
        bool any = false;
        for (int i = 0; i < loop.arrows.Count; i++)
        {
            PlayLoop.Arrow arrow = loop.arrows[i];
            if (arrow.from != id) continue;
            any = true;
            if (GUILayout.Button("→ " + TitleOf(arrow.to) + "   (" + ArrowText(arrow).Replace("\n", " · ") + ")", new GUIStyle(EditorStyles.miniButton) { alignment = TextAnchor.MiddleLeft }))
            {
                SelectArrow(i);
            }
        }
        if (!any) EditorGUILayout.LabelField("아직 없어요. 상자 아래 동그라미를 끌어 다른 단계에 놓으세요.", EditorStyles.wordWrappedMiniLabel);
        else EditorGUILayout.LabelField("조건이 있는 화살표를 먼저 봐요. 맞는 것이 없으면 조건 없는 화살표 중에서 비중에 따라 골라요.", EditorStyles.wordWrappedMiniLabel);
    }

    void DrawArrowSettings(SerializedProperty arrow, PlayLoop.Arrow data)
    {
        Header("화살표");
        EditorGUILayout.LabelField(TitleOf(data.from) + "  →  " + TitleOf(data.to), EditorStyles.wordWrappedLabel);

        PlayLoop.Node from = loop.Find(data.from);
        if (data.from != PlayLoop.StartId)
        {
            Popup(arrow.FindPropertyRelative("timing"), "언제 지나가나", from != null && from.Spawns ? SpawnTimingLabels : TimeTimingLabels);
        }
        FramesField(arrow.FindPropertyRelative("gap"), "다음 단계까지 쉬는 시간");

        Header("조건(모두 맞아야 지나감)");
        SerializedProperty conditions = arrow.FindPropertyRelative("conditions");
        for (int i = 0; i < conditions.arraySize; i++)
        {
            SerializedProperty condition = conditions.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginHorizontal();
            SerializedProperty fact = condition.FindPropertyRelative("fact");
            fact.enumValueIndex = EditorGUILayout.Popup(fact.enumValueIndex, FactLabels, GUILayout.MinWidth(120f));
            EditorGUILayout.PropertyField(condition.FindPropertyRelative("value"), GUIContent.none, GUILayout.Width(48f));
            SerializedProperty compare = condition.FindPropertyRelative("compare");
            compare.enumValueIndex = EditorGUILayout.Popup(compare.enumValueIndex, CompareLabels, GUILayout.Width(54f));
            bool remove = GUILayout.Button("X", GUILayout.Width(22f));
            EditorGUILayout.EndHorizontal();
            if (remove)
            {
                conditions.DeleteArrayElementAtIndex(i);
                break;
            }
        }
        if (conditions.arraySize == 0) EditorGUILayout.LabelField("조건 없음: 때가 되면 지나가요.", EditorStyles.miniLabel);
        if (GUILayout.Button("+ 조건 추가")) ConditionMenu(selectedArrow);
        if (data.timing == PlayArrowTiming.Anytime && data.from != PlayLoop.StartId)
        {
            if (data.conditions.Count == 0)
            {
                EditorGUILayout.HelpBox("조건이 없어서 이 단계를 시작하자마자 다음 단계로 넘어가요(두 단계가 동시에 진행돼요).", MessageType.Info);
            }
            else if (data.conditions.TrueForAll(c => c.compare == PlayCompare.AtMost && c.fact <= PlayFact.Spits))
            {
                EditorGUILayout.HelpBox("이 조건은 단계를 시작하자마자 맞아 버려요. '적이 모두 사라지면'으로 바꾸는 게 좋아요.", MessageType.Warning);
            }
        }

        Header("확률");
        Field(arrow, "weight", "비중");
        string percent = Percent(data);
        EditorGUILayout.LabelField(percent != null
            ? "같은 때, 같은 조건의 화살표 중에서 " + percent + " 확률로 골라요."
            : "같은 때에 지나갈 수 있는 화살표가 여럿일 때, 비중이 클수록 자주 골라요.", EditorStyles.wordWrappedMiniLabel);

        Header("바퀴");
        Field(arrow, "nextLap", "지나가면 바퀴 +1");

        EditorGUILayout.Space(8f);
        if (GUILayout.Button("화살표 지우기"))
        {
            serialized.ApplyModifiedProperties();
            DeleteSelected();
            GUIUtility.ExitGUI();
        }
    }

    void ConditionMenu(int arrowIndex)
    {
        var menu = new GenericMenu();
        for (int i = 0; i < FactMenu.Length; i++)
        {
            int fact = i;
            menu.AddItem(new GUIContent(FactMenu[i]), false, () =>
            {
                if (loop == null || arrowIndex >= loop.arrows.Count) return;
                Undo.RecordObject(loop, "조건 추가");
                loop.arrows[arrowIndex].conditions.Add(new PlayLoop.Condition { fact = (PlayFact)fact, compare = FactDefaults[fact].compare, value = FactDefaults[fact].value });
                GraphChanged();
            });
        }
        menu.ShowAsContext();
    }

    // ================= 이름과 경고 =================

    string TitleOf(int id)
    {
        if (id == PlayLoop.StartId) return "시작";
        if (id == PlayLoop.EndId) return "끝";
        PlayLoop.Node node = loop.Find(id);
        return node != null ? NodeTitle(node) : "(없는 단계)";
    }

    static string NodeTitle(PlayLoop.Node node)
    {
        switch (node.kind)
        {
            case PlayNodeKind.Wave: return node.wave != null ? node.wave.displayName : "등장 패턴 고르기";
            case PlayNodeKind.Enemies: return node.enemy != null ? node.enemy.displayName : "아무 적";
            case PlayNodeKind.Rest: return "쉬기 " + Seconds(node.frames);
            default: return "“" + node.message + "”";
        }
    }

    static string NodeInfo(PlayLoop.Node node)
    {
        string info = KindLabels[(int)node.kind];
        if (node.kind == PlayNodeKind.Enemies) info += " " + node.count + "마리";
        if (node.Spawns && node.times > 1) info += " ×" + node.times;
        return string.IsNullOrEmpty(node.label) ? info : info + " · " + node.label;
    }

    // 화살표에 붙는 글: 때, 조건들, 확률
    string ArrowText(PlayLoop.Arrow arrow)
    {
        var lines = new List<string>();
        PlayLoop.Node from = loop.Find(arrow.from);
        if (from != null)
        {
            switch (arrow.timing)
            {
                case PlayArrowTiming.AfterSpawn: lines.Add(from.Spawns ? "소환 끝나면" : "시간 되면"); break;
                case PlayArrowTiming.WhenCleared: lines.Add("모두 처치하면"); break;
                default: lines.Add(arrow.conditions.Count > 0 ? "도중에" : "동시에"); break;
            }
        }
        foreach (PlayLoop.Condition c in arrow.conditions)
        {
            lines.Add(FactShort[(int)c.fact] + " " + c.value.ToString("0.##") + " " + CompareLabels[(int)c.compare]);
        }
        string percent = Percent(arrow);
        if (percent != null) lines.Add(percent);
        if (arrow.nextLap) lines.Add("바퀴 +1");
        return lines.Count > 0 ? string.Join("\n", lines) : "바로";
    }

    // 같은 때, 같은 조건의 화살표끼리 겨루는 확률. 겨룰 상대가 없으면 null.
    string Percent(PlayLoop.Arrow arrow)
    {
        float total = 0f;
        int rivals = 0;
        foreach (PlayLoop.Arrow other in loop.arrows)
        {
            if (other.from != arrow.from || !SameWhen(other, arrow)) continue;
            total += other.weight;
            rivals++;
        }
        return rivals > 1 && total > 0f ? Mathf.RoundToInt(arrow.weight / total * 100f) + "%" : null;
    }

    static bool SameWhen(PlayLoop.Arrow a, PlayLoop.Arrow b)
    {
        if (a.from != PlayLoop.StartId && a.timing != b.timing || a.conditions.Count != b.conditions.Count) return false;
        for (int i = 0; i < a.conditions.Count; i++)
        {
            PlayLoop.Condition x = a.conditions[i], y = b.conditions[i];
            if (x.fact != y.fact || x.compare != y.compare || !Mathf.Approximately(x.value, y.value)) return false;
        }
        return true;
    }

    // 이 단계에 문제가 있으면 그 설명, 없으면 null
    string Warning(int id)
    {
        if (id == PlayLoop.EndId) return null;
        bool any = false, free = false, reached = id == PlayLoop.StartId;
        foreach (PlayLoop.Arrow arrow in loop.arrows)
        {
            if (arrow.to == id && arrow.from != id) reached = true;
            if (arrow.from != id) continue;
            any = true;
            if (arrow.conditions.Count == 0 && arrow.weight > 0f) free = true;
        }
        if (loop.Find(id) is PlayLoop.Node node && node.kind == PlayNodeKind.Wave && node.wave == null) return "등장 패턴이 비어 있어요. 이 단계는 그냥 지나가요.";
        if (id == PlayLoop.StartId && !any) return "'시작'에서 나가는 화살표가 없어요. 첫 단계로 이어 주세요.";
        if (!reached) return "이 단계로 들어오는 화살표가 없어서 열리지 않아요.";
        if (any && !free) return "나가는 화살표에 모두 조건이 있어요. 조건이 하나도 맞지 않으면 여기서 멈춰 있어요. 조건 없는 화살표를 하나 두면 안전해요.";
        return null;
    }

    void WarningBox(int id)
    {
        string warning = Warning(id);
        if (warning != null) EditorGUILayout.HelpBox(warning, MessageType.Warning);
    }

    // ================= 오른쪽: 미리보기 =================

    // 판에 표시할 진행 상황: 게임이 이 루프로 돌고 있으면 게임, 아니면 미리보기
    PlayLoopPlayer RunningPlayer
    {
        get
        {
            PlayLoopDirector director = PlayLoopDirector.Current;
            return Application.isPlaying && director != null && director.Loop == loop ? director.Player : player;
        }
    }

    void RestartPreview()
    {
        stage.Clear();
        fake = new PlayStats();
        fakeHp = 100f;
        seenDamage = 0;
        messageLeft = 0;
        restartWait = 0;
        simTime = 0f;
        player = loop != null ? new PlayLoopPlayer(loop, this, startNode) : null;
    }

    void PreviewFrom(int id)
    {
        startNode = id;
        playing = true;
        RestartPreview();
    }

    void Update()
    {
        double now = EditorApplication.timeSinceStartup;
        float elapsed = Mathf.Min((float)(now - lastTime), 0.25f);
        lastTime = now;
        if (loop == null) return;
        if (player == null) RestartPreview();
        if (!playing) return;

        simTime += elapsed * speed;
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
        player.Step();
        stage.Step();
        if (messageLeft > 0) messageLeft--;

        int damage = stage.sim.DamageTaken - seenDamage;
        seenDamage = stage.sim.DamageTaken;
        if (damage > 0)
        {
            fakeHp -= damage * 100f / PlayerMaxHp;
            if (fakeHp <= 0f) fakeHp = 100f; // 쓰러져도 미리보기는 계속된다
        }

        // 미리보기에는 플레이어의 공격이 없으므로, 적은 이 시간이 지나면 처치된 것으로 본다
        int lifetime = Mathf.RoundToInt(killAfter / BulletSimulator.SimStep);
        for (int i = stage.enemies.Count - 1; i >= 0; i--)
        {
            if (stage.enemies[i].age <= lifetime) continue;
            stage.enemies.RemoveAt(i);
            fake.kills++;
        }

        if (player.Finished && stage.enemies.Count == 0 && replay && ++restartWait >= RestartWait) RestartPreview();
    }

    void DrawPreview()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(PreviewWidth));
        EditorGUILayout.LabelField("미리보기", headerStyle);
        Rect rect = stage.Layout(PreviewWidth - 8f, position.height - 330f);
        if (stage.DragPlayer(rect)) Repaint();
        if (Event.current.type == EventType.Repaint && loop != null)
        {
            GUI.BeginClip(rect);
            var local = new Rect(0f, 0f, rect.width, rect.height);
            EnemyPreviewStage.DrawField(local);
            stage.DrawActors(local);
            DrawMessage(local);
            GUI.EndClip();
        }
        EditorGUILayout.LabelField(Status(), new GUIStyle(EditorStyles.boldLabel) { wordWrap = true }, GUILayout.Height(32f));

        using (new EditorGUI.DisabledScope(loop == null))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(playing ? "일시정지" : "재생")) playing = !playing;
            if (GUILayout.Button("처음부터")) PreviewFrom(PlayLoop.StartId);
            using (new EditorGUI.DisabledScope(loop == null || loop.Find(selectedNode) == null))
            {
                if (GUILayout.Button("고른 단계부터")) PreviewFrom(selectedNode);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUIUtility.labelWidth = 70f;
            speed = EditorGUILayout.Slider("재생 속도", speed, 0.1f, 5f);
            killAfter = EditorGUILayout.Slider(new GUIContent("적 처치(초)", "미리보기에는 플레이어의 공격이 없으므로, 적은 나온 지 이 시간이 지나면 처치된 것으로 본다"), killAfter, 1f, 30f);

            EditorGUILayout.LabelField("플레이어 행동 흉내 내기(조건 시험)", EditorStyles.miniBoldLabel);
            fakeHp = EditorGUILayout.Slider(new GUIContent("체력(%)", "탄환에 맞으면 줄고, 0이 되면 다시 가득 찬다"), fakeHp, 0f, 100f);
            EditorGUIUtility.labelWidth = 0f;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("맞음 +1")) fake.hitsTaken++;
            if (GUILayout.Button("뱉음 +1")) fake.spits++;
            if (GUILayout.Button("탄환 삼킴 +1")) fake.bulletsEaten++;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(stage.enemies.Count == 0))
            {
                if (GUILayout.Button("적 삼킴 +1"))
                {
                    stage.enemies.RemoveAt(0);
                    fake.enemiesEaten++;
                }
                if (GUILayout.Button("모두 처치"))
                {
                    fake.kills += stage.enemies.Count;
                    stage.enemies.Clear();
                }
            }
            EditorGUILayout.EndHorizontal();
            stage.showBullets = EditorGUILayout.ToggleLeft("탄막도 보기(맞으면 조건에 세어요)", stage.showBullets);
            replay = EditorGUILayout.ToggleLeft("끝나면 다시 재생", replay);
        }

        using (new EditorGUI.DisabledScope(!Application.isPlaying || loop == null))
        {
            bool fromNode = loop != null && loop.Find(selectedNode) != null;
            if (GUILayout.Button(fromNode ? "실행 중인 게임에서 고른 단계부터" : "실행 중인 게임에서 처음부터"))
            {
                var spawner = FindAnyObjectByType<EnemySpawner>();
                PlayLoopDirector.Play(loop, spawner != null ? spawner.Roster : roster, fromNode ? selectedNode : PlayLoop.StartId);
            }
        }
        EditorGUILayout.EndVertical();
    }

    string Status()
    {
        PlayLoopPlayer running = RunningPlayer;
        if (loop == null || running == null) return "";
        string where = running != player ? "게임: " : "";
        if (running.Finished) return where + "끝에 닿았어요.";
        string state = running.Moving ? " → 다음 단계로" : running.NodeId != PlayLoop.StartId && running.NodeDone ? " (화살표 조건을 기다리는 중)" : "";
        return where + running.Lap + "바퀴째 · " + TitleOf(running.NodeId) + state;
    }

    void DrawMessage(Rect local)
    {
        if (messageLeft <= 0 || messageNode == null) return;
        Vector2 at = BulletSimulator.ToPreview(local, messageNode.messagePosition);
        var style = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Clamp(Mathf.RoundToInt(messageNode.messageScale * 8f), 8, 60) };
        style.normal.textColor = messageNode.messageColor;
        GUI.Label(new Rect(at.x - 200f, at.y - 40f, 400f, 80f), message, style);
    }

    void OnInspectorUpdate()
    {
        if (Application.isPlaying) Repaint(); // 게임의 진행을 판에 보여 준다
    }

    // ---- IPlayLoopHost: 미리보기 안에서 펼친다 ----

    int IPlayLoopHost.AliveCount => stage.enemies.Count;

    PlayStats IPlayLoopHost.Stats
    {
        get
        {
            PlayStats stats = fake;
            stats.hitsTaken += stage.sim.HitCount;
            stats.hpPercent = fakeHp;
            stats.score = fake.kills * 100;
            return stats;
        }
    }

    void IPlayLoopHost.SpawnWaveEnemy(EnemyWave.Spawn spawn, float hpScale)
    {
        stage.Add(spawn);
    }

    void IPlayLoopHost.SpawnEnemy(EnemyDefinition enemy, float hpScale)
    {
        if (enemy == null && roster != null) enemy = roster.Pick();
        if (enemy != null) stage.Add(enemy);
    }

    void IPlayLoopHost.ShowMessage(string text, PlayLoop.Node node)
    {
        message = text;
        messageNode = node;
        messageLeft = node.frames;
    }

    // ---- 작은 도우미 ----

    void Header(string title)
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField(title, headerStyle);
        EditorGUI.DrawRect(GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true)), new Color(1f, 1f, 1f, 0.15f));
    }

    static void Field(SerializedObject so, string property, string label)
    {
        SerializedProperty p = so.FindProperty(property);
        TitledAssetField.Layout(p, new GUIContent(label, p.tooltip));
    }

    static void Field(SerializedProperty parent, string property, string label)
    {
        SerializedProperty p = parent.FindPropertyRelative(property);
        TitledAssetField.Layout(p, new GUIContent(label, p.tooltip));
    }

    static void Popup(SerializedProperty p, string label, string[] labels)
    {
        p.enumValueIndex = EditorGUILayout.Popup(new GUIContent(label, p.tooltip), p.enumValueIndex, labels);
    }

    static string Seconds(int frames) => (frames / 50f).ToString("0.##") + "초";

    // 프레임 수 칸 + 몇 초인지
    static void FramesField(SerializedProperty p, string label)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PropertyField(p, new GUIContent(label, (p.tooltip + " (프레임, 50 = 1초)").Trim()));
        GUILayout.Label(Seconds(p.intValue), EditorStyles.miniLabel, GUILayout.Width(46f));
        EditorGUILayout.EndHorizontal();
    }

    static void PercentField(SerializedProperty p, string label, float max)
    {
        EditorGUI.BeginChangeCheck();
        float percent = EditorGUILayout.FloatField(new GUIContent(label, p.tooltip), Mathf.Round(p.floatValue * 1000f) / 10f);
        if (EditorGUI.EndChangeCheck()) p.floatValue = Mathf.Clamp(percent, 0f, max) / 100f;
    }
}
