using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 플레이 루프 에디터의 가운데 판: 단계(상자)와 화살표를 그리고 마우스로 다룬다.
/// </summary>
public partial class PlayLoopWindow
{
    const float NodeWidth = 178f;
    const float NodeHeight = 46f;
    const float EndWidth = 96f;
    const float EndHeight = 32f;
    const float HandleSize = 13f;
    const float ArrowHit = 8f;
    const float MinZoom = 0.35f;
    const float MaxZoom = 1.5f;

    static readonly Color ArrowColor = new Color(0.78f, 0.78f, 0.82f, 1f);
    static readonly Color ConditionArrowColor = new Color(1f, 0.82f, 0.35f, 1f);
    static readonly Color SelectedColor = new Color(0.4f, 0.7f, 1f, 1f);
    static readonly Color RunningColor = new Color(0.4f, 1f, 0.6f, 1f);

    Vector2 view;            // 판 한가운데에 오는 자리
    float zoom = 1f;
    Rect canvas;
    int dragNode = int.MinValue;
    bool panning;
    int linkFrom = int.MinValue;   // 화살표를 잇는 중이면 출발 단계
    bool linkByClick;              // 메뉴에서 시작했다: 누르면 이어진다(끌기가 아니라)
    bool frameAllNext = true;
    GUIStyle nodeTitleStyle, nodeInfoStyle, arrowStyle, arrowBoxStyle;

    // ---- 자리 계산 ----

    Vector2 ToCanvas(Vector2 p) => canvas.size * 0.5f + (p - view) * zoom;
    Vector2 FromCanvas(Vector2 p) => (p - canvas.size * 0.5f) / zoom + view;

    Vector2 PositionOf(int id)
    {
        if (id == PlayLoop.StartId) return loop.startPosition;
        if (id == PlayLoop.EndId) return loop.endPosition;
        PlayLoop.Node node = loop.Find(id);
        return node != null ? node.position : Vector2.zero;
    }

    void SetPosition(int id, Vector2 p)
    {
        if (id == PlayLoop.StartId) loop.startPosition = p;
        else if (id == PlayLoop.EndId) loop.endPosition = p;
        else if (loop.Find(id) is PlayLoop.Node node) node.position = p;
    }

    Rect RectOf(int id)
    {
        bool box = id != PlayLoop.StartId && id != PlayLoop.EndId;
        Vector2 size = (box ? new Vector2(NodeWidth, NodeHeight) : new Vector2(EndWidth, EndHeight)) * zoom;
        return new Rect(ToCanvas(PositionOf(id)) - size * 0.5f, size);
    }

    Rect HandleRect(int id)
    {
        Rect rect = RectOf(id);
        float size = HandleSize * Mathf.Max(0.7f, zoom);
        return new Rect(rect.center.x - size * 0.5f, rect.yMax - size * 0.4f, size, size);
    }

    IEnumerable<int> AllIds()
    {
        yield return PlayLoop.StartId;
        foreach (PlayLoop.Node node in loop.nodes) yield return node.id;
        yield return PlayLoop.EndId;
    }

    bool Exists(int id) => id == PlayLoop.StartId || id == PlayLoop.EndId || loop.Find(id) != null;

    int NodeAt(Vector2 mouse)
    {
        int hit = int.MinValue;
        foreach (int id in AllIds()) if (RectOf(id).Contains(mouse)) hit = id;
        return hit;
    }

    // 화살표의 양 끝. 오가는 화살표와 여러 개의 화살표가 겹치지 않게 옆으로 비켜 긋는다.
    void ArrowLine(int index, out Vector2 a, out Vector2 b, out Vector2 label)
    {
        PlayLoop.Arrow arrow = loop.arrows[index];
        int same = 0;
        for (int i = 0; i < index; i++)
        {
            if (loop.arrows[i].from == arrow.from && loop.arrows[i].to == arrow.to) same++;
        }
        bool back = loop.arrows.Exists(o => o.from == arrow.to && o.to == arrow.from);

        Rect from = RectOf(arrow.from), to = RectOf(arrow.to);
        Vector2 direction = (to.center - from.center).normalized;
        var side = new Vector2(-direction.y, direction.x);
        Vector2 shift = side * ((back ? 16f : 0f) + same * 30f) * zoom;
        a = Edge(from, from.center + shift, direction);
        b = Edge(to, to.center + shift, -direction);
        label = Vector2.Lerp(a, b, 0.5f);
    }

