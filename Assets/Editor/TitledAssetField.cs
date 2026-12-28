using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>탄환·패턴·적·등장 패턴·플레이 루프 칸은 인스펙터를 포함해 어디서나 한국어 제목으로 고른다.</summary>
[CustomPropertyDrawer(typeof(BulletDefinition))]
[CustomPropertyDrawer(typeof(BulletPattern))]
[CustomPropertyDrawer(typeof(EnemyDefinition))]
[CustomPropertyDrawer(typeof(EnemyWave))]
[CustomPropertyDrawer(typeof(PlayLoop))]
[CustomPropertyDrawer(typeof(EnemyFormation))]
public class TitledAssetDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        TitledAssetField.Draw(position, property, label);
    }
}

/// <summary>
/// 에셋 칸: 지금 고른 것을 한국어 제목으로 보여 주고, 누르면 그림과 제목이 있는 목록에서 고른다.
/// 프로젝트 창에서 끌어다 놓을 수도 있고, 오른쪽 버튼은 프로젝트 창에서 그 파일을 찾아 준다.
/// </summary>
public static class TitledAssetField
{
    const string PickedCommand = "TitledAssetPicked";
    const float PingWidth = 22f;

    class Source
    {
        public string filter;
        public string folder;       // null이면 프로젝트 전체
        public Type component;      // 프리팹이면 이 컴포넌트를 고른다
    }

    static readonly Dictionary<string, Source> sources = new Dictionary<string, Source>
    {
        { nameof(BulletDefinition), new Source { filter = "t:BulletDefinition" } },
        { nameof(BulletPattern), new Source { filter = "t:BulletPattern" } },
        { nameof(EnemyDefinition), new Source { filter = "t:EnemyDefinition" } },
        { nameof(EnemyWave), new Source { filter = "t:EnemyWave" } },
        { nameof(PlayLoop), new Source { filter = "t:PlayLoop" } },
        { nameof(EnemyFormation), new Source { filter = "t:EnemyFormation" } },
        { nameof(AnimationClip), new Source { filter = "t:AnimationClip", folder = "Assets/Animations/Enemy" } },
        { nameof(GameObject), new Source { filter = "t:Prefab", folder = "Assets/Prefabs/FX" } },
        { nameof(EnemyController), new Source { filter = "t:Prefab", folder = "Assets/Prefabs", component = typeof(EnemyController) } },
        { nameof(SpriteFx), new Source { filter = "t:Prefab", folder = "Assets/Prefabs/FX", component = typeof(SpriteFx) } },
        { nameof(ParticleFx), new Source { filter = "t:Prefab", folder = "Assets/Prefabs/FX", component = typeof(ParticleFx) } },
        { nameof(HitSpark), new Source { filter = "t:Prefab", folder = "Assets/Prefabs/FX", component = typeof(HitSpark) } },
        { nameof(DamageNumber), new Source { filter = "t:Prefab", folder = "Assets/Prefabs/FX", component = typeof(DamageNumber) } },
    };

    // 목록에서 고른 값. 목록이 닫힌 뒤 원래 창의 같은 칸이 받아 간다.
    static string pickedKey;
    static Object pickedAsset;

    /// <summary>PropertyField 대신 쓴다. 제목으로 고를 수 있는 칸이면 그렇게, 아니면 평소대로 그린다.</summary>
    public static void Layout(SerializedProperty property, GUIContent label, bool includeChildren = true)
    {
        if (SourceOf(property) == null)
        {
            EditorGUILayout.PropertyField(property, label, includeChildren);
            return;
        }
        Draw(EditorGUILayout.GetControlRect(), property, label);
    }

    static Source SourceOf(SerializedProperty property)
    {
        if (property.propertyType != SerializedPropertyType.ObjectReference) return null;
        // "PPtr<$EnemyWave>" 또는 "PPtr<GameObject>"
        string type = property.type.Replace("PPtr<", "").Replace("$", "").Replace(">", "");
        return sources.TryGetValue(type, out Source source) ? source : null;
    }

