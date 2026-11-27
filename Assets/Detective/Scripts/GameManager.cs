using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum VerdictOutcome { Win, Weak, NoProof, Wrong, WrongWithConfession, AcquittedInnocent, AcquittedGuilty }

/// <summary>Что следователь кладёт в обвинение: кого, зачем, чем доказано и тип печати.</summary>
public class Accusation
{
    public string suspectId;
    public string motiveId;
    public string proofId;
    public bool acquit;
}

public class InterrogationRecord
{
    public int stress;
    public bool broke;
    public bool refusedSilence;
    public bool falseConfession;
}

/// <summary>
/// Модель текущего дела: факты, несостыковки, допросы, архив, звонки, директива сверху,
/// сквозная нить через 3 дела, вердикт и переход к следующему делу.
/// </summary>
public class GameManager : MonoBehaviour
{
    public const string ConfessionPrefix = "conf:";

    public static GameManager Instance { get; private set; }

    [Tooltip("Общие настройки: баланс, реплики, обучение. Пусто - значения по умолчанию")]
    [SerializeField] GameConfig config;
    [Tooltip("Список дел по порядку. Если пуст или устарел - подставляются актуальные данные из DemoCaseFactory / StreamingAssets.")]
    [SerializeField] List<CaseData> cases = new List<CaseData>();

    public event Action<FactData> FactAdded;
    public event Action<ContradictionData> ContradictionFound;
    public event Action<int> LinkFailed;
    public event Action ConfidenceExhausted;
    public event Action<bool> DirectiveResolved;

    CaseData caseData;
    readonly List<string> knownFacts = new List<string>();
    readonly List<string> foundContradictions = new List<string>();
    readonly List<string> confessions = new List<string>();
    readonly Dictionary<string, InterrogationRecord> interrogations = new Dictionary<string, InterrogationRecord>();
    readonly HashSet<string> archiveOpened = new HashSet<string>();
    readonly HashSet<string> calledContacts = new HashSet<string>();
    bool introPlayed;
    bool directiveHandled;
    bool directiveRefused;
    bool oldNewspapersInspected;
    bool isVerdictEvaluated;
    VerdictOutcome lastVerdictOutcome;
    int lastVerdictKarmaDelta;
    bool restored;
    int confidence;

    public GameConfig Config { get { return config; } }
    public CaseData Case { get { return caseData; } }
    public IReadOnlyList<CaseData> Cases { get { return cases; } }
    public IReadOnlyList<string> KnownFacts { get { return knownFacts; } }
    public IReadOnlyList<string> FoundContradictions { get { return foundContradictions; } }
    public int CaseNumber { get { return Progress.CaseIndex + 1; } }
    public int CaseCount { get { return cases.Count; } }
    public bool IsLastCase { get { return Progress.CaseIndex >= cases.Count - 1; } }
    public bool Restored { get { return restored; } }
    public bool IntroPlayed { get { return introPlayed; } }
    public bool DirectiveHandled { get { return directiveHandled; } }
    public bool DirectiveRefused { get { return directiveRefused; } }
    public bool OldNewspapersInspected { get { return oldNewspapersInspected; } }
    public bool IsVerdictEvaluated { get { return isVerdictEvaluated; } }
    public bool ShouldTriggerDirective { get { return caseData != null && caseData.directive != null && caseData.directive.enabled && !directiveHandled; } }
    public bool HasSecretConspiracy { get { return caseData != null && !string.IsNullOrEmpty(caseData.secretConspiracyFactId) && HasFact(caseData.secretConspiracyFactId); } }

    public int Confidence { get { return confidence; } }
    public bool CanLink { get { return confidence > 0; } }

    public void SetCases(IEnumerable<CaseData> newCases)
    {
        cases.Clear();
        if (newCases != null)
        {
            foreach (var c in newCases)
                if (c != null) cases.Add(c);
        }
    }

    void Awake()
    {
        Instance = this;
        isVerdictEvaluated = false;
        if (config == null) config = GameConfig.CreateDefault();
        EnsureUpToDateCases();
        SaveSystem.ApplyExternalCaseOverrides(cases);
        Progress.EnsureStarted(config.startKarma);
        Progress.ClampCase(cases.Count);
        caseData = cases[Progress.CaseIndex];
        confidence = config.startConfidence;
        ApplyPendingSave();
    }

