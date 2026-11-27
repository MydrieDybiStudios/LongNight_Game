using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Что должен сделать игрок, чтобы шаг обучения засчитался.</summary>
public enum TutorialGoal
{
    CloseCaseFolder,     // прочитать дело и закрыть папку (вступительный монолог прозвучал)
    InspectAllEvidence,  // найти все метки на всех уликах
    CallAllContacts,     // обзвонить всех
    OpenArchive,         // поднять хотя бы одно дело из архива (шаг пропускается, если архива нет)
    VisitBoard,          // заглянуть на доску (или найти несостыковку)
    InterrogateAll,      // допросить всех и закончить допрос
    Verdict              // последний шаг: не засчитывается, висит до вердикта
}

/// <summary>Что подсвечивать на шаге обучения: предмет на столе или кнопку экрана.</summary>
public enum TutorialTarget { None, CaseFolder, PendingEvidence, Phone, ArchiveCabinet, BoardScreen, InterrogationScreen }

[Serializable]
public class TutorialStepData
{
    public TutorialGoal goal;
    [Tooltip("Текст подсказки. {done} и {total} заменяются на счётчик шага (улики, звонки, допросы)")]
    [TextArea(2, 5)] public string text;
    public TutorialTarget highlight;
    [Tooltip("Дополнительно подсветить кнопку экрана (например, «Архив»)")]
    public bool alsoNavButton;
}

/// <summary>
/// Общие настройки игры, не привязанные к конкретному делу: баланс, реплики следователя, скорость интерфейса, обучение.
/// Ассет - Assets/Detective/Config/GameConfig.asset; без него используются значения по умолчанию (<see cref="CreateDefault"/>).
/// </summary>
[CreateAssetMenu(menuName = "Detective/Game Config", fileName = "GameConfig")]
public class GameConfig : ScriptableObject
{
    [Header("Карма")]
    public int startKarma = Progress.DefaultStartKarma;

    [Header("Доска")]
    [Range(1, 100)] public int startConfidence = 100;
    [Tooltip("Сколько процентов уверенности снимает неудачная попытка связать факты")]
    [Range(1, 100)] public int confidencePenalty = 25;

    [Header("Реплики следователя")]
    [Tooltip("Начало реплики, когда на доске найдена несостыковка; дальше идёт её текст")]
    public string contradictionPrefix = "Стоп. Не сходится. ";
    [TextArea(2, 4)] public string confidenceExhaustedLine =
        "Хватит. Я хватаюсь за всё подряд и сам запутался в своих версиях. Новых связей не будет - работаю с тем, что уже есть.";
    [Tooltip("Заголовок всплывающего окна при новом факте")]
    public string newFactToast = "Новый факт:";

    [Header("Интерфейс и единый шрифт")]
    [Tooltip("Единый TMP_FontAsset для всего текста игры (как на кнопках). Пусто - берётся с кнопок или Courier New SDF.")]
    public TMP_FontAsset uiFont;
    [Tooltip("Скорость печати текста в окне диалога, символов в секунду")]
    [Range(5, 200)] public float typingCharsPerSecond = 40f;
    [Tooltip("Сколько секунд висит всплывающее окно («Новый факт» и т. п.)")]
    [Range(1, 15)] public float toastSeconds = 4.5f;

    [Header("Обучение")]
    [Tooltip("Номер учебного дела в списке дел (с нуля); -1 - без обучения")]
    public int tutorialCaseIndex = 0;
    [Tooltip("В учебном деле первый запрос в архив бесплатный")]
    public bool firstArchiveFreeInTutorial = true;
    public List<TutorialStepData> tutorialSteps = new List<TutorialStepData>();

    public static GameConfig CreateDefault()
    {
        var c = CreateInstance<GameConfig>();
        c.name = "GameConfig (default)";
        c.tutorialSteps = DefaultTutorialSteps();
        return c;
    }

    public static List<TutorialStepData> DefaultTutorialSteps()
    {
        return new List<TutorialStepData>
        {
            Step(TutorialGoal.CloseCaseFolder, "Прочитайте дело в папке, затем закройте её - кнопкой «Закрыть» или ПКМ.", TutorialTarget.CaseFolder),
            Step(TutorialGoal.InspectAllEvidence, "Осмотрите все улики на столе ({done} из {total}). Ищите жёлтые метки и кликайте по ним. " +
                 "Некоторые видны только под лупой или УФ-лампой, а улику иногда нужно повернуть зажатой ЛКМ.", TutorialTarget.PendingEvidence),
            Step(TutorialGoal.CallAllContacts, "Обзвоните всех по телефону ({done} из {total}). Каждый звонок - новый факт в блокноте.", TutorialTarget.Phone),
            Step(TutorialGoal.OpenArchive, "Загляните в «Архив» - шкафы у стены. В старых похожих делах бывает зацепка, которой нет в материалах. " +
                 "Обычно запрос стоит кармы (её дают за раскрытые дела), но в учебном деле первый - бесплатно.", TutorialTarget.ArchiveCabinet, true),
            Step(TutorialGoal.VisitBoard, "Откройте «Доску» и поищите факты, которые противоречат друг другу. Выберите две карточки - " +
                 "но не гадайте наугад: каждая ошибка снижает уверенность.", TutorialTarget.BoardScreen),
            Step(TutorialGoal.InterrogateAll, "Допросите всех подозреваемых ({done} из {total}). Предъявляйте факты и несостыковки, следите за стрессом: " +
                 "сорвавшийся подпишет что угодно, даже невиновный.", TutorialTarget.InterrogationScreen),
            Step(TutorialGoal.Verdict, "Решите, кто виновен, нажмите на папку с делом на рабочем столе и выберите приговор. Обвинению нужны мотив (зачем) " +
                 "и доказательство (несостыковка или признание). Без мотива суд вернёт дело.", TutorialTarget.CaseFolder)
        };
    }

    static TutorialStepData Step(TutorialGoal goal, string text, TutorialTarget highlight, bool alsoNav = false)
    {
        return new TutorialStepData { goal = goal, text = text, highlight = highlight, alsoNavButton = alsoNav };
    }
}
