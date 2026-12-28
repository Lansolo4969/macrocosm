using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 적 궤적 에디터의 '줄지어 이동' 탭: 같은 무리의 적이 정해진 수 이상 쌓였을 때
/// 확률로 줄을 서서 따라갈 궤적(EnemyFormation)을 만든다.
/// </summary>
public partial class WaveToolWindow
{
    const string FormationFolder = "Assets/Data/Formations";
    const int PreviewJoinFrame = 120;   // 미리보기: 적들이 자리를 잡을 때까지 기다리는 시간

    static readonly string[] TriggerLabels = { "같은 적이 쌓였을 때", "같은 등장 패턴의 적이 쌓였을 때" };

    readonly List<EnemyFormation> formations = new List<EnemyFormation>();
    EnemyFormation selectedFormation;
    SerializedObject serializedFormation;
    bool previewJoined;

    void ReloadFormations()
    {
        formations.Clear();
        foreach (string guid in AssetDatabase.FindAssets("t:EnemyFormation"))
        {
            var formation = AssetDatabase.LoadAssetAtPath<EnemyFormation>(AssetDatabase.GUIDToAssetPath(guid));
            if (formation != null) formations.Add(formation);
        }
        formations.Sort((a, b) => EditorUtility.NaturalCompare(a.displayName, b.displayName));
        if (selectedFormation == null || !formations.Contains(selectedFormation)) SelectFormation(formations.Count > 0 ? formations[0] : null);
    }

    void SelectFormation(EnemyFormation formation)
    {
        selectedFormation = formation;
        serializedFormation = formation != null ? new SerializedObject(formation) : null;
        GUI.FocusControl(null);
        RestartPreview();
    }

    // ---- 목록 ----

