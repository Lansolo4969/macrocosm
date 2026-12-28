using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 이펙트 프리팹을 한곳에 모아 미리 보고 편집하는 창. (Tools ▸ 이펙트 툴)
/// - 이펙트 편집: Assets/Prefabs/FX의 프리팹 목록, 미리보기, 자주 만지는 값 편집
/// - 슬롯 배치: 게임의 어느 상황에 어떤 이펙트를 쓸지(FxSpawner) 편집
/// </summary>
public class EffectToolWindow : EditorWindow
{
    const string EffectFolder = "Assets/Prefabs/FX";
    const float FixedFps = 50f;          // FixedUpdate 횟수/초 (이펙트 수명의 프레임 단위)
    const float ListWidth = 240f;
    const float PreviewHeight = 260f;

    enum Kind { Sprite, Particle, Spark, Other }

    class Entry
    {
        public GameObject prefab;
        public string path;
        public Kind kind;
        public bool missingScript;
        public readonly List<string> usedBy = new List<string>();
    }

    static readonly string[] Tabs = { "이펙트 편집", "슬롯 배치" };
    static readonly string[] KindTitles = { "스프라이트 이펙트", "파티클 이펙트", "피격 불꽃", "기타" };

    readonly List<Entry> entries = new List<Entry>();
    readonly Dictionary<int, bool> foldouts = new Dictionary<int, bool>();
    Entry selected;
    int tab;
    string search = "";
    Vector2 listScroll, settingsScroll, slotScroll;
    bool needsRefresh = true;
    GameObject pendingSave;

    // 미리보기
    PreviewRenderUtility preview;
    GameObject previewInstance;
    ParticleSystem[] previewSystems = new ParticleSystem[0];
    Animator previewAnimator;
    AnimationClip previewClip;
    float previewClipSpeed = 1f;
    float previewTime, previewDuration = 1f, previewSpeed = 1f, previewZoom = 2.5f;
    bool previewPlaying = true, previewLoop = true, previewDirty = true;
    Color previewBackground = new Color(0.04f, 0.04f, 0.07f);
    double lastTick;

    [MenuItem("Tools/이펙트 툴")]
    static void Open()
    {
        EffectToolWindow window = GetWindow<EffectToolWindow>();
        window.titleContent = new GUIContent("이펙트 툴");
        window.minSize = new Vector2(760f, 520f);
        window.Show();
    }

    void OnEnable()
    {
        lastTick = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.projectChanged += RequestRefresh;
        EditorApplication.hierarchyChanged += RequestRefresh;
        Undo.undoRedoPerformed += OnUndoRedo;
        needsRefresh = true;
    }

    void OnDisable()
    {
        EditorApplication.update -= Tick;
        EditorApplication.projectChanged -= RequestRefresh;
        EditorApplication.hierarchyChanged -= RequestRefresh;
        Undo.undoRedoPerformed -= OnUndoRedo;
        SavePending();
        DestroyPreviewInstance();
        if (preview != null)
        {
            preview.Cleanup();
            preview = null;
        }
    }

    void OnLostFocus()
    {
        SavePending();
    }

    void RequestRefresh()
    {
        needsRefresh = true;
        Repaint();
    }

    void OnUndoRedo()
    {
        previewDirty = true;
        Repaint();
    }

    // ------------------------------------------------------------------ 목록

    void Refresh()
    {
        needsRefresh = false;
        string selectedPath = selected != null ? selected.path : null;
        entries.Clear();

        if (AssetDatabase.IsValidFolder(EffectFolder))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { EffectFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                entries.Add(new Entry
                {
                    prefab = prefab,
                    path = path,
                    kind = Classify(prefab),
                    missingScript = prefab.GetComponentsInChildren<Component>(true).Any(c => c == null),
                });
            }
        }

        entries.Sort((a, b) => a.kind != b.kind
            ? a.kind.CompareTo(b.kind)
            : string.CompareOrdinal(a.prefab.name, b.prefab.name));

        RefreshUsage();