    void EnsureUpToDateCases()
    {
        if (cases == null || cases.Count == 0)
        {
            cases = DemoCaseFactory.CreateAll();
            return;
        }
        bool hasOutdatedOrMissing = false;
        for (int i = 0; i < cases.Count; i++)
        {
            if (cases[i] == null || cases[i].scenarioVersion < 6 || string.IsNullOrEmpty(cases[i].caseTitle))
            {
                hasOutdatedOrMissing = true;
                break;
            }
        }
        if (!hasOutdatedOrMissing) return;

        var prefabsByModelId = new Dictionary<string, GameObject>();
        var suspectPrefabsById = new Dictionary<string, GameObject>();
        var suspectSpritesById = new Dictionary<string, Sprite[]>();
        foreach (var oldCase in cases)
        {
            if (oldCase == null) continue;
            foreach (var ev in oldCase.Evidence)
            {
                if (!string.IsNullOrEmpty(ev.modelId) && ev.modelPrefab != null && !prefabsByModelId.ContainsKey(ev.modelId))
                    prefabsByModelId[ev.modelId] = ev.modelPrefab;
            }
            foreach (var sus in oldCase.Suspects)
            {
                if (sus == null || string.IsNullOrEmpty(sus.id)) continue;
                if (sus.modelPrefab != null && !suspectPrefabsById.ContainsKey(sus.id))
                    suspectPrefabsById[sus.id] = sus.modelPrefab;
                if (!suspectSpritesById.ContainsKey(sus.id))
                    suspectSpritesById[sus.id] = new[] { sus.idleSprite, sus.blinkSprite, sus.worrySprite };
            }
        }
        var fresh = DemoCaseFactory.CreateAll();
        var freshByName = new Dictionary<string, CaseData>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in fresh)
        {
            if (c != null && !string.IsNullOrEmpty(c.name) && !freshByName.ContainsKey(c.name))
                freshByName[c.name] = c;
            foreach (var ev in c.Evidence)
            {
                GameObject p;
                if (!string.IsNullOrEmpty(ev.modelId) && prefabsByModelId.TryGetValue(ev.modelId, out p))
                    ev.modelPrefab = p;
            }
            foreach (var sus in c.Suspects)
            {
                if (sus == null || string.IsNullOrEmpty(sus.id)) continue;
                GameObject sp;
                if (suspectPrefabsById.TryGetValue(sus.id, out sp))
                    sus.modelPrefab = sp;
                Sprite[] sprites;
                if (suspectSpritesById.TryGetValue(sus.id, out sprites) && sprites != null && sprites.Length == 3)
                {
                    if (sus.idleSprite == null) sus.idleSprite = sprites[0];
                    if (sus.blinkSprite == null) sus.blinkSprite = sprites[1];
                    if (sus.worrySprite == null) sus.worrySprite = sprites[2];
                }
            }
        }

