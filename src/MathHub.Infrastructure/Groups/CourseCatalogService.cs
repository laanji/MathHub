using System.Text.Json;
using MathHub.Infrastructure.Integration;
using MathHub.Infrastructure.Persistence;
using MathHub.Modules.Assessment.Domain;
using MathHub.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using static MathHub.Infrastructure.Integration.IntegrationService;
namespace MathHub.Infrastructure.Groups;

public sealed record CatalogCourseCommand(string Title,string Description,string Context,decimal PricePerLesson,string[] Slots,bool Active,Guid? TeacherId=null,string Format="Group",string StudyMode="Online",int WeeklyLessons=2,string Purpose="Foundation",int MinAge=5,int MaxAge=100,decimal? ComparisonPrice=null,string Location="");
public sealed record TeacherProfileCommand(string Experience,decimal IndividualPrice,string[] Ranks,string[] Slots);
public sealed class CourseCatalogService(MathHubDbContext db,IntegrationService rules)
{
    public async Task<CourseRow> Save(Guid actor,Guid? id,CatalogCourseCommand r,CancellationToken ct)
    {
        var role=await db.Accounts.Where(u=>u.Id==actor).Select(u=>u.Role).SingleAsync(ct);
        var teacher=role=="Teacher"?await rules.Teacher(actor,ct):null;
        if(role!="Administrator" && teacher==null)throw Error("Немає права керувати курсами.",ErrorKind.Forbidden);
        var co=id.HasValue?await db.Courses.SingleOrDefaultAsync(c=>c.Id==id,ct)??throw Error("Курс не знайдено.",ErrorKind.NotFound):new CourseRow();
        if(teacher!=null && (!id.HasValue || co.TeacherId!=teacher.Id))throw Error("Викладач редагує лише власні курси.",ErrorKind.Forbidden);
        if(!SeedData.Contexts.Any(x=>x.Id==r.Context))throw Error("Контекст: оберіть навчальний напрям.");
        if(r.PricePerLesson is <1 or >100000 || decimal.Round(r.PricePerLesson,2)!=r.PricePerLesson)throw Error("Вартість: 1–100000 грн із точністю до копійки.");
        if(r.Format is not ("Group" or "Individual") || r.StudyMode is not ("Online" or "Offline") || r.WeeklyLessons is <1 or >7 || r.Purpose is not ("Foundation" or "Nmt" or "Olympiad" or "University"))throw Error("Перевірте формат, спосіб навчання, інтенсивність і мету курсу.");
        if(r.MinAge<5 || r.MaxAge>100 || r.MinAge>r.MaxAge)throw Error("Вік курсу: неперервний діапазон 5–100 років.");
        if(r.ComparisonPrice.HasValue && (r.ComparisonPrice<=r.PricePerLesson || r.ComparisonPrice>100000 || decimal.Round(r.ComparisonPrice.Value,2)!=r.ComparisonPrice))throw Error("Порівняльний індивідуальний тариф має бути більшим за груповий і не перевищувати 100000 грн.");
        if(r.Slots==null || r.Slots.Length is <1 or >10 || r.Slots.Any(x=>string.IsNullOrWhiteSpace(x) || x.Length>150) || r.Slots.Select(x=>x.Trim()).Distinct().Count()!=r.Slots.Length)throw Error("Розклад: 1–10 різних заповнених слотів.");
        var owner=teacher?.Id??r.TeacherId;
        if(owner.HasValue && !await db.Teachers.AnyAsync(t=>t.Id==owner && t.Active && t.Verified,ct))throw Error("Викладач: оберіть активний підтверджений профіль.");
        if(r.StudyMode=="Offline" && string.IsNullOrWhiteSpace(r.Location))throw Error("Для очного курсу вкажіть місце занять.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(id.HasValue)await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM groups.courses WHERE id={id.Value} FOR UPDATE",ct);
        if(id.HasValue && (co.Format!=r.Format || co.Context!=r.Context || co.MinAge!=r.MinAge || co.MaxAge!=r.MaxAge) && await db.Enrollments.AnyAsync(e=>e.CourseId==id && (e.Status=="Active" || e.Status=="Reserved" && e.ReservedUntil>rules.Now),ct))throw Error("Формат, контекст і вік чинного курсу змінювати не можна. Створіть новий курс.",ErrorKind.Conflict);
        co.Title=Text(r.Title,150,"Назва");co.Description=Text(r.Description,3000,"Опис");co.Context=r.Context;co.PricePerLesson=r.PricePerLesson;co.SlotsJson=JsonSerializer.Serialize(r.Slots.Select(s=>s.Trim()));co.Active=r.Active;co.TeacherId=owner;co.Format=r.Format;co.StudyMode=r.StudyMode;co.WeeklyLessons=r.WeeklyLessons;co.Purpose=r.Purpose;co.MinAge=r.MinAge;co.MaxAge=r.MaxAge;co.ComparisonPrice=r.Format=="Group"?r.ComparisonPrice:null;co.Location=r.StudyMode=="Offline"?Text(r.Location,300,"Місце занять"):"";
        if(!id.HasValue)db.Courses.Add(co);rules.Audit(actor,"course.save",co.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return co;
    }
    public async Task SaveTeacher(Guid actor,Guid teacherId,TeacherProfileCommand command,bool admin,CancellationToken ct)
    {
        var row=await db.Teachers.SingleOrDefaultAsync(t=>t.Id==teacherId,ct)??throw Error("Викладача не знайдено.");
        if(!admin && row.UserId!=actor)throw Error("Профіль іншого викладача.",ErrorKind.Forbidden);
        var codes=new[]{"S","E","I","A","P","M"};
        if(command.Ranks==null || command.Ranks.Length==0 || command.Ranks.Distinct().Count()!=command.Ranks.Length || command.Ranks.Any(x=>!codes.Contains(x)))throw Error("Оберіть різні ранги спеціалізації.");
        if(command.IndividualPrice is <1 or >100000 || decimal.Round(command.IndividualPrice,2)!=command.IndividualPrice || command.Slots==null || command.Slots.Length>20 || command.Slots.Any(s=>string.IsNullOrWhiteSpace(s) || s.Length>150))throw Error("Перевірте вартість та доступний розклад.");
        row.Experience=Text(command.Experience,1000,"Досвід");row.IndividualPrice=command.IndividualPrice;if(admin)row.RankCodesJson=JsonSerializer.Serialize(command.Ranks);row.AvailabilityJson=JsonSerializer.Serialize(command.Slots.Select(s=>s.Trim()).Distinct());
        rules.Audit(actor,"teacher.profile",teacherId);await db.SaveChangesAsync(ct);
    }
}
