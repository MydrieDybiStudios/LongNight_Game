using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class FactData
{
    public string id;
    [TextArea] public string text;
}

/// <summary>Чем нужно смотреть на улику, чтобы заметить зацепку.</summary>
public enum InspectTool { None, Magnifier, UV }

[Serializable]
public class HotspotData
{
    public Vector3 localPosition;
    public string label;
    public string factId;
    [Tooltip("None - метка видна сразу; Magnifier/UV - проявляется только под лупой или УФ-фонарём")]
    public InspectTool tool;
}

[Serializable]
public class EvidenceData
{
    public string id;
    public string displayName;
    [TextArea] public string description;
    [Tooltip("Полный текст машинописной расшифровки документа/осмотра по клавише Пробел / Tab")]
    [TextArea(4, 14)] public string transcript;
    [Tooltip("Ключ модели: по нему сборщик сцены создаёт префаб Prefabs/Evidence/<modelId> и подставляет его ниже")]
    public string modelId;
    [Tooltip("Префаб 3D-модели улики. Ставится на стол уменьшенной копией и в сцену осмотра; координаты меток - в его локальных осях")]
    public GameObject modelPrefab;
    public List<HotspotData> hotspots = new List<HotspotData>();
}

[Serializable]
public class ReactionData
{
    [Tooltip("id факта, несостыковки или признания, которое предъявляют")]
    public string presentedId;
    [TextArea] public string response;
    public string unlockFactId;
    [Tooltip("Изменение шкалы стресса")]
    public int stressDelta;
}

/// <summary>Характер подозреваемого при грубом давлении («Удар по столу» без предъявленных улик).</summary>
public enum SuspectSlamProfile
{
    TimidInnocent,
    CunningOrGuilty
}

[Serializable]
public class SuspectData
{
    public string id;
    public string displayName;
    public string role;
    [TextArea] public string about;
    [TextArea] public string statement;
    public string statementFactId;
    [TextArea] public string defaultResponse;
    public List<ReactionData> reactions = new List<ReactionData>();

    [Header("Допрос")]
    [Tooltip("Опциональный префаб 3D-модели подозреваемого (если пусто, берётся слот в InterrogationScreen или силуэт)")]
    public GameObject modelPrefab;
    [Tooltip("2D-спрайт спокойного состояния (idle, открытые глаза)")]
    public Sprite idleSprite;
    [Tooltip("2D-спрайт моргания (blink, закрытые/прикрытые глаза)")]
    public Sprite blinkSprite;
    [Tooltip("2D-спрайт стресса (worry, напряжённое лицо)")]
    public Sprite worrySprite;
    public Color clothColor = new Color(0.4f, 0.4f, 0.45f);
    [Range(0, 100)] public int baseStress = 20;
    [Tooltip("Сколько раз можно что-то предъявить за допрос")]
    public int patience = 4;
    [Tooltip("Стресс за предъявление факта без особой реакции")]
    public int irrelevantStressDelta = -5;
    [TextArea] public string breakResponse;
    public string breakFactId;
    [Tooltip("Срыв даёт признание, которое можно использовать в вердикте (у невиновных оно ложное)")]
    public bool confessesOnBreak = true;

    [Header("Реакция на давление")]
    [Tooltip("TimidInnocent - пугливый непричастный; CunningOrGuilty - уходит в отказ без улик")]
    public SuspectSlamProfile slamProfile = SuspectSlamProfile.CunningOrGuilty;
    [Tooltip("Ключевые улики и несостыковки, пробивающие отказ от показаний")]
    public List<string> keyEvidenceIds = new List<string>();
    [Tooltip("Признание пугливого фигуранта при давлении без улик")]
    [TextArea(2, 5)] public string slamPanicConfessionLine;
    [Tooltip("Уход в молчанку при давлении без улик")]
    [TextArea(2, 5)] public string slamSilenceLine;
    [Tooltip("Слом сопротивления после ключевой улики")]
    [TextArea(2, 6)] public string slamKnockoutLine;
    [Tooltip("Факт о покровителе, открываемый при сломе защиты")]
    public string slamKnockoutFactId;