        for (int i = 0; i < cases.Count; i++)
        {
            var cur = cases[i];
            if (cur != null && cur.scenarioVersion >= 6 && !string.IsNullOrEmpty(cur.caseTitle))
                continue;

            CaseData replacement = null;
            if (cur != null && !string.IsNullOrEmpty(cur.name))
                freshByName.TryGetValue(cur.name, out replacement);
            if (replacement == null && i < fresh.Count)
                replacement = fresh[i];
            if (replacement != null)
                cases[i] = replacement;
        }
    }

    public void Save()
    {
        var d = new SaveData
        {
            caseIndex = Progress.CaseIndex,
            karma = Progress.Karma,
            solved = Progress.Solved,
            framedInnocentInPast = Progress.FramedInnocentInPast,
            pastOutcomes = new List<int>(Progress.PastOutcomes),
            confidence = confidence,
            introPlayed = introPlayed,
            directiveHandled = directiveHandled,
            directiveRefused = directiveRefused,
            oldNewspapersInspected = oldNewspapersInspected,
            facts = new List<string>(knownFacts),
            contradictions = new List<string>(foundContradictions),
            confessions = new List<string>(confessions),
            archive = new List<string>(archiveOpened),
            called = new List<string>(calledContacts)
        };
        foreach (var kv in interrogations)
            d.interrogations.Add(new InterrogationSave
            {
                id = kv.Key,
                stress = kv.Value.stress,
                broke = kv.Value.broke,
                refusedSilence = kv.Value.refusedSilence,
                falseConfession = kv.Value.falseConfession
            });
        SaveSystem.Write(d);
    }

    public void ContinueFromSave()
    {
        var d = SaveSystem.Load();
        if (d == null) return;
        int index = Mathf.Clamp(d.caseIndex, 0, cases.Count - 1);
        ScreenFader.Transition(cases[index].caseTitle, () =>
        {
            Progress.Restore(index, d.karma, d.solved, d.framedInnocentInPast, d.pastOutcomes);
            SaveSystem.Pending = d;
            Reload();
        });
    }

    void ApplyPendingSave()
    {
        var d = SaveSystem.Pending;
        SaveSystem.Pending = null;
        if (d == null || d.caseIndex != Progress.CaseIndex) return;
        restored = true;
        confidence = Mathf.Clamp(d.confidence, 0, config.startConfidence);
        introPlayed = d.introPlayed;
        directiveHandled = d.directiveHandled;
        directiveRefused = d.directiveRefused;
        oldNewspapersInspected = d.oldNewspapersInspected;
        foreach (var id in d.facts) if (caseData.GetFact(id) != null && !knownFacts.Contains(id)) knownFacts.Add(id);
        foreach (var id in d.contradictions) if (caseData.GetContradiction(id) != null && !foundContradictions.Contains(id)) foundContradictions.Add(id);
        foreach (var id in d.confessions) if (caseData.GetSuspect(id) != null && !confessions.Contains(id)) confessions.Add(id);
        foreach (var id in d.archive) archiveOpened.Add(id);
        foreach (var id in d.called) calledContacts.Add(id);
        foreach (var r in d.interrogations)
            if (caseData.GetSuspect(r.id) != null)
                interrogations[r.id] = new InterrogationRecord
                {
                    stress = r.stress,
                    broke = r.broke,
                    refusedSilence = r.refusedSilence,
                    falseConfession = r.falseConfession
                };
    }

    public void MarkIntroPlayed()
    {
        if (introPlayed) return;
        introPlayed = true;
        Save();
    }

    public void ResolveDirective(bool refused)
    {
        if (directiveHandled) return;
        directiveHandled = true;
        directiveRefused = refused;
        if (refused && caseData.directive != null)
        {
            if (caseData.directive.refuseKarmaPenalty != 0)
                Progress.AdjustKarma(-caseData.directive.refuseKarmaPenalty, "Отказ от директивы");
            if (!string.IsNullOrEmpty(caseData.directive.refuseUnlockFactId))
                AddFact(caseData.directive.refuseUnlockFactId);
        }
        Save();
        if (DirectiveResolved != null) DirectiveResolved(refused);
    }

    /// <summary>Осмотр подшивки прошлых газет в Деле №3. Если игрок не сдал невиновных ранее - открывается фамилия диспетчера Ковалёва.</summary>
    public bool InspectOldNewspapers()
    {
        oldNewspapersInspected = true;
        bool unlocked = false;
        if (Progress.NoInnocentsFramed && !string.IsNullOrEmpty(caseData.oldNewspaperFactId))
            unlocked = AddFact(caseData.oldNewspaperFactId);
        else
            Save();
        return unlocked;
    }

    public bool WasCalled(string contactId) { return calledContacts.Contains(contactId); }

    public void MarkCalled(string contactId)
    {
        if (calledContacts.Add(contactId)) Save();
    }

    public bool HasFact(string id) { return knownFacts.Contains(id); }

    public bool AddFact(string id)
    {
        if (string.IsNullOrEmpty(id) || knownFacts.Contains(id)) return false;
        var fact = caseData.GetFact(id);
        if (fact == null) return false;
        knownFacts.Add(id);
        Save();
        if (FactAdded != null) FactAdded(fact);
        return true;
    }

    public ContradictionData TryLink(string a, string b)
    {
        var rule = caseData.FindContradiction(a, b);
        if (rule != null && foundContradictions.Contains(rule.id))
            return rule;
        if (!CanLink) return null;
        if (rule == null)
        {
            confidence = Mathf.Max(0, confidence - config.confidencePenalty);
            Save();
            if (LinkFailed != null) LinkFailed(confidence);
            if (confidence == 0 && ConfidenceExhausted != null) ConfidenceExhausted();
            return null;
        }
        foundContradictions.Add(rule.id);
        Save();
        if (ContradictionFound != null) ContradictionFound(rule);
        return rule;
    }

    public void GetEvidenceProgress(out int foundClues, out int totalClues, out int inspectedItems, out int totalItems)
    {
        foundClues = 0;
        totalClues = 0;
        inspectedItems = 0;
        totalItems = 0;
        if (caseData == null || caseData.Evidence == null) return;
        totalItems = caseData.Evidence.Count;
        foreach (var ev in caseData.Evidence)
        {
            if (ev == null || ev.hotspots == null) continue;
            int itemFound = 0;
            int itemTotal = ev.hotspots.Count;
            foreach (var h in ev.hotspots)
            {
                if (h == null) continue;
                totalClues++;
                if (HasFact(h.factId))
                {
                    foundClues++;
                    itemFound++;
                }
            }
            if (itemTotal > 0 && itemFound >= itemTotal)
                inspectedItems++;
        }
    }

    public bool HasKeyClueForInterrogation()
    {
        if (foundContradictions.Count > 0) return true;
        int foundClues, totalClues, inspectedItems, totalItems;
        GetEvidenceProgress(out foundClues, out totalClues, out inspectedItems, out totalItems);
        return foundClues > 0;
    }

    public List<string> Proofs()
    {
        var list = new List<string>(foundContradictions);
        foreach (var id in confessions) list.Add(ConfessionPrefix + id);
        return list;
    }

    public string LabelFor(string id)
    {
        if (id.StartsWith(ConfessionPrefix))
        {
            var s = caseData.GetSuspect(id.Substring(ConfessionPrefix.Length));
            return "Признание: " + (s != null ? s.displayName : "?") + " подписал(а) показания на допросе.";
        }
        var f = caseData.GetFact(id);
        if (f != null) return f.text;
        var c = caseData.GetContradiction(id);
        return c != null ? c.text : id;
    }

    public InterrogationSession ActiveInterrogation { get; private set; }

    public InterrogationRecord GetInterrogation(string suspectId)
    {
        InterrogationRecord r;
        return interrogations.TryGetValue(suspectId, out r) ? r : null;
    }

    public InterrogationSession BeginInterrogation(string suspectId)
    {
        var suspect = caseData.GetSuspect(suspectId);
        if (suspect == null || ActiveInterrogation != null || GetInterrogation(suspectId) != null) return null;
        ActiveInterrogation = new InterrogationSession(suspect);
        Record(ActiveInterrogation);
        return ActiveInterrogation;
    }

    public PresentOutcome Present(string id)
    {
        if (ActiveInterrogation == null) return null;
        string trapId = caseData != null ? caseData.secretTrapContradictionId : null;
        var outcome = ActiveInterrogation.Present(id, trapId);
        if (outcome != null && !outcome.blockedBySilence) Record(ActiveInterrogation);
        return outcome;
    }

    public PresentOutcome SlamDesk()
    {
        if (ActiveInterrogation == null) return null;
        var outcome = ActiveInterrogation.SlamDesk();
        if (outcome != null) Record(ActiveInterrogation);
        return outcome;
    }

    public void RevealFacts(PresentOutcome outcome)
    {
        if (outcome == null) return;
        foreach (var id in outcome.revealedFacts) AddFact(id);
    }

    public void EndInterrogation()
    {
        if (ActiveInterrogation == null) return;
        Record(ActiveInterrogation);
        ActiveInterrogation = null;
    }

    void Record(InterrogationSession session)
    {
        var suspect = session.Suspect;
        interrogations[suspect.id] = new InterrogationRecord
        {
            stress = session.Stress,
            broke = session.Broke,
            refusedSilence = session.RefusedToTestify,
            falseConfession = session.FalseSelfIncrimination
        };
        if (session.Confessed && !confessions.Contains(suspect.id)) confessions.Add(suspect.id);
        Save();
    }

    public bool IsArchiveOpened(string entryId) { return archiveOpened.Contains(entryId); }

    public bool ArchiveFreeInTutorial
    {
        get { return config.firstArchiveFreeInTutorial && Progress.CaseIndex == config.tutorialCaseIndex && archiveOpened.Count == 0; }
    }

    public int ArchiveCost(ArchiveEntryData entry)
    {
        return ArchiveFreeInTutorial ? 0 : entry.cost;
    }

    public bool AnyArchiveOpened { get { return archiveOpened.Count > 0; } }

    public bool OpenArchive(ArchiveEntryData entry)
    {
        if (archiveOpened.Contains(entry.id)) return true;
        if (!Progress.TrySpendKarma(ArchiveCost(entry), "Запрос в архив")) return false;
        archiveOpened.Add(entry.id);
        if (!AddFact(entry.unlockFactId)) Save();
        return true;
    }

    public bool MotiveOk(string id) { return caseData != null && caseData.IsAcceptedMotive(id); }

    public bool ProofOk(string id)
    {
        return id != null && caseData != null && (caseData.IsAcceptedProof(id) || id == ConfessionPrefix + caseData.guiltySuspectId);
    }

    public VerdictOutcome Evaluate(Accusation a, out int karmaDelta)
    {
        if (isVerdictEvaluated)
        {
            karmaDelta = lastVerdictKarmaDelta;
            return lastVerdictOutcome;
        }
        string suspectId = a.suspectId, proofId = a.proofId;
        bool rightSuspect = suspectId == caseData.guiltySuspectId;
        bool proofOk = ProofOk(proofId);
        VerdictOutcome outcome;
        if (a.acquit)
        {
            if (!rightSuspect)
            {
                outcome = VerdictOutcome.AcquittedInnocent;
                karmaDelta = Mathf.Max(1, caseData.karmaWin);
            }
            else
            {
                outcome = VerdictOutcome.AcquittedGuilty;
                karmaDelta = caseData.karmaLose;
            }
        }
        else if (rightSuspect && proofOk && MotiveOk(a.motiveId))
        {
            outcome = VerdictOutcome.Win;
            karmaDelta = caseData.karmaWin;
        }
        else if (rightSuspect && proofOk)
        {
            outcome = VerdictOutcome.Weak;
            karmaDelta = caseData.karmaWeak;
        }
        else if (rightSuspect)
        {
            outcome = VerdictOutcome.NoProof;
            karmaDelta = caseData.karmaNoProof;
        }
        else if (proofId == ConfessionPrefix + suspectId || HasFalseConfession(suspectId))
        {
            outcome = VerdictOutcome.WrongWithConfession;
            karmaDelta = caseData.karmaLose - 1;
        }
        else
        {
            outcome = VerdictOutcome.Wrong;
            karmaDelta = caseData.karmaLose;
        }
        isVerdictEvaluated = true;
        lastVerdictOutcome = outcome;
        lastVerdictKarmaDelta = karmaDelta;
        bool solved = outcome == VerdictOutcome.Win || outcome == VerdictOutcome.AcquittedInnocent;
        Progress.ApplyVerdict(karmaDelta, solved, outcome, Progress.CaseIndex);
        GameSettings.MarkCaseCompleted(Progress.CaseIndex, outcome);

        if (IsLastCase) SaveSystem.Delete();
        else
        {
            SaveSystem.Write(new SaveData
            {
                caseIndex = Progress.CaseIndex + 1,
                karma = Progress.Karma,
                solved = Progress.Solved,
                framedInnocentInPast = Progress.FramedInnocentInPast,
                pastOutcomes = new List<int>(Progress.PastOutcomes)
            });
        }
        return outcome;
    }

    bool HasFalseConfession(string suspectId)
    {
        var rec = GetInterrogation(suspectId);
        return rec != null && rec.falseConfession;
    }

    public void StartCaseByIndex(int index)
    {
        isVerdictEvaluated = false;
        int clamped = Mathf.Clamp(index, 0, Mathf.Max(0, cases.Count - 1));
        int startKarma = config != null ? config.startKarma : Progress.DefaultStartKarma;
        string caption = cases.Count > 0 ? cases[clamped].caseTitle : "Долгая Ночь";
        ScreenFader.Transition(caption, () =>
        {
            SaveSystem.Delete();
            Progress.NewGame(startKarma, false);
            Progress.SetCaseIndex(clamped, cases.Count);
            Reload();
        });
    }

    public void NextCase()
    {
        isVerdictEvaluated = false;
        int next = Mathf.Min(Progress.CaseIndex + 1, cases.Count - 1);
        ScreenFader.Transition(cases[next].caseTitle, () =>
        {
            Progress.AdvanceCase(cases.Count);
            Reload();
        });
    }

    public void RestartGame(bool toMainMenu = true)
    {
        isVerdictEvaluated = false;
        string caption = toMainMenu ? "Долгая Ночь" : cases[0].caseTitle;
        int startKarma = config.startKarma;
        ScreenFader.Transition(caption, () =>
        {
            if (!toMainMenu) SaveSystem.Delete();
            Progress.NewGame(startKarma, toMainMenu);
            Reload();
        });
    }

    static void Reload()
    {
        CursorManager.SetHover(false);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
