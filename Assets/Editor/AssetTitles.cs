using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 에셋의 한국어 제목. 툴에서는 파일 이름 대신 이 제목으로 보여 주고 고른다.
/// - 탄환·탄막 패턴·적·등장 패턴·플레이 루프: 에셋에 적은 이름(displayName)
/// - 이펙트·프리팹·애니메이션: 파일의 .meta(userData)에 적어 둔 제목. 없으면 파일 이름.
/// </summary>
[InitializeOnLoad]
public static class AssetTitles
{
    const string Prefix = "title=";

    static readonly Dictionary<string, string> importedTitles = new Dictionary<string, string>();

    static AssetTitles()
    {
        EditorApplication.projectChanged += importedTitles.Clear;
    }

    public static string Get(Object asset)
    {
        if (asset == null) return "없음";
        string title = OwnTitle(asset);
        return string.IsNullOrWhiteSpace(title) ? asset.name : title;
    }

    static string OwnTitle(Object asset)
    {
        switch (asset)
        {
            case BulletDefinition bullet: return bullet.displayName;
            case BulletPattern pattern: return pattern.displayName;
            case EnemyDefinition enemy: return enemy.displayName;
            case EnemyWave wave: return wave.displayName;
            case PlayLoop loop: return loop.displayName;
            case EnemyFormation formation: return formation.displayName;
        }

        string path = AssetDatabase.GetAssetPath(asset);
        if (string.IsNullOrEmpty(path)) return null;
        if (importedTitles.TryGetValue(path, out string title)) return title;

        AssetImporter importer = AssetImporter.GetAtPath(path);
        if (importer != null)
        {
            foreach (string line in importer.userData.Split('\n'))
            {
                if (line.StartsWith(Prefix, StringComparison.Ordinal)) title = line.Substring(Prefix.Length);
            }
        }
        importedTitles[path] = title;
        return title;
    }

    public static void Set(Object asset, string title)
    {
        title = title.Trim();
        if (asset is BulletDefinition || asset is BulletPattern || asset is EnemyDefinition || asset is EnemyWave || asset is PlayLoop || asset is EnemyFormation)
        {
            if (title.Length == 0) return;
            var serialized = new SerializedObject(asset);
            serialized.FindProperty("displayName").stringValue = title;
            serialized.ApplyModifiedProperties();
            return;
        }

        string path = AssetDatabase.GetAssetPath(asset);
        AssetImporter importer = AssetImporter.GetAtPath(path);
        if (importer == null) return;

        var lines = new List<string>(importer.userData.Split('\n'));
        lines.RemoveAll(l => l.Length == 0 || l.StartsWith(Prefix, StringComparison.Ordinal)); // 다른 정보는 남긴다
        if (title.Length > 0) lines.Add(Prefix + title);
        importer.userData = string.Join("\n", lines);
        EditorUtility.SetDirty(importer);
        AssetDatabase.WriteImportSettingsIfDirty(path);
        importedTitles[path] = title;
    }

    /// <summary>고를 때 알아보기 쉽게 보여 줄 그림. 없으면 null.</summary>
    public static Sprite Icon(Object asset)
    {
        switch (asset)
        {
            case BulletDefinition bullet:
                return bullet.sprite;
            case BulletPattern pattern:
                foreach (var volley in pattern.volleys)
                {
                    if (volley.bullet != null) return volley.bullet.sprite;
                }
                return null;
            case EnemyDefinition enemy:
                return enemy.prefab != null ? Icon(enemy.prefab) : null;
            case EnemyWave wave:
                foreach (EnemyWave.Group group in wave.groups)
                {
                    if (group.enemy != null) return Icon(group.enemy);
                }
                return null;
            case AnimationClip clip:
                foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                    if (keys.Length > 0 && keys[keys.Length / 2].value is Sprite sprite) return sprite;
                }
                return null;
            case Component component:
                return Icon(component.gameObject);
            case GameObject prefab:
                var renderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
                return renderer != null ? renderer.sprite : null;
        }
        return null;
    }

    public static void DrawIcon(Rect rect, Sprite sprite)
    {
        if (sprite == null || Event.current.type != EventType.Repaint) return;
        Rect tr = sprite.textureRect;
        Texture2D texture = sprite.texture;
        float scale = Mathf.Min(rect.width / tr.width, rect.height / tr.height);
        var size = new Vector2(tr.width * scale, tr.height * scale);
        var area = new Rect(rect.center - size * 0.5f, size);
        GUI.DrawTextureWithTexCoords(area, texture,
            new Rect(tr.x / texture.width, tr.y / texture.height, tr.width / texture.width, tr.height / texture.height));
    }
}