    // rect 안의 점에서 direction으로 나갈 때 테두리와 만나는 자리
    static Vector2 Edge(Rect rect, Vector2 inside, Vector2 direction)
    {
        inside.x = Mathf.Clamp(inside.x, rect.xMin + 4f, rect.xMax - 4f);
        inside.y = Mathf.Clamp(inside.y, rect.yMin + 4f, rect.yMax - 4f);
        float t = float.MaxValue;
        if (direction.x > 0.0001f) t = Mathf.Min(t, (rect.xMax - inside.x) / direction.x);
        if (direction.x < -0.0001f) t = Mathf.Min(t, (rect.xMin - inside.x) / direction.x);
        if (direction.y > 0.0001f) t = Mathf.Min(t, (rect.yMax - inside.y) / direction.y);
        if (direction.y < -0.0001f) t = Mathf.Min(t, (rect.yMin - inside.y) / direction.y);
        return t < float.MaxValue ? inside + direction * t : inside;
    }

    // 자기 자신으로 돌아오는 화살표: 상자 오른쪽의 고리
    void SelfLoop(int index, out Vector2 a, out Vector2 b, out Vector2 ca, out Vector2 cb, out Vector2 label)
    {
        PlayLoop.Arrow arrow = loop.arrows[index];
        int same = 0;
        for (int i = 0; i < index; i++) if (loop.arrows[i].from == arrow.from && loop.arrows[i].to == arrow.to) same++;
        Rect rect = RectOf(arrow.from);
        float reach = (70f + same * 36f) * zoom;
        a = new Vector2(rect.xMax, rect.center.y + 12f * zoom);
        b = new Vector2(rect.xMax, rect.center.y - 12f * zoom);
        ca = a + new Vector2(reach, reach * 0.5f);
        cb = b + new Vector2(reach, -reach * 0.5f);
        label = new Vector2(rect.xMax + reach * 0.75f, rect.center.y);
    }

    // ---- 그리기 ----

