using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 적 에디터. 적 정의(EnemyDefinition)를 만들고 고친다.
/// 왼쪽: 적 목록 / 가운데: 스탯·이동·행동(애니메이션과 탄막 패턴) 설정 / 오른쪽: 미리보기.
/// 미리보기는 플레이 모드 없이 적을 실제로 움직여 보인다. 게임과 같은 로직(EnemyBrain)과
/// 같은 탄환 계산(BulletSimulator)을 쓴다.
/// </summary>
public class EnemyToolWindow : EditorWindow
{
    const string DefinitionFolder = "Assets/Data/Enemies";
    const string RosterPath = "Assets/Data/Enemies/EnemyRoster.asset";
    const string DefaultPrefabPath = "Assets/Prefabs/Enemy/virus_1_prefab.prefab";
    const float ListWidth = 200f;
    const float PreviewWidth = 250f;

    static readonly string[] MoveLabels = { "배회(구역 안을 옮겨 다님)", "추격(플레이어를 쫓음)", "좌우 왕복", "자리 지키기" };
    static readonly string[] OrderLabels = { "무작위(비중에 따라)", "목록 순서대로" };

    readonly List<EnemyDefinition> definitions = new List<EnemyDefinition>();
    EnemyDefinition selected;
    SerializedObject serialized;
    EnemyRoster roster;
    Vector2 listScroll;
    Vector2 editScroll;
    GUIStyle headerStyle;

    // 미리보기
    readonly BulletSimulator sim = new BulletSimulator();
    readonly Dictionary<(AnimationClip, string), AnimationCurve> transformCurves = new Dictionary<(AnimationClip, string), AnimationCurve>();
    readonly Dictionary<AnimationClip, ObjectReferenceKeyframe[]> spriteKeys = new Dictionary<AnimationClip, ObjectReferenceKeyframe[]>();
    EnemyBrain brain;
    bool previewPlaying = true;
    bool showArea = true;
    float previewSpeed = 1f;
    float simTime;
    double lastTime;
    string lastFired = "";

    // 콤보 타임 탭
    static readonly string[] TabLabels = { "적", "콤보 타임" };
    static readonly string[] ComboKindLabels = { "메모만(구현 전 · AI 설명)", "모여서 기 모아 패턴 시전" };
    static readonly string[] FormationLabels = { "십자(+)", "X자", "매번 무작위" };
    int tab;
    int comboIndex;
    SerializedObject rosterSerialized;
    Vector2 comboListScroll;
    Vector2 comboEditScroll;

    [MenuItem("Tools/적 에디터")]
    static void Open()
    {
        GetWindow<EnemyToolWindow>("적 에디터").minSize = new Vector2(860f, 520f);
    }

    void OnEnable()
    {
        Reload();
    }

    void OnDisable()
    {
        sim.Clear();
    }

    void OnProjectChange()
    {
        Reload();
        Repaint();
    }

    void Reload()
    {
        definitions.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:EnemyDefinition"))
        {
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (definition != null) definitions.Add(definition);
        }
        definitions.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>(RosterPath);

        if (selected == null || !definitions.Contains(selected))
        {
            Select(definitions.Count > 0 ? definitions[0] : null);
        }
    }

    void Select(EnemyDefinition definition)
    {
        selected = definition;
        serialized = definition != null ? new SerializedObject(definition) : null;
        GUI.FocusControl(null);
        RestartPreview();
    }

    void OnGUI()
    {
        // 스크립트를 다시 불러온 뒤에는 고른 에셋만 남고 SerializedObject는 사라진다
        if (selected != null && serialized == null) serialized = new SerializedObject(selected);

        if (headerStyle == null)
        {
            headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
        }

        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        tab = GUILayout.Toolbar(tab, TabLabels, EditorStyles.toolbarButton, GUILayout.Width(220f));
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        if (tab == 1)
        {
            DrawCombos();
            return;
        }

        EditorGUILayout.BeginHorizontal();
        DrawList();
        DrawEditor();
        DrawPreview();
        EditorGUILayout.EndHorizontal();
    }

    // ---- 콤보 타임 탭 ----

