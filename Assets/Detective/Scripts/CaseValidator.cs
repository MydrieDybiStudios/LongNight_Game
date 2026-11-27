using System.Collections.Generic;

/// <summary>
/// Проверка данных дела без запуска игры: уникальность id, целостность ссылок, достижимость фактов,
/// наличие решения (виновный, мотив, доказательство), модели улик и тексты.
/// </summary>
public static class CaseValidator
{
    public class Report
    {
        public readonly List<string> errors = new List<string>();
        public readonly List<string> warnings = new List<string>();
        public bool Ok { get { return errors.Count == 0; } }
    }

    public static Report Validate(CaseData c)
    {
        var r = new Report();
        if (c == null)
        {
            r.errors.Add("дело не задано (пустой элемент в списке дел)");
            return r;
        }

        var ids = new HashSet<string>();
        foreach (var f in c.Facts) Unique(r, ids, f.id, "факт");
        foreach (var x in c.Contradictions) Unique(r, ids, x.id, "несостыковка");
        var other = new HashSet<string>();
        foreach (var e in c.Evidence) Unique(r, other, e.id, "улика");
        foreach (var s in c.Suspects) Unique(r, other, s.id, "подозреваемый");
        foreach (var ct in c.Contacts) Unique(r, other, ct.id, "контакт");
        foreach (var a in c.Archive) Unique(r, other, a.id, "архив");

        var reachable = new HashSet<string>();
        foreach (var e in c.Evidence)
        {
            if (e.hotspots.Count == 0) r.warnings.Add("у улики «" + e.id + "» нет меток");
            if (e.modelPrefab == null) r.warnings.Add("у улики «" + e.id + "» нет modelPrefab (Detective → Build Scene подставит по modelId «" + e.modelId + "»)");
            foreach (var h in e.hotspots) FactRef(r, c, h.factId, "метка улики «" + e.id + "»", reachable, true);
        }
        foreach (var ct in c.Contacts) FactRef(r, c, ct.factId, "звонок «" + ct.id + "»", reachable, true);
        foreach (var a in c.Archive)
        {
            FactRef(r, c, a.unlockFactId, "архив «" + a.id + "»", reachable, true);
            if (a.cost < 0) r.errors.Add("архив «" + a.id + "»: отрицательная цена");
        }
        if (c.directive != null && c.directive.enabled && !string.IsNullOrEmpty(c.directive.refuseUnlockFactId))
        {
            FactRef(r, c, c.directive.refuseUnlockFactId, "директива сверху", reachable, false);
        }
        if (!string.IsNullOrEmpty(c.oldNewspaperFactId))
        {
            FactRef(r, c, c.oldNewspaperFactId, "подшивка старых газет", reachable, false);
        }

        foreach (var s in c.Suspects)
        {
            FactRef(r, c, s.statementFactId, "показания «" + s.id + "»", reachable, false);
            FactRef(r, c, s.breakFactId, "срыв «" + s.id + "»", reachable, false);
            FactRef(r, c, s.slamKnockoutFactId, "нокаут на допросе «" + s.id + "»", reachable, false);
            if (s.keyEvidenceIds != null)
            {
                foreach (var kid in s.keyEvidenceIds)
                {
                    if (!IsFact(c, kid) && c.GetContradiction(kid) == null)
                        r.errors.Add("ключевая улика нокаута у «" + s.id + "» ссылается на неизвестный id «" + kid + "»");
                }
            }
            if (s.patience <= 0) r.errors.Add("подозреваемый «" + s.id + "»: терпение должно быть больше нуля");
            foreach (var re in s.reactions)
            {
                if (!IsFact(c, re.presentedId) && c.GetContradiction(re.presentedId) == null)
                    r.errors.Add("реакция «" + s.id + "» на неизвестный id «" + re.presentedId + "»");
                FactRef(r, c, re.unlockFactId, "реакция «" + s.id + "» на «" + re.presentedId + "»", reachable, false);
            }
        }

        foreach (var x in c.Contradictions)
        {
            if (!IsFact(c, x.factA) || !IsFact(c, x.factB))
                r.errors.Add("несостыковка «" + x.id + "» ссылается на неизвестный факт");
            else if (!reachable.Contains(x.factA) || !reachable.Contains(x.factB))
                r.warnings.Add("несостыковку «" + x.id + "» нельзя найти: один из её фактов игроку недоступен");
            else
                reachable.Add(x.id);
        }
        if (!string.IsNullOrEmpty(c.secretTrapContradictionId) && c.GetContradiction(c.secretTrapContradictionId) == null)
            r.errors.Add("секретная несостыковка «" + c.secretTrapContradictionId + "» не найдена");
        if (!string.IsNullOrEmpty(c.secretConspiracyFactId))
            FactRef(r, c, c.secretConspiracyFactId, "секретный вопрос-ловушка", reachable, false);

        foreach (var f in c.Facts)
            if (!reachable.Contains(f.id)) r.warnings.Add("факт «" + f.id + "» нельзя получить: ни улика, ни звонок, ни допрос, ни архив его не дают");

        var guilty = c.GetSuspect(c.guiltySuspectId);
        if (guilty == null) r.errors.Add("виновный «" + c.guiltySuspectId + "» не найден среди подозреваемых");
        bool proofReachable = guilty != null && guilty.confessesOnBreak;
        foreach (var id in c.AcceptedProofIds)
        {
            if (c.GetContradiction(id) == null) r.errors.Add("доказательство «" + id + "» - не несостыковка");
            else if (reachable.Contains(id)) proofReachable = true;
        }
        if (!proofReachable) r.errors.Add("доказательство получить невозможно: нет достижимой несостыковки и признания виновного");
        if (c.AcceptedMotiveIds.Count == 0) r.errors.Add("не задан ни один мотив - верный вердикт невозможен");
        bool motiveReachable = false;
        foreach (var id in c.AcceptedMotiveIds)
        {
            if (!IsFact(c, id) && c.GetContradiction(id) == null) r.errors.Add("мотив «" + id + "» - неизвестный id");
            else if (reachable.Contains(id)) motiveReachable = true;
        }
        if (c.AcceptedMotiveIds.Count > 0 && !motiveReachable) r.errors.Add("ни один из мотивов игроку недоступен");

        Text(r, c.caseTitle, "название дела");
        Text(r, c.briefing, "описание дела");
        Text(r, c.winText, "итог «раскрыто»");
        Text(r, c.weakText, "итог «на доследование»");
        Text(r, c.noProofText, "итог «развалилось»");
        Text(r, c.loseText, "итог «ошибка»");
        Issue(r, c.newsWin, "газета «раскрыто»");
        Issue(r, c.newsWeak, "газета «на доследование»");
        Issue(r, c.newsNoProof, "газета «развалилось»");
        Issue(r, c.newsWrong, "газета «ошибка»");
        if (string.IsNullOrEmpty(c.newsDate)) r.warnings.Add("не задана дата выпуска газеты");
        return r;
    }

    static void Unique(Report r, HashSet<string> ids, string id, string kind)
    {
        if (string.IsNullOrEmpty(id)) r.errors.Add(kind + " без id");
        else if (!ids.Add(id)) r.errors.Add("повторяется id «" + id + "» (" + kind + ")");
    }

    static bool IsFact(CaseData c, string id)
    {
        return !string.IsNullOrEmpty(id) && c.GetFact(id) != null;
    }

    static void FactRef(Report r, CaseData c, string id, string where, HashSet<string> reachable, bool required)
    {
        if (string.IsNullOrEmpty(id))
        {
            if (required) r.errors.Add(where + ": не указан факт");
            return;
        }
        if (!IsFact(c, id)) r.errors.Add(where + ": неизвестный факт «" + id + "»");
        else reachable.Add(id);
    }

    static void Text(Report r, string text, string what)
    {
        if (string.IsNullOrEmpty(text)) r.warnings.Add("пусто: " + what);
    }

    static void Issue(Report r, NewspaperIssue issue, string what)
    {
        if (issue == null || string.IsNullOrEmpty(issue.headline)) r.warnings.Add("нет выпуска: " + what + " (после вердикта сразу будут итоги)");
    }
}