    public bool IsKeyEvidence(string presentedId)
    {
        if (string.IsNullOrEmpty(presentedId)) return false;
        if (keyEvidenceIds != null && keyEvidenceIds.Count > 0)
            return keyEvidenceIds.Contains(presentedId);
        if (slamProfile != SuspectSlamProfile.CunningOrGuilty) return false;
        var reaction = reactions.Find(r => r.presentedId == presentedId);
        return reaction != null && reaction.stressDelta >= 40;
    }
}

[Serializable]
public class ContactData
{
    public string id;
    public string displayName;
    [TextArea] public string dialogue;
    public string factId;
}

[Serializable]
public class ContradictionData
{
    public string id;
    public string factA;
    public string factB;
    [TextArea] public string text;
}

[Serializable]
public class ArchiveEntryData
{
    public string id;
    public string title;
    public int cost = 1;
    [TextArea] public string text;
    public string unlockFactId;
}

/// <summary>Выпуск городской газеты наутро после вердикта: первые 1.5 сек видна честная версия, затем цензор ГлавЛита зачёркивает её партийной.</summary>
[Serializable]
public class NewspaperIssue
{
    [Tooltip("Честный заголовок по итогам расследования (виден 1.5 сек до цензуры)")]
    public string honestHeadline;
    [Tooltip("Честная заметка до правки ГлавЛита")]
    [TextArea(3, 10)] public string honestArticle;

    [Tooltip("Итоговый заголовок после правки красным карандашом цензора")]
    public string headline;
    [Tooltip("Партийный рапорт после правки")]
    [TextArea(3, 10)] public string article;
    [Tooltip("Колонка «Коротко»: мелкая заметка, в которой остаётся реальный исход и нить к следующему делу")]
    [TextArea(2, 6)] public string brief;
}

/// <summary>Входящий звонок «Директива сверху» с требованием закрыть дело на удобного фигуранта.</summary>
[Serializable]
public class DirectiveCallData
{
    public bool enabled;
    public string callerName;
    public string callerTitle;
    [TextArea(3, 8)] public string openingLine;
    public string complyOption;
    [TextArea(2, 6)] public string complyResponse;
    public string refuseOption;
    [TextArea(2, 6)] public string refuseResponse;
    public int refuseKarmaPenalty = 1;
    [Tooltip("Факт, открывающий жёсткую ветку допроса при отказе от директивы")]
    public string refuseUnlockFactId;
}

[CreateAssetMenu(menuName = "Detective/Case Data", fileName = "CaseData")]
public class CaseData : ScriptableObject
{
    [HideInInspector] public int scenarioVersion = 2;

    public string caseTitle;
    [Header("Машинописная вводная дела")]
    public string caseDate;
    public string caseLocation;
    [TextArea(4, 12)] public string typewriterSummary;

    [TextArea(4, 14)] public string briefing;
    [Tooltip("Мысль следователя в окне диалога при открытии дела")]
    [TextArea(2, 6)] public string introMonologue;
    [SerializeField] List<FactData> facts = new List<FactData>();
    [SerializeField] List<EvidenceData> evidence = new List<EvidenceData>();
    [SerializeField] List<SuspectData> suspects = new List<SuspectData>();
    [SerializeField] List<ContactData> contacts = new List<ContactData>();
    [SerializeField] List<ContradictionData> contradictions = new List<ContradictionData>();
    [SerializeField] List<ArchiveEntryData> archive = new List<ArchiveEntryData>();

    [Header("Директива сверху (входящий звонок)")]
    public DirectiveCallData directive = new DirectiveCallData();