    EnemyRoster EnsureRoster()
    {
        if (roster == null)
        {
            roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>(RosterPath);
        }
        if (roster == null)
        {
            roster = CreateInstance<EnemyRoster>();
            AssetDatabase.CreateAsset(roster, RosterPath);
            AssetDatabase.SaveAssets();
        }
        if (rosterSerialized == null || rosterSerialized.targetObject != roster)
        {
            rosterSerialized = new SerializedObject(roster);
        }
        return roster;
    }

    void DrawCombos()
    {
        EnsureRoster();
        rosterSerialized.Update();
        SerializedProperty list = rosterSerialized.FindProperty("combos");
        comboIndex = Mathf.Clamp(comboIndex, 0, Mathf.Max(0, list.arraySize - 1));

        EditorGUILayout.BeginHorizontal();

        // 왼쪽: 목록
        EditorGUILayout.BeginVertical(GUILayout.Width(ListWidth));
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("새 콤보", EditorStyles.toolbarButton))
        {
            Undo.RecordObject(roster, "콤보 추가");
            roster.combos.Add(new ComboDefinition());
            EditorUtility.SetDirty(roster);
            rosterSerialized.Update();
            comboIndex = roster.combos.Count - 1;
            GUI.FocusControl(null);
        }
        using (new EditorGUI.DisabledScope(list.arraySize == 0))
        {
            if (GUILayout.Button("복제", EditorStyles.toolbarButton))
            {
                Undo.RecordObject(roster, "콤보 복제");
                ComboDefinition copy = JsonUtility.FromJson<ComboDefinition>(JsonUtility.ToJson(roster.combos[comboIndex]));
                copy.pattern = roster.combos[comboIndex].pattern;
                copy.name += " 복사";
                roster.combos.Insert(comboIndex + 1, copy);
                EditorUtility.SetDirty(roster);
                rosterSerialized.Update();
                comboIndex++;
                GUI.FocusControl(null);
            }
            if (GUILayout.Button("삭제", EditorStyles.toolbarButton)
                && EditorUtility.DisplayDialog("콤보 삭제", "'" + roster.combos[comboIndex].name + "' 콤보를 지울까요?", "삭제", "취소"))
            {
                Undo.RecordObject(roster, "콤보 삭제");
                roster.combos.RemoveAt(comboIndex);
                EditorUtility.SetDirty(roster);
                rosterSerialized.Update();
                comboIndex = Mathf.Max(0, comboIndex - 1);
                GUI.FocusControl(null);
            }
        }
        EditorGUILayout.EndHorizontal();

