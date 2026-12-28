using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 콤보 타임. 패턴을 시전하고 있지 않은 적이 콤보에 필요한 수만큼 모이면 발동한다.
/// GatherBlast: "Combo!" 글씨 → 적들이 중심 둘레에 십자/X자로 모임 → 노란 기를 중심에 모음 → 중심에서 탄막 패턴 시전.
/// 도중에 한 마리라도 죽거나 삼켜지면 콤보가 깨지고 남은 적은 평소대로 돌아간다.
/// EnemySpawner가 등장 목록(EnemyRoster)의 콤보 목록을 넘겨 만든다.
/// </summary>
public class ComboDirector : MonoBehaviour
{
    const int FirstDelay = 400;           // 게임 시작 후 첫 콤보까지
    const int BrokenCooldown = 200;       // 콤보가 깨졌을 때 다시 시도할 때까지
    const int LineSegments = 14;
    const float LineWave = 0.09f;         // 기 줄기가 지그재그로 흔들리는 폭
    const float LineWidth = 0.07f;
    const float CoreMaxScale = 4f;        // 중심에 모이는 기 덩어리의 최대 크기(탄환 그림 배율)
    const int SortingOrder = 15;
    static readonly Color TextColor = new Color(1f, 0.82f, 0.2f, 1f);
    static readonly Color FailColor = new Color(1f, 0.15f, 0.12f, 1f);
    const int TitleHoldFrames = 100000;   // 콤보가 끝날 때까지 머문다

    enum Stage { Idle, Gather, Charge }

    List<ComboDefinition> combos;
    readonly List<EnemyController> members = new List<EnemyController>(8);
    readonly List<LineRenderer> lines = new List<LineRenderer>(8);
    readonly List<EnemyController> candidates = new List<EnemyController>(32);
    Stage stage;
    ComboDefinition combo;
    int cooldown = FirstDelay;
    int frame;
    Material lineMaterial;
    SpriteRenderer core;
    DamageNumber title;   // "Combo!" 글씨. 성공하면 흐려지고, 실패하면 붉게 부서진다

    public static ComboDirector Create(Transform parent, List<ComboDefinition> comboList)
    {
        var go = new GameObject("ComboDirector");
        go.transform.SetParent(parent, false);
        var director = go.AddComponent<ComboDirector>();
        director.combos = comboList;
        return director;
    }

    void FixedUpdate()
    {
        switch (stage)
        {
            case Stage.Idle:
                if (cooldown > 0) cooldown--;
                else TryStart();
                break;

            case Stage.Gather:
                if (!MembersAlive()) { Break(); return; }
                frame++;
                if (AllArrived() || frame >= combo.gatherTimeout) BeginCharge();
                break;

            case Stage.Charge:
                if (!MembersAlive()) { Break(); return; }
                frame++;
                DrawCharge();
                if (frame >= combo.chargeFrames) Fire();
                break;
        }
    }

    // ---- 시작 ----

    void TryStart()
    {
        if (combos == null || PlayerController.Instance == null) return;
        if (PlayLoopDirector.Current != null && !PlayLoopDirector.Current.Loop.combos) return;

        candidates.Clear();
        List<EnemyController> active = EnemyController.Active;
        for (int i = 0; i < active.Count; i++)
        {
            EnemyController enemy = active[i];
            if (enemy != null && !enemy.IsDead && enemy.Brain != null && enemy.Brain.Idle) candidates.Add(enemy);
        }

        ComboDefinition picked = Pick(out EnemyDefinition kind);
        if (picked == null) return;

        combo = picked;
        candidates.RemoveAll(e => e.Definition != kind); // 같은 적끼리만 모인다
        int count = combo.enemyCount;
        Vector2 center = combo.center;

        // 모일 자리: 십자는 위부터, X자는 오른쪽 위부터 같은 간격으로 둘러선다
        ComboFormation shape = combo.formation == ComboFormation.Random
            ? (Random.value < 0.5f ? ComboFormation.Cross : ComboFormation.X)
            : combo.formation;
        float startAngle = shape == ComboFormation.Cross ? 90f : 45f;

        members.Clear();
        for (int slot = 0; slot < count; slot++)
        {
            float angle = (startAngle + 360f * slot / count) * Mathf.Deg2Rad;
            Vector2 spot = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * combo.radius;

            // 이 자리에서 가장 가까운 적을 부른다
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                float distance = ((Vector2)candidates[i].transform.position - spot).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            EnemyController enemy = candidates[best];
            candidates.RemoveAt(best);
            enemy.Brain.HoldForCombo(spot, center);
            members.Add(enemy);
        }

        stage = Stage.Gather;
        frame = 0;
        title = FxSpawner.Instance.SpawnText(center + new Vector2(0f, combo.radius + 0.6f), "Combo!", TextColor, 2.2f, TitleHoldFrames);
        PlayerHud.Instance.Shake(0.08f);
    }

    // 발동할 수 있는 콤보를 비중에 따라 고른다. kind는 모일 적의 종류.
    ComboDefinition Pick(out EnemyDefinition kind)
    {
        kind = null;
        float total = 0f;
        for (int i = 0; i < combos.Count; i++)
        {
            if (Ready(combos[i], out _)) total += combos[i].weight;
        }
        if (total <= 0f) return null;

        float roll = Random.value * total;
        ComboDefinition last = null;
        for (int i = 0; i < combos.Count; i++)
        {
            if (!Ready(combos[i], out EnemyDefinition k)) continue;
            last = combos[i];
            kind = k;
            roll -= combos[i].weight;
            if (roll <= 0f) break;
        }
        return last;
    }

