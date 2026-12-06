using Xunit;
using MathHub.Modules.Groups.Domain;
using MathHub.Modules.Groups.Application;
using MathHub.SharedKernel.Domain;
namespace MathHub.Tests;
public sealed class GroupTests
{
 private static readonly DateTimeOffset Now=DateTimeOffset.Parse("2026-12-05T10:00:00Z");
 private static CohortGroup Group()=>new(Guid.NewGuid(),"adult",Now);
 [Fact] public void ReservesCountTowardFiveSeatsButNotReadyState()
 {var g=Group();for(int i=0;i<5;i++)g.Reserve(Guid.NewGuid(),50,250,Now);Assert.Equal(5,g.OccupiedSeats(Now));Assert.Equal(GroupState.Forming,g.State);Assert.False(g.CanAccept(50,Now));}
 [Fact] public void ThreeActiveOpensFiveActiveClosesAndLeaveReopens()
 {var g=Group();var ids=new List<Guid>();for(int i=0;i<5;i++){var e=g.Reserve(Guid.NewGuid(),50,250,Now);g.Confirm(e.Id,Now);ids.Add(e.Id);if(i==2)Assert.Equal(GroupState.Open,g.State);}Assert.Equal(GroupState.ClosedFull,g.State);g.Leave(ids[0]);Assert.Equal(GroupState.Open,g.State);}
 [Theory] [InlineData(45,true)] [InlineData(55,true)] [InlineData(44,false)] [InlineData(56,false)] [InlineData(-1,false)] [InlineData(101,false)]
 public void GroupSpreadIncludesAllOccupiedMembers(int score,bool accepts)
 {var g=Group();g.Reserve(Guid.NewGuid(),50,250,Now);Assert.Equal(accepts,g.CanAccept(score,Now));}
 [Fact] public void SpreadIsGlobalRatherThanDistanceToAverage()
 {var g=Group();g.Reserve(Guid.NewGuid(),50,250,Now);g.Reserve(Guid.NewGuid(),55,250,Now);Assert.False(g.CanAccept(49,Now));}
 [Fact] public void ReservationExpiresAtExactFifteenMinutes()
 {var g=Group();var e=g.Reserve(Guid.NewGuid(),50,250,Now);Assert.True(e.OccupiesSeat(Now.AddMinutes(15).AddTicks(-1)));Assert.False(e.OccupiesSeat(Now.AddMinutes(15)));Assert.Throws<BusinessRuleException>(()=>g.Confirm(e.Id,Now.AddMinutes(15)));g.ExpireReservations(Now.AddMinutes(15));Assert.Equal(EnrollmentStatus.Expired,e.Status);}
 [Fact] public void ConfirmIsIdempotentAndPriceIsSnapshot()
 {var g=Group();var e=g.Reserve(Guid.NewGuid(),50,275,Now);g.Confirm(e.Id,Now);g.Confirm(e.Id,Now.AddDays(1));Assert.Equal(1,g.ActiveCount);Assert.Equal(275,e.PriceSnapshot);Assert.True(e.OccupiesSeat(Now.AddYears(1)));}
 [Fact] public void DuplicateStudentCannotReserveTwoPlaces()
 {var g=Group();var id=Guid.NewGuid();g.Reserve(id,50,250,Now);Assert.Throws<BusinessRuleException>(()=>g.Reserve(id,50,250,Now));}
 [Fact] public void InvalidReservationRejected()
 {var g=Group();Assert.Throws<BusinessRuleException>(()=>g.Reserve(Guid.Empty,50,250,Now));Assert.Throws<BusinessRuleException>(()=>g.Reserve(Guid.NewGuid(),50,0,Now));Assert.Throws<BusinessRuleException>(()=>g.Confirm(Guid.NewGuid(),Now));Assert.Throws<BusinessRuleException>(()=>g.Leave(Guid.NewGuid()));}
 [Fact] public void ArchivePreventsAdmissionAndConfirmation()
 {var g=Group();var e=g.Reserve(Guid.NewGuid(),50,250,Now);g.Archive();Assert.Equal(GroupState.Archived,g.State);Assert.False(g.CanAccept(50,Now));Assert.Throws<BusinessRuleException>(()=>g.Confirm(e.Id,Now));}
 [Theory] [InlineData(6.999,true,false)] [InlineData(7,false,false)] [InlineData(7,true,true)]
 public void ExtendedDeltaRequiresFullSevenDaysAndConsent(double days,bool consent,bool accepts)
 {var g=Group();if(accepts){g.ExtendDelta(Now.AddDays(-days),consent,Now);Assert.Equal(10,g.DeltaLimit);}else Assert.Throws<BusinessRuleException>(()=>g.ExtendDelta(Now.AddDays(-days),consent,Now));}
 [Fact] public void MatchingFiltersCourseAndAgeAndPrefersSmallestSpread()
 {var course=Guid.NewGuid();var a=new CohortGroup(course,"adult",Now);a.Reserve(Guid.NewGuid(),50,250,Now);var b=new CohortGroup(course,"adult",Now);b.Reserve(Guid.NewGuid(),52,250,Now);var wrongAge=new CohortGroup(course,"child",Now);var wrongCourse=Group();Assert.Same(a,new DeltaMatchingStrategy().Select(new[]{wrongAge,wrongCourse,b,a},new(course,"adult",50),Now));}
 [Fact] public void MatchingPrefersReadyGroupThenOldest()
 {var course=Guid.NewGuid();var a=new CohortGroup(course,"adult",Now.AddDays(-1));var b=new CohortGroup(course,"adult",Now);var e=b.Reserve(Guid.NewGuid(),50,250,Now);b.Confirm(e.Id,Now);Assert.Same(b,new DeltaMatchingStrategy().Select(new[]{a,b},new(course,"adult",50),Now));b.Archive();Assert.Same(a,new DeltaMatchingStrategy().Select(new[]{b,a},new(course,"adult",50),Now));}
 [Fact] public void RestorePreservesExpiredAndLeftHistoryWithoutOccupyingSeats()
 {var es=new[]{Enrollment.Restore(Guid.NewGuid(),Guid.NewGuid(),10,100,Now,EnrollmentStatus.Expired),Enrollment.Restore(Guid.NewGuid(),Guid.NewGuid(),90,900,Now,EnrollmentStatus.Left)};var id=Guid.NewGuid();var g=CohortGroup.Restore(id,Guid.NewGuid(),"adult",Now,10,false,es);Assert.Equal(id,g.Id);Assert.Equal(0,g.OccupiedSeats(Now));Assert.Equal(10,g.DeltaLimit);Assert.Equal(2,g.Enrollments.Count);}
 [Theory] [InlineData("",100)] [InlineData("Title",0)] [InlineData("Title",-1)]
 public void InvalidCourseRejected(string title,decimal price)=>Assert.Throws<BusinessRuleException>(()=>new Course(title,price,Guid.NewGuid()));
 [Fact] public void CourseTrimsAndArchives(){var c=new Course(" Course ",250,Guid.NewGuid());Assert.Equal("Course",c.Title);c.Archive();Assert.False(c.IsActive);}
 [Fact] public void GroupRequiresCourseAndCohort(){Assert.Throws<BusinessRuleException>(()=>new CohortGroup(Guid.Empty,"adult",Now));Assert.Throws<BusinessRuleException>(()=>new CohortGroup(Guid.NewGuid(),"",Now));}
}
