using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 탄환 제작 툴. 탭 두 개로 이루어진다.
/// - 탄환: 탄환 정의(BulletDefinition)를 만들고 고친다.
/// - 탄막 패턴: 탄환들을 언제, 어느 각도로, 몇 발씩 쏠지(BulletPattern)를 만들고 고친다.
/// 왼쪽은 목록, 가운데는 설정, 오른쪽은 미리보기다.
/// 미리보기는 플레이 모드 없이 툴 안에서 실제로 쏴 보여 준다(BulletToolWindow.Preview.cs).
/// </summary>
public partial class BulletToolWindow : EditorWindow
{
    const string DefinitionFolder = "Assets/Data/Bullets";
    const string PatternFolder = "Assets/Data/Patterns";
    const string SharedPrefabPath = "Assets/Prefabs/Enemy/DefinedBullet.prefab";
    const float ListWidth = 200f;
    const float PreviewWidth = 250f;

    static readonly string[] TabLabels = { "탄환", "탄막 패턴" };
    static readonly string[] EndLabels = { "시간이 다 됨", "플레이어 명중", "벽에 닿아 소멸", "화면 밖으로 나감", "삼켜짐", "속도가 0이 됨" };
    static readonly string[] WallLabels = { "지나감", "닿으면 소멸", "튕김" };
    static readonly string[] TriggerLabels = { "사라질 때", "이동 중 계속" };
    static readonly string[] AimLabels = { "날아가던 방향", "플레이어 쪽", "화면 아래쪽" };
    static readonly string[] PatternAimLabels = { "플레이어 쪽", "화면 아래쪽" };

    int tab;

    readonly List<BulletDefinition> definitions = new List<BulletDefinition>();
    BulletDefinition selected;
    SerializedObject serialized;

    readonly List<BulletPattern> patterns = new List<BulletPattern>();
    BulletPattern selectedPattern;
    SerializedObject serializedPattern;

    Vector2 listScroll;
    Vector2 editScroll;
    GUIStyle headerStyle;

    [MenuItem("Tools/탄환 제작 툴")]
    static void Open()
    {
        GetWindow<BulletToolWindow>("탄환 제작 툴").minSize = new Vector2(860f, 520f);
    }

    void OnEnable()
    {
        Reload();
    }

    void OnProjectChange()
    {
        Reload();
        Repaint();
    }

    void Reload()
    {
        LoadAll(definitions);
        LoadAll(patterns);

        if (selected == null || !definitions.Contains(selected))
        {
            Select(definitions.Count > 0 ? definitions[0] : null);
        }
        if (selectedPattern == null || !patterns.Contains(selectedPattern))
        {
            SelectPattern(patterns.Count > 0 ? patterns[0] : null);
        }
    }

