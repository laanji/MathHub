using Xunit;
using System.IO.Compression;
using System.Text;
using MathHub.Modules.Identity.Domain;
using MathHub.Modules.Learning.Domain;
using MathHub.Modules.Gamification.Domain;
using MathHub.Infrastructure.Integration;
using MathHub.Infrastructure.Security;
using MathHub.Infrastructure.Billing;
using MathHub.SharedKernel.Application;
using MathHub.SharedKernel.Domain;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
namespace MathHub.Tests;
public sealed class PlatformRulesTests
{
 [Fact] public void DuplicateActivitiesDoNotInflateStreak()
 {var today=new DateOnly(2026,12,5);var s=Streak.Calculate(Guid.NewGuid(),new[]{today,today,today.AddDays(-1),today.AddDays(-1)},today);Assert.Equal(2,s.CurrentDays);Assert.Equal(today,s.LastActiveDay);}
 [Fact] public void YesterdayKeepsStreakUntilEndOfToday()
 {var today=new DateOnly(2026,12,5);Assert.Equal(3,Streak.Calculate(Guid.NewGuid(),new[]{today.AddDays(-1),today.AddDays(-2),today.AddDays(-3)},today).CurrentDays);}
 [Fact] public void MissedDayBreaksStreakAndEmptyHasNoLastDay()
 {var today=new DateOnly(2026,12,5);Assert.Equal(0,Streak.Calculate(Guid.NewGuid(),new[]{today.AddDays(-2)},today).CurrentDays);Assert.Null(Streak.Calculate(Guid.NewGuid(),Array.Empty<DateOnly>(),today).LastActiveDay);}
 [Theory] [InlineData("2026-01-01T21:59:59Z",2026,1,1)] [InlineData("2026-01-01T22:00:00Z",2026,1,2)] [InlineData("2026-07-01T20:59:59Z",2026,7,1)] [InlineData("2026-07-01T21:00:00Z",2026,7,2)]
 public void KyivDayUsesWinterAndSummerOffset(string utc,int y,int m,int day)=>Assert.Equal(new DateOnly(y,m,day),IntegrationService.KyivDay(DateTimeOffset.Parse(utc)));
 [Theory] [InlineData("2010-12-05",16)] [InlineData("2010-12-06",15)] [InlineData("2000-02-29",26)]
 public void AgeRespectsBirthday(string birth,int expected)=>Assert.Equal(expected,IdentityService.Age(DateOnly.Parse(birth),DateTimeOffset.Parse("2026-12-05T10:00:00Z")));
 [Theory] [InlineData("x",false)] [InlineData("a@",false)] [InlineData("ok@example.test",true)]
 public void UserEmailValidationAndNormalization(string email,bool valid)
 {if(!valid){Assert.Throws<BusinessRuleException>(()=>new User(email,"User",UserRole.Student,true));return;}var u=new User(email.ToUpperInvariant()," Name ",UserRole.Student,true);Assert.Equal(email,u.Email);Assert.Equal("Name",u.DisplayName);u.Deactivate();Assert.False(u.IsActive);}
 [Fact] public void EmptyUserNameRejected()=>Assert.Throws<BusinessRuleException>(()=>new User("a@example.test","",UserRole.Student,true));
 [Theory] [InlineData(14,-1,false)] [InlineData(15,-5,true)] [InlineData(180,0,true)] [InlineData(181,0,false)] [InlineData(60,-6,false)]
 public void ScheduleBounds(int duration,int minutesFromNow,bool valid)
 {var now=DateTimeOffset.Parse("2026-12-05T10:00:00Z");if(valid)Lesson.ValidateSchedule(now.AddMinutes(minutesFromNow),duration,now);else Assert.Throws<BusinessRuleException>(()=>Lesson.ValidateSchedule(now.AddMinutes(minutesFromNow),duration,now));}
 [Fact] public void ScheduleRejectsBeyondOneYear()
 {var now=DateTimeOffset.Parse("2026-12-05T10:00:00Z");Lesson.ValidateSchedule(now.AddYears(1),60,now);Assert.Throws<BusinessRuleException>(()=>Lesson.ValidateSchedule(now.AddYears(1).AddTicks(1),60,now));}
 [Theory] [InlineData("1234567",false)] [InlineData("12345678",true)] [InlineData("",false)]
 public void PasswordEightCharacterBoundary(string value,bool valid)
 {if(valid)AccountService.Password(value);else Assert.Throws<RequestRejectedException>(()=>AccountService.Password(value));}
 [Fact] public void PasswordLimitCountsUtf8Bytes()
 {AccountService.Password(new string('я',36));Assert.Throws<RequestRejectedException>(()=>AccountService.Password(new string('я',37)));}
 [Theory] [InlineData("https://example.org/room",true)] [InlineData("",true)] [InlineData("http://example.org",false)] [InlineData("javascript:alert(1)",false)] [InlineData("https://user:password@example.org",false)]
 public void ExternalLinkRequiresHttpsWithoutCredentials(string value,bool valid)
 {if(valid)Assert.Equal(value,IntegrationService.Url(value));else Assert.Throws<RequestRejectedException>(()=>IntegrationService.Url(value));}
 [Fact] public void TextValidationRejectsControlsAndPreservesPlainMarkup()
 {Assert.Equal("<b>Hello</b>",IntegrationService.Text(" <b>Hello</b> ",50,"Text"));Assert.Throws<RequestRejectedException>(()=>IntegrationService.Text("bad\0",50,"Text"));Assert.Throws<RequestRejectedException>(()=>IntegrationService.Text("too long",3,"Text"));Assert.Throws<RequestRejectedException>(()=>IntegrationService.Text(" ",30,"Text"));}
 [Theory] [InlineData("file.pdf","%PDF-1.7","application/pdf")] [InlineData("FILE.PDF","%PDF-1.4","application/pdf")]
 public void PdfRequiresMatchingSignature(string name,string bytes,string type)=>Assert.Equal(type,FileValidation.ContentType(name,Encoding.ASCII.GetBytes(bytes)));
 [Fact] public void ImageSignaturesAreChecked()
 {Assert.Equal("image/png",FileValidation.ContentType("f.png",new byte[]{137,80,78,71,13,10,26,10}));Assert.Equal("image/jpeg",FileValidation.ContentType("f.jpg",new byte[]{255,216,255,1}));Assert.Throws<RequestRejectedException>(()=>FileValidation.ContentType("f.png",Encoding.ASCII.GetBytes("<script/>")));Assert.Throws<RequestRejectedException>(()=>FileValidation.ContentType("f.exe",new byte[]{255,216,255,1}));}
 private static byte[] Docx(string xml,string? extra=null)
 {using var ms=new MemoryStream();using(var z=new ZipArchive(ms,ZipArchiveMode.Create,true)){using(var w=new StreamWriter(z.CreateEntry("[Content_Types].xml").Open()))w.Write("<Types/>");using(var w=new StreamWriter(z.CreateEntry("word/document.xml").Open()))w.Write(xml);if(extra!=null){using var w=new StreamWriter(z.CreateEntry(extra).Open());w.Write("payload");}}return ms.ToArray();}
 private const string ValidDocument="<w:document xmlns:w='http://schemas.openxmlformats.org/wordprocessingml/2006/main'><w:body/></w:document>";
 [Fact] public void ValidDocxAccepted()=>Assert.Contains("wordprocessingml",FileValidation.ContentType("a.docx",Docx(ValidDocument)));
 [Theory] [InlineData("word/vbaProject.bin")] [InlineData("../escape.txt")]
 public void DocxMacrosAndTraversalRejected(string extra)=>Assert.Throws<RequestRejectedException>(()=>FileValidation.ContentType("a.docx",Docx(ValidDocument,extra)));
 [Fact] public void DocxMalformedAfterValidRootIsRejected()=>Assert.Throws<RequestRejectedException>(()=>FileValidation.ContentType("a.docx",Docx(ValidDocument+"<unexpected/>")));
 [Fact] public void DocxRejectsDtdWrongRootAndCorruption()
 {Assert.Throws<RequestRejectedException>(()=>FileValidation.ContentType("a.docx",Docx("<!DOCTYPE x [<!ENTITY a SYSTEM 'file:///secret'>]><x/>")));Assert.Throws<RequestRejectedException>(()=>FileValidation.ContentType("a.docx",Docx("<html/>")));Assert.Throws<RequestRejectedException>(()=>FileValidation.ContentType("a.docx",new byte[]{1,2,3}));}
 [Fact] public async Task PaymentAdapterAcceptsPositiveAndRejectsNonPositiveAmounts()
 {var g=new MockPaymentGateway(new EnvironmentStub());var id=Guid.NewGuid();var a=await g.ChargeAsync(id,250,default);var b=await g.ChargeAsync(id,250,default);Assert.True(a.Succeeded);Assert.Equal(a.Reference,b.Reference);Assert.False((await g.ChargeAsync(id,0,default)).Succeeded);}
 [Fact] public async Task ProductionPaymentAndCancelledOperationRejected()
 {await Assert.ThrowsAsync<RequestRejectedException>(()=>new MockPaymentGateway(new EnvironmentStub("Production")).ChargeAsync(Guid.NewGuid(),250,default));await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new MockPaymentGateway(new EnvironmentStub()).ChargeAsync(Guid.NewGuid(),250,new CancellationToken(true)));}
 private sealed class EnvironmentStub(string name="Development"):IHostEnvironment
 {public string EnvironmentName{get;set;}=name;public string ApplicationName{get;set;}="Tests";public string ContentRootPath{get;set;}=Path.GetTempPath();public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();}
}
