using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Меню Detective → Validate Cases: проверяет все ассеты дел и пишет итог в консоль.</summary>
public static class CaseValidatorMenu
{
    [MenuItem("Detective/Validate Cases")]
    public static void ValidateAll()
    {
        var cases = new List<CaseData>();
        foreach (var guid in AssetDatabase.FindAssets("t:CaseData"))
            cases.Add(AssetDatabase.LoadAssetAtPath<CaseData>(AssetDatabase.GUIDToAssetPath(guid)));
        ValidateAndLog(cases);
    }

    /// <summary>Проверить дела и вывести ошибки (красным), предупреждения (жёлтым) и общий итог. Возвращает число ошибок.</summary>
    public static int ValidateAndLog(IReadOnlyList<CaseData> cases)
    {
        int errors = 0, warnings = 0;
        foreach (var c in cases)
        {
            var report = CaseValidator.Validate(c);
            string name = c != null ? c.name : "<пусто>";
            foreach (var e in report.errors) Debug.LogError("[Detective] " + name + ": " + e, c);
            foreach (var w in report.warnings) Debug.LogWarning("[Detective] " + name + ": " + w, c);
            errors += report.errors.Count;
            warnings += report.warnings.Count;
        }
        string summary = "[Detective] Проверка дел: " + cases.Count + " дел, ошибок " + errors + ", предупреждений " + warnings + ".";
        if (errors > 0) Debug.LogError(summary);
        else Debug.Log(summary);
        return errors;
    }
}