    void DrawFormationList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(ListWidth));
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("새 줄지어 이동", EditorStyles.toolbarButton)) CreateFormation(null);
        using (new EditorGUI.DisabledScope(selectedFormation == null))
        {
            if (GUILayout.Button("복제", EditorStyles.toolbarButton)) CreateFormation(selectedFormation);
            if (GUILayout.Button("삭제", EditorStyles.toolbarButton)) DeleteSelectedFormation();
        }
        EditorGUILayout.EndHorizontal();

        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        foreach (EnemyFormation formation in formations.ToArray())
        {
            if (formation == null) continue;
            Rect row = GUILayoutUtility.GetRect(ListWidth - 20f, 52f);
            if (formation == selectedFormation) EditorGUI.DrawRect(row, new Color(0.24f, 0.48f, 0.9f, 0.45f));
            GUI.Label(new Rect(row.x + 6f, row.y + 2f, row.width - 8f, 18f), formation.displayName, EditorStyles.boldLabel);
            GUI.Label(new Rect(row.x + 6f, row.y + 19f, row.width - 8f, 16f), WhoLabel(formation) + " " + formation.minCount + "마리 이상", EditorStyles.miniLabel);
            GUI.Label(new Rect(row.x + 6f, row.y + 34f, row.width - 8f, 16f),
                "확률 " + Mathf.RoundToInt(formation.chance * 100f) + "%" + (InRoster(formation) ? " · 게임 등장" : ""), EditorStyles.miniLabel);

            if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
            {
                SelectFormation(formation);
                Event.current.Use();
                Repaint();
            }
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    static string WhoLabel(EnemyFormation formation)
    {
        if (formation.trigger == FormationTrigger.SameWave)
        {
            return formation.wave != null ? "'" + formation.wave.displayName + "'의 적" : "같은 등장 패턴의 적";
        }
        return formation.enemy != null ? formation.enemy.displayName : "같은 적";
    }

    void CreateFormation(EnemyFormation source)
    {
        if (!AssetDatabase.IsValidFolder(FormationFolder)) AssetDatabase.CreateFolder("Assets/Data", "Formations");
        EnemyFormation formation;
        if (source != null)
        {
            formation = Instantiate(source);
            formation.displayName = source.displayName + " 복사본";
        }
        else
        {
            formation = CreateInstance<EnemyFormation>();
            ApplyPreset(formation.path, FormationPreset);
        }
        AssetDatabase.CreateAsset(formation, AssetDatabase.GenerateUniqueAssetPath(FormationFolder + "/Formation.asset"));
        AssetDatabase.SaveAssets();
        ReloadFormations();
        SelectFormation(formation);
    }

    void DeleteSelectedFormation()
    {
        if (!EditorUtility.DisplayDialog("줄지어 이동 삭제", "'" + selectedFormation.displayName + "'을(를) 지울까요?", "삭제", "취소")) return;
        SetInRoster(selectedFormation, false);
        AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(selectedFormation));
        selectedFormation = null;
        ReloadFormations();
    }

    bool InRoster(EnemyFormation formation)
    {
        return roster != null && roster.formations.Contains(formation);
    }

    void SetInRoster(EnemyFormation formation, bool include)
    {
        if (roster == null || include == InRoster(formation)) return;
        Undo.RecordObject(roster, "줄지어 이동 등장");
        if (include) roster.formations.Add(formation);
        else roster.formations.Remove(formation);
        EditorUtility.SetDirty(roster);
        AssetDatabase.SaveAssets();
    }

    // ---- 편집 ----

    void DrawFormationEditor()
    {
        EditorGUILayout.BeginVertical();
        if (selectedFormation == null)
        {
            EditorGUILayout.HelpBox("왼쪽 위의 '새 줄지어 이동'을 누르세요. 같은 적이 여러 마리 쌓였을 때 줄을 서서 함께 움직이는 궤적을 만들 수 있어요.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        if (serializedFormation == null || serializedFormation.targetObject != selectedFormation) serializedFormation = new SerializedObject(selectedFormation);
        serializedFormation.Update();
        EditorGUIUtility.labelWidth = 190f;
        EditorGUIUtility.wideMode = true;
        editScroll = EditorGUILayout.BeginScrollView(editScroll);

        Header("줄지어 이동");
        Field(serializedFormation, "displayName", "이름");
        AssetNameField(selectedFormation);
        bool inRoster = InRoster(selectedFormation);
        bool want = EditorGUILayout.Toggle(new GUIContent("게임에 등장", "켜면 게임에서 조건이 맞을 때 발동한다"), inRoster);
        if (want != inRoster) SetInRoster(selectedFormation, want);

        Header("언제 발동하나");
        SerializedProperty trigger = serializedFormation.FindProperty("trigger");
        Popup(trigger, "기준", TriggerLabels);
        bool byWave = trigger.enumValueIndex == (int)FormationTrigger.SameWave;
        if (byWave) Field(serializedFormation, "wave", "등장 패턴(없음 = 아무거나)");
        else Field(serializedFormation, "enemy", "적(없음 = 아무 종류나)");
        Field(serializedFormation, "minCount", "몇 마리 이상 쌓이면");
        Field(serializedFormation, "maxCount", "줄 서는 최대 수(0 = 모두)");
        SerializedProperty chance = serializedFormation.FindProperty("chance");
        chance.floatValue = EditorGUILayout.Slider(new GUIContent("발동 확률(%)", chance.tooltip), Mathf.Round(chance.floatValue * 100f), 0f, 100f) / 100f;
        Field(serializedFormation, "checkInterval", "살피는 간격(프레임)");
        Field(serializedFormation, "cooldown", "다시 발동까지(프레임)");
        EditorGUILayout.LabelField("화면 안을 평소처럼 돌아다니는 적만 세요. 공격 중, 등장 중, 콤보 중, 삼켜진 적은 빠져요.", EditorStyles.wordWrappedMiniLabel);

        Header("줄 서기와 궤적");
        SerializedProperty path = serializedFormation.FindProperty("path");
        Field(serializedFormation, "gatherFrames", "첫 점까지 모이는 시간(프레임)");
        Field(path, "spawnInterval", "적 사이 간격(프레임)");
        Field(path, "memberOffset", "적마다 궤적 옮기기");
        Popup(path.FindPropertyRelative("mirror"), "좌우 뒤집기", MirrorLabels);
        DrawPathFields(path, serializedFormation, selectedFormation, selectedFormation.path, "줄 설 때 이펙트");

        Header("AI 작업 메모");
        SerializedProperty notes = serializedFormation.FindProperty("aiNotes");
        notes.stringValue = EditorGUILayout.TextArea(notes.stringValue, new GUIStyle(EditorStyles.textArea) { wordWrap = true }, GUILayout.MinHeight(90f));

        EditorGUILayout.EndScrollView();
        EditorGUIUtility.labelWidth = 0f;
        if (serializedFormation.ApplyModifiedProperties()) RestartPreviewSoft();
        EditorGUILayout.EndVertical();
    }

    // ---- 미리보기: 적들이 돌아다니다가 줄을 서서 궤적을 따라간다 ----

    void StepFormation()
    {
        if (waveFrame == 0) AddFormationEnemies();
        if (previewJoined || waveFrame < PreviewJoinFrame) return;

        var idle = new List<EnemyPreviewStage.Enemy>();
        foreach (EnemyPreviewStage.Enemy e in stage.enemies) if (e.brain.Idle) idle.Add(e);
        if (idle.Count < Mathf.Min(selectedFormation.minCount, stage.enemies.Count)) return;

        Vector2 start = selectedFormation.path.BuildPath(0).Evaluate(0f, out _);
        idle.Sort((a, b) => (a.brain.Position - start).sqrMagnitude.CompareTo((b.brain.Position - start).sqrMagnitude));
        for (int i = 0; i < idle.Count; i++) idle[i].brain.JoinFormation(selectedFormation.path, i, selectedFormation.JoinFrames(i));
        previewJoined = true;
    }

    void AddFormationEnemies()
    {
        int count = selectedFormation.maxCount > 0 ? Mathf.Max(selectedFormation.minCount, selectedFormation.maxCount) : selectedFormation.minCount;
        var kinds = new List<EnemyDefinition>();
        if (selectedFormation.trigger == FormationTrigger.SameWave && selectedFormation.wave != null)
        {
            foreach (EnemyWave.Group group in selectedFormation.wave.groups)
            {
                for (int i = 0; i < group.count && group.enemy != null; i++) kinds.Add(group.enemy);
            }
        }
        if (kinds.Count == 0)
        {
            EnemyDefinition enemy = selectedFormation.trigger == FormationTrigger.SameEnemy && selectedFormation.enemy != null ? selectedFormation.enemy : FirstEnemy();
            if (enemy != null) kinds.Add(enemy);
        }
        for (int i = 0; i < count && kinds.Count > 0; i++) stage.Add(kinds[i % kinds.Count]);
    }

    bool FormationDone()
    {
        if (!previewJoined) return stage.enemies.Count == 0;
        foreach (EnemyPreviewStage.Enemy e in stage.enemies)
        {
            if (e.brain.InFormation) return false;
        }
        return true;
    }

    void PlayFormationInGame()
    {
        if (!FormationDirector.Play(selectedFormation))
        {
            ShowNotification(new GUIContent("지금 화면에 " + WhoLabel(selectedFormation) + "이(가) " + selectedFormation.minCount + "마리 모여 있지 않아요"));
        }
    }
}