    public static void Draw(Rect position, SerializedProperty property, GUIContent label)
    {
        Source source = SourceOf(property);
        label = EditorGUI.BeginProperty(position, label, property);
        Rect field = EditorGUI.PrefixLabel(position, label);
        int indent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;

        var button = new Rect(field.x, field.y, field.width - PingWidth - 2f, field.height);
        var ping = new Rect(field.xMax - PingWidth, field.y, PingWidth, field.height);
        string key = property.serializedObject.targetObject.GetHashCode() + ":" + property.propertyPath;
        Object value = property.objectReferenceValue;
        Event e = Event.current;

        if (e.type == EventType.ExecuteCommand && e.commandName == PickedCommand && pickedKey == key)
        {
            property.objectReferenceValue = pickedAsset;
            pickedKey = null;
            pickedAsset = null;
            GUI.changed = true;
            e.Use();
        }

        Drop(button, property, source);

        string title = property.hasMultipleDifferentValues ? "—" : AssetTitles.Get(value);
        Sprite icon = property.hasMultipleDifferentValues ? null : AssetTitles.Icon(value);
        var content = new GUIContent((icon != null ? "      " : "") + title, value != null ? "파일: " + value.name : "눌러서 고르기");
        if (EditorGUI.DropdownButton(button, content, FocusType.Keyboard, EditorStyles.popup))
        {
            EditorWindow host = EditorWindow.focusedWindow;
            PopupWindow.Show(button, new TitledAssetPopup(Candidates(source), value, Mathf.Max(button.width, 300f), picked =>
            {
                pickedKey = key;
                pickedAsset = picked;
                if (host != null) host.SendEvent(EditorGUIUtility.CommandEvent(PickedCommand));
            }));
        }
        AssetTitles.DrawIcon(new Rect(button.x + 4f, button.y + 1f, 16f, button.height - 2f), icon);

        using (new EditorGUI.DisabledScope(value == null))
        {
            if (GUI.Button(ping, new GUIContent("◎", "프로젝트 창에서 이 파일 보기"), EditorStyles.miniButton)) EditorGUIUtility.PingObject(value);
        }

        EditorGUI.indentLevel = indent;
        EditorGUI.EndProperty();
    }

    // 프로젝트 창에서 끌어다 놓기
    static void Drop(Rect rect, SerializedProperty property, Source source)
    {
        Event e = Event.current;
        if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !rect.Contains(e.mousePosition) || !GUI.enabled) return;
        if (DragAndDrop.objectReferences.Length != 1) return;

        Object dragged = DragAndDrop.objectReferences[0];
        if (source.component != null && dragged is GameObject prefab) dragged = prefab.GetComponent(source.component);
        if (dragged == null || !EditorUtility.IsPersistent(dragged)) return;
        string type = dragged.GetType().Name;
        if (!sources.TryGetValue(type, out Source own) || own != source) return;

        DragAndDrop.visualMode = DragAndDropVisualMode.Link;
        if (e.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();
            property.objectReferenceValue = dragged;
            GUI.changed = true;
        }
        e.Use();
    }

    static List<Object> Candidates(Source source)
    {
        var result = new List<Object>();
        string[] guids = source.folder != null
            ? AssetDatabase.FindAssets(source.filter, new[] { source.folder })
            : AssetDatabase.FindAssets(source.filter);
        foreach (string guid in guids)
        {
            Object asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (source.component != null && asset is GameObject prefab) asset = prefab.GetComponent(source.component);
            if (asset != null && !result.Contains(asset)) result.Add(asset);
        }
        result.Sort((a, b) => EditorUtility.NaturalCompare(AssetTitles.Get(a), AssetTitles.Get(b)));
        return result;
    }
}

/// <summary>에셋 고르기 목록: 검색, 그림, 한국어 제목(아래에 작게 파일 이름), 제목 고치기.</summary>
public class TitledAssetPopup : PopupWindowContent
{
    const float RowHeight = 34f;

    readonly List<Object> assets;
    readonly Object current;
    readonly float width;
    readonly Action<Object> onPick;
    readonly Dictionary<Object, Sprite> icons = new Dictionary<Object, Sprite>();

    string search = "";
    Vector2 scroll;
    bool focused;
    Object renaming;
    string renameText;

    public TitledAssetPopup(List<Object> assets, Object current, float width, Action<Object> onPick)
    {
        this.assets = assets;
        this.current = current;
        this.width = width;
        this.onPick = onPick;
        foreach (Object asset in assets) icons[asset] = AssetTitles.Icon(asset);
    }