        list = rosterSerialized.FindProperty("combos");
        comboListScroll = EditorGUILayout.BeginScrollView(comboListScroll);
        for (int i = 0; i < roster.combos.Count; i++)
        {
            ComboDefinition combo = roster.combos[i];
            Rect row = GUILayoutUtility.GetRect(ListWidth - 20f, 38f);
            if (i == comboIndex) EditorGUI.DrawRect(row, new Color(0.24f, 0.48f, 0.9f, 0.45f));
            GUI.Label(new Rect(row.x + 6f, row.y + 2f, row.width - 8f, 18f), combo.name, EditorStyles.boldLabel);
            string who = combo.enemy != null ? combo.enemy.displayName : "같은 적";
            string summary = combo.kind == ComboKind.Memo ? "메모(구현 전)" : (who + " " + combo.enemyCount + "마리 · " + (combo.Playable ? "게임에서 발동" : "꺼짐/패턴 없음"));
            GUI.Label(new Rect(row.x + 6f, row.y + 19f, row.width - 8f, 16f), summary, EditorStyles.miniLabel);
            if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
            {
                comboIndex = i;
                GUI.FocusControl(null);
                Event.current.Use();
                Repaint();
            }
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();

        // 오른쪽: 편집
        EditorGUILayout.BeginVertical();
        comboEditScroll = EditorGUILayout.BeginScrollView(comboEditScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
        EditorGUIUtility.wideMode = true;
        if (list.arraySize == 0)
        {
            EditorGUILayout.HelpBox("콤보가 없어요. '새 콤보'로 추가하세요.", MessageType.Info);
        }
        else
        {
            SerializedProperty item = list.GetArrayElementAtIndex(comboIndex);
            EditorGUIUtility.labelWidth = 150f;

            Header("콤보");
            Field(item, "name", "이름");
            Field(item, "enabled", "게임에서 발동");
            SerializedProperty kind = item.FindPropertyRelative("kind");
            kind.enumValueIndex = EditorGUILayout.Popup(new GUIContent("종류"), kind.enumValueIndex, ComboKindLabels);

            if (kind.enumValueIndex == (int)ComboKind.Memo)
            {
                EditorGUILayout.HelpBox("아직 구현되지 않은 콤보예요. 아래에 어떤 콤보인지 적어 두고, 나중에 AI에게 이 콤보를 구현해 달라고 부탁하세요. 게임에서는 발동하지 않아요.", MessageType.Info);
                Field(item, "enemy", "콤보를 쓰는 적");
            }
            else
            {
                Header("발동 조건");
                Field(item, "enemy", "콤보를 쓰는 적");
                if (item.FindPropertyRelative("enemy").objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("비워 두면 같은 종류의 적이면 어떤 적이든 모여서 발동해요.", MessageType.None);
                }
                Field(item, "enemyCount", "필요한 같은 적 수(쉬는 적)");
                Field(item, "cooldown", "재발동 대기(프레임)");
                Field(item, "weight", "비중");

                Header("모이기");
                SerializedProperty formation = item.FindPropertyRelative("formation");
                formation.enumValueIndex = EditorGUILayout.Popup(new GUIContent("모양"), formation.enumValueIndex, FormationLabels);
                Field(item, "center", "중심");
                Field(item, "radius", "중심과의 거리");
                Field(item, "gatherTimeout", "모이기 최대 시간(프레임)");

                Header("기 모으기와 시전");
                Field(item, "chargeFrames", "기 모으는 시간(프레임)");
                EditorGUILayout.LabelField(" ", (item.FindPropertyRelative("chargeFrames").intValue / 50f).ToString("0.##") + "초", EditorStyles.miniLabel);
                Field(item, "energyColor", "기 색");
                Field(item, "pattern", "시전할 탄막 패턴");
                if (item.FindPropertyRelative("pattern").objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("탄막 패턴이 비어 있으면 발동하지 않아요.", MessageType.Warning);
                }
            }

            Header("AI 작업 메모");
            SerializedProperty notes = item.FindPropertyRelative("aiNotes");
            notes.stringValue = EditorGUILayout.TextArea(notes.stringValue, new GUIStyle(EditorStyles.textArea) { wordWrap = true }, GUILayout.MinHeight(140f));
            EditorGUIUtility.labelWidth = 0f;
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndHorizontal();
        rosterSerialized.ApplyModifiedProperties();
    }

    // ---- 왼쪽: 목록 ----

    void DrawList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(ListWidth));

        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("새 적", EditorStyles.toolbarButton)) Create(null);
        using (new EditorGUI.DisabledScope(selected == null))
        {
            if (GUILayout.Button("복제", EditorStyles.toolbarButton)) Create(selected);
            if (GUILayout.Button("삭제", EditorStyles.toolbarButton)) DeleteSelected();
        }
        EditorGUILayout.EndHorizontal();

        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        foreach (EnemyDefinition definition in definitions.ToArray())
        {
            Rect row = GUILayoutUtility.GetRect(ListWidth - 20f, 38f);
            if (definition == selected)
            {
                EditorGUI.DrawRect(row, new Color(0.24f, 0.48f, 0.9f, 0.45f));
            }

            var icon = new Rect(row.x + 4f, row.y + 3f, 32f, 32f);
            EditorGUI.DrawRect(icon, new Color(0.1f, 0.1f, 0.14f, 1f));
            Sprite sprite = SpriteAt(definition, definition.idleAnimation, 0);
            if (sprite != null)
            {
                Rect tr = sprite.textureRect;
                Color old = GUI.color;
                GUI.color = definition.color;
                GUI.DrawTextureWithTexCoords(icon, sprite.texture, new Rect(tr.x / sprite.texture.width, tr.y / sprite.texture.height, tr.width / sprite.texture.width, tr.height / sprite.texture.height));
                GUI.color = old;
            }

            GUI.Label(new Rect(row.x + 42f, row.y + 2f, row.width - 44f, 18f), definition.displayName, EditorStyles.boldLabel);
            string summary = "체력 " + definition.maxHp + " · 행동 " + definition.actions.Count + (InRoster(definition) ? " · 등장" : "");
            GUI.Label(new Rect(row.x + 42f, row.y + 19f, row.width - 44f, 16f), summary, EditorStyles.miniLabel);

            if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
            {
                Select(definition);
                Event.current.Use();
                Repaint();
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.EndVertical();
    }

    void Create(EnemyDefinition source)
    {
        Directory.CreateDirectory(DefinitionFolder);

        EnemyDefinition definition = source != null ? Instantiate(source) : CreateInstance<EnemyDefinition>();
        definition.displayName = source != null ? source.displayName + " 복사본" : "새 적";
        if (definition.prefab == null)
        {
            definition.prefab = AssetDatabase.LoadAssetAtPath<EnemyController>(DefaultPrefabPath);
        }

        string path = AssetDatabase.GenerateUniqueAssetPath(DefinitionFolder + "/" + (source != null ? source.name : "Enemy") + ".asset");
        AssetDatabase.CreateAsset(definition, path);
        AssetDatabase.SaveAssets();
        Reload();
        Select(definition);
    }

    void DeleteSelected()
    {
        if (!EditorUtility.DisplayDialog("적 삭제", "'" + selected.displayName + "' 적을 지울까요?", "삭제", "취소")) return;

        SetInRoster(selected, false);
        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(selected));
        selected = null;
        Reload();
    }

