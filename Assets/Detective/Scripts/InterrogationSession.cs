using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Запись протокола допроса. Тексты пунктов (что предъявили) интерфейс берёт по id из данных дела.</summary>
public class ProtocolEntry
{
    public enum Kind { Statement, Question, Slam, FalseConfession, Refusal, Knockout, Break, Silence }

    public Kind kind;
    /// <summary>Что предъявили (только для Question).</summary>
    public string presentedId;
    /// <summary>Ответ подозреваемого: показания, ответ на вопрос, отказ или слова при срыве.</summary>
    public string answer;
    public int stressDelta;
}

/// <summary>Реакция подозреваемого на удар кулаком по столу.</summary>
public enum SlamOutcomeKind
{
    None,
    PanicFalseConfession,
    RefusedSilence,
    PsychologicalKnockout
}

/// <summary>Итог предъявления улики или удара по столу.</summary>
public class PresentOutcome
{
    public string presentedId;
    public string answer;
    public int stressDelta;
    public readonly List<string> revealedFacts = new List<string>();
    public bool broke;
    public bool confession;
    public bool silenced;
    public bool blockedBySilence;
    public bool brokeSilence;
    public SlamOutcomeKind slamKind;
    public bool falseConfession;
    public bool patronExposed;
}

/// <summary>
/// Модель одного допроса: стресс, лимит вопросов, 1 удар по столу за допрос, уход в молчанку и три сценария срыва.
/// </summary>
public class InterrogationSession
{
    public const int MaxStress = 100;
    public const int SlamStressMin = 10;
    public const int SlamStressMax = 12;

    readonly HashSet<string> presented = new HashSet<string>();
    readonly List<ProtocolEntry> protocol = new List<ProtocolEntry>();

    public SuspectData Suspect { get; private set; }
    public int Stress { get; private set; }
    public int QuestionsLeft { get; private set; }
    /// <summary>Больше ничего предъявить нельзя: срыв или кончились вопросы.</summary>
    public bool Finished { get; private set; }
    public bool Broke { get; private set; }
    public bool Confessed { get { return Broke && (Suspect.confessesOnBreak || FalseSelfIncrimination); } }
    public bool SlamUsed { get; private set; }
    public bool KeyEvidencePresented { get; private set; }
    public bool RefusedToTestify { get; private set; }
    public bool FalseSelfIncrimination { get; private set; }
    public IReadOnlyList<ProtocolEntry> Protocol { get { return protocol; } }

    /// <summary>Стресс, вопросы, статус молчанки или протокол изменились.</summary>
    public event Action Changed;