        Entry previous = selected;
        selected = entries.FirstOrDefault(e => e.path == selectedPath) ?? entries.FirstOrDefault();
        if (previous == null || selected == null || previous.prefab != selected.prefab)
        {
            previewDirty = true;
        }
    }

    static Kind Classify(GameObject prefab)
    {
        if (prefab.GetComponent<HitSpark>() != null) return Kind.Spark;
        if (prefab.GetComponentInChildren<ParticleSystem>(true) != null) return Kind.Particle;
        if (prefab.GetComponentInChildren<Animator>(true) != null
            && prefab.GetComponentInChildren<SpriteRenderer>(true) != null) return Kind.Sprite;
        return Kind.Other;
    }

    // 열린 씬에서 각 이펙트 프리팹을 참조하는 곳을 찾는다
    void RefreshUsage()
    {
        var byPrefab = new Dictionary<GameObject, Entry>();
        foreach (Entry entry in entries)
        {
            entry.usedBy.Clear();
            byPrefab[entry.prefab] = entry;
        }

        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) continue;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null) continue;

                    var serialized = new SerializedObject(behaviour);
                    SerializedProperty property = serialized.GetIterator();
                    bool enterChildren = true;
                    while (property.NextVisible(enterChildren))
                    {
                        enterChildren = true;
                        if (property.propertyPath == "m_Script")
                        {
                            enterChildren = false;
                            continue;
                        }
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;

                        Object target = property.objectReferenceValue;
                        if (target == null || !EditorUtility.IsPersistent(target)) continue;

                        GameObject go = target as GameObject;
                        if (go == null && target is Component component) go = component.gameObject;
                        if (go == null) continue;

                        if (byPrefab.TryGetValue(go.transform.root.gameObject, out Entry entry))
                        {
                            entry.usedBy.Add(SlotLabel(behaviour, serialized, property));
                        }
                    }
                }
            }
        }
    }

    static string SlotLabel(MonoBehaviour owner, SerializedObject serialized, SerializedProperty property)
    {
        string path = property.propertyPath;
        string fieldName = path.Split('.')[0];
        SerializedProperty field = serialized.FindProperty(fieldName);

        string label = field != null && !string.IsNullOrEmpty(field.tooltip)
            ? field.tooltip
            : field != null ? field.displayName : fieldName;

        int open = path.LastIndexOf('[');
        if (open >= 0 && path.EndsWith("]"))
        {
            label += " #" + (int.Parse(path.Substring(open + 1, path.Length - open - 2)) + 1);
        }
        return owner.GetType().Name + " ▸ " + label;
    }

    // ------------------------------------------------------------------ GUI

    void OnGUI()
    {
        if (needsRefresh) Refresh();

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            tab = GUILayout.Toolbar(tab, Tabs, EditorStyles.toolbarButton, GUILayout.Width(220f));
            GUILayout.FlexibleSpace();
            GUILayout.Label(EffectFolder, EditorStyles.miniLabel);
            if (GUILayout.Button("새로 고침", EditorStyles.toolbarButton, GUILayout.Width(70f)))
            {
                needsRefresh = true;
            }
        }

        if (tab == 0)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawList();
                using (new EditorGUILayout.VerticalScope())
                {
                    if (selected == null)
                    {
                        EditorGUILayout.HelpBox(EffectFolder + " 폴더에 이펙트 프리팹이 없어요.", MessageType.Info);
                    }
                    else
                    {
                        DrawPreview();
                        DrawSettings(selected);
                    }
                }
            }
        }
        else
        {
            DrawSlots();
        }

        // 드래그나 글자 입력이 끝난 뒤에 프리팹을 저장한다
        if (pendingSave != null && GUIUtility.hotControl == 0 && !EditorGUIUtility.editingTextField)
        {
            SavePending();
        }
    }

    void DrawList()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(ListWidth)))
        {
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);

            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            Kind? currentKind = null;
            foreach (Entry entry in entries)
            {
                if (!string.IsNullOrEmpty(search)
                    && entry.prefab.name.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0
                    && AssetTitles.Get(entry.prefab).IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                if (currentKind != entry.kind)
                {
                    currentKind = entry.kind;
                    GUILayout.Space(4f);
                    EditorGUILayout.LabelField(KindTitles[(int)entry.kind], EditorStyles.miniBoldLabel);
                }

                Rect row = GUILayoutUtility.GetRect(ListWidth - 20f, 22f);
                if (entry == selected)
                {
                    EditorGUI.DrawRect(row, new Color(0.24f, 0.48f, 0.9f, 0.45f));
                }

                var iconRect = new Rect(row.x + 4f, row.y + 3f, 16f, 16f);
                var nameRect = new Rect(row.x + 24f, row.y + 2f, row.width - 84f, 18f);
                var badgeRect = new Rect(row.xMax - 58f, row.y + 3f, 54f, 16f);

                GUI.DrawTexture(iconRect, AssetPreview.GetMiniThumbnail(entry.prefab));
                GUI.Label(nameRect, new GUIContent(AssetTitles.Get(entry.prefab), "파일: " + entry.prefab.name));
                GUI.Label(badgeRect, entry.missingScript ? "오류" : entry.usedBy.Count > 0 ? "사용 중" : "미사용",
                    EditorStyles.centeredGreyMiniLabel);

                if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition))
                {
                    Select(entry);
                    Event.current.Use();
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }

    void Select(Entry entry)
    {
        if (selected == entry) return;
        SavePending();
        GUI.FocusControl(null);
        selected = entry;
        previewDirty = true;
        previewTime = 0f;
        previewPlaying = true;
        Repaint();
    }

    // ------------------------------------------------------------------ 미리보기

    void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        float delta = Mathf.Min((float)(now - lastTick), 0.1f);
        lastTick = now;

        if (tab != 0 || selected == null || previewInstance == null || !previewPlaying) return;

        previewTime += delta * previewSpeed;
        if (previewTime >= previewDuration)
        {
            if (previewLoop)
            {
                previewTime = 0f;
            }
            else
            {
                previewTime = previewDuration;
                previewPlaying = false;
            }
        }
        Repaint();
    }

    void DestroyPreviewInstance()
    {
        if (previewInstance != null)
        {
            DestroyImmediate(previewInstance);
        }
        previewInstance = null;
        previewSystems = new ParticleSystem[0];
        previewAnimator = null;
        previewClip = null;
    }

    void RebuildPreview()
    {
        previewDirty = false;
        DestroyPreviewInstance();
        if (selected == null || selected.prefab == null) return;

        if (preview == null)
        {
            preview = new PreviewRenderUtility();
            Camera camera = preview.camera;
            camera.orthographic = true;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
        }

        previewInstance = Instantiate(selected.prefab, Vector3.zero, Quaternion.identity);
        previewInstance.hideFlags = HideFlags.HideAndDontSave;
        // 미리보기에서는 게임 스크립트가 필요 없다(시간은 이 창이 직접 흘린다)
        foreach (MonoBehaviour behaviour in previewInstance.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour != null) DestroyImmediate(behaviour);
        }
        preview.AddSingleGO(previewInstance);

        previewSystems = previewInstance.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < previewSystems.Length; i++)
        {
            // 같은 시각을 다시 그려도 같은 모양이 나오도록 난수를 고정한다
            ParticleSystem system = previewSystems[i];
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = (uint)(1234 + i);
        }

        previewAnimator = previewInstance.GetComponentInChildren<Animator>(true);
        previewClipSpeed = 1f;
        if (previewAnimator != null)
        {
            AnimatorState state = DefaultState(previewAnimator);
            if (state != null)
            {
                previewClip = state.motion as AnimationClip;
                previewClipSpeed = Mathf.Max(0.01f, state.speed);
            }
            previewAnimator.enabled = false;
        }

        previewDuration = ComputeDuration(selected.prefab);
        previewTime = Mathf.Min(previewTime, previewDuration);
    }

    float ComputeDuration(GameObject prefab)
    {
        float duration = 0f;
        if (previewClip != null)
        {
            duration = previewClip.length / previewClipSpeed;
        }

        if (previewSystems.Length > 0)
        {
            ParticleFx particleFx = prefab.GetComponent<ParticleFx>();
            int lifetimeFrames = particleFx != null
                ? new SerializedObject(particleFx).FindProperty("lifetimeFrames").intValue
                : 0;

            if (lifetimeFrames > 0)
            {
                duration = Mathf.Max(duration, lifetimeFrames / FixedFps); // 게임에서 사라지는 시점
            }
            else
            {
                foreach (ParticleSystem system in previewSystems)
                {
                    ParticleSystem.MainModule main = system.main;
                    duration = Mathf.Max(duration, Mathf.Min(main.duration, 2f) + main.startLifetime.constantMax);
                }
                duration = Mathf.Min(duration, 4f);
            }
        }

        if (prefab.GetComponent<HitSpark>() != null) duration = 30f / FixedFps;
        return duration > 0f ? duration : 1f;
    }

    static AnimatorState DefaultState(Animator animator)
    {
        var controller = animator.runtimeAnimatorController as AnimatorController;
        if (controller == null || controller.layers.Length == 0) return null;
        return controller.layers[0].stateMachine.defaultState;
    }

    void ApplyPreviewTime()
    {
        if (previewClip != null && previewAnimator != null)
        {
            float clipTime = Mathf.Min(previewTime * previewClipSpeed, previewClip.length - 0.0001f);
            previewClip.SampleAnimation(previewAnimator.gameObject, Mathf.Max(0f, clipTime));
        }

        for (int i = 0; i < previewSystems.Length; i++)
        {
            if (!previewSystems[i].gameObject.activeInHierarchy) continue;
            previewSystems[i].Simulate(previewTime, false, true, true);
        }
    }

    void DrawPreview()
    {
        if (previewDirty) RebuildPreview();

        Rect rect = GUILayoutUtility.GetRect(100f, 4000f, PreviewHeight, PreviewHeight);
        Event current = Event.current;

        if (current.type == EventType.ScrollWheel && rect.Contains(current.mousePosition))
        {
            previewZoom = Mathf.Clamp(previewZoom * (1f + current.delta.y * 0.05f), 0.3f, 12f);
            current.Use();
        }

        if (current.type == EventType.Repaint && preview != null && previewInstance != null && rect.width > 1f)
        {
            ApplyPreviewTime();
            preview.camera.orthographicSize = previewZoom;
            preview.camera.backgroundColor = previewBackground;
            preview.BeginPreview(rect, GUIStyle.none);
            preview.camera.Render();
            Texture texture = preview.EndPreview();
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, false);
        }

        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button(previewPlaying ? "일시정지" : "재생", EditorStyles.toolbarButton, GUILayout.Width(60f)))
            {
                if (!previewPlaying && previewTime >= previewDuration) previewTime = 0f;
                previewPlaying = !previewPlaying;
            }
            if (GUILayout.Button("처음부터", EditorStyles.toolbarButton, GUILayout.Width(60f)))
            {
                previewTime = 0f;
                previewPlaying = true;
            }
            previewLoop = GUILayout.Toggle(previewLoop, "반복", EditorStyles.toolbarButton, GUILayout.Width(40f));

            EditorGUI.BeginChangeCheck();
            float scrub = GUILayout.HorizontalSlider(previewTime, 0f, previewDuration, GUILayout.MinWidth(80f));
            if (EditorGUI.EndChangeCheck())
            {
                previewTime = scrub;
                previewPlaying = false;
            }
            GUILayout.Label(string.Format("{0:0.00} / {1:0.00}초 ({2}프레임)", previewTime, previewDuration,
                Mathf.RoundToInt(previewDuration * FixedFps)), EditorStyles.miniLabel, GUILayout.Width(150f));
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUIUtility.labelWidth = 60f;
            previewSpeed = EditorGUILayout.Slider("재생 배속", previewSpeed, 0.1f, 2f);
            previewZoom = EditorGUILayout.Slider("화면 범위", previewZoom, 0.3f, 12f);
            previewBackground = EditorGUILayout.ColorField("배경", previewBackground, GUILayout.Width(120f));
            EditorGUIUtility.labelWidth = 0f;
        }
    }

    // ------------------------------------------------------------------ 편집

    void MarkChanged(Object changed)
    {
        EditorUtility.SetDirty(changed);
        if (selected != null) pendingSave = selected.prefab;
        previewDirty = true;
    }

    void SavePending()
    {
        if (pendingSave == null) return;
        GameObject prefab = pendingSave;
        pendingSave = null;
        PrefabUtility.SavePrefabAsset(prefab);
        AssetDatabase.SaveAssets(); // 애니메이터 컨트롤러(재생 속도) 등 함께 바뀐 에셋
    }

    void DrawSettings(Entry entry)
    {
        GameObject prefab = entry.prefab;

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(prefab.name, EditorStyles.boldLabel);
            if (GUILayout.Button("프로젝트에서 보기", GUILayout.Width(110f)))
            {
                EditorGUIUtility.PingObject(prefab);
            }
            if (GUILayout.Button("프리팹 열기", GUILayout.Width(80f)))
            {
                SavePending();
                AssetDatabase.OpenAsset(prefab);
            }
            using (new EditorGUI.DisabledScope(entry.missingScript))
            {
                if (GUILayout.Button("복제", GUILayout.Width(50f)))
                {
                    Duplicate(entry);
                    GUIUtility.ExitGUI();
                }
            }
            using (new EditorGUI.DisabledScope(!Application.isPlaying || entry.missingScript))
            {
                if (GUILayout.Button(new GUIContent("게임에서 재생", "플레이 모드에서 플레이어 위치에 소환한다"),
                    GUILayout.Width(90f)))
                {
                    SpawnInGame(prefab);
                }
            }
        }

        string title = EditorGUILayout.DelayedTextField(new GUIContent("제목", "툴에서 고를 때 보이는 이름. 비우면 파일 이름으로 보인다."), AssetTitles.Get(prefab));
        if (title != AssetTitles.Get(prefab)) AssetTitles.Set(prefab, title);

        settingsScroll = EditorGUILayout.BeginScrollView(settingsScroll);

        if (entry.usedBy.Count > 0)
        {
            EditorGUILayout.HelpBox("쓰이는 곳\n" + string.Join("\n", entry.usedBy), MessageType.None);
        }
        else
        {
            EditorGUILayout.HelpBox("열린 씬에서는 쓰이지 않아요. '슬롯 배치' 탭에서 연결할 수 있어요.", MessageType.None);
        }

        if (entry.missingScript)
        {
            EditorGUILayout.HelpBox("스크립트가 빠진 컴포넌트가 있어 여기서는 편집할 수 없어요. 프리팹을 열어 빠진 컴포넌트를 지워 주세요.",
                MessageType.Warning);
            EditorGUILayout.EndScrollView();
            return;
        }

        // 공통
        Section("공통");
        Transform rootTransform = prefab.transform;
        EditorGUI.BeginChangeCheck();
        Vector3 scale = EditorGUILayout.Vector3Field("크기", rootTransform.localScale);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(rootTransform, "이펙트 크기 변경");
            rootTransform.localScale = scale;
            MarkChanged(rootTransform);
        }

        foreach (MonoBehaviour behaviour in prefab.GetComponents<MonoBehaviour>())
        {
            DrawScriptFields(behaviour);
        }

        // 스프라이트
        foreach (SpriteRenderer renderer in prefab.GetComponentsInChildren<SpriteRenderer>(true))
        {
            Section(renderer.gameObject == prefab ? "스프라이트" : "스프라이트: " + renderer.name);
            DrawSpriteRenderer(renderer);
        }

        // 애니메이션
        foreach (Animator animator in prefab.GetComponentsInChildren<Animator>(true))
        {
            Section("애니메이션");
            DrawAnimator(animator);
        }

        // 파티클
        ParticleSystem[] systems = prefab.GetComponentsInChildren<ParticleSystem>(true);
        if (systems.Length > 0)
        {
            Section("파티클 (" + systems.Length + "개)");
            foreach (ParticleSystem system in systems)
            {
                DrawParticleSystem(system);
            }
        }

        if (entry.kind == Kind.Spark)
        {
            EditorGUILayout.HelpBox("색과 개수는 맞는 순간 코드(EnemyAnimController.TakeDamage)에서 정해요.", MessageType.Info);
        }

        EditorGUILayout.EndScrollView();
    }

    static void Section(string title)
    {
        GUILayout.Space(8f);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
    }

    // 이펙트 스크립트의 인스펙터 값(수명 프레임 등)
    void DrawScriptFields(MonoBehaviour behaviour)
    {
        if (behaviour == null) return;

        var serialized = new SerializedObject(behaviour);
        SerializedProperty property = serialized.GetIterator();
        bool enterChildren = true;
        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (property.propertyPath == "m_Script") continue;
            EditorGUILayout.PropertyField(property, true);
        }
        if (serialized.ApplyModifiedProperties())
        {
            MarkChanged(behaviour);
        }
    }

    void DrawSpriteRenderer(SpriteRenderer renderer)
    {
        EditorGUI.BeginChangeCheck();
        var sprite = (Sprite)EditorGUILayout.ObjectField("스프라이트", renderer.sprite, typeof(Sprite), false,
            GUILayout.Height(EditorGUIUtility.singleLineHeight));
        Color color = EditorGUILayout.ColorField("색", renderer.color);
        var material = (Material)EditorGUILayout.ObjectField("머티리얼", renderer.sharedMaterial, typeof(Material), false);
        int order = EditorGUILayout.IntField(new GUIContent("그리는 순서", "Order in Layer. 클수록 앞에 그려진다"),
            renderer.sortingOrder);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(renderer, "이펙트 스프라이트 변경");
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            MarkChanged(renderer);
        }
    }

    void DrawAnimator(Animator animator)
    {
        AnimatorState state = DefaultState(animator);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("컨트롤러", animator.runtimeAnimatorController, typeof(RuntimeAnimatorController), false);
        }
        if (state == null)
        {
            EditorGUILayout.HelpBox("기본 상태가 없는 컨트롤러예요.", MessageType.Warning);
            return;
        }

        EditorGUI.BeginChangeCheck();
        var clip = (AnimationClip)EditorGUILayout.ObjectField("클립", state.motion, typeof(AnimationClip), false);
        float speed = EditorGUILayout.Slider("재생 속도", state.speed, 0.1f, 4f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(state, "이펙트 애니메이션 변경");
            state.motion = clip;
            state.speed = speed;
            MarkChanged(state);
        }

        if (clip != null)
        {
            float seconds = clip.length / Mathf.Max(0.01f, state.speed);
            bool hasEnd = AnimationUtility.GetAnimationEvents(clip).Any(e => e.functionName == "End");
            EditorGUILayout.LabelField("길이", string.Format("{0:0.00}초 (약 {1}프레임){2}", seconds,
                Mathf.RoundToInt(seconds * FixedFps), hasEnd ? "" : "  ※ End 이벤트 없음: 스스로 사라지지 않음"));
        }
    }

    void DrawParticleSystem(ParticleSystem system)
    {
        int id = system.GetInstanceID();
        foldouts.TryGetValue(id, out bool open);

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            bool active = EditorGUILayout.Toggle(system.gameObject.activeSelf, GUILayout.Width(16f));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(system.gameObject, "이펙트 파티클 켜기/끄기");
                system.gameObject.SetActive(active);
                MarkChanged(system.gameObject);
            }
            open = EditorGUILayout.Foldout(open, system.name, true);
        }
        foldouts[id] = open;
        if (!open) return;

        EditorGUI.indentLevel++;
        ParticleSystem.MainModule main = system.main;

        if (GradientField("색", main.startColor, out ParticleSystem.MinMaxGradient startColor))
        {
            Undo.RecordObject(system, "이펙트 파티클 변경");
            main.startColor = startColor;
            MarkChanged(system);
        }
        if (!main.startSize3D && CurveField("크기", main.startSize, out ParticleSystem.MinMaxCurve startSize))
        {
            Undo.RecordObject(system, "이펙트 파티클 변경");
            main.startSize = startSize;
            MarkChanged(system);
        }
        if (CurveField("입자 수명(초)", main.startLifetime, out ParticleSystem.MinMaxCurve startLifetime))
        {
            Undo.RecordObject(system, "이펙트 파티클 변경");
            main.startLifetime = startLifetime;
            MarkChanged(system);
        }
        if (CurveField("입자 속도", main.startSpeed, out ParticleSystem.MinMaxCurve startSpeed))
        {
            Undo.RecordObject(system, "이펙트 파티클 변경");
            main.startSpeed = startSpeed;
            MarkChanged(system);
        }

        EditorGUI.BeginChangeCheck();
        float simulationSpeed = EditorGUILayout.Slider("재생 속도", main.simulationSpeed, 0.1f, 4f);
        int maxParticles = EditorGUILayout.IntField("최대 입자 수", main.maxParticles);
        bool loop = EditorGUILayout.Toggle("반복", main.loop);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(system, "이펙트 파티클 변경");
            main.simulationSpeed = simulationSpeed;
            main.maxParticles = Mathf.Max(0, maxParticles);
            main.loop = loop;
            MarkChanged(system);
        }

        ParticleSystem.EmissionModule emission = system.emission;
        if (emission.enabled)
        {
            if (CurveField("초당 방출 수", emission.rateOverTime, out ParticleSystem.MinMaxCurve rate))
            {
                Undo.RecordObject(system, "이펙트 파티클 변경");
                emission.rateOverTime = rate;
                MarkChanged(system);
            }
            for (int i = 0; i < emission.burstCount; i++)
            {
                ParticleSystem.Burst burst = emission.GetBurst(i);
                if (CurveField("한 번에 터지는 수 #" + (i + 1), burst.count, out ParticleSystem.MinMaxCurve count))
                {
                    Undo.RecordObject(system, "이펙트 파티클 변경");
                    burst.count = count;
                    emission.SetBurst(i, burst);
                    MarkChanged(system);
                }
            }
        }

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            EditorGUI.BeginChangeCheck();
            var material = (Material)EditorGUILayout.ObjectField("머티리얼", renderer.sharedMaterial, typeof(Material), false);
            int order = EditorGUILayout.IntField("그리는 순서", renderer.sortingOrder);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(renderer, "이펙트 파티클 변경");
                renderer.sharedMaterial = material;
                renderer.sortingOrder = order;
                MarkChanged(renderer);
            }
        }
        EditorGUI.indentLevel--;
    }

    // 고정값/두 값 사이 모드만 여기서 편집한다. 곡선은 프리팹을 열어 편집한다.
    static bool CurveField(string label, ParticleSystem.MinMaxCurve curve, out ParticleSystem.MinMaxCurve result)
    {
        result = curve;
        switch (curve.mode)
        {
            case ParticleSystemCurveMode.Constant:
            {
                EditorGUI.BeginChangeCheck();
                float value = EditorGUILayout.FloatField(label, curve.constant);
                if (!EditorGUI.EndChangeCheck()) return false;
                result = new ParticleSystem.MinMaxCurve(value);
                return true;
            }
            case ParticleSystemCurveMode.TwoConstants:
            {
                EditorGUI.BeginChangeCheck();
                Vector2 range = EditorGUILayout.Vector2Field(label + " (최소, 최대)",
                    new Vector2(curve.constantMin, curve.constantMax));
                if (!EditorGUI.EndChangeCheck()) return false;
                result = new ParticleSystem.MinMaxCurve(range.x, range.y);
                return true;
            }
            default:
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField(label, "곡선 사용 중 (프리팹을 열어 편집)");
                }
                return false;
        }
    }

    static bool GradientField(string label, ParticleSystem.MinMaxGradient gradient, out ParticleSystem.MinMaxGradient result)
    {
        result = gradient;
        switch (gradient.mode)
        {
            case ParticleSystemGradientMode.Color:
            {
                EditorGUI.BeginChangeCheck();
                Color color = EditorGUILayout.ColorField(label, gradient.color);
                if (!EditorGUI.EndChangeCheck()) return false;
                result = new ParticleSystem.MinMaxGradient(color);
                return true;
            }
            case ParticleSystemGradientMode.TwoColors:
            {
                EditorGUI.BeginChangeCheck();
                Color min = EditorGUILayout.ColorField(label + " 1", gradient.colorMin);
                Color max = EditorGUILayout.ColorField(label + " 2", gradient.colorMax);
                if (!EditorGUI.EndChangeCheck()) return false;
                result = new ParticleSystem.MinMaxGradient(min, max);
                return true;
            }
            default:
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField(label, "그라디언트 사용 중 (프리팹을 열어 편집)");
                }
                return false;
        }
    }

    // ------------------------------------------------------------------ 동작

    // 프리팹(과 전용 애니메이터 컨트롤러)을 복사해 새 이펙트를 만든다
    void Duplicate(Entry entry)
    {
        SavePending();

        string newPath = AssetDatabase.GenerateUniqueAssetPath(entry.path);
        if (!AssetDatabase.CopyAsset(entry.path, newPath)) return;

        GameObject copy = AssetDatabase.LoadAssetAtPath<GameObject>(newPath);
        Animator animator = copy.GetComponentInChildren<Animator>(true);
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            // 컨트롤러를 같이 쓰면 재생 속도가 원본과 함께 바뀌므로 따로 만든다
            string controllerPath = AssetDatabase.GetAssetPath(animator.runtimeAnimatorController);
            string newControllerPath = AssetDatabase.GenerateUniqueAssetPath(
                System.IO.Path.GetDirectoryName(controllerPath).Replace('\\', '/') + "/" + copy.name + ".controller");
            if (AssetDatabase.CopyAsset(controllerPath, newControllerPath))
            {
                animator.runtimeAnimatorController =
                    AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(newControllerPath);
                PrefabUtility.SavePrefabAsset(copy);
            }
        }

        Refresh();
        Entry created = entries.FirstOrDefault(e => e.path == newPath);
        if (created != null) Select(created);
        EditorGUIUtility.PingObject(copy);
    }

    static void SpawnInGame(GameObject prefab)
    {
        PlayerController player = PlayerController.Instance;
        Vector3 position = player != null ? player.transform.position : Vector3.zero;

        if (prefab.GetComponent<HitSpark>() != null)
        {
            // 불꽃은 Play를 불러야 움직인다: 실제 피격처럼 여러 조각을 뿌린다
            for (int i = 0; i < 10; i++)
            {
                HitSpark spark = Instantiate(prefab, position, Quaternion.identity, RuntimeGroup.Effects)
                    .GetComponent<HitSpark>();
                spark.Play(Color.white, position + Vector3.down);
            }
            return;
        }

        GameObject instance = Instantiate(prefab, position, Quaternion.identity, RuntimeGroup.Effects);
        // 스스로 사라지지 않는 이펙트(기 모으기 등)가 남지 않게 한다
        Destroy(instance, 3f);
    }

    // ------------------------------------------------------------------ 슬롯 배치

    void DrawSlots()
    {
        slotScroll = EditorGUILayout.BeginScrollView(slotScroll);

        FxSpawner spawner = FindAnyObjectByType<FxSpawner>(FindObjectsInactive.Include);
        if (spawner == null)
        {
            EditorGUILayout.HelpBox("열린 씬에 FxSpawner가 없어요. 게임 씬(Main)을 열어 주세요.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.HelpBox("게임의 각 상황에 어떤 이펙트 프리팹을 쓸지 정해요. 바꾸면 씬(" + spawner.gameObject.scene.name
                + ")이 수정되므로 저장해야 해요.", MessageType.None);
            if (DrawAllFields(spawner)) needsRefresh = true;
        }

        TouchInputController touch = FindAnyObjectByType<TouchInputController>(FindObjectsInactive.Include);
        if (touch != null)
        {
            Section("게임 시작");
            var serialized = new SerializedObject(touch);
            SerializedProperty startEffect = serialized.FindProperty("startEffectPrefab");
            if (startEffect != null)
            {
                TitledAssetField.Layout(startEffect, new GUIContent("시작 이펙트", "타이틀에서 플레이어를 탭했을 때"));
                if (serialized.ApplyModifiedProperties()) needsRefresh = true;
            }
        }

        EditorGUILayout.EndScrollView();
    }

    static bool DrawAllFields(Object target)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.GetIterator();
        bool enterChildren = true;
        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (property.propertyPath == "m_Script") continue;
            TitledAssetField.Layout(property, new GUIContent(property.displayName, property.tooltip));
        }
        return serialized.ApplyModifiedProperties();
    }
}
