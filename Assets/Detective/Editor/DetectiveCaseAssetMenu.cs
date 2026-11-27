using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Создание и синхронизация ассетов CaseData в Assets/Detective/Cases.
/// Меню:
/// • Detective → Create Case Assets (создаёт недостающие ассеты)
/// • Detective → Sync Case Assets (Update Existing) (обновляет тексты, факты, директивы и газеты 3 дел, сохраняя назначенные 3D-префабы)
/// </summary>
public static class DetectiveCaseAssetMenu
{
    const string Dir = "Assets/Detective/Cases";

    [MenuItem("Detective/Create Case Assets")]
    public static void CreateAssets()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Detective")) AssetDatabase.CreateFolder("Assets", "Detective");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Detective", "Cases");

        int created = 0;
        foreach (var data in DemoCaseFactory.CreateAll())
        {
            string path = Dir + "/" + data.name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<CaseData>(path) != null)
            {
                Debug.Log("[Detective] Ассет уже существует, не перезаписываю: " + path);
                continue;
            }
            AssetDatabase.CreateAsset(data, path);
            created++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Detective] Создано ассетов дел: " + created + " (" + Dir + ")");
    }

    [MenuItem("Detective/Sync Case Assets (Update Existing)")]
    public static void SyncAssets()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Detective")) AssetDatabase.CreateFolder("Assets", "Detective");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Detective", "Cases");

        var fresh = DemoCaseFactory.CreateAll();
        int updated = 0;

        foreach (var src in fresh)
        {
            string path = Dir + "/" + src.name + ".asset";
            var dst = AssetDatabase.LoadAssetAtPath<CaseData>(path);
            if (dst == null)
            {
                AssetDatabase.CreateAsset(src, path);
                updated++;
                continue;
            }

            // Сохраняем пользовательские 3D-префабы улик (если назначены вручную или сборщиком)
            var savedByEvId = new Dictionary<string, GameObject>();
            var savedByModelId = new Dictionary<string, GameObject>();
            foreach (var ev in dst.Evidence)
            {
                if (ev.modelPrefab == null) continue;
                if (!string.IsNullOrEmpty(ev.id) && !savedByEvId.ContainsKey(ev.id)) savedByEvId[ev.id] = ev.modelPrefab;
                if (!string.IsNullOrEmpty(ev.modelId) && !savedByModelId.ContainsKey(ev.modelId)) savedByModelId[ev.modelId] = ev.modelPrefab;
            }

            EditorUtility.CopySerialized(src, dst);
            dst.name = src.name;
            foreach (var ev in dst.Evidence)
            {
                GameObject p;
                if (savedByEvId.TryGetValue(ev.id, out p) || savedByModelId.TryGetValue(ev.modelId, out p))
                    ev.modelPrefab = p;
            }
            EditorUtility.SetDirty(dst);
            Object.DestroyImmediate(src);
            updated++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[Detective] Синхронизировано ассетов дел: " + updated);
    }
}
