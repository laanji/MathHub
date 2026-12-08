using MathHub.Infrastructure.Persistence;
using MathHub.Infrastructure.Security;
using MathHub.Modules.Assessment.Domain;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;

namespace MathHub.Infrastructure.Integration;

public sealed record LeagueCommand(string Alias,bool OptIn);
public sealed record ReviewCommand(Guid TeacherId,int Rating,string Text);
public sealed class CommunityService(MathHubDbContext db,IntegrationService rules)
{
    public async Task SetLeague(Guid actor,Guid student,LeagueCommand command,CancellationToken ct)
    {
        var account=await rules.Student(actor,student,false,ct);
        var alias=Text(command.Alias,40,"Псевдонім");
        if(alias.Contains('@') || alias.Contains("http",StringComparison.OrdinalIgnoreCase))throw Error("Не використовуйте email або посилання як псевдонім.");
        if(IdentityService.Age(account.BirthDate,rules.Now)<16 && actor==student)throw Error("Участь дитини в лізі налаштовують батьки.",MathHub.SharedKernel.Application.ErrorKind.Forbidden);
        await using var tx=await db.Database.BeginTransactionAsync(ct);await rules.LockUser(student,ct);
        var row=await db.LeagueProfiles.SingleOrDefaultAsync(x=>x.StudentId==student,ct);
        if(row==null){row=new LeagueProfileRow{StudentId=student};db.LeagueProfiles.Add(row);}
        row.Alias=alias;row.OptIn=command.OptIn;row.ParentConsent=actor!=student;row.ChangedBy=actor;
        rules.Audit(actor,"league.consent",student);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<object> Boards(Guid actor,Guid student,CancellationToken ct)
    {
        var user=await rules.Student(actor,student,false,ct);
        var profile=await db.LeagueProfiles.AsNoTracking().SingleOrDefaultAsync(x=>x.StudentId==student,ct);
        var groupIds=await db.Enrollments.Where(e=>e.StudentId==student && e.Status=="Active").Select(e=>e.GroupId).ToListAsync(ct);
        var groups=new List<object>();
        foreach(var cohortGroup in await db.Groups.Where(g=>groupIds.Contains(g.Id)).ToListAsync(ct))
        {
            var members=await (from e in db.Enrollments join u in db.Accounts on e.StudentId equals u.Id where e.GroupId==cohortGroup.Id && e.Status=="Active" select u).ToListAsync(ct);
            var entries=new List<(string Alias,int Streak,bool IsMe)>();
            foreach(var member in members)
            {
                var nickname=await db.LeagueProfiles.Where(p=>p.StudentId==member.Id).Select(p=>p.Alias).SingleOrDefaultAsync(ct);
                entries.Add((nickname??"Учень "+member.Id.ToString("N")[..6],await rules.Streak(member.Id,ct),member.Id==student));
            }
            groups.Add(new {cohortGroup.Id,cohortGroup.Slot,entries=entries.OrderByDescending(e=>e.Streak).ThenBy(e=>e.Alias).Select((e,i)=>new{position=i+1,alias=e.Alias,streak=e.Streak,isMe=e.IsMe})});
        }
        var league=new List<(string Alias,int Score,bool IsMe)>();
        string? cohort=null;string? rank=user.MathScore.HasValue?RankResolver.Resolve(new(user.MathScore.Value)).Name:null;
        if(rank!=null)
        {
            var revision=await db.CohortPolicies.Select(x=>x.Version).SingleAsync(ct);
            var definitions=await db.AgeCohorts.Where(x=>x.Revision==revision).ToListAsync(ct);
            var current=definitions.Single(x=>x.MinAge<=IdentityService.Age(user.BirthDate,rules.Now) && x.MaxAge>=IdentityService.Age(user.BirthDate,rules.Now));cohort=current.Name;
            var candidates=await (from p in db.LeagueProfiles join u in db.Accounts on p.StudentId equals u.Id where p.OptIn && u.IsActive && u.MathScore!=null select new{profile=p,user=u}).ToListAsync(ct);
            foreach(var item in candidates)
            {
                var age=IdentityService.Age(item.user.BirthDate,rules.Now);
                if(age<current.MinAge || age>current.MaxAge || RankResolver.Resolve(new(item.user.MathScore!.Value)).Name!=rank)continue;
                if(age<16 && (!item.profile.ParentConsent || !await db.ParentLinks.AnyAsync(l=>l.ChildId==item.user.Id && l.ParentId==item.profile.ChangedBy && l.ConfirmedAt!=null,ct)))continue;
                league.Add((item.profile.Alias,item.user.MathScore.Value,item.user.Id==student));
            }
        }
        var score=user.MathScore;var next=score.HasValue?AssessmentMilestones.Progress(score.Value):((int NextScore,int Percent)?)null;
        return new {profile,groups,cohort,rank,canEditLeague=actor!=student || IdentityService.Age(user.BirthDate,rules.Now)>=16,nextScore=next?.NextScore,subrankPercent=next?.Percent,score,entries=league.OrderByDescending(x=>x.Score).ThenBy(x=>x.Alias).Select((x,i)=>new{position=i+1,alias=x.Alias,score=x.Score,isMe=x.IsMe}).Take(100)};
    }
    public async Task<object> ReviewOptions(Guid actor,Guid student,CancellationToken ct)
    {
        var user=await rules.Student(actor,student,false,ct);
        var teachers=await db.Teachers.Where(t=>t.Active && t.Verified).ToListAsync(ct);
        var result=new List<object>();
        foreach(var teacher in teachers)
        {
            var visits=await (from a in db.Attendances join l in db.Lessons on a.LessonId equals l.Id where a.StudentId==student && a.Present && l.TeacherId==teacher.Id && l.Status!="Cancelled" select a.Id).CountAsync(ct);
            if(visits==0)continue;
            result.Add(new{teacher.Id,teacher.DisplayName,visits,canReview=visits>=4 && (IdentityService.Age(user.BirthDate,rules.Now)>=16 || actor!=student),review=await db.TeacherReviews.AsNoTracking().SingleOrDefaultAsync(r=>r.TeacherId==teacher.Id && r.StudentId==student,ct)});
        }
        return result;
    }
    public async Task SaveReview(Guid actor,Guid student,ReviewCommand command,CancellationToken ct)
    {
        var account=await rules.Student(actor,student,false,ct);
        if(IdentityService.Age(account.BirthDate,rules.Now)<16 && actor==student)throw Error("Відгук дитини до 16 років залишають батьки.",MathHub.SharedKernel.Application.ErrorKind.Forbidden);
        if(command.Rating is <1 or >5)throw Error("Оцінка викладача — від 1 до 5.");
        var text=Text(command.Text,2000,"Відгук");
        await using var tx=await db.Database.BeginTransactionAsync(ct);await rules.LockUser(student,ct);
        if(!await db.Teachers.AnyAsync(t=>t.Id==command.TeacherId && t.Active && t.Verified,ct))throw Error("Викладач недоступний.");
        var count=await (from a in db.Attendances join l in db.Lessons on a.LessonId equals l.Id where a.StudentId==student && a.Present && l.TeacherId==command.TeacherId && l.Status!="Cancelled" select a.Id).CountAsync(ct);
        if(count<4)throw Error("Відгук доступний після 4 відвіданих занять.");
        var review=await db.TeacherReviews.SingleOrDefaultAsync(r=>r.TeacherId==command.TeacherId && r.StudentId==student,ct);
        if(review==null){review=new(){StudentId=student,TeacherId=command.TeacherId,CreatedAt=rules.Now};db.TeacherReviews.Add(review);}
        review.AuthorId=actor;review.Rating=command.Rating;review.Text=text;
        rules.Audit(actor,"review.save",review.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<object> PublicReviews(Guid teacher,CancellationToken ct)
    {
        if(!await db.Teachers.AnyAsync(t=>t.Id==teacher && t.Active && t.Verified,ct))throw Error("Викладача не знайдено.",MathHub.SharedKernel.Application.ErrorKind.NotFound);
        var rows=await db.TeacherReviews.AsNoTracking().Where(r=>r.TeacherId==teacher && !r.Hidden).OrderByDescending(r=>r.CreatedAt).ToListAsync(ct);
        var entries=new List<object>();
        foreach(var row in rows.Take(100)){var alias=await db.LeagueProfiles.Where(p=>p.StudentId==row.StudentId).Select(p=>p.Alias).SingleOrDefaultAsync(ct);entries.Add(new{row.Id,row.Rating,row.Text,row.CreatedAt,author=alias??"Учень MathHub"});}
        return new{average=rows.Count>0?(double?)Math.Round(rows.Average(x=>x.Rating),2):null,count=rows.Count,entries};
    }
}
