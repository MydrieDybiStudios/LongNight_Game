using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class InterrogationSave
{
    public string id;
    public int stress;
    public bool broke;
    public bool refusedSilence;
    public bool falseConfession;
}

/// <summary>Снимок прогресса: общий (номер дела, карма, репутация, архив газет) и состояние текущего дела.</summary>
[Serializable]
public class SaveData
{
    public int version = 1;
    public int caseIndex;
    public int karma;
    public int solved;
    public bool framedInnocentInPast;
    public List<int> pastOutcomes = new List<int>();

    public int confidence = 100;
    public bool introPlayed;
    public bool directiveHandled;
    public bool directiveRefused;
    public bool oldNewspapersInspected;
    public List<string> facts = new List<string>();
    public List<string> contradictions = new List<string>();
    public List<string> confessions = new List<string>();
    public List<string> archive = new List<string>();
    public List<string> called = new List<string>();
    public List<InterrogationSave> interrogations = new List<InterrogationSave>();
}

/// <summary>Сохранение в JSON-файл в папке данных игры. Одна ячейка, автосохранение.</summary>
public static class SaveSystem
{
    /// <summary>Сохранение, которое надо применить, когда сцена дела загрузится («Продолжить»).</summary>
    public static SaveData Pending;

    static string FilePath { get { return Path.Combine(Application.persistentDataPath, "save.json"); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        Pending = null;
    }

    public static bool HasSave { get { return File.Exists(FilePath) && Load() != null; } }

    public static SaveData Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            return data != null && data.version == 1 ? data : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static void Write(SaveData data)
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
        }
        catch (Exception)
        {
        }
    }

    public static void Delete()
    {
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        catch (Exception)
        {
        }
    }

    [Serializable]
    class ExternalCaseHeader
    {
        public string caseId;
        public string caseTitle;
        public int caseIndex = -1;
    }

    /// <summary>
    /// Опционально загружает внешние JSON-конфиги дел из StreamingAssets/Cases/ поверх или в дополнение к базовым.
    /// Если папка или JSON-файлы отсутствуют - штатно использует встроенные ScriptableObject дела.
    /// </summary>
    public static void ApplyExternalCaseOverrides(List<CaseData> baseCases)
    {
        if (baseCases == null) return;
        string casesDir = Path.Combine(Application.streamingAssetsPath, "Cases");
        if (!Directory.Exists(casesDir)) return;

        string[] files;
        try
        {
            files = Directory.GetFiles(casesDir, "*.json", SearchOption.TopDirectoryOnly);
        }
        catch (Exception)
        {
            return;
        }
        if (files == null || files.Length == 0) return;
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        var prefabsByModelId = new Dictionary<string, GameObject>();
        var suspectPrefabsById = new Dictionary<string, GameObject>();
        var suspectSpritesById = new Dictionary<string, Sprite[]>();
        foreach (var c in baseCases)
        {
            if (c == null) continue;
            foreach (var ev in c.Evidence)
            {
                if (ev != null && !string.IsNullOrEmpty(ev.modelId) && ev.modelPrefab != null && !prefabsByModelId.ContainsKey(ev.modelId))
                    prefabsByModelId[ev.modelId] = ev.modelPrefab;
            }
            foreach (var sus in c.Suspects)
            {
                if (sus == null || string.IsNullOrEmpty(sus.id)) continue;
                if (sus.modelPrefab != null && !suspectPrefabsById.ContainsKey(sus.id))
                    suspectPrefabsById[sus.id] = sus.modelPrefab;
                if (!suspectSpritesById.ContainsKey(sus.id))
                    suspectSpritesById[sus.id] = new[] { sus.idleSprite, sus.blinkSprite, sus.worrySprite };
            }
        }

        foreach (var path in files)
        {
            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) continue;

                var header = JsonUtility.FromJson<ExternalCaseHeader>(json);
                string fileKey = Path.GetFileNameWithoutExtension(path);
                int matchIndex = FindMatchingCaseIndex(baseCases, header, fileKey);

                CaseData target;
                if (matchIndex >= 0 && baseCases[matchIndex] != null)
                {
                    target = UnityEngine.Object.Instantiate(baseCases[matchIndex]);
                    target.name = baseCases[matchIndex].name;
                    target.ApplyJsonOverride(json);
                    baseCases[matchIndex] = target;
                }
                else
                {
                    target = ScriptableObject.CreateInstance<CaseData>();
                    target.name = header != null && !string.IsNullOrEmpty(header.caseId) ? header.caseId : fileKey;
                    target.ApplyJsonOverride(json);
                    if (target.scenarioVersion < 6) target.scenarioVersion = 7;
                    baseCases.Add(target);
                }

                RestoreVisualLinksFromPool(target, prefabsByModelId, suspectPrefabsById, suspectSpritesById);
            }
            catch (Exception)
            {
            }
        }
    }

    static int FindMatchingCaseIndex(List<CaseData> baseCases, ExternalCaseHeader header, string fileKey)
    {
        string targetId = header != null && !string.IsNullOrEmpty(header.caseId) ? header.caseId : fileKey;
        if (!string.IsNullOrEmpty(targetId))
        {
            for (int i = 0; i < baseCases.Count; i++)
            {
                if (baseCases[i] != null && string.Equals(baseCases[i].name, targetId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        if (header != null && header.caseIndex >= 0 && header.caseIndex < baseCases.Count)
            return header.caseIndex;
        if (header != null && !string.IsNullOrEmpty(header.caseTitle))
        {
            for (int i = 0; i < baseCases.Count; i++)
            {
                if (baseCases[i] != null && string.Equals(baseCases[i].caseTitle, header.caseTitle, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        return -1;
    }

    static void RestoreVisualLinksFromPool(
        CaseData target,
        Dictionary<string, GameObject> prefabsByModelId,
        Dictionary<string, GameObject> suspectPrefabsById,
        Dictionary<string, Sprite[]> suspectSpritesById)
    {
        if (target == null) return;
        foreach (var ev in target.Evidence)
        {
            if (ev == null || ev.modelPrefab != null || string.IsNullOrEmpty(ev.modelId)) continue;
            GameObject prefab;
            if (prefabsByModelId.TryGetValue(ev.modelId, out prefab))
                ev.modelPrefab = prefab;
        }
        foreach (var sus in target.Suspects)
        {
            if (sus == null || string.IsNullOrEmpty(sus.id)) continue;
            GameObject mp;
            if (sus.modelPrefab == null && suspectPrefabsById.TryGetValue(sus.id, out mp))
                sus.modelPrefab = mp;
            Sprite[] sp;
            if (suspectSpritesById.TryGetValue(sus.id, out sp) && sp != null && sp.Length == 3)
            {
                if (sus.idleSprite == null) sus.idleSprite = sp[0];
                if (sus.blinkSprite == null) sus.blinkSprite = sp[1];
                if (sus.worrySprite == null) sus.worrySprite = sp[2];
            }
        }
    }
}
