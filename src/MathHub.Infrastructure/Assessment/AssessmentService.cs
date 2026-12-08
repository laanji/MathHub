using MathHub.Infrastructure.Integration;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MathHub.Infrastructure.Persistence;
using MathHub.Modules.Assessment.Application;
using MathHub.Modules.Assessment.Domain;
using MathHub.SharedKernel.Application;
namespace MathHub.Infrastructure.Assessment;
public sealed class AssessmentService(MathHubDbContext db, IScoringEngine engine, IClock clock, IntegrationService rules, SchoolSettingsService settings) : IAssessmentService
{
    private static RequestRejectedException Fail(ErrorKind kind, string code, string message) => new(kind, code, message);
    public async Task<TestView> StartAsync(Guid studentId, string context, CancellationToken ct)
    {
        var info = SeedData.Contexts.SingleOrDefault(c => c.Id == context) ?? throw Fail(ErrorKind.Validation, "test.context", "Оберіть навчальний контекст.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.Accounts.FromSqlInterpolated($"SELECT * FROM identity.users WHERE id={studentId} FOR UPDATE").SingleAsync(ct);
        var active = await db.Tests.SingleOrDefaultAsync(t => t.StudentId == studentId && t.Status == "InProgress", ct);
        if (active is not null) return await ViewAsync(active, ct);
        var policy=await settings.Get(ct);
        if (user.LastTestAt > clock.UtcNow.AddDays(-policy.RetakeDays)) throw Fail(ErrorKind.Conflict, "test.retake", $"Повторна діагностика доступна через {policy.RetakeDays} днів після попередньої.");
        var test = new TestRow { StudentId = studentId, Context = context, Theta = info.InitialTheta, StartedAt = clock.UtcNow, QuestionStartedAt = clock.UtcNow };
        var question = await NextAsync(test, ct) ?? throw Fail(ErrorKind.Conflict, "test.bank", "Для цього контексту немає завдань.");
        test.CurrentQuestionId = question.Id; db.Tests.Add(test); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return await ViewAsync(test, ct);
    }
    public async Task<TestView?> GetCurrentAsync(Guid studentId, CancellationToken ct)
    {
        var test = await db.Tests.AsNoTracking().Where(t => t.StudentId == studentId).OrderByDescending(t => t.StartedAt).FirstOrDefaultAsync(ct);
        return test is null ? null : await ViewAsync(test, ct);
    }
    public async Task<TestView> GetAsync(Guid studentId, Guid testId, CancellationToken ct)
    {
        var test = await db.Tests.AsNoTracking().SingleOrDefaultAsync(t => t.Id == testId && t.StudentId == studentId, ct) ?? throw Fail(ErrorKind.NotFound, "test.missing", "Тест не знайдено.");
        return await ViewAsync(test, ct);
    }
    public async Task<TestView> SubmitAsync(Guid studentId, Guid testId, AnswerCommand command, CancellationToken ct)
    {
        if (command.RequestId == Guid.Empty || command.QuestionId == Guid.Empty || string.IsNullOrWhiteSpace(command.Answer) || command.Answer.Length > 200)
            throw Fail(ErrorKind.Validation, "answer.invalid", "Оберіть відповідь на поточне завдання.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await rules.LockUser(studentId,ct);
        var test = await db.Tests.FromSqlInterpolated($"SELECT * FROM assessment.tests WHERE id={testId} AND student_id={studentId} FOR UPDATE").SingleOrDefaultAsync(ct) ?? throw Fail(ErrorKind.NotFound, "test.missing", "Тест не знайдено.");
        var previous = await db.Answers.SingleOrDefaultAsync(a => a.TestId == testId && a.RequestId == command.RequestId, ct);
        if (previous is not null)
        {
            if (previous.QuestionId != command.QuestionId || previous.RawAnswer != command.Answer.Trim() || previous.Number - 1 != command.Version) throw Fail(ErrorKind.Conflict, "idempotency.conflict", "Цей ключ запиту вже використаний для іншої відповіді.");
            return JsonSerializer.Deserialize<TestView>(previous.ResponseJson)!;
        }
        if (test.Status != "InProgress" || test.Version != command.Version || test.CurrentQuestionId != command.QuestionId)
            throw Fail(ErrorKind.Conflict, "test.version", "Стан тесту змінився. Оновіть поточне завдання.");
        var q = await db.Questions.SingleAsync(q => q.Id == command.QuestionId, ct);
        var options = JsonSerializer.Deserialize<string[]>(q.OptionsJson)!;
        var correct = QuestionAnswerRules.Evaluate(q.AnswerType,q.CorrectAnswer,command.Answer,options,q.NumericTolerance);
        var answers = await db.Answers.Where(a => a.TestId == testId).OrderBy(a => a.Number).ToListAsync(ct);
        var domain = TestSession.Restore(test.Id, studentId, test.Theta, TestStatus.InProgress, answers.Select(a => new TestAnswer(a.QuestionId, a.QuestionVersion, a.DifficultySnapshot, a.Correct, a.ThetaAfter, a.RequestId)));
        var challenge=test.Kind=="LevelUp";
        var after=challenge ? engine.Update(test.Theta,q.Difficulty,correct,test.Version+1) : domain.Submit(q.Id,q.Version,q.Difficulty,correct,command.RequestId,test.Version,engine).ThetaAfter;
        var count=test.Version+1;
        var completed=challenge ? count==5 : domain.Status==TestStatus.Completed;
        var row = new AnswerRow { TestId = testId, QuestionId = q.Id, RequestId = command.RequestId, QuestionVersion = q.Version, DifficultySnapshot = q.Difficulty, RawAnswer = command.Answer.Trim(), Correct = correct, ThetaAfter = after, Number = count };
        db.Answers.Add(row); test.Theta=after;test.Version=count;test.Status=completed?"Completed":"InProgress";
        await db.SaveChangesAsync(ct);
        if(!completed)
        {
            var next=await NextAsync(test,ct);
            if(next is null){test.Status="InsufficientData";test.CurrentQuestionId=null;}
            else{test.CurrentQuestionId=next.Id;test.QuestionStartedAt=clock.UtcNow;}
        }
        if(completed && !challenge)
        {
            var covered=await (from a in db.Answers join question in db.Questions on a.QuestionId equals question.Id where a.TestId==test.Id select question.Topic).Distinct().ToListAsync(ct);
            if(!AdaptiveQuestionSelector.CoversKeyTopics(covered,AssessmentCurriculum.Topics(test.Context))) {test.Status="InsufficientData";test.CurrentQuestionId=null;}
        }
        if(test.Status=="Completed")
        {
            test.CompletedAt=clock.UtcNow;test.Score=MathScore.FromEstimate(after).Value;test.CurrentQuestionId=null;
            var user=await rules.LockUser(studentId,ct);var before=user.MathScore;
            user.MathScore=test.Score;user.WaitingSince=clock.UtcNow;
            if(test.Kind=="Entry")user.LastTestAt=clock.UtcNow;
            var rank=RankResolver.Resolve(new(test.Score.Value));
            if(before.HasValue && AssessmentMilestones.IsPromotion(before.Value,test.Score.Value))
                await rules.Notify(studentId,$"promotion:{test.Id}","Новий рівень знань",$"Ви досягли рівня {RankPresentation.Ukrainian(rank.Name+" "+rank.SubRank)}. Ваш рейтинг — {test.Score}.",ct);
            if(test.Kind=="Exit")
            {
                var module=await db.LearningModules.SingleAsync(m=>m.Id==test.ModuleId,ct);
                db.Certificates.Add(new CertificateRow {TestId=test.Id,StudentId=studentId,StudentName=user.DisplayName,ModuleTitle=module.Title,InitialScore=test.BaselineScore!.Value,FinalScore=test.Score.Value,Rank=rank.Name+" "+rank.SubRank,IssuedAt=clock.UtcNow});
            }
            await rules.Notify(studentId,$"test:{test.Id}",test.Kind=="Exit"?"Підсумковий тест завершено":test.Kind=="LevelUp"?"Додатковий тест завершено":"Діагностику завершено",$"Ваш рейтинг: {test.Score}. Деталі та наступні кроки — у розділі Прогрес.",ct);
        }
        await db.SaveChangesAsync(ct); var view = await ViewAsync(test, ct); row.ResponseJson = JsonSerializer.Serialize(view); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return view;
    }
    public async Task<bool> CanChallenge(Guid studentId,Guid parentId,CancellationToken ct)
    {
        var test=await db.Tests.AsNoTracking().SingleOrDefaultAsync(t=>t.Id==parentId && t.StudentId==studentId && t.Status=="Completed" && t.Kind=="Entry",ct);
        if(test?.Score is not int score || AssessmentMilestones.NextRank(score)==null || await db.Tests.AnyAsync(t=>t.ParentTestId==parentId,ct))return false;
        var latest=await db.Tests.Where(t=>t.StudentId==studentId && t.Status=="Completed").OrderByDescending(t=>t.CompletedAt).Select(t=>t.Id).FirstAsync(ct);
        if(latest!=parentId)return false;
        var rank=RankResolver.Resolve(new(score)).Name;
        var answers=await db.Answers.Where(a=>a.TestId==parentId).ToListAsync(ct);
        var current=answers.Where(a=>QuestionAnswerRules.RankFor(a.DifficultySnapshot)==rank).ToList();
        return AssessmentMilestones.CanChallenge(current.Count(a=>a.Correct),current.Count);
    }
    public async Task<TestView> StartChallenge(Guid studentId,Guid parentId,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);await rules.LockUser(studentId,ct);
        var existing=await db.Tests.SingleOrDefaultAsync(t=>t.StudentId==studentId && t.ParentTestId==parentId,ct);
        if(existing!=null)return await ViewAsync(existing,ct);
        if(await db.Tests.AnyAsync(t=>t.StudentId==studentId && t.Status=="InProgress",ct))throw Fail(ErrorKind.Conflict,"test.active","Спочатку завершіть поточний тест.");
        if(!await CanChallenge(studentId,parentId,ct))throw Fail(ErrorKind.Conflict,"challenge.unavailable","Для додаткового тесту потрібні щонайменше 90% правильних відповідей поточного рангу в останній діагностиці.");
        var parent=await db.Tests.SingleAsync(t=>t.Id==parentId,ct);
        var test=new TestRow{StudentId=studentId,Context=parent.Context,Kind="LevelUp",ParentTestId=parentId,BaselineScore=parent.Score,Theta=parent.Score!.Value,ChallengeRank=AssessmentMilestones.NextRank(parent.Score.Value)!,StartedAt=clock.UtcNow,QuestionStartedAt=clock.UtcNow};
        var q=await NextAsync(test,ct) ?? throw Fail(ErrorKind.Conflict,"challenge.bank","Немає задач наступного рангу. Зверніться до викладача.");
        test.CurrentQuestionId=q.Id;db.Tests.Add(test);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await ViewAsync(test,ct);
    }
    public async Task<TestView> StartExit(Guid studentId,Guid moduleId,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);await rules.LockUser(studentId,ct);
        var existing=await db.Tests.SingleOrDefaultAsync(t=>t.StudentId==studentId && t.ModuleId==moduleId && t.Kind=="Exit",ct);
        if(existing!=null)return await ViewAsync(existing,ct);
        var participant=await db.ModuleParticipants.SingleOrDefaultAsync(p=>p.ModuleId==moduleId && p.StudentId==studentId,ct) ?? throw Fail(ErrorKind.Forbidden,"module.member","Ви не проходили цей модуль.");
        var module=await db.LearningModules.SingleAsync(m=>m.Id==moduleId,ct);
        if(module.Status!="Closed")throw Fail(ErrorKind.Conflict,"module.open","Підсумковий тест відкриється після завершення модуля викладачем.");
        if(await db.Tests.AnyAsync(t=>t.StudentId==studentId && t.Status=="InProgress",ct))throw Fail(ErrorKind.Conflict,"test.active","Спочатку завершіть поточний тест.");
        var group=await db.Groups.SingleAsync(g=>g.Id==module.GroupId,ct);var course=await db.Courses.SingleAsync(c=>c.Id==group.CourseId,ct);
        var test=new TestRow{StudentId=studentId,Context=course.Context,Kind="Exit",ModuleId=moduleId,BaselineScore=participant.InitialScore,Theta=participant.InitialScore,StartedAt=clock.UtcNow,QuestionStartedAt=clock.UtcNow};
        var q=await NextAsync(test,ct) ?? throw Fail(ErrorKind.Conflict,"test.bank","Для підсумкового тесту недостатньо завдань.");
        test.CurrentQuestionId=q.Id;db.Tests.Add(test);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await ViewAsync(test,ct);
    }
    private async Task<QuestionRow?> NextAsync(TestRow test, CancellationToken ct)
    {
        var history = await (from a in db.Answers join q in db.Questions on a.QuestionId equals q.Id where a.TestId == test.Id select new SeenQuestion(q.Id,q.Topic)).ToListAsync(ct);
        if(test.Kind=="LevelUp")
        {
            var seen=await db.Answers.Where(a=>a.TestId==test.Id || a.TestId==test.ParentTestId).Select(a=>a.QuestionId).ToListAsync(ct);
            var bank=await db.Questions.AsNoTracking().Where(q=>q.Context==test.Context && q.Active && !seen.Contains(q.Id)).ToListAsync(ct);
            return bank.Where(q=>QuestionAnswerRules.RankFor(q.Difficulty)==test.ChallengeRank).OrderBy(q=>history.Count(h=>h.Topic==q.Topic)).ThenBy(q=>Math.Abs(q.Difficulty-test.Theta)).ThenBy(q=>q.Id).FirstOrDefault();
        }
        var minimum=Math.Max(0,test.Theta-5);var maximum=Math.Min(100,test.Theta+5);
        var candidates=await db.Questions.AsNoTracking().Where(q=>q.Context==test.Context && q.Active && q.Difficulty>=minimum && q.Difficulty<=maximum)
            .Select(q=>new AdaptiveCandidate(q.Id,q.Topic,q.Difficulty)).ToListAsync(ct);
        var selected=AdaptiveQuestionSelector.Select(candidates,test.Theta,history,AssessmentCurriculum.Topics(test.Context));
        return selected is null ? null : await db.Questions.AsNoTracking().SingleAsync(q=>q.Id==selected.Id,ct);
    }
    private async Task<TestView> ViewAsync(TestRow test, CancellationToken ct)
    {
        QuestionView? question = null; ResultView? result = null;
        if (test.Status == "InProgress" && test.CurrentQuestionId is Guid questionId)
        { var q = await db.Questions.AsNoTracking().SingleAsync(q => q.Id == questionId, ct); question = new(q.Id, q.Text, q.Topic, JsonSerializer.Deserialize<string[]>(q.OptionsJson)!.OrderBy(o => MathHub.Infrastructure.Security.IdentityService.Hash($"{test.Id}:{q.Id}:{o}")).ToArray(), test.QuestionStartedAt, q.AnswerType); }
        if (test.Status == "Completed" && test.Score is int score)
        { var rank = RankResolver.Resolve(new(score)); var correct = await db.Answers.CountAsync(a => a.TestId == test.Id && a.Correct, ct); result = new(score, rank.Name, rank.SubRank, correct, test.Version, test.CompletedAt!.Value,test.BaselineScore,test.BaselineScore.HasValue?score-test.BaselineScore.Value:null); }
        return new(test.Id, test.Context, test.Status, test.Version, test.Kind=="LevelUp"?5:15, test.Kind=="LevelUp"?5:20, question, result,test.Kind);
    }
}
