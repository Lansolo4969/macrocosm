using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 탄환 제작 툴의 목록 분류: 어떤 적이 어떤 탄막 패턴(과 그 탄환)을 쓰는지에 따라 묶어 보여 준다.
/// 적의 행동(EnemyDefinition.actions)과 콤보 타임에 들어 있는 패턴을 읽어 만든다.
/// 여러 적이 함께 쓰는 것은 각 적 아래에 모두 보인다.
/// </summary>
public partial class BulletToolWindow
{
    const string RosterPath = "Assets/Data/Enemies/EnemyRoster.asset";
    const string GroupedKey = "Macrocosm.BulletTool.ByEnemy";
    const string FoldKey = "Macrocosm.BulletTool.Fold.";

    class Usage
    {
        public string title;
        public string key;
        public Sprite icon;
        public readonly List<BulletPattern> patterns = new List<BulletPattern>();
        public readonly List<BulletDefinition> bullets = new List<BulletDefinition>();
        // 패턴마다 쓰는 행동(또는 콤보)의 이름
        public readonly Dictionary<BulletPattern, string> actions = new Dictionary<BulletPattern, string>();
    }

    readonly List<Usage> usages = new List<Usage>();

    static bool ByEnemy
    {
        get => EditorPrefs.GetBool(GroupedKey, true);
        set => EditorPrefs.SetBool(GroupedKey, value);
    }

    // 적 에디터에서 패턴을 바꿔 달았을 수도 있으니 창을 다시 볼 때마다 새로 센다
    void OnFocus()
    {
        ReloadUsages();
    }

    void ReloadUsages()
    {
        usages.Clear();
        var enemies = new List<EnemyDefinition>();
        LoadAll(enemies);
        enemies.Sort((a, b) => EditorUtility.NaturalCompare(a.displayName, b.displayName));
        foreach (EnemyDefinition enemy in enemies)
        {
            var usage = new Usage { title = enemy.displayName, key = enemy.name, icon = AssetTitles.Icon(enemy) };
            foreach (EnemyDefinition.Action action in enemy.actions) AddPattern(usage, action.pattern, action.label);
            usages.Add(usage);
        }

        var roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>(RosterPath);
        if (roster != null)
        {
            var combos = new Usage { title = "콤보 타임", key = "combo" };
            foreach (ComboDefinition combo in roster.combos) AddPattern(combos, combo.pattern, combo.name);
            if (combos.patterns.Count > 0) usages.Add(combos);
        }
    }

    static void AddPattern(Usage usage, BulletPattern pattern, string action)
    {
        if (pattern == null) return;
        if (usage.actions.TryGetValue(pattern, out string actions))
        {
            usage.actions[pattern] = actions + ", " + action;
            return;
        }
        usage.actions[pattern] = action;
        usage.patterns.Add(pattern);
        foreach (BulletPattern.Volley volley in pattern.volleys) AddBullet(usage, volley.bullet);
    }

    // 탄환이 방출하는 탄환까지 따라간다
    static void AddBullet(Usage usage, BulletDefinition bullet)
    {
        if (bullet == null || usage.bullets.Contains(bullet)) return;
        usage.bullets.Add(bullet);
        foreach (BulletDefinition.Emission emission in bullet.emissions) AddBullet(usage, emission.bullet);
    }

    // '적별로 / 모두' 고르기
    static void DrawGroupToggle()
    {
        int mode = GUILayout.Toolbar(ByEnemy ? 0 : 1, new[] { "적별로", "모두" }, EditorStyles.miniButton);
        ByEnemy = mode == 0;
    }