    // 쉬는 '같은' 적이 콤보에 필요한 수만큼 있는가. 있으면 그 적의 종류를 kind로 돌려준다.
    bool Ready(ComboDefinition definition, out EnemyDefinition kind)
    {
        kind = null;
        if (definition == null || !definition.Playable || definition.kind != ComboKind.GatherBlast) return false;

        int best = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            EnemyDefinition type = candidates[i].Definition;
            if (definition.enemy != null && type != definition.enemy) continue;
            int count = 0;
            for (int j = 0; j < candidates.Count; j++)
            {
                if (candidates[j].Definition == type) count++;
            }
            if (count > best) { best = count; kind = type; }
        }
        return best >= definition.enemyCount;
    }

    // ---- 진행 ----

    bool MembersAlive()
    {
        for (int i = 0; i < members.Count; i++)
        {
            EnemyController enemy = members[i];
            if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy || !enemy.Brain.InCombo) return false;
        }
        return true;
    }

    bool AllArrived()
    {
        for (int i = 0; i < members.Count; i++)
        {
            if (!members[i].Brain.AtComboSpot) return false;
        }
        return true;
    }

    void BeginCharge()
    {
        stage = Stage.Charge;
        frame = 0;
        EnsureVisuals();
        for (int i = 0; i < members.Count; i++) Line(i).enabled = true;
        core.enabled = true;
        core.sprite = CoreSprite();
    }

    void DrawCharge()
    {
        float t = frame / (float)combo.chargeFrames;
        Vector2 center = combo.center;
        Color color = combo.energyColor;

        for (int i = 0; i < members.Count; i++)
        {
            LineRenderer line = Line(i);
            Vector2 from = members[i].Body.position;
            Vector2 along = center - from;
            Vector2 side = new Vector2(-along.y, along.x).normalized;
            for (int p = 0; p <= LineSegments; p++)
            {
                float u = p / (float)LineSegments;
                // 양 끝은 고정하고 가운데만 지그재그로 꿈틀거린다
                float wave = Mathf.Sin(u * 21f - frame * 0.9f + i * 1.7f) * Mathf.Sin(u * Mathf.PI) * LineWave * (0.6f + t);
                line.SetPosition(p, from + along * u + side * wave);
            }
            float width = LineWidth * (0.5f + t);
            line.startWidth = width * 0.6f;
            line.endWidth = width;
            Color c = color;
            c.a = Mathf.Lerp(0.5f, 1f, t) * (0.8f + 0.2f * Mathf.Sin(frame * 0.8f + i));
            line.startColor = c;
            line.endColor = Color.Lerp(c, Color.white, 0.5f);
        }

        float pulse = 1f + Mathf.Sin(frame * 0.7f) * 0.12f;
        core.transform.position = center;
        core.transform.localScale = Vector3.one * (CoreMaxScale * Mathf.SmoothStep(0.15f, 1f, t) * pulse);
        core.transform.rotation = Quaternion.Euler(0f, 0f, frame * 9f);
        core.color = Color.Lerp(color, Color.white, 0.35f + 0.25f * Mathf.Sin(frame * 0.5f));

        if (frame % 10 == 0) PlayerHud.Instance.Shake(0.02f + 0.05f * t);
    }

    void Fire()
    {
        PatternEmitter.Fire(combo.pattern, combo.center);
        FxSpawner.Instance.SpawnEnemyMuzzle(combo.center);
        PlayerHud.Instance.Shake(0.06f);
        cooldown = combo.cooldown;
        if (title != null) title.Fade();
        End();
    }

    void Break()
    {
        cooldown = BrokenCooldown;
        if (title != null) title.Shatter(FailColor);
        End();
    }

    void End()
    {
        for (int i = 0; i < members.Count; i++)
        {
            if (members[i] != null && members[i].Brain != null) members[i].Brain.ReleaseFromCombo();
        }
        members.Clear();
        for (int i = 0; i < lines.Count; i++) lines[i].enabled = false;
        if (core != null) core.enabled = false;
        stage = Stage.Idle;
        combo = null;
        title = null;
    }

    void OnDisable()
    {
        if (stage != Stage.Idle) End();
    }

    // ---- 그림 ----

    void EnsureVisuals()
    {
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        if (core == null)
        {
            var go = new GameObject("ComboCore");
            go.transform.SetParent(transform, false);
            core = go.AddComponent<SpriteRenderer>();
            core.sortingOrder = SortingOrder + 1;
        }
    }

    LineRenderer Line(int index)
    {
        while (lines.Count <= index)
        {
            var go = new GameObject("ComboLine");
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.positionCount = LineSegments + 1;
            line.useWorldSpace = true;
            line.numCapVertices = 2;
            line.sortingOrder = SortingOrder;
            lines.Add(line);
        }
        return lines[index];
    }

    // 중심의 기 덩어리는 곧 쏠 패턴의 첫 탄환 그림을 쓴다
    Sprite CoreSprite()
    {
        if (combo.pattern != null && combo.pattern.volleys.Count > 0 && combo.pattern.volleys[0].bullet != null)
        {
            return combo.pattern.volleys[0].bullet.sprite;
        }
        return null;
    }
}
