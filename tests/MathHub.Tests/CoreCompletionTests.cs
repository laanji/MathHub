using MathHub.Infrastructure.Integration;
using MathHub.Modules.Assessment.Domain;
using MathHub.Modules.Groups.Domain;
using MathHub.SharedKernel.Domain;
using Xunit;

namespace MathHub.Tests;

public sealed class CoreCompletionTests
{
    [Fact]
    public void SelectorNeverEscapesWindowEvenWhenNoQuestionIsAvailable()
    {
        var bank=new[]{new AdaptiveCandidate(Guid.NewGuid(),"A",44.9),new AdaptiveCandidate(Guid.NewGuid(),"B",55.1)};
        Assert.Null(AdaptiveQuestionSelector.Select(bank,50,[],["A","B"]));
    }
    [Theory]
    [InlineData(0,0)] [InlineData(0,5)] [InlineData(100,95)] [InlineData(100,100)] [InlineData(50,45)] [InlineData(50,55)]
    public void SelectorIncludesValidWindowBoundaries(double theta,double difficulty)
    {
        var candidate=new AdaptiveCandidate(Guid.NewGuid(),"A",difficulty);
        Assert.Equal(candidate,AdaptiveQuestionSelector.Select([candidate],theta,[],["A"]));
    }
    [Fact]
    public void SelectorPrioritizesUncoveredKeyTopicAndNeverRepeatsAQuestion()
    {
        var seen=new AdaptiveCandidate(Guid.NewGuid(),"A",50);
        var near=new AdaptiveCandidate(Guid.NewGuid(),"A",50);
        var uncovered=new AdaptiveCandidate(Guid.NewGuid(),"B",54);
        Assert.Equal(uncovered,AdaptiveQuestionSelector.Select([seen,near,uncovered],50,[new(seen.Id,"A")],["A","B"]));
        Assert.False(AdaptiveQuestionSelector.CoversKeyTopics(["A","A"],["A","B"]));
        Assert.True(AdaptiveQuestionSelector.CoversKeyTopics(["A","B","A"],["A","B"]));
    }
    [Theory]
    [InlineData("2,5","2.50",0,true)] [InlineData("-3","-3.000",0,true)]
    [InlineData("1.000001","1",0.000001,true)] [InlineData("1.000002","1",0.000001,false)]
    public void NumericAnswersHaveInvariantDecimalSemantics(string actual,string expected,double tolerance,bool correct)
        => Assert.Equal(correct,QuestionAnswerRules.Evaluate("Numeric",expected,actual,[],(decimal)tolerance));
    [Theory]
    [InlineData("NaN")] [InlineData("1e8")] [InlineData("1/2")] [InlineData("1,2.3")]
    [InlineData("-79228162514264337593543950335")] [InlineData("1000000000001")]
    public void InvalidNumbersDoNotCrashOrBecomeValidAnswers(string value)
    {
        Assert.False(QuestionAnswerRules.TryNumber(value,out _));
        Assert.Throws<BusinessRuleException>(()=>QuestionAnswerRules.Evaluate("Numeric","1",value,[],0));
    }
    [Fact]
    public void AnswerTypeAndOptionsMustAgree()
    {
        QuestionAnswerRules.Validate("SingleChoice","2",["1","2","3","4"],0);
        QuestionAnswerRules.Validate("Numeric","2,5",[],0);
        Assert.Throws<BusinessRuleException>(()=>QuestionAnswerRules.Validate("Numeric","2",[],0.0000001m));
        Assert.Throws<BusinessRuleException>(()=>QuestionAnswerRules.Validate("SingleChoice","2",["1","2","3"," 4"],0));
        Assert.Throws<BusinessRuleException>(()=>QuestionAnswerRules.Validate("Numeric","2",["1","2","3","4"],0));
        Assert.Throws<BusinessRuleException>(()=>QuestionAnswerRules.Validate("SingleChoice","5",["1","2","3","4"],0));
        Assert.Throws<BusinessRuleException>(()=>QuestionAnswerRules.Validate("Numeric","2",[],-0.1m));
    }
    [Theory]
    [InlineData(14.4,"Starter")] [InlineData(14.5,"Elementary")] [InlineData(34.5,"Intermediate")]
    [InlineData(54.5,"Advanced")] [InlineData(74.5,"Proficient")] [InlineData(89.5,"Master")]
    public void QuestionRankUsesSameRoundingAndBoundariesAsStudentRating(double difficulty,string expected)
        => Assert.Equal(expected,QuestionAnswerRules.RankFor(difficulty));
    [Theory]
    [InlineData(5,"5–8")] [InlineData(8,"5–8")] [InlineData(9,"9–12")] [InlineData(15,"13–15")]
    [InlineData(16,"16–17")] [InlineData(18,"18+")] [InlineData(100,"18+")]
    public void CohortBoundariesResolveExactlyOnce(int age,string name)
        => Assert.Equal(name,AgeCohortPolicy.Resolve(AgeCohortPolicy.Defaults,age).Name);
    [Fact]
    public void CohortPoliciesRejectGapsOverlapsDuplicateNamesAndMissingAges()
    {
        Assert.Throws<BusinessRuleException>(()=>AgeCohortPolicy.Validate([new("A",5,10),new("B",12,100)]));
        Assert.Throws<BusinessRuleException>(()=>AgeCohortPolicy.Validate([new("A",5,11),new("B",11,100)]));
        Assert.Throws<BusinessRuleException>(()=>AgeCohortPolicy.Validate([new("A",5,10),new("a",11,100)]));
        Assert.Throws<BusinessRuleException>(()=>AgeCohortPolicy.Validate([new("A",6,100)]));
        Assert.Throws<BusinessRuleException>(()=>AgeCohortPolicy.Resolve(AgeCohortPolicy.Defaults,4));
        Assert.Equal("Школярі",AgeCohortPolicy.Resolve([new("Школярі",5,17),new("Дорослі",18,100)],17).Name);
    }
    [Fact]
    public void ExternalSmtpCannotDisableTlsEvenWithLocalTestFlag()
    {
        var settings=new MailSettings {Mode="Smtp",Host="smtp.gmail.com",FromEmail="sender@example.test",UserName="sender",Password="secret",Security="None",AllowInsecureLocal=true};
        Assert.Throws<InvalidOperationException>(()=>settings.Validate(true));
        settings.Security="StartTls";settings.Validate(false);
        settings.Security="None";settings.Host="127.0.0.1";settings.Validate(true);
        Assert.Throws<InvalidOperationException>(()=>settings.Validate(false));
    }
}
