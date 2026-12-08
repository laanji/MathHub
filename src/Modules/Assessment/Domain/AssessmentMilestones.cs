namespace MathHub.Modules.Assessment.Domain;

public static class AssessmentMilestones
{
    public static readonly string[] RankNames = ["Starter","Elementary","Intermediate","Advanced","Proficient","Master"];
    public static string? NextRank(int score)
    {
        var index=Array.IndexOf(RankNames,RankResolver.Resolve(new(score)).Name);
        return index < RankNames.Length-1 ? RankNames[index+1] : null;
    }
    public static bool CanChallenge(int correct,int total) => total>0 && correct>=0 && correct<=total && correct*100>=total*90;
    public static (int NextScore,int Percent) Progress(int score)
    {
        var r=RankResolver.Resolve(new(score));
        var next=Math.Min(100,r.End+1);
        return score==100 ? (100,100) : (next,(score-r.Start)*100/(next-r.Start));
    }
    public static bool IsPromotion(int before,int after)
    {
        var a=RankResolver.Resolve(new(before));var b=RankResolver.Resolve(new(after));
        return after>before && (a.Name!=b.Name || a.SubRank!=b.SubRank);
    }
}