    public InterrogationSession(SuspectData suspect)
    {
        if (suspect == null) throw new ArgumentNullException("suspect");
        Suspect = suspect;
        Stress = Mathf.Clamp(suspect.baseStress, 0, MaxStress);
        QuestionsLeft = Mathf.Max(1, suspect.patience);
        protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.Statement, answer = suspect.statement });
    }

    public bool WasPresented(string id) { return presented.Contains(id); }

    public bool CanPresent(string id)
    {
        return !Finished && !string.IsNullOrEmpty(id) && !presented.Contains(id);
    }

    public bool IsIroncladTrap(string id, string secretTrapId = null)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (!string.IsNullOrEmpty(secretTrapId) && id == secretTrapId) return true;
        return Suspect != null && Suspect.IsKeyEvidence(id);
    }

    /// <summary>
    /// Предъявить факт, несостыковку или признание.
    /// Если подозреваемый ушёл в молчанку, слабые/средние вопросы не повышают стресс - пробить может только железная улика.
    /// </summary>
    public PresentOutcome Present(string id, string secretTrapId = null)
    {
        if (!CanPresent(id)) return null;

        bool isKey = IsIroncladTrap(id, secretTrapId);
        if (RefusedToTestify && !isKey)
        {
            return new PresentOutcome
            {
                presentedId = id,
                blockedBySilence = true,
                stressDelta = 0,
                answer = "Бесполезно, он закрылся. Нужны прямые улики."
            };
        }

        presented.Add(id);
        bool piercedSilence = RefusedToTestify && isKey;
        if (piercedSilence) RefusedToTestify = false;
        if (isKey) KeyEvidencePresented = true;

        var reaction = Suspect.reactions.Find(r => r.presentedId == id);
        var outcome = new PresentOutcome
        {
            presentedId = id,
            stressDelta = reaction != null ? reaction.stressDelta : Suspect.irrelevantStressDelta,
            answer = reaction != null ? reaction.response : Suspect.defaultResponse,
            brokeSilence = piercedSilence
        };
        if (reaction != null && !string.IsNullOrEmpty(reaction.unlockFactId))
            outcome.revealedFacts.Add(reaction.unlockFactId);

        Stress = Mathf.Clamp(Stress + outcome.stressDelta, 0, MaxStress);
        QuestionsLeft--;
        protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.Question, presentedId = id, answer = outcome.answer, stressDelta = outcome.stressDelta });

        if (Stress >= MaxStress)
        {
            Broke = true;
            Finished = true;
            outcome.broke = true;
            outcome.confession = Suspect.confessesOnBreak;
            if (Suspect.confessesOnBreak && Suspect.slamProfile == SuspectSlamProfile.TimidInnocent)
            {
                FalseSelfIncrimination = true;
                outcome.falseConfession = true;
            }
            if (!string.IsNullOrEmpty(Suspect.breakFactId)) outcome.revealedFacts.Add(Suspect.breakFactId);
            protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.Break, answer = Suspect.breakResponse });
        }
        else if (QuestionsLeft <= 0)
        {
            Finished = true;
            outcome.silenced = true;
            protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.Silence });
        }

        if (Changed != null) Changed();
        return outcome;
    }

    /// <summary>
    /// Удар кулаком по столу (ровно 1 раз за допрос, без траты вопросов).
    /// Добавляет +10..12% стресса; если стресс достигает 100%, ломает подозреваемого, иначе пугает/закрывает его.
    /// </summary>
    public PresentOutcome SlamDesk()
    {
        if (Finished || SlamUsed) return null;
        SlamUsed = true;

        int rawDelta = UnityEngine.Random.Range(SlamStressMin, SlamStressMax + 1);
        int delta = Mathf.Min(rawDelta, MaxStress - Stress);
        Stress = Mathf.Clamp(Stress + delta, 0, MaxStress);

        if (Stress >= MaxStress)
        {
            Broke = true;
            Finished = true;
            RefusedToTestify = false;

            if (KeyEvidencePresented)
            {
                string knockout = !string.IsNullOrEmpty(Suspect.slamKnockoutLine)
                    ? Suspect.slamKnockoutLine
                    : Suspect.breakResponse;

                var ko = new PresentOutcome
                {
                    slamKind = SlamOutcomeKind.PsychologicalKnockout,
                    stressDelta = delta,
                    broke = true,
                    confession = Suspect.confessesOnBreak,
                    patronExposed = !string.IsNullOrEmpty(Suspect.slamKnockoutFactId),
                    answer = knockout
                };
                if (!string.IsNullOrEmpty(Suspect.slamKnockoutFactId))
                    ko.revealedFacts.Add(Suspect.slamKnockoutFactId);
                if (!string.IsNullOrEmpty(Suspect.breakFactId) && !ko.revealedFacts.Contains(Suspect.breakFactId))
                    ko.revealedFacts.Add(Suspect.breakFactId);

                protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.Knockout, stressDelta = delta, answer = knockout });
                if (Changed != null) Changed();
                return ko;
            }

            if (Suspect.slamProfile == SuspectSlamProfile.TimidInnocent)
            {
                FalseSelfIncrimination = true;
                string panicLine = !string.IsNullOrEmpty(Suspect.slamPanicConfessionLine)
                    ? Suspect.slamPanicConfessionLine
                    : "- Хватит... Да, это я сделал, пишите... Я всё подпишу.";

                var panic = new PresentOutcome
                {
                    slamKind = SlamOutcomeKind.PanicFalseConfession,
                    stressDelta = delta,
                    broke = true,
                    confession = true,
                    falseConfession = true,
                    answer = panicLine
                };
                if (!string.IsNullOrEmpty(Suspect.breakFactId))
                    panic.revealedFacts.Add(Suspect.breakFactId);

                protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.FalseConfession, stressDelta = delta, answer = panicLine });
                if (Changed != null) Changed();
                return panic;
            }

            var brk = new PresentOutcome
            {
                slamKind = SlamOutcomeKind.None,
                stressDelta = delta,
                broke = true,
                confession = Suspect.confessesOnBreak,
                answer = Suspect.breakResponse
            };
            if (!string.IsNullOrEmpty(Suspect.breakFactId))
                brk.revealedFacts.Add(Suspect.breakFactId);
            protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.Break, stressDelta = delta, answer = Suspect.breakResponse });
            if (Changed != null) Changed();
            return brk;
        }

        // Стресс ниже 100%: хитрый/виновный без улик уходит в молчанку; остальные вздрагивают, но допрос продолжается
        if (!KeyEvidencePresented && Suspect.slamProfile == SuspectSlamProfile.CunningOrGuilty)
        {
            RefusedToTestify = true;
            string silenceLine = !string.IsNullOrEmpty(Suspect.slamSilenceLine)
                ? Suspect.slamSilenceLine
                : "- Отказываюсь отвечать на вопросы в таком тоне. Пишите протокол, я больше ни слова не скажу.";

            var refusal = new PresentOutcome
            {
                slamKind = SlamOutcomeKind.RefusedSilence,
                stressDelta = delta,
                answer = silenceLine
            };

            protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.Refusal, stressDelta = delta, answer = silenceLine });
            if (Changed != null) Changed();
            return refusal;
        }

        string pushLine = Suspect.slamProfile == SuspectSlamProfile.TimidInnocent
            ? "- Ой!.. Не стучите так, я и так всё рассказываю..."
            : "- Хватит орать... Дайте сообразить, при чём здесь я.";

        var slamOutcome = new PresentOutcome
        {
            slamKind = SlamOutcomeKind.None,
            stressDelta = delta,
            answer = pushLine
        };
        protocol.Add(new ProtocolEntry { kind = ProtocolEntry.Kind.Slam, stressDelta = delta, answer = pushLine });
        if (Changed != null) Changed();
        return slamOutcome;
    }
}