    public override Vector2 GetWindowSize()
    {
        return new Vector2(width, Mathf.Clamp(34f + (assets.Count + 1) * RowHeight, 120f, 420f));
    }

    public override void OnGUI(Rect rect)
    {
        Event e = Event.current;
        var shown = new List<Object>();
        foreach (Object asset in assets)
        {
            if (asset != null && Matches(asset)) shown.Add(asset);
        }

        if (renaming == null && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            && search.Length > 0 && shown.Count > 0)
        {
            e.Use();
            Pick(shown[0]);
            return;
        }

        GUI.SetNextControlName("search");
        search = EditorGUI.TextField(new Rect(6f, 6f, rect.width - 12f, 20f), search, EditorStyles.toolbarSearchField);
        if (!focused)
        {
            focused = true;
            EditorGUI.FocusTextInControl("search");
        }

        var view = new Rect(0f, 30f, rect.width, rect.height - 32f);
        bool withNone = search.Length == 0;
        int rows = shown.Count + (withNone ? 1 : 0);
        var inner = new Rect(0f, 0f, rect.width - 16f, rows * RowHeight);
        scroll = GUI.BeginScrollView(view, scroll, inner);
        float y = 0f;
        if (withNone)
        {
            Row(new Rect(0f, y, inner.width, RowHeight), null);
            y += RowHeight;
        }
        foreach (Object asset in shown)
        {
            Row(new Rect(0f, y, inner.width, RowHeight), asset);
            y += RowHeight;
        }
        GUI.EndScrollView();
        if (rows == 0) GUI.Label(new Rect(10f, 36f, rect.width - 20f, 20f), "찾는 것이 없어요.", EditorStyles.miniLabel);

        if (e.type == EventType.MouseMove) editorWindow.Repaint();
    }

    public override void OnOpen()
    {
        editorWindow.wantsMouseMove = true;
    }

    bool Matches(Object asset)
    {
        return search.Length == 0
            || AssetTitles.Get(asset).IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0
            || asset.name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    void Row(Rect row, Object asset)
    {
        Event e = Event.current;
        if (asset == current) EditorGUI.DrawRect(row, new Color(0.24f, 0.48f, 0.9f, 0.45f));
        else if (row.Contains(e.mousePosition)) EditorGUI.DrawRect(row, new Color(1f, 1f, 1f, 0.08f));

        if (asset == null)
        {
            GUI.Label(new Rect(row.x + 40f, row.y + 8f, row.width - 44f, 18f), "없음");
        }
        else
        {
            AssetTitles.DrawIcon(new Rect(row.x + 6f, row.y + 4f, 26f, 26f), icons[asset]);
            var titleRect = new Rect(row.x + 40f, row.y + 1f, row.width - 84f, 18f);
            if (renaming == asset)
            {
                bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
                renameText = EditorGUI.TextField(titleRect, renameText);
                if (GUI.Button(new Rect(row.xMax - 42f, row.y + 8f, 40f, 18f), "확인", EditorStyles.miniButton) || enter)
                {
                    AssetTitles.Set(asset, renameText);
                    renaming = null;
                    GUI.FocusControl(null);
                    if (e.type != EventType.Used) e.Use();
                }
            }
            else
            {
                GUI.Label(titleRect, AssetTitles.Get(asset), EditorStyles.boldLabel);
                if (GUI.Button(new Rect(row.xMax - 42f, row.y + 8f, 40f, 18f), new GUIContent("제목", "보이는 제목을 고친다(파일 이름은 그대로)"), EditorStyles.miniButton))
                {
                    renaming = asset;
                    renameText = AssetTitles.Get(asset);
                }
            }
            GUI.Label(new Rect(row.x + 40f, row.y + 17f, row.width - 84f, 15f), asset.name, EditorStyles.miniLabel);
        }

        if (e.type == EventType.MouseDown && e.button == 0 && renaming != asset && row.Contains(e.mousePosition))
        {
            e.Use();
            Pick(asset);
        }
        else if (asset == null && e.type == EventType.MouseDown && row.Contains(e.mousePosition))
        {
            e.Use();
            Pick(null);
        }
    }

    void Pick(Object asset)
    {
        editorWindow.Close();
        onPick(asset);
        GUIUtility.ExitGUI();
    }
}