    // ---- 등장 목록 ----

    bool InRoster(EnemyDefinition definition)
    {
        return roster != null && roster.entries.Exists(e => e.enemy == definition);
    }

    void SetInRoster(EnemyDefinition definition, bool include)
    {
        if (include == InRoster(definition)) return;

        if (roster == null)
        {
            Directory.CreateDirectory(DefinitionFolder);
            roster = CreateInstance<EnemyRoster>();
            AssetDatabase.CreateAsset(roster, RosterPath);
        }

        Undo.RecordObject(roster, "적 등장 목록");
        if (include)
        {
            roster.entries.Add(new EnemyRoster.Entry { enemy = definition });
        }
        else
        {
            roster.entries.RemoveAll(e => e.enemy == definition);
        }
        EditorUtility.SetDirty(roster);
    }

    // ---- 가운데: 설정 ----

    void DrawEditor()
    {
        EditorGUILayout.BeginVertical();

        if (serialized == null || selected == null)
        {
            EditorGUILayout.HelpBox("왼쪽 위의 '새 적'으로 적을 만드세요.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        serialized.Update();
        EditorGUIUtility.labelWidth = 230f;
        editScroll = EditorGUILayout.BeginScrollView(editScroll);

        Header("생김새");
        Field("displayName", "이름");
        Field("prefab", "몸 프리팹");
        Field("color", "색");
        Field("idleAnimation", "평소 애니메이션");
        Field("useAnimator", "애니메이터 컨트롤러로 재생");

        Header("게임에 등장");
        bool inRoster = InRoster(selected);
        bool wantRoster = EditorGUILayout.Toggle(new GUIContent("게임에 등장", "켜면 게임에서 이 적이 소환된다. 켜진 적이 하나도 없으면 예전 방식의 적이 나온다."), inRoster);
        if (wantRoster != inRoster) SetInRoster(selected, wantRoster);
        if (wantRoster)
        {
            EnemyRoster.Entry entry = roster.entries.Find(e => e.enemy == selected);
            float weight = EditorGUILayout.FloatField(new GUIContent("   등장 비중", "다른 적들과 견주어 얼마나 자주 나오는지"), entry.weight);
            if (weight != entry.weight)
            {
                Undo.RecordObject(roster, "적 등장 비중");
                entry.weight = Mathf.Max(0f, weight);
                EditorUtility.SetDirty(roster);
            }
        }

        Header("스탯");
        Field("maxHp", "체력");
        Field("mass", "질량");
        Field("killScore", "처치 점수");
        Field("contactDamage", "몸통 피해(플레이어가 입음)");
        Field("contactSelfDamage", "몸통 피해(이 적이 입음)");

        Header("이동");
        Field("enterSpeed", "등장 속도(유닛/프레임)");
        SerializedProperty move = serialized.FindProperty("move");
        move.enumValueIndex = EditorGUILayout.Popup("이동 방식", move.enumValueIndex, MoveLabels);
        using (new EditorGUI.DisabledScope(selected.move == EnemyMove.Stay))
        {
            Field("moveSpeed", "이동 속도(유닛/프레임)");
        }
        Field("areaCenter", "구역 중심");
        Field("areaSize", "구역 크기");
        if (selected.move == EnemyMove.Wander) Field("pauseFrames", "옮긴 뒤 쉬는 시간(최소~최대 프레임)");
        if (selected.move == EnemyMove.Chase) Field("keepDistance", "플레이어와 두는 거리");
        Field("bobHeight", "둥실거림 폭");
        Field("bobFrames", "둥실거림 주기(프레임)");

        Header("행동 (애니메이션 + 탄막 패턴)");
        SerializedProperty order = serialized.FindProperty("actionOrder");
        order.enumValueIndex = EditorGUILayout.Popup("고르는 방식", order.enumValueIndex, OrderLabels);
        Field("firstActionDelay", "첫 행동까지(프레임)");
        Field("actionGap", "행동 사이 쉬는 시간(최소~최대 프레임)");
        DrawActions(serialized.FindProperty("actions"));

        Header("AI 작업 메모");
        EditorGUILayout.LabelField("위 항목으로 표현할 수 없는 행동이나 연출을 적어 두면, AI에게 작업을 맡길 때 이 적에 적용합니다.", EditorStyles.wordWrappedMiniLabel);
        SerializedProperty notes = serialized.FindProperty("aiNotes");
        notes.stringValue = EditorGUILayout.TextArea(notes.stringValue, new GUIStyle(EditorStyles.textArea) { wordWrap = true }, GUILayout.MinHeight(90f));

        EditorGUILayout.EndScrollView();
        EditorGUIUtility.labelWidth = 0f;

        if (serialized.ApplyModifiedProperties())
        {
            Repaint();
        }

        EditorGUILayout.EndVertical();
    }

    void Header(string title)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField(title, headerStyle);
        Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(line, new Color(1f, 1f, 1f, 0.15f));
    }

    void Field(string property, string label)
    {
        SerializedProperty p = serialized.FindProperty(property);
        TitledAssetField.Layout(p, new GUIContent(label, p.tooltip));
    }

    static void Field(SerializedProperty parent, string property, string label)
    {
        SerializedProperty p = parent.FindPropertyRelative(property);
        TitledAssetField.Layout(p, new GUIContent(label, p.tooltip));
    }

    void DrawActions(SerializedProperty list)
    {
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty action = list.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            action.isExpanded = EditorGUILayout.Foldout(action.isExpanded, (i + 1) + ". " + action.FindPropertyRelative("label").stringValue, true, EditorStyles.foldoutHeader);
            if (GUILayout.Button("복제", GUILayout.Width(44f)))
            {
                list.InsertArrayElementAtIndex(i);
            }
            if (GUILayout.Button("X", GUILayout.Width(24f)))
            {
                list.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            if (action.isExpanded)
            {
                Field(action, "label", "행동 이름");
                Field(action, "animation", "애니메이션");
                Field(action, "pattern", "탄막 패턴");

                SerializedProperty duration = action.FindPropertyRelative("duration");
                var clip = action.FindPropertyRelative("animation").objectReferenceValue as AnimationClip;
                Field(action, "timingFromEvents", "이벤트로 타이밍 맞추기");
                bool fromEvents = action.FindPropertyRelative("timingFromEvents").boolValue;
                if (fromEvents)
                {
                    EnemyDefinition.Action live = selected.actions[i];
                    EditorGUILayout.HelpBox("애니메이션 이벤트에서 읽어요 · 시전 " + live.FireFrame + "프레임 · 끝 " + live.Duration + "프레임\n(Attack 또는 Fire 이벤트 = 패턴 시전, Ani_End 이벤트 = 행동 끝. 이벤트가 없으면 아래 값을 써요)", MessageType.None);
                }
                EditorGUI.BeginDisabledGroup(fromEvents);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(duration, new GUIContent("행동 길이(프레임)", duration.tooltip));
                using (new EditorGUI.DisabledScope(clip == null))
                {
                    int clipFrames = clip != null ? Mathf.CeilToInt(clip.length / BulletSimulator.SimStep) : 0;
                    if (GUILayout.Button(new GUIContent(clip != null ? "애니 " + clipFrames : "애니 길이", "애니메이션의 길이로 맞춘다"), GUILayout.Width(74f)))
                    {
                        duration.intValue = Mathf.Max(1, clipFrames);
                    }
                }
                EditorGUILayout.EndHorizontal();

                Field(action, "fireFrame", "패턴 시전 시점(프레임)");
                if (action.FindPropertyRelative("fireFrame").intValue >= duration.intValue)
                {
                    EditorGUILayout.HelpBox("시전 시점이 행동 길이보다 늦어서 패턴이 나가지 않습니다.", MessageType.Warning);
                }
                EditorGUI.EndDisabledGroup();
                Field(action, "facePlayer", "플레이어 쪽을 봄");
                Field(action, "stopMoving", "행동 중 이동을 멈춤");
                Field(action, "weight", "비중(무작위일 때)");
            }

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("+ 행동 추가"))
        {
            // 직렬화된 기본값이 0으로 채워지지 않도록 새 행동을 직접 넣는다
            serialized.ApplyModifiedProperties();
            Undo.RecordObject(selected, "행동 추가");
            selected.actions.Add(new EnemyDefinition.Action());
            EditorUtility.SetDirty(selected);
            serialized.Update();
            list.GetArrayElementAtIndex(list.arraySize - 1).isExpanded = true;
        }
    }

    // ---- 오른쪽: 미리보기 ----

    void RestartPreview()
    {
        sim.Clear();
        simTime = 0f;
        lastFired = "";
        brain = null;
        if (selected != null)
        {
            brain = new EnemyBrain();
            brain.Begin(selected);
        }
    }

    // 에디터가 한가할 때마다 불린다: 지난 실제 시간만큼 미리보기를 진행한다
    void Update()
    {
        double now = EditorApplication.timeSinceStartup;
        float elapsed = Mathf.Min((float)(now - lastTime), 0.25f); // 에디터가 드물게 불러도 게임과 같은 속도로 흐르게 한다
        lastTime = now;

        if (!previewPlaying || brain == null) return;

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
        if (brain == null) return;

        BulletPattern fired = brain.Step(sim.Target);
        Vector2 position = BodyPosition(out _); // 애니메이션이 몸을 움직였으면 그 자리에서 쏜다
        sim.MoveEmitters(position); // 쏘는 중인 패턴은 적을 따라간다
        if (fired != null)
        {
            sim.Fire(fired, position);
            lastFired = fired.displayName;
        }
        sim.Step();
    }

    void DrawPreview()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(PreviewWidth));
        EditorGUILayout.LabelField("미리보기", headerStyle);

