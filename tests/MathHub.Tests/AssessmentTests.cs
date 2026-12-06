using Xunit;
using MathHub.Modules.Assessment.Domain;
using MathHub.Modules.Assessment.Application;
using MathHub.SharedKernel.Domain;
namespace MathHub.Tests;
public sealed class AssessmentTests
{
 [Theory]
 [InlineData(1,true,54)] [InlineData(5,false,46)] [InlineData(6,true,52)]
 [InlineData(10,false,48)] [InlineData(11,true,51)] [InlineData(20,false,49)]
 public void EqualDifficultyUsesSpecifiedK(int answer,bool correct,double expected)
 => Assert.Equal(expected,new EloScoringEngine().Update(50,50,correct,answer),10);
 [Fact] public void HardCorrectAnswerRewardsMoreThanEasyOne()
 {var e=new EloScoringEngine();Assert.True(e.Update(50,80,true,1)>e.Update(50,20,true,1));}
 [Theory] [InlineData(0,false,0)] [InlineData(100,true,100)]
 public void ScoreNeverLeavesScale(double theta,bool correct,double expected)
 =>Assert.Equal(expected,new EloScoringEngine().Update(theta,theta,correct,1));
 [Theory] [InlineData(-1,50,1)] [InlineData(101,50,1)] [InlineData(50,-1,1)] [InlineData(50,101,1)] [InlineData(50,50,0)] [InlineData(double.NaN,50,1)] [InlineData(50,double.PositiveInfinity,1)]
 public void InvalidEloInputsRejected(double theta,double difficulty,int number)
 =>Assert.Throws<BusinessRuleException>(()=>new EloScoringEngine().Update(theta,difficulty,true,number));
 [Theory] [InlineData(-10,0)] [InlineData(0,0)] [InlineData(0.49,0)] [InlineData(0.5,1)] [InlineData(49.5,50)] [InlineData(99.5,100)] [InlineData(150,100)]
 public void EstimateIsClampedAndRoundedAwayFromZero(double estimate,int expected)=>Assert.Equal(expected,MathScore.FromEstimate(estimate).Value);
 [Theory] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)] [InlineData(double.NegativeInfinity)]
 public void NonFiniteEstimateRejected(double estimate)=>Assert.Throws<BusinessRuleException>(()=>MathScore.FromEstimate(estimate));
 public static TheoryData<int> AllScores=>new(Enumerable.Range(0,101));
 [Theory] [MemberData(nameof(AllScores))]
 public void EveryScoreHasExactlyOneContainingRank(int value)
 {var rank=RankResolver.Resolve(MathScore.FromEstimate(value));Assert.InRange(value,rank.Start,rank.End);Assert.Contains(rank.SubRank,new[]{"−","Core","+"});}
 [Theory] [InlineData(0,"S")] [InlineData(14,"S")] [InlineData(15,"E")] [InlineData(34,"E")] [InlineData(35,"I")] [InlineData(54,"I")] [InlineData(55,"A")] [InlineData(74,"A")] [InlineData(75,"P")] [InlineData(89,"P")] [InlineData(90,"M")] [InlineData(100,"M")]
 public void RankBoundaryMatchesSpecification(int score,string code)=>Assert.Equal(code,RankResolver.Resolve(MathScore.FromEstimate(score)).Code);
 [Fact] public void PreviewCombinesEngineRoundingAndRank()
 {var p=new ScorePreviewService(new EloScoringEngine()).Calculate(50,50,true);Assert.Equal(54,p.MathScore);Assert.Equal("I",p.Rank.Code);}
 [Theory] [InlineData("","Topic","2",1,50)] [InlineData("Question","","2",1,50)] [InlineData("Question","Topic","",1,50)] [InlineData("Q","T","2",0,50)] [InlineData("Q","T","2",1,101)] [InlineData("Q","T","2",1,double.NaN)]
 public void BadQuestionRejected(string text,string topic,string answer,int version,double difficulty)=>Assert.Throws<BusinessRuleException>(()=>new Question(text,topic,difficulty,answer,version));
 [Fact] public void QuestionTrimsAnswersAndCanBeArchived()
 {var q=new Question(" Q "," T ",20," Answer ");Assert.True(q.Evaluate(" answer "));Assert.False(q.Evaluate("other"));Assert.False(q.Evaluate(null!));q.Archive();Assert.False(q.IsActive);Assert.Equal("Q",q.Text);}
 [Fact] public void SessionRejectsEmptyStudent()=>Assert.Throws<BusinessRuleException>(()=>new TestSession(Guid.Empty,50));
 [Theory] [InlineData(double.NaN)] [InlineData(-1)] [InlineData(101)]
 public void SessionRejectsInvalidInitialEstimate(double initial)=>Assert.Throws<BusinessRuleException>(()=>new TestSession(Guid.NewGuid(),initial));
 [Fact] public void RepeatedAnswerIsIdempotentEvenWithStaleVersion()
 {var s=new TestSession(Guid.NewGuid(),50);var q=Guid.NewGuid();var id=Guid.NewGuid();var e=new EloScoringEngine();var a=s.Submit(q,1,50,true,id,0,e);Assert.Same(a,s.Submit(q,1,50,true,id,0,e));Assert.Single(s.Answers);}
 [Fact] public void ReusedRequestWithDifferentPayloadRejected()
 {var s=new TestSession(Guid.NewGuid(),50);var q=Guid.NewGuid();var id=Guid.NewGuid();var e=new EloScoringEngine();s.Submit(q,1,50,true,id,0,e);Assert.Throws<BusinessRuleException>(()=>s.Submit(q,1,50,false,id,1,e));}
 [Fact] public void DuplicateQuestionAndStaleVersionRejected()
 {var s=new TestSession(Guid.NewGuid(),50);var q=Guid.NewGuid();var e=new EloScoringEngine();s.Submit(q,1,50,true,Guid.NewGuid(),0,e);Assert.Throws<BusinessRuleException>(()=>s.Submit(q,1,50,true,Guid.NewGuid(),1,e));Assert.Throws<BusinessRuleException>(()=>s.Submit(Guid.NewGuid(),1,50,true,Guid.NewGuid(),0,e));}
 [Fact] public void InvalidAnswerIdentifiersRejected()
 {var s=new TestSession(Guid.NewGuid(),50);var e=new EloScoringEngine();Assert.Throws<BusinessRuleException>(()=>s.Submit(Guid.Empty,1,50,true,Guid.NewGuid(),0,e));Assert.Throws<BusinessRuleException>(()=>s.Submit(Guid.NewGuid(),0,50,true,Guid.NewGuid(),0,e));Assert.Throws<BusinessRuleException>(()=>s.Submit(Guid.NewGuid(),1,50,true,Guid.Empty,0,e));}
 [Fact] public void StableSessionFinishesAtFifteenAndRejectsNewAnswers()
 {var s=new TestSession(Guid.NewGuid(),50);var e=new ConstantEngine();for(int i=0;i<15;i++)s.Submit(Guid.NewGuid(),1,50,true,Guid.NewGuid(),i,e);Assert.Equal(TestStatus.Completed,s.Status);Assert.Equal(50,s.Result!.Value.Value);Assert.Throws<BusinessRuleException>(()=>s.Submit(Guid.NewGuid(),1,50,true,Guid.NewGuid(),15,e));}
 [Fact] public void UnstableSessionFinishesAtTwenty()
 {var s=new TestSession(Guid.NewGuid(),10);for(int i=0;i<20;i++)s.Submit(Guid.NewGuid(),1,50,true,Guid.NewGuid(),i,new IncreasingEngine());Assert.Equal(TestStatus.Completed,s.Status);Assert.Equal(50,s.Result!.Value.Value);}
 [Fact] public void ExhaustedBankBeforeFifteenHasNoResult()
 {var s=new TestSession(Guid.NewGuid(),50);s.MarkBankExhausted();Assert.Equal(TestStatus.InsufficientData,s.Status);Assert.Null(s.Result);s.MarkBankExhausted();Assert.Equal(TestStatus.InsufficientData,s.Status);}
 [Fact] public void RestorePreservesAnswerHistory()
 {var id=Guid.NewGuid();var a=new TestAnswer(Guid.NewGuid(),2,20,true,30,Guid.NewGuid());var s=TestSession.Restore(id,Guid.NewGuid(),30,TestStatus.Completed,new[]{a});Assert.Equal(id,s.Id);Assert.Equal(1,s.Version);Assert.Equal(30,s.Result!.Value.Value);Assert.Equal(a,s.Answers[0]);}
 private sealed class ConstantEngine:IScoringEngine {public double Update(double theta,double difficulty,bool correct,int answerNumber)=>theta;}
 private sealed class IncreasingEngine:IScoringEngine {public double Update(double theta,double difficulty,bool correct,int answerNumber)=>theta+2;}
}
