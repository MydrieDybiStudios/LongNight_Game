using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Прогресс между делами: номер дела, карма, число раскрытых, чистота репутации (не сдавал ли невиновных)
/// и исходы прошлых дел (для подшивки «Зареченской правды» в Деле №3).
/// </summary>
public static class Progress
{
    public const int DefaultStartKarma = 2;

    public static int CaseIndex { get; private set; }
    public static int Karma { get; private set; }
    public static int Solved { get; private set; }
    public static bool ShowMainMenu { get; private set; } = true;
    public static bool FramedInnocentInPast { get; private set; }
    public static bool NoInnocentsFramed { get { return !FramedInnocentInPast; } }

    static readonly List<int> pastOutcomes = new List<int>();
    public static IReadOnlyList<int> PastOutcomes { get { return pastOutcomes; } }

    static bool started;

    public static event Action Changed;
    public static event Action<int, string> KarmaChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        CaseIndex = 0;
        Karma = DefaultStartKarma;
        Solved = 0;
        ShowMainMenu = true;
        FramedInnocentInPast = false;
        pastOutcomes.Clear();
        started = false;
        Changed = null;
        KarmaChanged = null;
    }

    public static void EnsureStarted(int startKarma)
    {
        if (started) return;
        started = true;
        Karma = startKarma;
        Notify();
    }

    public static void NewGame(int startKarma, bool showMainMenu)
    {
        started = true;
        CaseIndex = 0;
        Karma = startKarma;
        Solved = 0;
        FramedInnocentInPast = false;
        pastOutcomes.Clear();
        ShowMainMenu = showMainMenu;
        Notify();
    }

    public static void Restore(int caseIndex, int karma, int solved, bool framedInnocent = false, List<int> savedOutcomes = null)
    {
        started = true;
        CaseIndex = Mathf.Max(0, caseIndex);
        Karma = karma;
        Solved = Mathf.Max(0, solved);
        FramedInnocentInPast = framedInnocent;
        pastOutcomes.Clear();
        if (savedOutcomes != null) pastOutcomes.AddRange(savedOutcomes);
        ShowMainMenu = false;
        Notify();
    }

    public static void HideMainMenu()
    {
        ShowMainMenu = false;
    }

    public static void ClampCase(int caseCount)
    {
        int clamped = Mathf.Clamp(CaseIndex, 0, Mathf.Max(0, caseCount - 1));
        if (clamped == CaseIndex) return;
        CaseIndex = clamped;
        Notify();
    }

    public static void SetCaseIndex(int index, int caseCount)
    {
        CaseIndex = Mathf.Clamp(index, 0, Mathf.Max(0, caseCount - 1));
        Notify();
    }

    public static void AdvanceCase(int caseCount)
    {
        CaseIndex = Mathf.Min(CaseIndex + 1, Mathf.Max(0, caseCount - 1));
        Notify();
    }

    public static void ApplyVerdict(int karmaDelta, bool solved)
    {
        ApplyVerdict(karmaDelta, solved, solved ? VerdictOutcome.Win : VerdictOutcome.Weak, CaseIndex);
    }

    public static void ApplyVerdict(int karmaDelta, bool solved, VerdictOutcome outcome, int caseIndex)
    {
        Karma += karmaDelta;
        if (solved) Solved++;
        if (outcome == VerdictOutcome.Wrong || outcome == VerdictOutcome.WrongWithConfession)
            FramedInnocentInPast = true;
        while (pastOutcomes.Count <= caseIndex) pastOutcomes.Add((int)VerdictOutcome.Win);
        pastOutcomes[caseIndex] = (int)outcome;
        Notify();
        if (karmaDelta != 0 && KarmaChanged != null) KarmaChanged(karmaDelta, "Вердикт");
    }

    /// <summary>Изменить карму напрямую (например, штраф за отказ от «Директивы сверху»).</summary>
    public static void AdjustKarma(int delta, string reason = null)
    {
        if (delta == 0) return;
        Karma += delta;
        Notify();
        if (KarmaChanged != null) KarmaChanged(delta, reason ?? "");
    }

    public static bool TrySpendKarma(int cost, string reason = "Запрос в архив")
    {
        if (cost < 0 || Karma < cost) return false;
        if (cost == 0) return true;
        Karma -= cost;
        Notify();
        if (KarmaChanged != null) KarmaChanged(-cost, reason ?? "");
        return true;
    }

    static void Notify()
    {
        if (Changed != null) Changed();
    }
}