    static void LoadAll<T>(List<T> list) where T : ScriptableObject
    {
        list.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null) list.Add(asset);
        }
        list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
    }

    void Select(BulletDefinition definition)
    {
        selected = definition;
        serialized = definition != null ? new SerializedObject(definition) : null;
        GUI.FocusControl(null);
        ResetPreview();
    }

    void SelectPattern(BulletPattern pattern)
    {
        selectedPattern = pattern;
        serializedPattern = pattern != null ? new SerializedObject(pattern) : null;
        GUI.FocusControl(null);
        ResetPreview();
    }

    void OnGUI()
    {
        if (headerStyle == null)
        {
            headerStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
        }

        int newTab = GUILayout.Toolbar(tab, TabLabels, GUILayout.Height(24f));
        if (newTab != tab)
        {
            tab = newTab;
            GUI.FocusControl(null);
            ResetPreview();
        }

        EditorGUILayout.BeginHorizontal();
        if (tab == 0)
        {
            DrawBulletList();
            DrawBulletEditor();
        }
        else
        {
            DrawPatternList();
            DrawPatternEditor();
        }
        DrawPreview();
        EditorGUILayout.EndHorizontal();
    }

    // ---- 공통 그리기 ----

    void Header(string title)
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField(title, headerStyle);
        Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(line, new Color(1f, 1f, 1f, 0.15f));
    }

    static void Field(SerializedObject target, string property, string label)
    {
        SerializedProperty p = target.FindProperty(property);
        EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip));
    }

    static void Field(SerializedProperty parent, string property, string label)
    {
        SerializedProperty p = parent.FindPropertyRelative(property);
        EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip));
    }

    static void DrawSprite(Rect rect, Sprite sprite, Color color)
    {
        EditorGUI.DrawRect(rect, new Color(0.1f, 0.1f, 0.14f, 1f));
        if (sprite == null) return;

        Rect tr = sprite.textureRect;
        Texture2D texture = sprite.texture;
        var uv = new Rect(tr.x / texture.width, tr.y / texture.height, tr.width / texture.width, tr.height / texture.height);
        Color old = GUI.color;
        GUI.color = color;
        GUI.DrawTextureWithTexCoords(rect, texture, uv);
        GUI.color = old;
    }

    // 목록의 한 줄. 눌렸으면 true.
    bool ListRow(bool isSelected, Sprite sprite, Color color, string title, string summary, string assetName)
    {
        Rect row = GUILayoutUtility.GetRect(ListWidth - 20f, 52f);
        if (isSelected)
        {
            EditorGUI.DrawRect(row, new Color(0.24f, 0.48f, 0.9f, 0.45f));
        }

        DrawSprite(new Rect(row.x + 4f, row.y + 10f, 32f, 32f), sprite, color);
        GUI.Label(new Rect(row.x + 42f, row.y + 2f, row.width - 44f, 18f), title, EditorStyles.boldLabel);
        GUI.Label(new Rect(row.x + 42f, row.y + 19f, row.width - 44f, 16f), summary, EditorStyles.miniLabel);
        Color old = GUI.contentColor;
        GUI.contentColor = new Color(0.6f, 0.8f, 1f, 1f);
        GUI.Label(new Rect(row.x + 42f, row.y + 34f, row.width - 44f, 16f), assetName + ".asset", EditorStyles.miniLabel);
        GUI.contentColor = old;

        if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
        {
            Event.current.Use();
            Repaint();
            return true;
        }
        return false;
    }

    // 스크립터블 오브젝트(에셋 파일)의 이름. 고치면 파일 이름이 바뀐다.
    void AssetNameField(Object asset)
    {
        string current = asset.name;
        string typed = EditorGUILayout.DelayedTextField(new GUIContent("파일 이름", "프로젝트 창에 보이는 에셋(.asset) 이름. 고치고 Enter를 누르면 파일 이름이 바뀐다."), current);
        if (typed != current && !string.IsNullOrWhiteSpace(typed))
        {
            string error = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(asset), typed.Trim());
            if (!string.IsNullOrEmpty(error)) Debug.LogWarning("이름을 바꾸지 못했어요: " + error);
            GUI.FocusControl(null);
        }
        EditorGUILayout.LabelField(" ", AssetDatabase.GetAssetPath(asset), EditorStyles.miniLabel);
    }

    // ================= 탄환 탭 =================

    void DrawBulletList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(ListWidth));

        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("새 탄환", EditorStyles.toolbarButton)) CreateBullet(null);
        using (new EditorGUI.DisabledScope(selected == null))
        {
            if (GUILayout.Button("복제", EditorStyles.toolbarButton)) CreateBullet(selected);
            if (GUILayout.Button("삭제", EditorStyles.toolbarButton)) DeleteBullet();
        }
        EditorGUILayout.EndHorizontal();

        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        foreach (BulletDefinition definition in definitions.ToArray())
        {
            if (ListRow(definition == selected, definition.sprite, definition.color, definition.displayName, Summary(definition), definition.name))
            {
                Select(definition);
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.EndVertical();
    }

    static string Summary(BulletDefinition definition)
    {
        var parts = new List<string> { "속도 " + definition.speed.ToString("0.###") };
        if (definition.homing) parts.Add("유도");
        if (definition.turnPerFrame != 0f || definition.sideSpeed != 0f || definition.sideAcceleration != 0f) parts.Add("휨");
        if (definition.wall == BulletWall.Bounce) parts.Add("튕김");
        if (definition.EmitsWhileMoving) parts.Add("흩뿌림");
        if (definition.emissions.Count > 0) parts.Add("방출 " + definition.emissions.Count);
        return string.Join(" · ", parts);
    }

    void CreateBullet(BulletDefinition source)
    {
        Directory.CreateDirectory(DefinitionFolder);

        BulletDefinition definition = source != null ? Instantiate(source) : CreateInstance<BulletDefinition>();
        definition.displayName = source != null ? source.displayName + " 복사본" : "새 탄환";
        definition.prefab = AssetDatabase.LoadAssetAtPath<DefinedBullet>(SharedPrefabPath);

        string path = AssetDatabase.GenerateUniqueAssetPath(DefinitionFolder + "/" + (source != null ? source.name : "Bullet") + ".asset");
        AssetDatabase.CreateAsset(definition, path);
        AssetDatabase.SaveAssets();
        Reload();
        Select(definition);
    }

    void DeleteBullet()
    {
        if (!EditorUtility.DisplayDialog("탄환 삭제", "'" + selected.displayName + "' 탄환을 지울까요?\n다른 탄환의 방출 목록이나 탄막 패턴에 들어 있었다면 그 칸은 비게 됩니다.", "삭제", "취소")) return;

        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(selected));
        selected = null;
        Reload();
    }

    void DrawBulletEditor()
    {
        EditorGUILayout.BeginVertical();

        if (serialized == null || selected == null)
        {
            EditorGUILayout.HelpBox("왼쪽 위의 '새 탄환'으로 탄환을 만드세요.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        serialized.Update();
        EditorGUIUtility.labelWidth = 230f; // 한글 항목 이름이 잘리지 않게
        editScroll = EditorGUILayout.BeginScrollView(editScroll);

        Header("생김새");
        Field(serialized, "displayName", "이름");
        AssetNameField(selected);
        Field(serialized, "sprite", "그림");
        Field(serialized, "color", "색");
        Field(serialized, "scale", "크기 배율");
        Field(serialized, "faceDirection", "날아가는 방향을 봄");
        using (new EditorGUI.DisabledScope(selected.faceDirection))
        {
            Field(serialized, "spinPerFrame", "회전(도/프레임)");
        }

        Header("궤적(트레일)");
        Field(serialized, "trail", "궤적 표시");
        using (new EditorGUI.DisabledScope(!selected.trail))
        {
            Field(serialized, "trailTime", "길이(초)");
            Field(serialized, "trailStartWidth", "탄환 쪽 굵기");
            Field(serialized, "trailEndWidth", "꼬리 끝 굵기");
            Field(serialized, "trailGradient", "색(탄환 쪽 → 꼬리 끝)");
            Field(serialized, "trailTint", "탄환 색을 곱함");
            Field(serialized, "trailMaterial", "머티리얼(비우면 기본)");
        }

        Header("판정");
        Field(serialized, "damage", "피해량");
        Field(serialized, "hitRadius", "충돌 반지름");
        Field(serialized, "edible", "삼킬 수 있음");
        using (new EditorGUI.DisabledScope(!selected.edible))
        {
            Field(serialized, "mass", "질량(뱉을 때)");
        }

        Header("이동");
        Field(serialized, "speed", "앞으로 가는 속도(유닛/프레임)");
        Field(serialized, "acceleration", "가속(프레임마다)");
        Field(serialized, "minSpeed", "최저 속도");
        Field(serialized, "maxSpeed", "최고 속도");
        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("좌우 이동 (+ 왼쪽, - 오른쪽 · 탄환이 보는 방향 기준)", EditorStyles.miniBoldLabel);
        Field(serialized, "turnPerFrame", "휘어짐(도/프레임)");
        Field(serialized, "sideSpeed", "옆걸음 속도(유닛/프레임)");
        Field(serialized, "sideAcceleration", "옆걸음 가속(프레임마다)");

        Header("유도");
        Field(serialized, "homing", "플레이어를 따라감");
        using (new EditorGUI.DisabledScope(!selected.homing))
        {
            Field(serialized, "turnRate", "유도 정도(도/프레임)");
            Field(serialized, "homingDelay", "유도 시작까지(프레임)");
            Field(serialized, "homingFrames", "유도 지속(프레임, 0=끝까지)");
        }

        Header("사라지는 조건");
        Field(serialized, "despawnOutside", "화면 밖으로 나가면");
        using (new EditorGUI.DisabledScope(!selected.despawnOutside))
        {
            Field(serialized, "outsideMargin", "   여유 거리");
        }
        Field(serialized, "lifetimeFrames", "시간이 지나면(프레임, 0=없음)");
        if (selected.lifetimeFrames > 0)
        {
            EditorGUILayout.LabelField(" ", (selected.lifetimeFrames / 50f).ToString("0.##") + "초", EditorStyles.miniLabel);
        }
        Field(serialized, "despawnOnHit", "플레이어에 맞으면");
        Field(serialized, "despawnWhenStopped", "속도가 0이 되면");
        if (selected.despawnWhenStopped && (selected.acceleration >= 0f || selected.minSpeed > 0f))
        {
            EditorGUILayout.HelpBox("가속이 음수이고 최저 속도가 0이어야 속도가 0에 닿습니다.", MessageType.Info);
        }
        SerializedProperty wall = serialized.FindProperty("wall");
        wall.enumValueIndex = EditorGUILayout.Popup("벽에 닿으면", wall.enumValueIndex, WallLabels);
        if (selected.wall == BulletWall.Bounce)
        {
            Field(serialized, "wallBounces", "   튕기는 횟수");
        }

        Header("방출하는 탄환");
        EditorGUILayout.LabelField("줄마다 '사라질 때' 한 번 방출할지, '이동 중 계속' 일정한 간격으로 방출할지 고릅니다.", EditorStyles.wordWrappedMiniLabel);
        SerializedProperty emitOn = serialized.FindProperty("emitOn");
        emitOn.intValue = EditorGUILayout.MaskField(new GUIContent("사라질 때 방출하는 경우", "'사라질 때' 줄들이 어떤 까닭으로 사라질 때 방출할지(여러 개 선택 가능)"), emitOn.intValue, EndLabels);
        DrawEmissions(serialized.FindProperty("emissions"));

        Header("사라질 때 이펙트");
        Field(serialized, "endEffect", "이펙트 프리팹");
        using (new EditorGUI.DisabledScope(selected.endEffect == null))
        {
            SerializedProperty effectOn = serialized.FindProperty("effectOn");
            effectOn.intValue = EditorGUILayout.MaskField(new GUIContent("이펙트를 내는 경우", "어떤 까닭으로 사라질 때 이펙트를 낼지(여러 개 선택 가능)"), effectOn.intValue, EndLabels);
            SerializedProperty tintMode = serialized.FindProperty("endEffectTintMode");
            tintMode.enumValueIndex = EditorGUILayout.Popup(new GUIContent("이펙트 색 바꾸기", tintMode.tooltip), tintMode.enumValueIndex, new[] { "없음(프리팹 색 그대로)", "곱하기", "색 바꾸기(밝기 유지)" });
            using (new EditorGUI.DisabledScope(tintMode.enumValueIndex == 0))
            {
                Field(serialized, "endEffectTint", "이펙트 색");
            }
        }
        EditorGUILayout.LabelField("미리보기에서는 이펙트가 나는 자리를 번지는 고리로만 표시합니다. 실제 모습은 이펙트 툴에서 확인하세요.", EditorStyles.wordWrappedMiniLabel);

        Header("AI 작업 메모");
        EditorGUILayout.LabelField("위 항목으로 표현할 수 없는 특별한 효과를 적어 두면, AI에게 작업을 맡길 때 이 탄환에 적용합니다.", EditorStyles.wordWrappedMiniLabel);
        NotesArea(serialized.FindProperty("aiNotes"));

        EditorGUILayout.Space(8f);
        if (selected.prefab == null)
        {
            EditorGUILayout.HelpBox("공용 탄환 프리팹이 연결돼 있지 않아 게임에서 쏠 수 없습니다.", MessageType.Warning);
            Field(serialized, "prefab", "공용 프리팹");
        }

        EditorGUILayout.EndScrollView();
        EditorGUIUtility.labelWidth = 0f;

        if (serialized.ApplyModifiedProperties())
        {
            Repaint();
        }

        EditorGUILayout.EndVertical();
    }

    // 퍼지는 각도. 옆의 '사방' 버튼은 360도를 넣는다: 개수만큼 원형으로 고르게 퍼진다.
    static void SpreadField(SerializedProperty parent)
    {
        SerializedProperty spread = parent.FindPropertyRelative("spread");
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PropertyField(spread, new GUIContent("퍼지는 각도", spread.tooltip));
        if (GUILayout.Button(new GUIContent("사방", "360도: 개수만큼 원형으로 고르게 퍼진다"), GUILayout.Width(44f)))
        {
            spread.floatValue = 360f;
        }
        EditorGUILayout.EndHorizontal();
    }

    static void NotesArea(SerializedProperty notes)
    {
        notes.stringValue = EditorGUILayout.TextArea(notes.stringValue, new GUIStyle(EditorStyles.textArea) { wordWrap = true }, GUILayout.MinHeight(90f));
    }

    void DrawEmissions(SerializedProperty list)
    {
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty element = list.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(element.FindPropertyRelative("bullet"), new GUIContent("탄환"));
            if (GUILayout.Button("X", GUILayout.Width(24f)))
            {
                list.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            SerializedProperty trigger = element.FindPropertyRelative("trigger");
            trigger.enumValueIndex = EditorGUILayout.Popup(new GUIContent("방출 조건", trigger.tooltip), trigger.enumValueIndex, TriggerLabels);
            if (trigger.enumValueIndex == (int)EmissionTrigger.WhileMoving)
            {
                SerializedProperty interval = element.FindPropertyRelative("interval");
                EditorGUILayout.PropertyField(interval, new GUIContent("   간격(프레임)", interval.tooltip));
                EditorGUILayout.LabelField(" ", "초당 " + (50f / Mathf.Max(1, interval.intValue)).ToString("0.#") + "번", EditorStyles.miniLabel);
                Field(element, "startDelay", "   시작까지(프레임)");
            }

            Field(element, "count", "개수");
            SerializedProperty aim = element.FindPropertyRelative("aim");
            aim.enumValueIndex = EditorGUILayout.Popup("기준 방향", aim.enumValueIndex, AimLabels);
            Field(element, "angle", "각도");
            SpreadField(element);
            Field(element, "speedScale", "속도 배율");

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("+ 방출할 탄환 추가"))
        {
            list.InsertArrayElementAtIndex(list.arraySize);
            SerializedProperty added = list.GetArrayElementAtIndex(list.arraySize - 1);
            added.FindPropertyRelative("bullet").objectReferenceValue = null;
            added.FindPropertyRelative("count").intValue = 1;
            added.FindPropertyRelative("aim").enumValueIndex = 0;
            added.FindPropertyRelative("angle").floatValue = 0f;
            added.FindPropertyRelative("spread").floatValue = 0f;
            added.FindPropertyRelative("speedScale").floatValue = 1f;
            added.FindPropertyRelative("trigger").enumValueIndex = 0;
            added.FindPropertyRelative("interval").intValue = 6;
            added.FindPropertyRelative("startDelay").intValue = 0;
        }
    }

    // ================= 탄막 패턴 탭 =================

    void DrawPatternList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(ListWidth));

        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("새 패턴", EditorStyles.toolbarButton)) CreatePattern(null);
        using (new EditorGUI.DisabledScope(selectedPattern == null))
        {
            if (GUILayout.Button("복제", EditorStyles.toolbarButton)) CreatePattern(selectedPattern);
            if (GUILayout.Button("삭제", EditorStyles.toolbarButton)) DeletePattern();
        }
        EditorGUILayout.EndHorizontal();

        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        foreach (BulletPattern pattern in patterns.ToArray())
        {
            BulletDefinition first = pattern.volleys.Count > 0 ? pattern.volleys[0].bullet : null;
            string summary = "묶음 " + pattern.volleys.Count + " · " + ((pattern.LastFrame + 1) / 50f).ToString("0.#") + "초";
            if (ListRow(pattern == selectedPattern, first != null ? first.sprite : null, first != null ? first.color : Color.white, pattern.displayName, summary, pattern.name))
            {
                SelectPattern(pattern);
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.EndVertical();
    }

    void CreatePattern(BulletPattern source)
    {
        Directory.CreateDirectory(PatternFolder);

        BulletPattern pattern = source != null ? Instantiate(source) : CreateInstance<BulletPattern>();
        pattern.displayName = source != null ? source.displayName + " 복사본" : "새 패턴";
        if (source == null)
        {
            // 바로 뭔가 보이도록 첫 묶음을 하나 넣어 둔다
            pattern.volleys.Add(new BulletPattern.Volley { bullet = selected != null ? selected : (definitions.Count > 0 ? definitions[0] : null) });
        }

        string path = AssetDatabase.GenerateUniqueAssetPath(PatternFolder + "/" + (source != null ? source.name : "Pattern") + ".asset");
        AssetDatabase.CreateAsset(pattern, path);
        AssetDatabase.SaveAssets();
        Reload();
        SelectPattern(pattern);
    }

    void DeletePattern()
    {
        if (!EditorUtility.DisplayDialog("패턴 삭제", "'" + selectedPattern.displayName + "' 패턴을 지울까요?", "삭제", "취소")) return;

        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(selectedPattern));
        selectedPattern = null;
        Reload();
    }

    void DrawPatternEditor()
    {
        EditorGUILayout.BeginVertical();

        if (serializedPattern == null || selectedPattern == null)
        {
            EditorGUILayout.HelpBox("왼쪽 위의 '새 패턴'으로 탄막 패턴을 만드세요.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        serializedPattern.Update();
        EditorGUIUtility.labelWidth = 230f;
        editScroll = EditorGUILayout.BeginScrollView(editScroll);

        Header("패턴");
        Field(serializedPattern, "displayName", "이름");
        AssetNameField(selectedPattern);
        EditorGUILayout.LabelField("전체 길이", (selectedPattern.LastFrame + 1) + "프레임 (" + ((selectedPattern.LastFrame + 1) / 50f).ToString("0.##") + "초)");

        Header("발사 묶음");
        EditorGUILayout.LabelField("묶음 하나가 '같은 탄환을 부채꼴로 펴서 한 번 또는 여러 번 쏘기'입니다. 묶음들은 동시에, 각자의 시간표대로 나갑니다.", EditorStyles.wordWrappedMiniLabel);
        DrawVolleys(serializedPattern.FindProperty("volleys"));

        Header("AI 작업 메모");
        EditorGUILayout.LabelField("위 항목으로 표현할 수 없는 연출이나 조건을 적어 두면, AI에게 작업을 맡길 때 이 패턴에 적용합니다.", EditorStyles.wordWrappedMiniLabel);
        NotesArea(serializedPattern.FindProperty("aiNotes"));

        EditorGUILayout.EndScrollView();
        EditorGUIUtility.labelWidth = 0f;

        if (serializedPattern.ApplyModifiedProperties())
        {
            Repaint();
        }

        EditorGUILayout.EndVertical();
    }

    void DrawVolleys(SerializedProperty list)
    {
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty volley = list.GetArrayElementAtIndex(i);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();
            SerializedProperty label = volley.FindPropertyRelative("label");
            volley.isExpanded = EditorGUILayout.Foldout(volley.isExpanded, (i + 1) + ". " + label.stringValue, true, EditorStyles.foldoutHeader);
            if (GUILayout.Button("복제", GUILayout.Width(44f)))
            {
                list.InsertArrayElementAtIndex(i); // 같은 값으로 바로 아래에 하나 더 생긴다
            }
            if (GUILayout.Button("X", GUILayout.Width(24f)))
            {
                list.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            if (volley.isExpanded)
            {
                Field(volley, "label", "묶음 이름");
                Field(volley, "bullet", "탄환");

                EditorGUILayout.LabelField("언제", EditorStyles.miniBoldLabel);
                Field(volley, "startDelay", "첫 발사까지(프레임)");
                Field(volley, "shots", "발사 횟수");
                using (new EditorGUI.DisabledScope(volley.FindPropertyRelative("shots").intValue <= 1))
                {
                    Field(volley, "interval", "발사 간격(프레임)");
                }
                Field(volley, "bulletDelay", "한 발씩 차례로(프레임, 0=동시)");

                EditorGUILayout.LabelField("어디로", EditorStyles.miniBoldLabel);
                SerializedProperty aim = volley.FindPropertyRelative("aim");
                aim.enumValueIndex = EditorGUILayout.Popup("기준 방향", aim.enumValueIndex, PatternAimLabels);
                using (new EditorGUI.DisabledScope(aim.enumValueIndex != (int)PatternAim.AtPlayer))
                {
                    Field(volley, "aimEveryShot", "발사할 때마다 다시 겨눔");
                }
                Field(volley, "angle", "각도");
                Field(volley, "count", "한 번에 쏘는 수");
                SpreadField(volley);
                Field(volley, "anglePerShot", "발사마다 돌리는 각도");
                Field(volley, "offset", "발사 위치 어긋남");

                EditorGUILayout.LabelField("탄환 조정", EditorStyles.miniBoldLabel);
                Field(volley, "speedScale", "속도 배율");
                Field(volley, "speedPerBullet", "   탄환마다 더하기");
                Field(volley, "speedPerShot", "   발사마다 더하기");
                Field(volley, "sizeScale", "크기 배율");
                Field(volley, "turnPerFrame", "꺾이는 정도(도/프레임)");
                Field(volley, "mirrorTurn", "   탄환마다 방향 번갈아");
                Field(volley, "sideSpeed", "옆걸음 속도 더하기");
            }

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("+ 발사 묶음 추가"))
        {
            // 직렬화된 기본값이 0으로 채워지지 않도록 새 묶음을 직접 넣는다
            serializedPattern.ApplyModifiedProperties();
            Undo.RecordObject(selectedPattern, "발사 묶음 추가");
            selectedPattern.volleys.Add(new BulletPattern.Volley { bullet = selected });
            EditorUtility.SetDirty(selectedPattern);
            serializedPattern.Update();
            SerializedProperty added = list.GetArrayElementAtIndex(list.arraySize - 1);
            added.isExpanded = true;
        }
    }
}
