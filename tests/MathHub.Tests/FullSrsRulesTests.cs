using MathHub.Modules.Assessment.Domain;
using MathHub.Modules.Groups.Domain;
using MathHub.Modules.Learning.Domain;
using Xunit;
namespace MathHub.Tests;
public class FullSrsRulesTests
{
    [Theory]
    [InlineData(9,10,true)][InlineData(18,20,true)][InlineData(8,10,false)][InlineData(0,0,false)][InlineData(1,1,true)][InlineData(-1,10,false)][InlineData(11,10,false)]
    public void Challenge_requires_ninety_percent_of_observed_rank(int correct,int total,bool expected)=>Assert.Equal(expected,AssessmentMilestones.CanChallenge(correct,total));
    [Theory]
    [InlineData(0,"Elementary")][InlineData(14,"Elementary")][InlineData(15,"Intermediate")][InlineData(89,"Master")][InlineData(90,null)][InlineData(100,null)]
    public void Challenge_moves_to_next_rank_and_stops_at_master(int score,string? next)=>Assert.Equal(next,AssessmentMilestones.NextRank(score));
    [Theory]
    [InlineData(11,59,false)][InlineData(12,0,true)][InlineData(12,1,true)][InlineData(0,0,false)]
    public void Cancellation_boundary_is_exactly_twelve_hours(int hours,int minutes,bool free)
    {var now=DateTimeOffset.Parse("2026-12-07T10:00:00Z");Assert.Equal(free,IndividualCancellation.IsFree(now.AddHours(hours).AddMinutes(minutes),now));}
    [Fact]
    public void Subrank_progress_is_bounded_for_the_entire_rating_scale()
    {
        foreach(var score in Enumerable.Range(0,101)){var (next,percent)=AssessmentMilestones.Progress(score);Assert.InRange(percent,0,100);Assert.InRange(next,score,100);if(score<100)Assert.True(next>score);}
        Assert.True(AssessmentMilestones.IsPromotion(14,15));Assert.True(AssessmentMilestones.IsPromotion(4,5));Assert.False(AssessmentMilestones.IsPromotion(5,4));Assert.False(AssessmentMilestones.IsPromotion(7,8));
    }
    [Fact]
    public void Individual_group_is_full_after_one_confirmed_student()
    {
        var now=DateTimeOffset.Parse("2026-12-07T10:00:00Z");var group=CohortGroup.Restore(Guid.NewGuid(),Guid.NewGuid(),"16–100",now,5,false,[],1,1);
        var reservation=group.Reserve(Guid.NewGuid(),50,400,now,7);Assert.Equal(now.AddMinutes(7),reservation.ReservedUntil);Assert.False(group.CanAccept(50,now));group.Confirm(reservation.Id,now);Assert.Equal(GroupState.ClosedFull,group.State);
    }
}