        BulletSimulator.ViewScale = 1f; // 적 에디터는 게임 화면 그대로
        float height = (PreviewWidth - 10f) * BulletSimulator.FieldHalfHeight / BulletSimulator.FieldHalfWidth;
        Rect rect = GUILayoutUtility.GetRect(PreviewWidth - 10f, height, GUILayout.ExpandWidth(false));
        EditorGUI.DrawRect(rect, new Color(0.05f, 0.05f, 0.08f, 1f));
        BulletSimulator.SetView(1f, Vector2.zero); // 적 에디터는 화면 전체를 보여 준다

        Event e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && rect.Contains(e.mousePosition))
        {
            sim.Target = BulletSimulator.ToWorld(rect, e.mousePosition);
            e.Use();
            Repaint();
        }

        if (brain != null && selected != null && e.type == EventType.Repaint)
        {
            GUI.BeginClip(rect);
            var local = new Rect(0f, 0f, rect.width, rect.height);

            if (showArea)
            {
                // 움직일 수 있는 구역
                Rect area = selected.Area;
                Vector2 min = BulletSimulator.ToPreview(local, new Vector2(area.xMin, area.yMax));
                Vector2 max = BulletSimulator.ToPreview(local, new Vector2(area.xMax, area.yMin));
                Handles.color = new Color(1f, 1f, 1f, 0.25f);
                Handles.DrawSolidRectangleWithOutline(new Rect(min, max - min), new Color(1f, 1f, 1f, 0.03f), new Color(1f, 1f, 1f, 0.25f));
            }

            Sprite sprite = SpriteAt(selected, brain.Clip, brain.ClipFrame);
            Vector2 position = BodyPosition(out float bodyAngle);
            if (sprite != null)
            {
                BulletSimulator.DrawSprite(local, sprite, position, 1f, brain.Facing + bodyAngle, selected.color);
            }
            else
            {
                BulletSimulator.DrawDot(local, position, selected.color, 10f);
            }

            sim.DrawPlayer(local);
            sim.DrawBullets(local);
            GUI.EndClip();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(previewPlaying ? "일시정지" : "재생")) previewPlaying = !previewPlaying;
        if (GUILayout.Button("다시 등장")) { RestartPreview(); previewPlaying = true; }
        using (new EditorGUI.DisabledScope(previewPlaying))
        {
            if (GUILayout.Button("한 프레임")) { StepPreview(); Repaint(); }
        }
        EditorGUILayout.EndHorizontal();

        EditorGUIUtility.labelWidth = 70f;
        previewSpeed = EditorGUILayout.Slider("재생 속도", previewSpeed, 0.1f, 3f);
        EditorGUIUtility.labelWidth = 0f;
        showArea = EditorGUILayout.ToggleLeft("이동 구역 표시", showArea);

        string state = "";
        if (brain != null)
        {
            EnemyDefinition.Action action = brain.CurrentAction;
            state = (action != null ? "행동 중: " + action.label : "평소")
                + "\n애니메이션: " + AssetTitles.Get(brain.Clip)
                + (lastFired.Length > 0 ? "\n마지막 시전: " + lastFired : "");
        }
        EditorGUILayout.LabelField("하늘색 원: 플레이어(드래그로 이동)\n" + state + "\n탄환 " + sim.BulletCount + "발", EditorStyles.wordWrappedMiniLabel);

        EditorGUILayout.Space(6f);
        using (new EditorGUI.DisabledScope(!Application.isPlaying || selected == null || selected.prefab == null))
        {
            if (GUILayout.Button("실행 중인 게임에 소환"))
            {
                EnemySpawner.Spawn(selected);
            }
        }

        EditorGUILayout.EndVertical();
    }

    // 몸(Body)의 월드 위치. 애니메이션이 몸을 옮기거나 돌렸으면 게임처럼 반영한다(몸의 위치는 적의 회전을 따라 돈다).
    Vector2 BodyPosition(out float bodyAngle)
    {
        Vector2 root = brain.Position + new Vector2(0f, brain.Bob);
        bodyAngle = 0f;
        AnimationClip clip = brain.Clip;
        if (clip == null) return root;

        float time = brain.ClipFrame * BulletSimulator.SimStep;
        if (clip.isLooping && clip.length > 0f) time %= clip.length;
        else time = Mathf.Min(time, clip.length);

        Vector2 local = new Vector2(Sample(clip, "m_LocalPosition.x", time), Sample(clip, "m_LocalPosition.y", time));
        bodyAngle = Sample(clip, "localEulerAnglesRaw.z", time);

        float radians = brain.Facing * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
        return root + new Vector2(local.x * cos - local.y * sin, local.x * sin + local.y * cos);
    }

    // 클립에서 몸 자신('' 경로)의 Transform 값 하나를 읽는다. 곡선이 없으면 0.
    float Sample(AnimationClip clip, string property, float time)
    {
        var key = (clip, property);
        if (!transformCurves.TryGetValue(key, out AnimationCurve curve))
        {
            curve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), property));
            transformCurves[key] = curve;
        }
        return curve != null ? curve.Evaluate(time) : 0f;
    }

    // 애니메이션의 frame 프레임째에 보이는 스프라이트. 애니메이션이 없으면 프리팹의 그림을 쓴다.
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
                for (int i = 0; i < keys.Length && keys[i].time <= time; i++)
                {
                    sprite = keys[i].value as Sprite;
                }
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