    [Header("Сквозной сюжет (Дело №3)")]
    [Tooltip("Факт из колонки «Коротко» старых газет (доступен, если в прошлых делах не сдали невиновного)")]
    public string oldNewspaperFactId;
    [Tooltip("Секретная несостыковка на доске, соединяющая старую заметку с новой уликой")]
    public string secretTrapContradictionId;
    [Tooltip("Факт разоблачения всей схемы Автобазы №2, открываемый секретным вопросом-ловушкой")]
    public string secretConspiracyFactId;

    [Header("Вердикт: обвинение держится на мотиве и доказательстве")]
    public string guiltySuspectId;
    [Tooltip("Несостыковки, которые считаются доказательством. Признание виновного принимается всегда.")]
    [SerializeField] List<string> acceptedProofIds = new List<string>();
    [Tooltip("Факты и несостыковки, которые суд примет как мотив виновного")]
    [SerializeField] List<string> acceptedMotiveIds = new List<string>();
    [TextArea] public string winText;
    [Tooltip("Виновный и доказательство верны, но мотив не доказан - дело вернули на доследование")]
    [TextArea] public string weakText;
    [TextArea] public string noProofText;
    [TextArea] public string loseText;

    [Header("Газета наутро")]
    [Tooltip("Строка под шапкой: день недели, дата, номер выпуска, цена")]
    public string newsDate;
    public NewspaperIssue newsWin = new NewspaperIssue();
    public NewspaperIssue newsWeak = new NewspaperIssue();
    public NewspaperIssue newsNoProof = new NewspaperIssue();
    [Tooltip("Осуждён невиновный - и по ошибке, и по выбитому признанию")]
    public NewspaperIssue newsWrong = new NewspaperIssue();

    [Header("Карма")]
    public int karmaWin = 2;
    public int karmaWeak = 0;
    public int karmaNoProof = -1;
    public int karmaLose = -2;

    public IReadOnlyList<FactData> Facts { get { return facts; } }
    public IReadOnlyList<EvidenceData> Evidence { get { return evidence; } }
    public IReadOnlyList<SuspectData> Suspects { get { return suspects; } }
    public IReadOnlyList<ContactData> Contacts { get { return contacts; } }
    public IReadOnlyList<ContradictionData> Contradictions { get { return contradictions; } }
    public IReadOnlyList<ArchiveEntryData> Archive { get { return archive; } }
    public IReadOnlyList<string> AcceptedProofIds { get { return acceptedProofIds; } }
    public IReadOnlyList<string> AcceptedMotiveIds { get { return acceptedMotiveIds; } }

    public void AddFactData(FactData item) { if (item != null) facts.Add(item); }
    public void AddEvidenceData(EvidenceData item) { if (item != null) evidence.Add(item); }
    public void AddSuspectData(SuspectData item) { if (item != null) suspects.Add(item); }
    public void AddContactData(ContactData item) { if (item != null) contacts.Add(item); }
    public void AddContradictionData(ContradictionData item) { if (item != null) contradictions.Add(item); }
    public void AddArchiveEntryData(ArchiveEntryData item) { if (item != null) archive.Add(item); }
    public void AddAcceptedProofId(string id) { if (!string.IsNullOrEmpty(id)) acceptedProofIds.Add(id); }
    public void AddAcceptedProofIds(IEnumerable<string> ids) { if (ids != null) acceptedProofIds.AddRange(ids); }
    public void AddAcceptedMotiveId(string id) { if (!string.IsNullOrEmpty(id)) acceptedMotiveIds.Add(id); }
    public void AddAcceptedMotiveIds(IEnumerable<string> ids) { if (ids != null) acceptedMotiveIds.AddRange(ids); }

    public bool IsAcceptedProof(string id) { return !string.IsNullOrEmpty(id) && acceptedProofIds.Contains(id); }
    public bool IsAcceptedMotive(string id) { return !string.IsNullOrEmpty(id) && acceptedMotiveIds.Contains(id); }
    public int IndexOfArchiveEntry(ArchiveEntryData entry) { return entry != null ? archive.IndexOf(entry) : -1; }

