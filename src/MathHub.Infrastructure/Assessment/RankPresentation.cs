namespace MathHub.Infrastructure.Assessment;

public static class RankPresentation
{
    public static string Ukrainian(string value)
    {
        var parts=value.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length==0)return value;
        var name=parts[0] switch {"Starter"=>"Початковий","Elementary"=>"Базовий","Intermediate"=>"Середній","Advanced"=>"Просунутий","Proficient"=>"Професійний","Master"=>"Майстерний",_=>parts[0]};
        var stage=parts.Length>1 ? parts[1] switch {"Core"=>"Основний етап","−" or "-"=>"Початковий етап","+"=>"Завершальний етап",_=>parts[1]} : "";
        return stage.Length==0?name:name+" · "+stage;
    }
}