    void DrawCanvas()
    {
        canvas = GUILayoutUtility.GetRect(200f, 4000f, 200f, 4000f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        if (Event.current.type == EventType.Layout) return;
        if (canvas.width < 10f) return;

        GUI.BeginClip(canvas);
        var area = new Rect(Vector2.zero, canvas.size);
        EditorGUI.DrawRect(area, new Color(0.13f, 0.13f, 0.15f, 1f));
        if (loop != null)
        {
            if (frameAllNext)
            {
                frameAllNext = false;
                FrameAll();
            }
            MakeStyles();
            DrawGrid(area);
            for (int i = 0; i < loop.arrows.Count; i++) DrawArrow(i);
            DrawLinkPreview();
            foreach (int id in AllIds()) DrawNode(id);
            GUI.Label(new Rect(8f, area.height - 20f, area.width, 18f),
                linkFrom != int.MinValue ? "이을 단계를 누르세요. 빈 곳이면 새 단계를 만들어 이어요. (Esc = 그만)" : "빈 곳 오른쪽 클릭 = 단계 추가 · 상자 아래 동그라미 끌기 = 화살표 잇기 · 빈 곳 끌기 = 판 옮기기 · 휠 = 확대 · Delete = 지우기",
                EditorStyles.miniLabel);
            HandleCanvas(area);
        }
        GUI.EndClip();
    }

    void MakeStyles()
    {
        nodeTitleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = Mathf.Max(6, Mathf.RoundToInt(12f * zoom)), clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft, padding = new RectOffset() };
        nodeTitleStyle.normal.textColor = Color.white;
        nodeInfoStyle = new GUIStyle(nodeTitleStyle) { fontStyle = FontStyle.Normal, fontSize = Mathf.Max(5, Mathf.RoundToInt(10f * zoom)) };
        nodeInfoStyle.normal.textColor = new Color(0.8f, 0.8f, 0.85f, 1f);
        arrowStyle = new GUIStyle(nodeInfoStyle) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Max(6, Mathf.RoundToInt(10f * zoom)) };
        arrowStyle.normal.textColor = Color.white;
    }

    void DrawGrid(Rect area)
    {
        if (Event.current.type != EventType.Repaint) return;
        float step = 40f * zoom;
        Vector2 origin = ToCanvas(Vector2.zero);
        Handles.color = new Color(1f, 1f, 1f, 0.04f);
        for (float x = Mathf.Repeat(origin.x, step); x < area.width; x += step) Handles.DrawLine(new Vector3(x, 0f), new Vector3(x, area.height));
        for (float y = Mathf.Repeat(origin.y, step); y < area.height; y += step) Handles.DrawLine(new Vector3(0f, y), new Vector3(area.width, y));
    }

    void DrawNode(int id)
    {
        if (Event.current.type != EventType.Repaint) return;
        Rect rect = RectOf(id);
        PlayLoop.Node node = loop.Find(id);
        Color accent = node != null ? KindColors[(int)node.kind] : id == PlayLoop.StartId ? new Color(0.35f, 0.85f, 0.5f) : new Color(0.95f, 0.45f, 0.4f);
        PlayLoopPlayer running = RunningPlayer;
        bool now = running != null && running.NodeId == id;

        if (now) EditorGUI.DrawRect(Grow(rect, 4f), RunningColor);
        else if (selectedNode == id) EditorGUI.DrawRect(Grow(rect, 2.5f), SelectedColor);
        EditorGUI.DrawRect(Grow(rect, 1f), new Color(0f, 0f, 0f, 0.6f));

        if (node == null)
        {
            EditorGUI.DrawRect(rect, Color.Lerp(accent, Color.black, 0.45f));
            GUI.Label(rect, id == PlayLoop.StartId ? "시작" : "끝", new GUIStyle(nodeTitleStyle) { alignment = TextAnchor.MiddleCenter });
        }
        else
        {
            EditorGUI.DrawRect(rect, new Color(0.24f, 0.24f, 0.28f, 1f));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 5f * zoom, rect.height), accent);
            float x = rect.x + 10f * zoom;
            Sprite icon = node.kind == PlayNodeKind.Wave ? AssetTitles.Icon(node.wave) : node.kind == PlayNodeKind.Enemies ? AssetTitles.Icon(node.enemy) : null;
            if (icon != null)
            {
                AssetTitles.DrawIcon(new Rect(x, rect.y + 9f * zoom, 28f * zoom, 28f * zoom), icon);
                x += 33f * zoom;
            }
            GUI.Label(new Rect(x, rect.y + 4f * zoom, rect.xMax - x - 4f * zoom, 20f * zoom), NodeTitle(node), nodeTitleStyle);
            GUI.Label(new Rect(x, rect.y + 24f * zoom, rect.xMax - x - 4f * zoom, 17f * zoom), NodeInfo(node), nodeInfoStyle);
        }

        if (Warning(id) != null)
        {
            GUI.Label(new Rect(rect.xMax - 17f * zoom, rect.y - 9f * zoom, 20f * zoom, 20f * zoom), EditorGUIUtility.IconContent("console.warnicon.sml"));
        }
        if (id != PlayLoop.EndId)
        {
            Rect handle = HandleRect(id);
            Handles.color = new Color(0.1f, 0.1f, 0.12f, 1f);
            Handles.DrawSolidDisc(handle.center, Vector3.forward, handle.width * 0.5f);
            Handles.color = handle.Contains(Event.current.mousePosition) || linkFrom == id ? Color.white : accent;
            Handles.DrawSolidDisc(handle.center, Vector3.forward, handle.width * 0.5f - 2f);
        }
    }

    static Rect Grow(Rect rect, float by) => new Rect(rect.x - by, rect.y - by, rect.width + by * 2f, rect.height + by * 2f);

    void DrawArrow(int index)
    {
        if (Event.current.type != EventType.Repaint) return;
        PlayLoop.Arrow arrow = loop.arrows[index];
        if (!Exists(arrow.from) || !Exists(arrow.to)) return;

        PlayLoopPlayer running = RunningPlayer;
        Color color = arrow.conditions.Count > 0 ? ConditionArrowColor : ArrowColor;
        if (arrow.weight <= 0f) color.a = 0.35f;
        if (running != null && running.LastArrow == arrow) color = RunningColor;
        if (selectedArrow == index) color = SelectedColor;
        float width = (selectedArrow == index ? 4f : 2.5f) * Mathf.Max(0.6f, zoom);
        Handles.color = color;

        Vector2 tip, direction, label;
        if (arrow.from == arrow.to)
        {
            SelfLoop(index, out Vector2 a, out Vector2 b, out Vector2 ca, out Vector2 cb, out label);
            Handles.DrawBezier(a, b, ca, cb, color, null, width);
            tip = b;
            direction = (b - cb).normalized;
        }
        else
        {
            ArrowLine(index, out Vector2 a, out Vector2 b, out label);
            Handles.DrawAAPolyLine(width, a, b);
            tip = b;
            direction = (b - a).normalized;
        }
        float head = 11f * Mathf.Max(0.7f, zoom);
        var side = new Vector2(-direction.y, direction.x) * head * 0.5f;
        Handles.DrawAAConvexPolygon(tip, tip - direction * head + side, tip - direction * head - side);

        if (zoom < 0.5f) return;
        Rect box = ArrowLabelRect(arrow, label);
        EditorGUI.DrawRect(Grow(box, 1f), new Color(color.r, color.g, color.b, 0.55f));
        EditorGUI.DrawRect(box, new Color(0.1f, 0.1f, 0.12f, 0.95f));
        GUI.Label(box, ArrowText(arrow), arrowStyle);
    }

    Rect ArrowLabelRect(PlayLoop.Arrow arrow, Vector2 center)
    {
        Vector2 size = arrowStyle.CalcSize(new GUIContent(ArrowText(arrow))) + new Vector2(8f, 4f);
        return new Rect(center - size * 0.5f, size);
    }

    int ArrowAt(Vector2 mouse)
    {
        for (int i = loop.arrows.Count - 1; i >= 0; i--)
        {
            PlayLoop.Arrow arrow = loop.arrows[i];
            if (!Exists(arrow.from) || !Exists(arrow.to)) continue;
            Vector2 label;
            float distance;
            if (arrow.from == arrow.to)
            {
                SelfLoop(i, out Vector2 a, out Vector2 b, out Vector2 ca, out Vector2 cb, out label);
                distance = HandleUtility.DistancePointBezier(mouse, a, b, ca, cb);
            }
            else
            {
                ArrowLine(i, out Vector2 a, out Vector2 b, out label);
                distance = HandleUtility.DistancePointLine(mouse, a, b);
            }
            if (distance <= ArrowHit || (zoom >= 0.5f && ArrowLabelRect(arrow, label).Contains(mouse))) return i;
        }
        return -1;
    }

    void DrawLinkPreview()
    {
        if (linkFrom == int.MinValue || Event.current.type != EventType.Repaint) return;
        Handles.color = SelectedColor;
        Handles.DrawAAPolyLine(3f, RectOf(linkFrom).center, Event.current.mousePosition);
    }

    // ---- 마우스와 키 ----

    void HandleCanvas(Rect area)
    {
        Event e = Event.current;
        bool inside = area.Contains(e.mousePosition);
        if (linkFrom != int.MinValue && !Exists(linkFrom)) linkFrom = int.MinValue;

        switch (e.type)
        {
            case EventType.MouseMove:
                if (inside) Repaint();
                break;

            case EventType.ScrollWheel when inside:
                Vector2 before = FromCanvas(e.mousePosition);
                zoom = Mathf.Clamp(zoom * Mathf.Pow(1.05f, -e.delta.y), MinZoom, MaxZoom);
                view += before - FromCanvas(e.mousePosition);
                e.Use();
                Repaint();
                break;

            case EventType.MouseDown when inside:
                GUI.FocusControl(null);
                MouseDown(e);
                break;

            case EventType.MouseDrag when panning:
                view -= e.delta / zoom;
                e.Use();
                Repaint();
                break;

            case EventType.MouseDrag when dragNode != int.MinValue:
                SetPosition(dragNode, PositionOf(dragNode) + e.delta / zoom);
                EditorUtility.SetDirty(loop);
                e.Use();
                Repaint();
                break;

            case EventType.MouseDrag when linkFrom != int.MinValue:
                e.Use();
                Repaint();
                break;

            case EventType.MouseUp:
            case EventType.Ignore:
                if (linkFrom != int.MinValue && !linkByClick && e.type == EventType.MouseUp) FinishLink(e.mousePosition);
                if (dragNode != int.MinValue)
                {
                    Vector2 p = PositionOf(dragNode); // 가지런해 보이게 10칸에 맞춘다
                    SetPosition(dragNode, new Vector2(Mathf.Round(p.x / 10f) * 10f, Mathf.Round(p.y / 10f) * 10f));
                }
                dragNode = int.MinValue;
                panning = false;
                Repaint();
                break;

            case EventType.DragUpdated when inside:
            case EventType.DragPerform when inside:
                DropWave(e);
                break;

            case EventType.KeyDown when !EditorGUIUtility.editingTextField:
                KeyDown(e);
                break;
        }
    }

    void MouseDown(Event e)
    {
        int node = NodeAt(e.mousePosition);
        if (linkFrom != int.MinValue && linkByClick)
        {
            if (e.button == 0) FinishLink(e.mousePosition);
            else linkFrom = int.MinValue;
            e.Use();
            return;
        }

        if (e.button == 0 && !e.alt)
        {
            foreach (int id in AllIds())
            {
                if (id == PlayLoop.EndId || !HandleRect(id).Contains(e.mousePosition)) continue;
                linkFrom = id;
                linkByClick = false;
                e.Use();
                return;
            }
            if (node != int.MinValue)
            {
                SelectNode(node);
                Undo.RecordObject(loop, "단계 옮기기");
                dragNode = node;
                if (e.clickCount == 2 && loop.Find(node) is PlayLoop.Node picked && picked.kind == PlayNodeKind.Wave && picked.wave != null)
                {
                    dragNode = int.MinValue;
                    EnemyWave wave = picked.wave;
                    EditorApplication.delayCall += () => WaveToolWindow.Open(wave);
                }
                e.Use();
                return;
            }
            int arrow = ArrowAt(e.mousePosition);
            if (arrow >= 0)
            {
                SelectArrow(arrow);
                e.Use();
                return;
            }
            SelectNothing();
            panning = true;
            e.Use();
            return;
        }

        if (e.button == 2 || (e.button == 0 && e.alt))
        {
            panning = true;
            e.Use();
            return;
        }

        if (e.button == 1)
        {
            int arrow = node == int.MinValue ? ArrowAt(e.mousePosition) : -1;
            if (node != int.MinValue)
            {
                SelectNode(node);
                NodeMenu(node);
            }
            else if (arrow >= 0)
            {
                SelectArrow(arrow);
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("화살표 지우기"), false, DeleteSelected);
                menu.ShowAsContext();
            }
            else
            {
                AddMenu(FromCanvas(e.mousePosition), int.MinValue);
            }
            e.Use();
        }
    }

    void KeyDown(Event e)
    {
        if (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace)
        {
            DeleteSelected();
            e.Use();
        }
        else if (e.keyCode == KeyCode.Escape && linkFrom != int.MinValue)
        {
            linkFrom = int.MinValue;
            e.Use();
            Repaint();
        }
        else if (e.keyCode == KeyCode.F)
        {
            FrameAll();
            e.Use();
            Repaint();
        }
        else if (e.keyCode == KeyCode.D && (e.control || e.command))
        {
            DuplicateSelected();
            e.Use();
        }
    }

    void NodeMenu(int id)
    {
        var menu = new GenericMenu();
        if (id != PlayLoop.EndId)
        {
            menu.AddItem(new GUIContent("화살표 잇기"), false, () => { linkFrom = id; linkByClick = true; Repaint(); });
        }
        if (loop.Find(id) is PlayLoop.Node node)
        {
            menu.AddItem(new GUIContent("자기 자신으로 되돌아오는 화살표"), false, () => AddArrow(id, id));
            menu.AddItem(new GUIContent("여기서부터 미리보기"), false, () => PreviewFrom(id));
            if (node.kind == PlayNodeKind.Wave && node.wave != null)
            {
                EnemyWave wave = node.wave;
                menu.AddItem(new GUIContent("적 궤적 에디터에서 열기"), false, () => WaveToolWindow.Open(wave));
            }
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("복제"), false, DuplicateSelected);
            menu.AddItem(new GUIContent("지우기"), false, DeleteSelected);
        }
        menu.ShowAsContext();
    }

    // 단계 추가 메뉴. from이 있으면 거기서 새 단계로 화살표도 잇는다.
    void AddMenu(Vector2 at, int from)
    {
        var menu = new GenericMenu();
        foreach (EnemyWave wave in AllWaves())
        {
            EnemyWave picked = wave;
            menu.AddItem(new GUIContent("등장 패턴/" + wave.displayName.Replace("/", "∕")), false, () => AddNode(PlayNodeKind.Wave, picked, at, from));
        }
        menu.AddItem(new GUIContent("적 소환"), false, () => AddNode(PlayNodeKind.Enemies, null, at, from));
        menu.AddItem(new GUIContent("쉬기"), false, () => AddNode(PlayNodeKind.Rest, null, at, from));
        menu.AddItem(new GUIContent("글자"), false, () => AddNode(PlayNodeKind.Message, null, at, from));
        menu.ShowAsContext();
    }

    void FinishLink(Vector2 mouse)
    {
        int from = linkFrom;
        linkFrom = int.MinValue;
        int to = NodeAt(mouse);
        if (to == int.MinValue)
        {
            if (!HandleRect(from).Contains(mouse)) AddMenu(FromCanvas(mouse), from);
        }
        else if (to != PlayLoop.StartId && (to != from || linkByClick))
        {
            AddArrow(from, to);
        }
        else if (to == PlayLoop.StartId && from != to)
        {
            ShowNotification(new GUIContent("'시작'으로는 이을 수 없어요. 되돌리려면 첫 단계나 '끝'(처음부터 다시)으로 이으세요."));
        }
        Repaint();
    }

    // 프로젝트 창에서 등장 패턴을 끌어다 놓으면 단계가 된다
    void DropWave(Event e)
    {
        if (DragAndDrop.objectReferences.Length == 0 || !(DragAndDrop.objectReferences[0] is EnemyWave wave)) return;
        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
        if (e.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();
            AddNode(PlayNodeKind.Wave, wave, FromCanvas(e.mousePosition), int.MinValue);
        }
        e.Use();
    }

    // ---- 고치기 ----

    void AddNode(PlayNodeKind kind, EnemyWave wave, Vector2 at, int from)
    {
        Undo.RecordObject(loop, "단계 추가");
        var node = new PlayLoop.Node { id = loop.NewId(), kind = kind, wave = wave, position = new Vector2(Mathf.Round(at.x / 10f) * 10f, Mathf.Round(at.y / 10f) * 10f) };
        loop.nodes.Add(node);
        if (from != int.MinValue) loop.arrows.Add(NewArrow(from, node.id));
        SelectNode(node.id);
        GraphChanged();
    }

    PlayLoop.Arrow NewArrow(int from, int to)
    {
        PlayLoop.Node node = loop.Find(from);
        bool spawns = node != null && node.Spawns;
        return new PlayLoop.Arrow
        {
            from = from,
            to = to,
            timing = spawns ? PlayArrowTiming.WhenCleared : PlayArrowTiming.AfterSpawn,
            gap = spawns ? 50 : 0,
        };
    }

    void AddArrow(int from, int to)
    {
        Undo.RecordObject(loop, "화살표 잇기");
        loop.arrows.Add(NewArrow(from, to));
        SelectArrow(loop.arrows.Count - 1);
        GraphChanged();
    }

    void DeleteSelected()
    {
        if (selectedArrow >= 0 && selectedArrow < loop.arrows.Count)
        {
            Undo.RecordObject(loop, "화살표 지우기");
            loop.arrows.RemoveAt(selectedArrow);
        }
        else if (loop.Find(selectedNode) != null)
        {
            Undo.RecordObject(loop, "단계 지우기");
            int id = selectedNode;
            loop.nodes.RemoveAll(n => n.id == id);
            loop.arrows.RemoveAll(a => a.from == id || a.to == id);
        }
        else
        {
            return; // 시작과 끝은 지울 수 없다
        }
        SelectNothing();
        GraphChanged();
    }

    void DuplicateSelected()
    {
        PlayLoop.Node source = loop.Find(selectedNode);
        if (source == null) return;
        Undo.RecordObject(loop, "단계 복제");
        var copy = new PlayLoop.Node
        {
            id = loop.NewId(), position = source.position + new Vector2(30f, 70f), label = source.label, kind = source.kind,
            wave = source.wave, enemy = source.enemy, count = source.count, interval = source.interval, times = source.times, timesGap = source.timesGap,
            frames = source.frames, message = source.message, messageColor = source.messageColor, messageScale = source.messageScale, messagePosition = source.messagePosition,
        };
        loop.nodes.Add(copy);
        SelectNode(copy.id);
        GraphChanged();
    }

    void GraphChanged()
    {
        EditorUtility.SetDirty(loop);
        if (serialized != null) serialized.Update();
        RestartPreview();
        Repaint();
    }

    // ---- 보기 ----

    void FrameAll()
    {
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (int id in AllIds())
        {
            min = Vector2.Min(min, PositionOf(id));
            max = Vector2.Max(max, PositionOf(id));
        }
        view = (min + max) * 0.5f;
        Vector2 size = max - min + new Vector2(NodeWidth + 80f, NodeHeight + 90f);
        zoom = Mathf.Clamp(Mathf.Min(canvas.width / size.x, canvas.height / size.y), MinZoom, 1f);
    }

    // '시작'에서 몇 번 만에 가는지에 따라 위에서 아래로 늘어놓는다
    void ArrangeNodes()
    {
        Undo.RecordObject(loop, "자동 정렬");
        var depth = new Dictionary<int, int> { { PlayLoop.StartId, 0 } };
        var queue = new Queue<int>();
        queue.Enqueue(PlayLoop.StartId);
        while (queue.Count > 0)
        {
            int id = queue.Dequeue();
            foreach (PlayLoop.Arrow arrow in loop.arrows)
            {
                if (arrow.from != id || arrow.to == PlayLoop.EndId || depth.ContainsKey(arrow.to) || loop.Find(arrow.to) == null) continue;
                depth[arrow.to] = depth[id] + 1;
                queue.Enqueue(arrow.to);
            }
        }
        int deepest = 0;
        foreach (int d in depth.Values) deepest = Mathf.Max(deepest, d);

        var rows = new SortedDictionary<int, List<int>>();
        foreach (PlayLoop.Node node in loop.nodes)
        {
            int row = depth.TryGetValue(node.id, out int d) ? d : deepest + 2; // 이어지지 않은 단계는 맨 아래
            if (!rows.ContainsKey(row)) rows[row] = new List<int>();
            rows[row].Add(node.id);
        }
        loop.startPosition = Vector2.zero;
        loop.endPosition = new Vector2(0f, (deepest + 1) * 130f);
        foreach (KeyValuePair<int, List<int>> row in rows)
        {
            for (int i = 0; i < row.Value.Count; i++)
            {
                SetPosition(row.Value[i], new Vector2((i - (row.Value.Count - 1) * 0.5f) * 260f, row.Key * 130f));
            }
        }
        EditorUtility.SetDirty(loop);
        frameAllNext = true;
        Repaint();
    }
}