    /// <summary>Накладывает внешний JSON поверх данных дела, сохраняя ссылки на 3D-префабы улик и 2D-спрайты.</summary>
    public void ApplyJsonOverride(string json)
    {
        if (string.IsNullOrEmpty(json)) return;

        var savedEvById = new Dictionary<string, GameObject>();
        var savedEvByModelId = new Dictionary<string, GameObject>();
        if (evidence != null)
        {
            foreach (var ev in evidence)
            {
                if (ev == null || ev.modelPrefab == null) continue;
                if (!string.IsNullOrEmpty(ev.id) && !savedEvById.ContainsKey(ev.id)) savedEvById[ev.id] = ev.modelPrefab;
                if (!string.IsNullOrEmpty(ev.modelId) && !savedEvByModelId.ContainsKey(ev.modelId)) savedEvByModelId[ev.modelId] = ev.modelPrefab;
            }
        }

        var savedSusModels = new Dictionary<string, GameObject>();
        var savedSusSprites = new Dictionary<string, Sprite[]>();
        if (suspects != null)
        {
            foreach (var sus in suspects)
            {
                if (sus == null || string.IsNullOrEmpty(sus.id)) continue;
                if (sus.modelPrefab != null && !savedSusModels.ContainsKey(sus.id)) savedSusModels[sus.id] = sus.modelPrefab;
                if (!savedSusSprites.ContainsKey(sus.id))
                    savedSusSprites[sus.id] = new[] { sus.idleSprite, sus.blinkSprite, sus.worrySprite };
            }
        }

        JsonUtility.FromJsonOverwrite(json, this);

        if (facts == null) facts = new List<FactData>();
        if (evidence == null) evidence = new List<EvidenceData>();
        if (suspects == null) suspects = new List<SuspectData>();
        if (contacts == null) contacts = new List<ContactData>();
        if (contradictions == null) contradictions = new List<ContradictionData>();
        if (archive == null) archive = new List<ArchiveEntryData>();
        if (acceptedProofIds == null) acceptedProofIds = new List<string>();
        if (acceptedMotiveIds == null) acceptedMotiveIds = new List<string>();

        foreach (var ev in evidence)
        {
            if (ev == null || ev.modelPrefab != null) continue;
            GameObject p;
            if ((!string.IsNullOrEmpty(ev.id) && savedEvById.TryGetValue(ev.id, out p)) ||
                (!string.IsNullOrEmpty(ev.modelId) && savedEvByModelId.TryGetValue(ev.modelId, out p)))
                ev.modelPrefab = p;
        }
        foreach (var sus in suspects)
        {
            if (sus == null || string.IsNullOrEmpty(sus.id)) continue;
            GameObject mp;
            if (sus.modelPrefab == null && savedSusModels.TryGetValue(sus.id, out mp))
                sus.modelPrefab = mp;
            Sprite[] sp;
            if (savedSusSprites.TryGetValue(sus.id, out sp) && sp != null && sp.Length == 3)
            {
                if (sus.idleSprite == null) sus.idleSprite = sp[0];
                if (sus.blinkSprite == null) sus.blinkSprite = sp[1];
                if (sus.worrySprite == null) sus.worrySprite = sp[2];
            }
        }
    }

    public FactData GetFact(string id) { return facts.Find(f => f.id == id); }
    public EvidenceData GetEvidence(string id) { return evidence.Find(e => e.id == id); }
    public SuspectData GetSuspect(string id) { return suspects.Find(s => s.id == id); }
    public ContradictionData GetContradiction(string id) { return contradictions.Find(c => c.id == id); }

    public ContradictionData FindContradiction(string a, string b)
    {
        return contradictions.Find(c => (c.factA == a && c.factB == b) || (c.factA == b && c.factB == a));
    }
}