    // 묶음의 제목 줄. 펼쳐져 있으면 true.
    static bool UsageHeader(string title, string key, Sprite icon, int count)
    {
        Rect row = GUILayoutUtility.GetRect(ListWidth - 20f, 24f);
        EditorGUI.DrawRect(new Rect(row.x, row.y + 1f, row.width, row.height - 2f), new Color(1f, 1f, 1f, 0.07f));
        bool open = EditorPrefs.GetBool(FoldKey + key, true);
        bool now = EditorGUI.Foldout(new Rect(row.x + 14f, row.y + 3f, row.width - 14f, 18f), open, (icon != null ? "       " : "") + title + "  (" + count + ")", true, new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold });
        AssetTitles.DrawIcon(new Rect(row.x + 30f, row.y + 3f, 18f, 18f), icon);
        if (now != open) EditorPrefs.SetBool(FoldKey + key, now);
        return now;
    }

    void DrawPatternRows()
    {
        if (!ByEnemy)
        {
            foreach (BulletPattern pattern in patterns.ToArray()) PatternRow(pattern, null);
            return;
        }

        var unused = new List<BulletPattern>(patterns);
        foreach (Usage usage in usages.ToArray())
        {
            foreach (BulletPattern pattern in usage.patterns) unused.Remove(pattern);
            if (!UsageHeader(usage.title, usage.key, usage.icon, usage.patterns.Count)) continue;
            if (usage.patterns.Count == 0) EditorGUILayout.LabelField("쓰는 패턴이 없어요.", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(ListWidth - 24f));
            foreach (BulletPattern pattern in usage.patterns) if (pattern != null) PatternRow(pattern, usage.actions[pattern]);
        }
        if (unused.Count > 0 && UsageHeader("아직 안 쓰는 패턴", "unused", null, unused.Count))
        {
            foreach (BulletPattern pattern in unused) PatternRow(pattern, null);
        }
    }

    // action: 이 패턴을 쓰는 행동의 이름(적별로 볼 때)
    void PatternRow(BulletPattern pattern, string action)
    {
        BulletDefinition first = pattern.volleys.Count > 0 ? pattern.volleys[0].bullet : null;
        string summary = action != null
            ? "행동: " + action
            : "묶음 " + pattern.volleys.Count + " · " + ((pattern.LastFrame + 1) / 50f).ToString("0.#") + "초";
        if (ListRow(pattern == selectedPattern, first != null ? first.sprite : null, first != null ? first.color : Color.white, pattern.displayName, summary, pattern.name))
        {
            SelectPattern(pattern);
        }
    }

    void DrawBulletRows()
    {
        if (!ByEnemy)
        {
            foreach (BulletDefinition definition in definitions.ToArray()) BulletRow(definition);
            return;
        }

        var unused = new List<BulletDefinition>(definitions);
        foreach (Usage usage in usages.ToArray())
        {
            foreach (BulletDefinition bullet in usage.bullets) unused.Remove(bullet);
            if (!UsageHeader(usage.title, usage.key, usage.icon, usage.bullets.Count)) continue;
            foreach (BulletDefinition bullet in usage.bullets) if (bullet != null) BulletRow(bullet);
        }
        if (unused.Count > 0 && UsageHeader("적이 안 쓰는 탄환", "unused", null, unused.Count))
        {
            foreach (BulletDefinition bullet in unused) BulletRow(bullet);
        }
    }

    void BulletRow(BulletDefinition definition)
    {
        if (ListRow(definition == selected, definition.sprite, definition.color, definition.displayName, Summary(definition), definition.name))
        {
            Select(definition);
        }
    }

    // 편집 칸 위쪽의 '쓰는 곳' 한 줄
    void UsageLabel(BulletPattern pattern)
    {
        var users = new List<string>();
        foreach (Usage usage in usages)
        {
            if (usage.actions.TryGetValue(pattern, out string action)) users.Add(usage.title + "(" + action + ")");
        }
        EditorGUILayout.LabelField("쓰는 곳", users.Count > 0 ? string.Join(", ", users) : "아직 없음(적 에디터의 행동에서 연결)", EditorStyles.wordWrappedLabel);
    }

    void UsageLabel(BulletDefinition bullet)
    {
        var users = new List<string>();
        foreach (Usage usage in usages)
        {
            if (usage.bullets.Contains(bullet)) users.Add(usage.title);
        }
        EditorGUILayout.LabelField("쓰는 곳", users.Count > 0 ? string.Join(", ", users) : "아직 없음", EditorStyles.wordWrappedLabel);
    }
}
